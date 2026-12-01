using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CeMSe.ReportesFlota.Aplicacion.Auditoria;
using CeMSe.ReportesFlota.Aplicacion.Seguridad;
using CeMSe.ReportesFlota.Infraestructura.Seguridad;
using CeMSe.ReportesFlota.Infraestructura.Sistema;

namespace CeMSe.ReportesFlota.Infraestructura.Auditoria;

/// <summary>Contenido de un evento, antes de cifrarse. Ver docs/05 §4.6.</summary>
internal sealed record EventoDto(
    DateTime FechaUtc,
    DateTime FechaLocal,
    string ZonaHoraria,
    string Accion,
    string? Usuario,
    string Maquina,
    string CuentaWindows,
    IReadOnlyDictionary<string, string> Detalle);

/// <summary>Una línea del log: secuencia, hash de la línea anterior y el evento cifrado.</summary>
internal sealed record LineaLogDto(long Secuencia, string HashAnterior, SobreHibrido Evento);

/// <summary>
/// Log en la carpeta de SharePoint, **uno por máquina** (CA-01): auditoria_&lt;MÁQUINA&gt;.alog, una línea JSON por evento.
/// Así dos máquinas nunca escriben el mismo archivo y OneDrive no genera conflictos. El auditoria.alog de antes de
/// CA-01 se sigue leyendo.
/// Cada evento se cifra con la clave pública de auditoría (cualquiera puede escribir; solo el Auditor
/// y el Administrador pueden leer) y queda encadenado al anterior para detectar borrados o cambios.
/// </summary>
public sealed class RegistroAuditoriaArchivo(
    IConfiguracion configuracion, RepositorioUsuariosArchivo usuarios, EstadoLocal estadoLocal, string? maquina = null)
    : IRegistroAuditoria, IArchivoAuditoria
{
    /// <summary>Log único de antes de CA-01; se sigue leyendo, ya no se escribe.</summary>
    public const string NombreArchivo = "auditoria.alog";

    private readonly string _maquina = MaquinaODefecto(maquina);

    /// <summary>"auditoria_PC-OPER-03.alog". Los caracteres no válidos en un nombre de archivo se cambian por "_".</summary>
    public static string ArchivoDeMaquina(string maquina) =>
        $"auditoria_{string.Concat(maquina.Select(CaracterParaArchivo))}.alog";

    /// <summary>Todos los logs de la carpeta: el de antes de CA-01 y uno por máquina.</summary>
    public static IReadOnlyList<string> Logs(string carpeta)
    {
        if (!Directory.Exists(carpeta))
        {
            return [];
        }

        return [.. Directory.GetFiles(carpeta, "auditoria_*.alog").Concat(new[] { Path.Combine(carpeta, NombreArchivo) }.Where(File.Exists))
            .Order(StringComparer.OrdinalIgnoreCase)];
    }

    public string? CarpetaActual()
    {
        if (RutaLog() is { } ruta)
        {
            return Path.GetDirectoryName(ruta);
        }
        else
        {
            return null;
        }
    }

    private static string MaquinaODefecto(string? maquina)
    {
        if (maquina is null)
        {
            return Environment.MachineName;
        }
        else
        {
            return maquina;
        }
    }

    private static char CaracterParaArchivo(char c)
    {
        if (Path.GetInvalidFileNameChars().Contains(c))
        {
            return '_';
        }
        else
        {
            return c;
        }
    }

    public bool ExisteEn(string carpeta) => Logs(carpeta).Count > 0;

    /// <summary>Mueve todos los logs (de todas las máquinas) a la carpeta nueva.</summary>
    public void MoverA(string carpeta)
    {
        lock (_bloqueo)
        {
            if (CarpetaActual() is not { } origen)
            {
                return;
            }

            foreach (var log in Logs(origen))
            {
                var destino = Path.Combine(carpeta, Path.GetFileName(log));
                // Entre unidades distintas File.Move copia y borra; si falla a mitad, el origen sigue intacto.
                EscrituraSegura.Reintentar(() => File.Move(log, destino));
            }
        }
    }

    private readonly Lock _bloqueo = new();

    public void Registrar(EventoAuditoria evento)
    {
        ArgumentNullException.ThrowIfNull(evento);
        if (Destino() is not { } destino)
        {
            // Sin clave de auditoría verificada no se puede cifrar. Solo ocurre si el archivo de usuarios
            // no es confiable y esta máquina nunca tuvo uno; en ese caso la aplicación no deja operar.
            return;
        }

        var (clavePublica, ruta) = destino;
        var sobre = Cifrar(evento, clavePublica);
        lock (_bloqueo)
        {
            try
            {
                if (ruta is null)
                {
                    throw new DirectoryNotFoundException("No hay carpeta de auditoría configurada.");
                }

                IReadOnlyList<string> sobres = [.. estadoLocal.LeerPendientes(), sobre];
                EscrituraSegura.Reintentar(() => Agregar(ruta, sobres));
                estadoLocal.BorrarPendientes();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // SharePoint/OneDrive no disponible: se guarda cifrado en la cola local y se reintenta en el próximo evento.
                estadoLocal.AgregarPendiente(sobre);
            }
        }
    }

    internal string? RutaLog()
    {
        string? carpeta = null;
        if (configuracion.Cargar() is { } actual)
        {
            carpeta = actual.CarpetaAuditoria;
        }

        if (carpeta is null)
        {
            carpeta = usuarios.CarpetaArchivoUsuarios();
        }

        if (carpeta is null)
        {
            return null;
        }
        else
        {
            return Path.Combine(carpeta, ArchivoDeMaquina(_maquina));
        }
    }

    /// <summary>
    /// Con usuarios.sec: su clave de auditoría y su log. Si falta (por ejemplo, durante una reinstalación),
    /// la clave y el log de la instalación anclada en esta máquina, para que el Auditor anterior lo vea.
    /// </summary>
    private (byte[] ClavePublica, string? Ruta)? Destino()
    {
        if (usuarios.Existe())
        {
            try
            {
                return (usuarios.ClavePublicaAuditoria(), RutaLog());
            }
            catch (ArchivoUsuariosInvalidoException)
            {
                return null;
            }
        }

        if (estadoLocal.LeerInstalacion() is { } anclada)
        {
            return (Cripto.DeB64(anclada.ClavePublicaAuditoria), anclada.RutaLog);
        }
        else
        {
            return null;
        }
    }

    private static string Cifrar(EventoAuditoria evento, byte[] clavePublica)
    {
        var fecha = evento.Fecha;
        var dto = new EventoDto(
            fecha.ToUniversalTime(), fecha, TimeZoneInfo.Local.Id, evento.Accion, evento.Usuario, evento.Maquina,
            Environment.UserName, evento.Detalle);
        var sobre = Cripto.CifrarPara(clavePublica, Json.Bytes(dto));
        return JsonSerializer.Serialize(sobre, Json.Opciones);
    }

    /// <summary>Agrega los sobres al final del log, continuando la secuencia y la cadena de hashes.</summary>
    private static void Agregar(string ruta, IReadOnlyList<string> sobres)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(ruta)!);
        using var flujo = new FileStream(ruta, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read);
        var (secuencia, hashAnterior) = UltimaLinea(flujo);
        flujo.Seek(0, SeekOrigin.End);
        using var escritor = new StreamWriter(flujo, new UTF8Encoding(false));
        foreach (var sobreJson in sobres)
        {
            var sobre = JsonSerializer.Deserialize<SobreHibrido>(sobreJson, Json.Opciones)!;
            var linea = JsonSerializer.Serialize(new LineaLogDto(++secuencia, hashAnterior, sobre), Json.Opciones);
            escritor.Write(linea);
            escritor.Write('\n');
            hashAnterior = HashDeLinea(linea);
        }

        escritor.Flush();
        flujo.Flush(flushToDisk: true);
    }

    private static (long Secuencia, string Hash) UltimaLinea(FileStream flujo)
    {
        flujo.Seek(0, SeekOrigin.Begin);
        using var lector = new StreamReader(flujo, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, leaveOpen: true);
        string? ultima = null;
        while (lector.ReadLine() is { } linea)
        {
            if (linea.Length > 0)
            {
                ultima = linea;
            }
        }

        if (ultima is null)
        {
            return (0, string.Empty);
        }
        else
        {
            return (JsonSerializer.Deserialize<LineaLogDto>(ultima, Json.Opciones)!.Secuencia, HashDeLinea(ultima));
        }
    }

    internal static string HashDeLinea(string linea) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(linea)));
}

