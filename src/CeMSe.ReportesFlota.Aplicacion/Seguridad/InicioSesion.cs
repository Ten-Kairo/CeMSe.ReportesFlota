using CeMSe.ReportesFlota.Aplicacion.Auditoria;
using CeMSe.ReportesFlota.Aplicacion.Puertos;
using CeMSe.ReportesFlota.Dominio.Seguridad;

namespace CeMSe.ReportesFlota.Aplicacion.Seguridad;

public sealed record SolicitudRecuperacion(
    string ClaveRecuperacion,
    string NombreUsuario,
    string NombreCompleto,
    string Contrasena,
    string Confirmacion);

/// <summary>
/// Inicio de sesión, registro de intentos fallidos repetidos y máquina autorizada (D-26, D-32, docs/01 §6.4).
/// No hay bloqueo: al quinto fallo seguido se registra en la auditoría con qué usuario intentaron entrar.
/// </summary>
public sealed class InicioSesion(
    IRepositorioUsuarios repositorio,
    IRegistroIntentos intentos,
    IRegistroAuditoria auditoria,
    IEquipo equipo,
    IReloj reloj,
    ContextoSesion contexto,
    IRegistroHora registroHora)
{
    /// <summary>Margen para ajustes normales del reloj (sincronización con el servidor de hora).</summary>
    public static readonly TimeSpan ToleranciaReloj = TimeSpan.FromMinutes(5);

    public const string MensajeCredencialesIncorrectas = "Usuario o contraseña incorrectos.";
    private const string AutorRecuperacion = "(clave de recuperación)";
    private const int LargoMaximoUsuarioRegistrado = 64;

    private readonly RegistradorEventos _eventos = new(auditoria, equipo, reloj);

    public ResultadoInicioSesion Iniciar(string nombreUsuario, string contrasena)
    {
        var nombre = PoliticaNombreUsuario.Normalizar(nombreUsuario);
        if (nombre.Length == 0 || string.IsNullOrEmpty(contrasena))
        {
            return ResultadoInicioSesion.Fallido("Escribe tu usuario y tu contraseña.");
        }

        ArchivoUsuarios archivo;
        try
        {
            archivo = repositorio.Cargar();
        }
        catch (ArchivoUsuariosInvalidoException ex)
        {
            return ResultadoInicioSesion.Fallido(ex.Message);
        }

        var cuenta = archivo.BuscarPorNombre(nombre);
        LlavesUsuario? llaves = null;
        if (cuenta is { Usuario.Activo: true, CredencialIntegra: true })
        {
            llaves = repositorio.Verificar(archivo, cuenta.Usuario.Id, contrasena);
        }

        if (cuenta is null || llaves is null)
        {
            RegistrarFallo(nombre, nombreUsuario);
            return ResultadoInicioSesion.Fallido(MensajeCredencialesIncorrectas);
        }

        intentos.Guardar(nombre, IntentosInicioSesion.Ninguno);
        return AbrirSesion(archivo, cuenta, llaves);
    }

    /// <summary>
    /// Con la clave de recuperación se crea un Administrador nuevo y se entra con él (D-27).
    /// Sirve cuando nadie recuerda una contraseña de Administrador.
    /// </summary>
    public ResultadoInicioSesion IniciarConRecuperacion(SolicitudRecuperacion solicitud)
    {
        ArgumentNullException.ThrowIfNull(solicitud);
        var errores = ValidacionesUsuario.ValidarAlta(
            solicitud.NombreUsuario, solicitud.NombreCompleto, solicitud.Contrasena, solicitud.Confirmacion);
        if (errores.Count > 0)
        {
            return ResultadoInicioSesion.Fallido(string.Join(Environment.NewLine, errores));
        }

        try
        {
            var archivo = repositorio.Cargar();
            if (archivo.BuscarPorNombre(solicitud.NombreUsuario) is not null)
            {
                return ResultadoInicioSesion.Fallido("Ya existe un usuario con ese nombre.");
            }

            using var llavesRecuperadas = repositorio.DesbloquearConRecuperacion(archivo, solicitud.ClaveRecuperacion);
            if (llavesRecuperadas is null)
            {
                return ResultadoInicioSesion.Fallido("La clave de recuperación no es correcta.");
            }

            var administrador = new Usuario(
                Guid.NewGuid(), PoliticaNombreUsuario.Normalizar(solicitud.NombreUsuario), solicitud.NombreCompleto.Trim(),
                NivelAcceso.Administrador, Activo: true, reloj.Ahora, AutorRecuperacion);
            repositorio.Aplicar(archivo, llavesRecuperadas,
                new CrearUsuario(AutorRecuperacion, administrador, solicitud.Contrasena, DebeCambiarContrasena: false));
            _eventos.Registrar(AccionesAuditoria.AccesoConClaveRecuperacion, administrador.NombreUsuario,
                ("NuevoAdministrador", administrador.NombreUsuario));
        }
        catch (Exception ex) when (ex is ArchivoUsuariosInvalidoException or ConflictoArchivoUsuariosException or EscrituraFallidaException)
        {
            return ResultadoInicioSesion.Fallido(ex.Message);
        }

        return Iniciar(solicitud.NombreUsuario, solicitud.Contrasena);
    }

    /// <summary>
    /// Cuenta el fallo; al quinto seguido registra el evento con el usuario tal como se escribió
    /// (sin la contraseña) y vuelve a empezar el conteo.
    /// </summary>
    private void RegistrarFallo(string nombreNormalizado, string nombreEscrito)
    {
        var registro = intentos.Obtener(nombreNormalizado).RegistrarFallo();
        if (!registro.AlcanzoElLimite)
        {
            intentos.Guardar(nombreNormalizado, registro);
            return;
        }

        var escrito = nombreEscrito.Trim();
        if (escrito.Length > LargoMaximoUsuarioRegistrado)
        {
            escrito = escrito[..LargoMaximoUsuarioRegistrado];
        }

        auditoria.Registrar(new EventoAuditoria(
            reloj.Ahora,
            AccionesAuditoria.IntentosFallidosRepetidos,
            escrito,
            equipo.NombreMaquina,
            new Dictionary<string, string>
            {
                ["intentos"] = registro.Fallidos.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["motivo"] = "Contraseña incorrecta, usuario inexistente o desactivado",
            }));
        intentos.Guardar(nombreNormalizado, IntentosInicioSesion.Ninguno);
    }

    /// <summary>
    /// R-05: si el reloj marca una hora anterior a la última vista (más allá de la tolerancia), alguien lo
    /// atrasó y las fechas de la auditoría y de los turnos dejan de ser confiables: queda registrado.
    /// Se compara en UTC para que un cambio de horario no cuente como atraso.
    /// </summary>
    private void RevisarReloj(string usuario)
    {
        var ahora = reloj.Ahora.ToUniversalTime();
        var ultima = registroHora.UltimaVista();
        if (ultima is { } anterior && ahora < anterior - ToleranciaReloj)
        {
            _eventos.Registrar(AccionesAuditoria.RelojAtrasado, usuario,
                ("UltimaHoraVistaUtc", anterior.ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture)),
                ("HoraActualUtc", ahora.ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture)));
            return; // se conserva la hora más reciente como referencia
        }

        registroHora.Guardar(ahora);
    }

    private ResultadoInicioSesion AbrirSesion(ArchivoUsuarios archivo, CuentaUsuario cuenta, LlavesUsuario llaves)
    {
        var maquinaAutorizada = archivo.EstaAutorizada(equipo.NombreMaquina);
        var esAdministrador = cuenta.Usuario.Nivel == NivelAcceso.Administrador;
        var usuario = cuenta.Usuario.NombreUsuario;
        RevisarReloj(usuario);
        if (!maquinaAutorizada)
        {
            string resultado;
            if (esAdministrador)
            {
                resultado = "Solo puede autorizar la máquina";
            }
            else
            {
                resultado = "Acceso rechazado";
            }

            _eventos.Registrar(AccionesAuditoria.MaquinaNoAutorizada, usuario,
                ("MaquinasAutorizadas", string.Join(", ", archivo.MaquinasAutorizadas)),
                ("Resultado", resultado));
        }
        else
        {
            _eventos.Registrar(AccionesAuditoria.InicioSesion, usuario,
                ("Nivel", Permisos.Nombre(cuenta.Usuario.Nivel)), ("Version", equipo.VersionAplicacion));
        }

        if (!maquinaAutorizada && !esAdministrador)
        {
            llaves.Dispose();
            return ResultadoInicioSesion.Fallido(
                $"Esta máquina ({equipo.NombreMaquina}) no está autorizada para usar la aplicación. " +
                "Solo un Administrador puede autorizarla.");
        }

        contexto.Iniciar(new Sesion(cuenta.Usuario, llaves, soloReautorizacion: !maquinaAutorizada));
        return new ResultadoInicioSesion(true, null, cuenta.DebeCambiarContrasena, !maquinaAutorizada);
    }
}
