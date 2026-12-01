using CeMSe.ReportesFlota.Aplicacion.Auditoria;
using CeMSe.ReportesFlota.Aplicacion.Puertos;
using CeMSe.ReportesFlota.Dominio.Seguridad;

namespace CeMSe.ReportesFlota.Aplicacion.Seguridad;

public sealed record SolicitudNuevoUsuario(
    string NombreUsuario, string NombreCompleto, NivelAcceso Nivel, string ContrasenaTemporal, string Confirmacion);

/// <summary>
/// Módulo de Usuarios: el Auditor solo ve la lista; el Administrador crea y modifica (docs/01 §5.5, §6.1).
/// Nadie ve contraseñas: la lista solo trae datos de la cuenta.
/// </summary>
public sealed class GestionUsuarios(
    IRepositorioUsuarios repositorio, ContextoSesion contexto, IEquipo equipo, IReloj reloj, IRegistroAuditoria auditoria)
{
    private const string SinPermiso = "No tienes permiso para esta acción.";

    private readonly RegistradorEventos _eventos = new(auditoria, equipo, reloj);

    public ResultadoOperacion<IReadOnlyList<CuentaUsuario>> Listar()
    {
        if (contexto.Actual?.Puede(Permiso.VerUsuarios) != true)
        {
            return Resultado.Fallido<IReadOnlyList<CuentaUsuario>>(SinPermiso);
        }

        try
        {
            var cuentas = repositorio.Cargar().Cuentas
                .OrderBy(c => c.Usuario.NombreUsuario, StringComparer.Ordinal)
                .ToList();
            _eventos.Registrar(AccionesAuditoria.UsuariosConsultados, contexto.Actual.Usuario.NombreUsuario);
            return Resultado.Con<IReadOnlyList<CuentaUsuario>>(cuentas);
        }
        catch (ArchivoUsuariosInvalidoException ex)
        {
            return Resultado.Fallido<IReadOnlyList<CuentaUsuario>>(ex.Message);
        }
    }

    public ResultadoOperacion Crear(SolicitudNuevoUsuario solicitud)
    {
        ArgumentNullException.ThrowIfNull(solicitud);
        return Administrar(archivo =>
        {
            var errores = ValidacionesUsuario.ValidarAlta(
                solicitud.NombreUsuario, solicitud.NombreCompleto, solicitud.ContrasenaTemporal, solicitud.Confirmacion);
            if (archivo.BuscarPorNombre(solicitud.NombreUsuario) is not null)
            {
                errores.Add("Ya existe un usuario con ese nombre.");
            }

            return errores;
        },
        autor => new CrearUsuario(autor, new Usuario(
            Guid.NewGuid(),
            PoliticaNombreUsuario.Normalizar(solicitud.NombreUsuario),
            solicitud.NombreCompleto.Trim(),
            solicitud.Nivel,
            Activo: true,
            reloj.Ahora,
            autor), solicitud.ContrasenaTemporal));
    }

    public ResultadoOperacion CambiarNivel(Guid idUsuario, NivelAcceso nivel) =>
        Administrar(archivo => ValidarSobreOtro(archivo, idUsuario), autor => new CambiarNivel(autor, idUsuario, nivel));

    public ResultadoOperacion RestablecerContrasena(Guid idUsuario, string contrasenaTemporal, string confirmacion) =>
        Administrar(archivo =>
        {
            var errores = ValidarSobreOtro(archivo, idUsuario);
            errores.AddRange(ValidacionesUsuario.ValidarContrasenaNueva(
                contrasenaTemporal, confirmacion, archivo.BuscarPorId(idUsuario)?.Usuario.NombreUsuario));
            return errores;
        },
        autor => new RestablecerContrasena(autor, idUsuario, contrasenaTemporal));

    public ResultadoOperacion CambiarEstado(Guid idUsuario, bool activo) =>
        Administrar(archivo => ValidarSobreOtro(archivo, idUsuario), autor => new CambiarEstado(autor, idUsuario, activo));

    /// <summary>
    /// Agrega la máquina actual a las autorizadas (CA-01: varias máquinas con la misma carpeta compartida). Las demás siguen
    /// autorizadas; una máquina reemplazada se quita con <see cref="QuitarMaquina"/>.
    /// </summary>
    public ResultadoOperacion ReautorizarEstaMaquina()
    {
        if (contexto.Actual is not { Usuario.Nivel: NivelAcceso.Administrador } sesion)
        {
            return ResultadoOperacion.Fallido(SinPermiso);
        }

        var resultado = Aplicar(sesion, _ => [], autor => new AutorizarMaquina(autor, equipo.NombreMaquina));
        if (resultado.Exitoso)
        {
            contexto.Cerrar(); // Se vuelve a entrar ya con la máquina autorizada.
        }

        return resultado;
    }

    /// <summary>Máquinas autorizadas (Auditor y Administrador).</summary>
    public ResultadoOperacion<IReadOnlyList<string>> Maquinas()
    {
        if (contexto.Actual?.Puede(Permiso.VerUsuarios) != true)
        {
            return Resultado.Fallido<IReadOnlyList<string>>(SinPermiso);
        }

        try
        {
            return Resultado.Con(repositorio.Cargar().MaquinasAutorizadas);
        }
        catch (ArchivoUsuariosInvalidoException ex)
        {
            return Resultado.Fallido<IReadOnlyList<string>>(ex.Message);
        }
    }

    /// <summary>Quita una máquina de las autorizadas. No se puede quitar la máquina en uso ni la última.</summary>
    public ResultadoOperacion QuitarMaquina(string maquina) =>
        Administrar(archivo =>
        {
            if (!archivo.EstaAutorizada(maquina))
            {
                return ["Esa máquina ya no está autorizada. Recarga la lista."];
            }

            if (string.Equals(maquina, equipo.NombreMaquina, StringComparison.OrdinalIgnoreCase))
            {
                return ["No puedes quitar la máquina que estás usando."];
            }

            if (archivo.MaquinasAutorizadas.Count <= 1)
            {
                return ["Debe quedar al menos una máquina autorizada."];
            }
            else
            {
                return [];
            }
        },
        autor => new QuitarMaquina(autor, maquina));

    private ResultadoOperacion Administrar(Func<ArchivoUsuarios, List<string>> validar, Func<string, CambioUsuarios> cambio)
    {
        var sesion = contexto.Actual;
        if (sesion is not null && sesion.Puede(Permiso.AdministrarUsuarios))
        {
            return Aplicar(sesion, validar, cambio);
        }
        else
        {
            return ResultadoOperacion.Fallido(SinPermiso);
        }
    }

    private ResultadoOperacion Aplicar(Sesion sesion, Func<ArchivoUsuarios, List<string>> validar, Func<string, CambioUsuarios> cambio)
    {
        try
        {
            var archivo = repositorio.Cargar();
            var errores = validar(archivo);
            if (errores.Count > 0)
            {
                return ResultadoOperacion.Fallido(errores);
            }

            var aplicado = cambio(sesion.Usuario.NombreUsuario);
            repositorio.Aplicar(archivo, sesion.Llaves, aplicado);
            RegistrarCambio(archivo, sesion.Usuario.NombreUsuario, aplicado);
            return ResultadoOperacion.Correcto;
        }
        catch (Exception ex) when (ex is ArchivoUsuariosInvalidoException or ConflictoArchivoUsuariosException or EscrituraFallidaException)
        {
            return ResultadoOperacion.Fallido(ex.Message);
        }
    }

    /// <summary>Qué cambió y sobre quién (con el archivo leído antes del cambio). Nunca la contraseña.</summary>
    private void RegistrarCambio(ArchivoUsuarios antes, string autor, CambioUsuarios cambio)
    {
        string Nombre(Guid id)
        {
            if (antes.BuscarPorId(id) is { } cuenta)
            {
                return cuenta.Usuario.NombreUsuario;
            }
            else
            {
                return id.ToString();
            }
        }

        string Nivel(Guid id)
        {
            if (antes.BuscarPorId(id) is { } cuenta)
            {
                return Permisos.Nombre(cuenta.Usuario.Nivel);
            }
            else
            {
                return "—";
            }
        }

        switch (cambio)
        {
            case CrearUsuario c:
                _eventos.Registrar(AccionesAuditoria.UsuarioCreado, autor,
                    ("UsuarioAfectado", c.Usuario.NombreUsuario), ("Nivel", Permisos.Nombre(c.Usuario.Nivel)));
                break;
            case CambiarNivel n:
                _eventos.Registrar(AccionesAuditoria.NivelCambiado, autor,
                    ("UsuarioAfectado", Nombre(n.IdUsuario)), ("NivelAnterior", Nivel(n.IdUsuario)), ("NivelNuevo", Permisos.Nombre(n.Nivel)));
                break;
            case RestablecerContrasena r:
                _eventos.Registrar(AccionesAuditoria.ContrasenaRestablecida, autor, ("UsuarioAfectado", Nombre(r.IdUsuario)));
                break;
            case CambiarEstado e:
                string accion;
                if (e.Activo)
                {
                    accion = AccionesAuditoria.UsuarioReactivado;
                }
                else
                {
                    accion = AccionesAuditoria.UsuarioDesactivado;
                }

                _eventos.Registrar(accion, autor, ("UsuarioAfectado", Nombre(e.IdUsuario)));
                break;
            case AutorizarMaquina m:
                _eventos.Registrar(AccionesAuditoria.MaquinaAutorizada, autor,
                    ("Maquina", m.Maquina), ("YaAutorizadas", string.Join(", ", antes.MaquinasAutorizadas)));
                break;
            case QuitarMaquina q:
                _eventos.Registrar(AccionesAuditoria.MaquinaRetirada, autor, ("Maquina", q.Maquina));
                break;
        }
    }

    /// <summary>Un Administrador no se modifica a sí mismo: así siempre queda al menos uno activo.</summary>
    private List<string> ValidarSobreOtro(ArchivoUsuarios archivo, Guid idUsuario)
    {
        if (archivo.BuscarPorId(idUsuario) is null)
        {
            return ["El usuario ya no existe en el archivo. Recarga la lista."];
        }

        if (contexto.Actual is { } sesion && idUsuario == sesion.Usuario.Id)
        {
            return ["No puedes cambiar tu propio nivel, estado ni contraseña desde aquí. Usa \"Mi contraseña\"."];
        }
        else
        {
            return [];
        }
    }
}