/// <summary>Lee y verifica el log con la clave privada de auditoría.</summary>
internal static class LectorAuditoria
{
    /// <param name="CadenaValida">La línea está en su lugar (secuencia y hash de la anterior) y es una línea del log válida.</param>
    /// <param name="Evento">El evento descifrado, o null si no se puede leer con esta clave (por ejemplo, de una instalación anterior).</param>
    public sealed record EventoLeido(long Secuencia, EventoDto? Evento, bool CadenaValida);

    public static IReadOnlyList<EventoLeido> Leer(string ruta, byte[] privadaAuditoria)
    {
        var eventos = new List<EventoLeido>();
        var hashEsperado = string.Empty;
        long secuenciaEsperada = 1;
        string[] lineas = [];
        EscrituraSegura.Reintentar(() => lineas = LeerCompartido(ruta));
        foreach (var linea in lineas.Where(l => l.Length > 0))
        {
            LineaLogDto? dto;
            try
            {
                dto = JsonSerializer.Deserialize<LineaLogDto>(linea, Json.Opciones);
            }
            catch (JsonException)
            {
                dto = null;
            }

            if (dto?.Evento is null)
            {
                // Línea alterada o cortada: se muestra como problema y la cadena sigue desde ella.
                eventos.Add(new EventoLeido(secuenciaEsperada, null, false));
                hashEsperado = RegistroAuditoriaArchivo.HashDeLinea(linea);
                secuenciaEsperada++;
                continue;
            }

            var valida = dto.Secuencia == secuenciaEsperada && dto.HashAnterior == hashEsperado;
            var datos = Descifrar(privadaAuditoria, dto.Evento);
            EventoDto? evento = null;
            if (datos is not null)
            {
                evento = LeerEvento(datos);
            }

            // Descifrar y verificar la cadena son cosas distintas: un evento cifrado con la clave de una
            // instalación anterior no se puede leer, pero sigue en su lugar y no está alterado.
            eventos.Add(new EventoLeido(dto.Secuencia, evento, valida));
            hashEsperado = RegistroAuditoriaArchivo.HashDeLinea(linea);
            secuenciaEsperada = dto.Secuencia + 1;
        }

        return eventos;
    }

