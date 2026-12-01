using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CeMSe.ReportesFlota.Aplicacion.Puertos;
using CeMSe.ReportesFlota.Aplicacion.Seguridad;
using CeMSe.ReportesFlota.Dominio.Seguridad;
using CeMSe.ReportesFlota.Infraestructura.Sistema;

namespace CeMSe.ReportesFlota.Infraestructura.Seguridad;

/// <summary>
/// Implementa usuarios.sec: contraseñas con PBKDF2, estructura firmada por el Administrador,
/// credenciales firmadas por cada usuario y claves de nivel envueltas para cada destinatario.
/// Ver docs/05 §4.4.
/// </summary>
public sealed class RepositorioUsuariosArchivo(
    IConfiguracion configuracion, EstadoLocal estadoLocal, IReloj reloj, int iteracionesPbkdf2 = RepositorioUsuariosArchivo.IteracionesRecomendadas)
    : IRepositorioUsuarios
{
    /// <summary>Recomendación OWASP para PBKDF2-SHA256.</summary>
    public const int IteracionesRecomendadas = 600_000;

    private const string Formato = "CeMSe.ReportesFlota.Usuarios";

    // TEMPORAL (migración de nombre, 2026-11-29): FormatoAnterior, ClaveOfuscacionAnterior y Convertir se eliminan cuando
    // todos los usuarios.sec estén convertidos al formato nuevo. Ver docs/05 §10.
    /// <summary>Formato de cuando la aplicación se llamaba IncidentesTrafico: se lee y se convierte al nuevo al abrirlo.</summary>
    private const string FormatoAnterior = "IncidentesTrafico.Usuarios";
    private const int VersionFormato = 1;
    private const int BytesClaveRecuperacion = 20;

    /// <summary>
    /// Clave fija de la aplicación para que el archivo no sea legible a simple vista.
    /// Es solo ofuscación: la protección real son los hashes, las firmas y las claves envueltas.
    /// </summary>
    internal static readonly byte[] ClaveOfuscacion = SHA256.HashData(Encoding.UTF8.GetBytes("CeMSe.ReportesFlota/usuarios.sec/v1"));

    internal static readonly byte[] ClaveOfuscacionAnterior = SHA256.HashData(Encoding.UTF8.GetBytes("IncidentesTrafico/usuarios.sec/v1"));

    public bool Existe() => RutaConfigurada() is { } ruta && File.Exists(ruta);

    public ArchivoUsuarios Cargar() => Interpretar(LeerCrudo());

    /// <summary>Clave pública de auditoría ya verificada (firma y huella), para cifrar el log.</summary>
    internal byte[] ClavePublicaAuditoria() => Cripto.DeB64(Decodificar(LeerCrudo()).Estructura.ClavePublicaAuditoria);

    /// <summary>Carpeta donde está usuarios.sec (el log va junto a él si no se configura otra).</summary>
    internal string? CarpetaArchivoUsuarios()
    {
        if (RutaConfigurada() is { } ruta)
        {
            return Path.GetDirectoryName(Path.GetFullPath(ruta));
        }
        else
        {
            return null;
        }
    }

    public LlavesUsuario? Verificar(ArchivoUsuarios archivo, Guid idUsuario, string contrasena)
    {
        var contenido = LeerVersion(archivo);
        var usuario = contenido.Estructura.Usuarios.FirstOrDefault(u => u.Id == idUsuario);
        if (usuario is null || !contenido.Credenciales.TryGetValue(idUsuario, out var credencial))
        {
            return null;
        }

        var (verificador, claveEnvoltura) = Cripto.DerivarDeContrasena(
            contrasena, Cripto.DeB64(credencial.Sal), credencial.Iteraciones);
        try
        {
            if (!CryptographicOperations.FixedTimeEquals(verificador, Cripto.DeB64(credencial.Verificador)))
            {
                return null;
            }

            var personales = AbrirPersonales(claveEnvoltura, credencial);
            if (personales is null)
            {
                return null;
            }
            else
            {
                return DesbloquearNivel(usuario, personales);
            }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(verificador);
            CryptographicOperations.ZeroMemory(claveEnvoltura);
        }
    }

    public InstalacionPrevia? InstalacionPrevia()
    {
        if (estadoLocal.LeerAncla() is null)
        {
            return null;
        }

        string? rutaAnterior = null;
        if (estadoLocal.LeerInstalacion() is { } anclada)
        {
            rutaAnterior = anclada.RutaArchivoUsuarios;
        }

        return new InstalacionPrevia(rutaAnterior);
    }

    public ClaveRecuperacion Inicializar(Usuario administrador, string contrasena, string maquina, bool reemplazaInstalacionPrevia = false)
    {
        ArgumentNullException.ThrowIfNull(administrador);
        var ruta = RutaObligatoria();
        if (File.Exists(ruta))
        {
            throw new ArchivoUsuariosInvalidoException("Ya existe un archivo de usuarios en esa ubicación.");
        }

        if (!reemplazaInstalacionPrevia && estadoLocal.LeerAncla() is not null)
        {
            throw new ArchivoUsuariosInvalidoException(
                "Esta máquina ya tuvo un archivo de usuarios. Restáuralo o reinstala de forma deliberada.");
        }

        var firma = Cripto.NuevoRsa();
        var auditoria = Cripto.NuevoRsa();
        var claveRecuperacion = NuevaClaveRecuperacion();
        var sistema = new LlavesSistemaDto(Cripto.B64(firma.Privada), Cripto.B64(auditoria.Privada));

        var (usuario, credencial) = CrearCuenta(administrador, contrasena, debeCambiar: false,
            firma.Privada, auditoria.Privada);
        var estructura = new EstructuraDto(
            Revision: 1,
            reloj.Ahora,
            administrador.CreadoPor,
            maquina,
            Cripto.B64(firma.Publica),
            Cripto.B64(auditoria.Publica),
            EnvolverRecuperacion(claveRecuperacion, sistema),
            [usuario],
            [maquina]);

        Guardar(ruta, versionEsperada: null, firma.Privada, estructura, new() { [usuario.Id.ToString()] = credencial });
        estadoLocal.GuardarAncla(Cripto.Huella(firma.Publica));
        AnclarInstalacion(estructura.ClavePublicaAuditoria);
        CryptographicOperations.ZeroMemory(firma.Privada);
        CryptographicOperations.ZeroMemory(auditoria.Privada);
        return new ClaveRecuperacion(claveRecuperacion);
    }

    public LlavesUsuario? DesbloquearConRecuperacion(ArchivoUsuarios archivo, string claveRecuperacion)
    {
        var recuperacion = LeerVersion(archivo).Estructura.Recuperacion;
        var (_, clave) = Cripto.DerivarDeContrasena(
            NormalizarClaveRecuperacion(claveRecuperacion), Cripto.DeB64(recuperacion.Sal), recuperacion.Iteraciones);
        try
        {
            var datos = Cripto.Abrir(clave, recuperacion.Sobre);
            if (datos is null)
            {
                return null;
            }

            var sistema = Json.Leer<LlavesSistemaDto>(datos);
            CryptographicOperations.ZeroMemory(datos);
            return new LlavesUsuario(Guid.Empty, null, null, Cripto.DeB64(sistema.Auditoria), Cripto.DeB64(sistema.Firma));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(clave);
        }
    }

    public void CambiarContrasenaPropia(ArchivoUsuarios archivo, LlavesUsuario llaves, string nuevaContrasena)
    {
        ArgumentNullException.ThrowIfNull(llaves);
        if (llaves.PrivadaCifrado is null || llaves.PrivadaVerificacion is null)
        {
            throw new InvalidOperationException("Las claves no pertenecen a un usuario.");
        }

        var crudo = LeerCrudo();
        ComprobarVersion(crudo, archivo);
        var credencial = Credencial(llaves.IdUsuario, nuevaContrasena, debeCambiar: false,
            llaves.PrivadaCifrado, llaves.PrivadaVerificacion);
        var credenciales = new Dictionary<string, FirmadoDto>(crudo.Archivo.Credenciales)
        {
            [llaves.IdUsuario.ToString()] = credencial,
        };
        Escribir(crudo.Ruta, crudo.Version, crudo.Archivo with { Credenciales = credenciales });
    }

    public void Aplicar(ArchivoUsuarios archivo, LlavesUsuario llavesAdministrador, CambioUsuarios cambio)
    {
        ArgumentNullException.ThrowIfNull(llavesAdministrador);
        ArgumentNullException.ThrowIfNull(cambio);
        var claveFirma = llavesAdministrador.PrivadaFirma;
        if (claveFirma is null)
        {
            throw new InvalidOperationException("Hace falta la clave de firma del Administrador.");
        }

        var crudo = LeerCrudo();
        ComprobarVersion(crudo, archivo);
        var contenido = Decodificar(crudo);
        var usuarios = contenido.Estructura.Usuarios.ToList();
        var credenciales = new Dictionary<string, FirmadoDto>(crudo.Archivo.Credenciales);
        var maquinas = contenido.Estructura.Maquinas().ToList();

        switch (cambio)
        {
            case CrearUsuario crear:
                var (nuevo, credencial) = CrearCuenta(crear.Usuario, crear.ContrasenaTemporal, crear.DebeCambiarContrasena,
                    claveFirma, llavesAdministrador.PrivadaAuditoria);
                usuarios.Add(nuevo);
                credenciales[nuevo.Id.ToString()] = credencial;
                break;
            case CambiarNivel nivel:
                Reemplazar(usuarios, nivel.IdUsuario, u => ConSobres(u with { Nivel = nivel.Nivel }, claveFirma, llavesAdministrador.PrivadaAuditoria));
                break;
            case RestablecerContrasena restablecer:
                var actual = usuarios.First(u => u.Id == restablecer.IdUsuario);
                var (rehecho, nuevaCredencial) = CrearCuenta(ADominio(actual), restablecer.ContrasenaTemporal, debeCambiar: true,
                    claveFirma, llavesAdministrador.PrivadaAuditoria);
                Reemplazar(usuarios, actual.Id, _ => rehecho);
                credenciales[actual.Id.ToString()] = nuevaCredencial;
                break;
            case CambiarEstado estado:
                Reemplazar(usuarios, estado.IdUsuario, u => u with { Activo = estado.Activo });
                break;
            case AutorizarMaquina autorizar:
                if (!maquinas.Contains(autorizar.Maquina, StringComparer.OrdinalIgnoreCase))
                {
                    maquinas.Add(autorizar.Maquina);
                }

                break;
            case QuitarMaquina quitar:
                maquinas.RemoveAll(m => string.Equals(m, quitar.Maquina, StringComparison.OrdinalIgnoreCase));
                if (maquinas.Count == 0)
                {
                    throw new InvalidOperationException("Debe quedar al menos una máquina autorizada.");
                }

                break;
            default:
                throw new NotSupportedException($"Cambio no soportado: {cambio.GetType().Name}");
        }

        var estructura = contenido.Estructura with
        {
            Revision = contenido.Estructura.Revision + 1,
            Modificado = reloj.Ahora,
            ModificadoPor = cambio.Autor,
            MaquinaAutorizada = maquinas[0],
            MaquinasAutorizadas = maquinas,
            Usuarios = usuarios,
        };
        Guardar(crudo.Ruta, crudo.Version, claveFirma, estructura, credenciales);
    }

    // ───────────────────────── Lectura y verificación ─────────────────────────

    private sealed record Crudo(string Ruta, string Version, ArchivoDto Archivo);

    private sealed record Contenido(EstructuraDto Estructura, Dictionary<Guid, CredencialDto> Credenciales, Dictionary<Guid, bool> Integras);

    private Crudo LeerCrudo()
    {
        var ruta = RutaObligatoria();
        if (!File.Exists(ruta))
        {
            throw new ArchivoUsuariosInvalidoException($"No se encontró el archivo de usuarios en \"{ruta}\".");
        }

        byte[] bytes;
        try
        {
            using var flujo = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var memoria = new MemoryStream();
            flujo.CopyTo(memoria);
            bytes = memoria.ToArray();
        }
        catch (IOException ex)
        {
            throw new ArchivoUsuariosInvalidoException(
                "No se pudo leer el archivo de usuarios. Verifica que OneDrive lo haya descargado.", ex);
        }

        try
        {
            var exterior = Json.Leer<ExteriorDto>(bytes);
            var anterior = exterior.Formato == FormatoAnterior;
            if ((exterior.Formato != Formato && !anterior) || exterior.Version != VersionFormato)
            {
                throw new ArchivoUsuariosInvalidoException("El archivo de usuarios tiene un formato desconocido.");
            }

            byte[] claveOfuscacion;
            if (anterior)
            {
                claveOfuscacion = ClaveOfuscacionAnterior;
            }
            else
            {
                claveOfuscacion = ClaveOfuscacion;
            }

            var interior = Cripto.Abrir(claveOfuscacion, exterior.Contenido);
            if (interior is null)
            {
                throw new ArchivoUsuariosInvalidoException("El archivo de usuarios está dañado o fue alterado.");
            }

            var archivo = Json.Leer<ArchivoDto>(interior);
            var version = Convert.ToHexString(SHA256.HashData(bytes));
            if (anterior)
            {
                version = Convertir(ruta, version, archivo);
            }

            return new Crudo(ruta, version, archivo);
        }
        catch (Exception ex) when (ex is JsonException or FormatException or NotSupportedException)
        {
            throw new ArchivoUsuariosInvalidoException("El archivo de usuarios está dañado.", ex);
        }
    }

    /// <summary>
    /// Reescribe un usuarios.sec del formato anterior con el formato nuevo. El contenido firmado no cambia (mismas cuentas,
    /// firmas y claves); solo la envoltura exterior. Si no se puede (otra máquina lo cambió, sin acceso), se sigue usando el
    /// anterior y se intenta la próxima vez.
    /// </summary>
    /// <returns>La versión (huella) del archivo tal como quedó.</returns>
    private static string Convertir(string ruta, string versionLeida, ArchivoDto archivo)
    {
        try
        {
            Escribir(ruta, versionLeida, archivo);
            return Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(ruta)));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ConflictoArchivoUsuariosException or EscrituraFallidaException)
        {
            return versionLeida;
        }
    }

    private Contenido Decodificar(Crudo crudo)
    {
        try
        {
            var bytesEstructura = Cripto.DeB64(crudo.Archivo.Estructura.Datos);
            var estructura = Json.Leer<EstructuraDto>(bytesEstructura);
            var publicaFirma = Cripto.DeB64(estructura.ClavePublicaFirma);
            if (!Cripto.VerificarRsa(publicaFirma, bytesEstructura, Cripto.DeB64(crudo.Archivo.Estructura.Firma)))
            {
                throw new ArchivoUsuariosInvalidoException(
                    "La firma del archivo de usuarios no es válida: alguien lo modificó fuera de la aplicación.");
            }

            ComprobarAncla(publicaFirma);
            AnclarInstalacion(estructura.ClavePublicaAuditoria);

            var credenciales = new Dictionary<Guid, CredencialDto>();
            var integras = new Dictionary<Guid, bool>();
            foreach (var usuario in estructura.Usuarios)
            {
                var credencial = LeerCredencial(crudo.Archivo, usuario);
                integras[usuario.Id] = credencial is not null;
                if (credencial is not null)
                {
                    credenciales[usuario.Id] = credencial;
                }
            }

            return new Contenido(estructura, credenciales, integras);
        }
        catch (Exception ex) when (ex is JsonException or FormatException or CryptographicException)
        {
            throw new ArchivoUsuariosInvalidoException("El archivo de usuarios está dañado.", ex);
        }
    }

    private static CredencialDto? LeerCredencial(ArchivoDto archivo, UsuarioDto usuario)
    {
        if (!archivo.Credenciales.TryGetValue(usuario.Id.ToString(), out var firmada))
        {
            return null;
        }

        var datos = Cripto.DeB64(firmada.Datos);
        if (!Cripto.VerificarEcdsa(Cripto.DeB64(usuario.PublicaVerificacion), datos, Cripto.DeB64(firmada.Firma)))
        {
            return null;
        }

        var credencial = Json.Leer<CredencialDto>(datos);
        if (credencial.IdUsuario == usuario.Id)
        {
            return credencial;
        }
        else
        {
            return null;
        }
    }

    /// <summary>Recuerda dónde avisar si después falta usuarios.sec (ver <see cref="EstadoLocal.LeerInstalacion"/>).</summary>
    private void AnclarInstalacion(string clavePublicaAuditoria)
    {
        if (RutaConfigurada() is not { } ruta)
        {
            return;
        }

        string? carpetaLog = null;
        if (configuracion.Cargar() is { } actual)
        {
            carpetaLog = actual.CarpetaAuditoria;
        }

        if (carpetaLog is null)
        {
            carpetaLog = CarpetaArchivoUsuarios();
        }

        string? rutaLog = null;
        if (carpetaLog is not null)
        {
            rutaLog = Path.Combine(carpetaLog, Auditoria.RegistroAuditoriaArchivo.ArchivoDeMaquina(Environment.MachineName));
        }

        estadoLocal.GuardarInstalacion(new InstalacionAnclada(Path.GetFullPath(ruta), clavePublicaAuditoria, rutaLog));
    }

    /// <summary>La primera vez se ancla la huella; después, una clave de firma distinta es una alerta.</summary>
    private void ComprobarAncla(byte[] publicaFirma)
    {
        var huella = Cripto.Huella(publicaFirma);
        var anclada = estadoLocal.LeerAncla();
        if (anclada is null)
        {
            estadoLocal.GuardarAncla(huella);
        }
        else if (!string.Equals(anclada, huella, StringComparison.Ordinal))
        {
            throw new ArchivoUsuariosInvalidoException(
                "El archivo de usuarios está firmado con una clave distinta a la conocida en esta máquina. " +
                "Puede ser un archivo reemplazado: avisa al Administrador.");
        }
    }

    private ArchivoUsuarios Interpretar(Crudo crudo)
    {
        var contenido = Decodificar(crudo);
        var cuentas = contenido.Estructura.Usuarios
            .Select(u => new CuentaUsuario(
                ADominio(u),
                DebeCambiarContrasena(contenido, u.Id),
                contenido.Integras[u.Id]))
            .ToList();
        return new ArchivoUsuarios(
            cuentas, contenido.Estructura.Maquinas(),
            Cripto.Huella(Cripto.DeB64(contenido.Estructura.ClavePublicaFirma)), crudo.Version);
    }

    private Contenido LeerVersion(ArchivoUsuarios archivo)
    {
        var crudo = LeerCrudo();
        ComprobarVersion(crudo, archivo);
        return Decodificar(crudo);
    }

    private static void ComprobarVersion(Crudo crudo, ArchivoUsuarios archivo)
    {
        if (!string.Equals(crudo.Version, archivo.Version, StringComparison.Ordinal))
        {
            throw new ConflictoArchivoUsuariosException();
        }
    }

    // ───────────────────────── Construcción ─────────────────────────

    private (UsuarioDto Usuario, FirmadoDto Credencial) CrearCuenta(
        Usuario usuario, string contrasena, bool debeCambiar, byte[] privadaFirma, byte[]? privadaAuditoria)
    {
        var cifrado = Cripto.NuevoRsa();
        var verificacion = Cripto.NuevoEcdsa();
        var dto = new UsuarioDto(
            usuario.Id, usuario.NombreUsuario, usuario.NombreCompleto, usuario.Nivel, usuario.Activo,
            usuario.FechaCreacion, usuario.CreadoPor, Cripto.B64(cifrado.Publica), Cripto.B64(verificacion.Publica),
            SobreAuditoria: null, SobreFirma: null);
        var credencial = Credencial(usuario.Id, contrasena, debeCambiar, cifrado.Privada, verificacion.Privada);
        CryptographicOperations.ZeroMemory(cifrado.Privada);
        CryptographicOperations.ZeroMemory(verificacion.Privada);
        return (ConSobres(dto, privadaFirma, privadaAuditoria), credencial);
    }

    /// <summary>Envuelve para el usuario las claves que corresponden a su nivel (y quita las que no).</summary>
    private static UsuarioDto ConSobres(UsuarioDto usuario, byte[] privadaFirma, byte[]? privadaAuditoria)
    {
        var publica = Cripto.DeB64(usuario.PublicaCifrado);
        SobreHibrido? sobreAuditoria = null;
        if (Permisos.RecibeClaveDeAuditoria(usuario.Nivel))
        {
            if (privadaAuditoria is null)
            {
                throw new InvalidOperationException("Hace falta la clave de auditoría para dar este nivel.");
            }

            sobreAuditoria = Cripto.CifrarPara(publica, privadaAuditoria);
        }

        SobreHibrido? sobreFirma = null;
        if (Permisos.RecibeClaveDeFirma(usuario.Nivel))
        {
            sobreFirma = Cripto.CifrarPara(publica, privadaFirma);
        }

        return usuario with { SobreAuditoria = sobreAuditoria, SobreFirma = sobreFirma };
    }

    private FirmadoDto Credencial(Guid idUsuario, string contrasena, bool debeCambiar, byte[] privadaCifrado, byte[] privadaVerificacion)
    {
        var sal = Cripto.Aleatorio(Cripto.BytesSal);
        var (verificador, claveEnvoltura) = Cripto.DerivarDeContrasena(contrasena, sal, iteracionesPbkdf2);
        var personales = Json.Bytes(new LlavesPersonalesDto(Cripto.B64(privadaCifrado), Cripto.B64(privadaVerificacion)));
        var credencial = new CredencialDto(
            idUsuario, Cripto.B64(sal), iteracionesPbkdf2, Cripto.B64(verificador),
            Cripto.Sellar(claveEnvoltura, personales, idUsuario.ToByteArray()), debeCambiar, reloj.Ahora);
        CryptographicOperations.ZeroMemory(claveEnvoltura);
        CryptographicOperations.ZeroMemory(personales);

        var datos = Json.Bytes(credencial);
        return new FirmadoDto(Cripto.B64(datos), Cripto.B64(Cripto.FirmarEcdsa(privadaVerificacion, datos)));
    }

    private static LlavesPersonalesDto? AbrirPersonales(byte[] claveEnvoltura, CredencialDto credencial)
    {
        var datos = Cripto.Abrir(claveEnvoltura, credencial.PrivadasPersonales, credencial.IdUsuario.ToByteArray());
        if (datos is null)
        {
            return null;
        }

        var personales = Json.Leer<LlavesPersonalesDto>(datos);
        CryptographicOperations.ZeroMemory(datos);
        return personales;
    }

    private static LlavesUsuario? DesbloquearNivel(UsuarioDto usuario, LlavesPersonalesDto personales)
    {
        var privadaCifrado = Cripto.DeB64(personales.Cifrado);
        byte[]? auditoria = null;
        byte[]? firma = null;
        if (usuario.SobreAuditoria is not null && (auditoria = Cripto.Descifrar(privadaCifrado, usuario.SobreAuditoria)) is null)
        {
            return null;
        }

        if (usuario.SobreFirma is not null && (firma = Cripto.Descifrar(privadaCifrado, usuario.SobreFirma)) is null)
        {
            return null;
        }

        return new LlavesUsuario(usuario.Id, privadaCifrado, Cripto.DeB64(personales.Verificacion), auditoria, firma);
    }

    private RecuperacionDto EnvolverRecuperacion(string claveRecuperacion, LlavesSistemaDto sistema)
    {
        var sal = Cripto.Aleatorio(Cripto.BytesSal);
        var (_, clave) = Cripto.DerivarDeContrasena(NormalizarClaveRecuperacion(claveRecuperacion), sal, iteracionesPbkdf2);
        var datos = Json.Bytes(sistema);
        var sobre = Cripto.Sellar(clave, datos);
        CryptographicOperations.ZeroMemory(clave);
        CryptographicOperations.ZeroMemory(datos);
        return new RecuperacionDto(Cripto.B64(sal), iteracionesPbkdf2, sobre);
    }

    /// <summary>20 bytes aleatorios en Base32 (A–Z, 2–7), en 8 grupos de 4: fácil de imprimir y teclear.</summary>
    private static string NuevaClaveRecuperacion()
    {
        const string Alfabeto = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var bytes = Cripto.Aleatorio(BytesClaveRecuperacion);
        var texto = new StringBuilder();
        var buffer = 0;
        var bits = 0;
        foreach (var b in bytes)
        {
            buffer = (buffer << 8) | b;
            bits += 8;
            while (bits >= 5)
            {
                texto.Append(Alfabeto[(buffer >> (bits - 5)) & 31]);
                bits -= 5;
            }
        }

        CryptographicOperations.ZeroMemory(bytes);
        var sinGuiones = texto.ToString();
        return string.Join('-', Enumerable.Range(0, sinGuiones.Length / 4).Select(i => sinGuiones.Substring(i * 4, 4)));
    }

    private static string NormalizarClaveRecuperacion(string? clave)
    {
        if (clave is null)
        {
            return string.Empty;
        }

        return new string(clave.ToUpperInvariant().Where(char.IsLetterOrDigit).ToArray());
    }

    private static bool DebeCambiarContrasena(Contenido contenido, Guid idUsuario)
    {
        if (contenido.Credenciales.GetValueOrDefault(idUsuario) is { } credencial)
        {
            return credencial.DebeCambiarContrasena;
        }
        else
        {
            return false;
        }
    }

    private static void Reemplazar(List<UsuarioDto> usuarios, Guid id, Func<UsuarioDto, UsuarioDto> cambio)
    {
        var indice = usuarios.FindIndex(u => u.Id == id);
        if (indice < 0)
        {
            throw new ArchivoUsuariosInvalidoException("El usuario ya no existe en el archivo.");
        }

        usuarios[indice] = cambio(usuarios[indice]);
    }

    private static Usuario ADominio(UsuarioDto u) =>
        new(u.Id, u.NombreUsuario, u.NombreCompleto, u.Nivel, u.Activo, u.Creado, u.CreadoPor);

    // ───────────────────────── Escritura ─────────────────────────

    private static void Guardar(
        string ruta, string? versionEsperada, byte[] privadaFirma, EstructuraDto estructura, Dictionary<string, FirmadoDto> credenciales)
    {
        var datos = Json.Bytes(estructura);
        var firmada = new FirmadoDto(Cripto.B64(datos), Cripto.B64(Cripto.FirmarRsa(privadaFirma, datos)));
        Escribir(ruta, versionEsperada, new ArchivoDto(firmada, credenciales));
    }

    /// <summary>Comprueba que nadie cambió el archivo desde que se leyó y lo reemplaza de forma atómica.</summary>
    private static void Escribir(string ruta, string? versionEsperada, ArchivoDto archivo)
    {
        if (versionEsperada is not null && File.Exists(ruta)
            && !string.Equals(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(ruta))), versionEsperada, StringComparison.Ordinal))
        {
            throw new ConflictoArchivoUsuariosException();
        }

        var exterior = new ExteriorDto(Formato, VersionFormato, Cripto.Sellar(ClaveOfuscacion, Json.Bytes(archivo)));
        var bytes = Json.Bytes(exterior);
        EscrituraSegura.Reemplazar(ruta, temporal => File.WriteAllBytes(temporal, bytes), ".tmp");
    }

    private string? RutaConfigurada() => configuracion.Cargar()?.RutaArchivoUsuarios;

    private string RutaObligatoria()
    {
        var ruta = RutaConfigurada();
        if (ruta is null)
        {
            throw new ArchivoUsuariosInvalidoException("No está configurada la ubicación del archivo de usuarios.");
        }

        return ruta;
    }
}