/// <summary>Cambio de la contraseña propia: disponible para todos los niveles.</summary>
public sealed class GestionContrasena(
    IRepositorioUsuarios repositorio, ContextoSesion contexto, IRegistroAuditoria auditoria, IEquipo equipo, IReloj reloj)
{
    public const string MensajeActualIncorrecta = "La contraseña actual no es correcta.";

    private readonly RegistradorEventos _eventos = new(auditoria, equipo, reloj);

    public ResultadoOperacion CambiarPropia(string actual, string nueva, string confirmacion)
    {
        if (contexto.Actual is not { } sesion)
        {
            return ResultadoOperacion.Fallido("No hay una sesión iniciada.");
        }

        var errores = ValidacionesUsuario.ValidarContrasenaNueva(nueva, confirmacion, sesion.Usuario.NombreUsuario);
        if (string.Equals(actual, nueva, StringComparison.Ordinal))
        {
            errores.Add("La contraseña nueva debe ser distinta de la actual.");
        }

        if (errores.Count > 0)
        {
            return ResultadoOperacion.Fallido(errores);
        }

        try
        {
            var archivo = repositorio.Cargar();
            using var llaves = repositorio.Verificar(archivo, sesion.Usuario.Id, actual);
            if (llaves is null)
            {
                return ResultadoOperacion.Fallido(MensajeActualIncorrecta);
            }

            repositorio.CambiarContrasenaPropia(archivo, llaves, nueva);
            _eventos.Registrar(AccionesAuditoria.ContrasenaCambiada, sesion.Usuario.NombreUsuario);
            return ResultadoOperacion.Correcto;
        }
        catch (Exception ex) when (ex is ArchivoUsuariosInvalidoException or ConflictoArchivoUsuariosException or EscrituraFallidaException)
        {
            return ResultadoOperacion.Fallido(ex.Message);
        }
    }
}