    /// <summary>Lee aunque el escritor tenga el archivo abierto (OneDrive o la propia app).</summary>
    private static string[] LeerCompartido(string ruta)
    {
        using var flujo = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var lector = new StreamReader(flujo, Encoding.UTF8);
        return lector.ReadToEnd().Split('\n', StringSplitOptions.TrimEntries);
    }

    private static byte[]? Descifrar(byte[] privada, SobreHibrido sobre)
    {
        try
        {
            return Cripto.Descifrar(privada, sobre);
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException)
        {
            return null;
        }
    }

    private static EventoDto? LeerEvento(byte[] datos)
    {
        try
        {
            return Json.Leer<EventoDto>(datos);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

/// <summary>Puerto de lectura para la pantalla del Auditor.</summary>
public sealed class LectorAuditoriaArchivo(RegistroAuditoriaArchivo registro, EstadoLocal estadoLocal) : ILectorAuditoria
{
    /// <summary>Lee los logs de todas las máquinas; cada uno se verifica con su propia cadena.</summary>
    public LecturaAuditoria Leer(byte[] privadaAuditoria)
    {
        var carpeta = registro.CarpetaActual();
        var pendientes = estadoLocal.LeerPendientes().Count;
        if (carpeta is null)
        {
            return new LecturaAuditoria(null, [], pendientes);
        }

        var eventos = RegistroAuditoriaArchivo.Logs(carpeta)
            .SelectMany(log => LectorAuditoria.Leer(log, privadaAuditoria))
            .Select(Convertir)
            .ToList();
        return new LecturaAuditoria(carpeta, eventos, pendientes);
    }

    private static EventoLeido Convertir(LectorAuditoria.EventoLeido e)
    {
        if (e.Evento is { } evento)
        {
            IReadOnlyDictionary<string, string> detalle = new Dictionary<string, string>();
            if (evento.Detalle is not null)
            {
                detalle = evento.Detalle;
            }

            return new EventoLeido(
                e.Secuencia, e.CadenaValida, evento.FechaLocal, evento.Accion, evento.Usuario, evento.Maquina,
                evento.CuentaWindows, detalle, Legible: true);
        }
        else
        {
            return new EventoLeido(
                e.Secuencia, e.CadenaValida, null, null, null, null, null, new Dictionary<string, string>(), Legible: false);
        }
    }
}
