using CeMSe.ReportesFlota.Aplicacion.Auditoria;
using CeMSe.ReportesFlota.Aplicacion.Puertos;
using CeMSe.ReportesFlota.Dominio.Seguridad;

namespace CeMSe.ReportesFlota.Aplicacion.Seguridad;

/// <summary>El archivo del log de auditoría, para cambiarlo de carpeta sin romper la cadena.</summary>
public interface IArchivoAuditoria
{
    /// <summary>Carpeta donde está (o estará) el log; null si no hay ninguna configurada.</summary>
    string? CarpetaActual();

    bool ExisteEn(string carpeta);

    /// <summary>Mueve el log completo (con su cadena) a la carpeta. Si todavía no hay log, no hace nada.</summary>
    void MoverA(string carpeta);
}

/// <summary>
/// El Administrador elige otra carpeta para el log de auditoría (D-24, docs/01 §7.2). El log se mueve
/// entero, así la cadena de hashes sigue completa, y el cambio queda registrado en él.
/// </summary>
public sealed class CambioCarpetaAuditoria(
    IArchivoAuditoria archivo,
    IConfiguracion configuracion,
    ISistemaArchivos sistemaArchivos,
    ContextoSesion contexto,
    IRegistroAuditoria auditoria,
    IEquipo equipo,
    IReloj reloj)
{
    private readonly RegistradorEventos _eventos = new(auditoria, equipo, reloj);

    /// <summary>
    /// Revisa si se puede cambiar a esa carpeta sin cambiar nada. La pantalla la usa antes de pedir
    /// confirmación, para no preguntar por un cambio que de todos modos se rechazaría.
    /// </summary>
    public ResultadoOperacion Validar(string? carpetaNueva)
    {
        var error = Revisar(carpetaNueva).Error;
        if (error is null)
        {
            return ResultadoOperacion.Correcto;
        }
        else
        {
            return error;
        }
    }

    public ResultadoOperacion Cambiar(string? carpetaNueva)
    {
        var (error, sesion, actual, nueva, anterior) = Revisar(carpetaNueva);
        if (error is not null)
        {
            return error;
        }

        var carpetaAnterior = "(ninguna)";
        if (anterior is not null)
        {
            carpetaAnterior = anterior;
        }

        // Primero el aviso, en el log de siempre: así viaja con él y queda dentro de la misma cadena.
        _eventos.Registrar(AccionesAuditoria.CarpetaAuditoriaCambiada, sesion!.Usuario.NombreUsuario,
            ("CarpetaAnterior", carpetaAnterior), ("CarpetaNueva", nueva!));
        try
        {
            archivo.MoverA(nueva!);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or EscrituraFallidaException)
        {
            return ResultadoOperacion.Fallido($"No se pudo mover el log de auditoría; sigue en la carpeta anterior. {ex.Message}");
        }

        configuracion.Guardar(actual! with { CarpetaAuditoria = nueva });
        return ResultadoOperacion.Correcto;
    }

    private (ResultadoOperacion? Error, Sesion? Sesion, ConfiguracionAplicacion? Actual, string? Nueva, string? Anterior) Revisar(
        string? carpetaNueva)
    {
        if (contexto.Actual is not { } sesion || !sesion.Puede(Permiso.VerArchivosDelPrograma))
        {
            return (ResultadoOperacion.Fallido("Solo el Administrador puede cambiar la carpeta de auditoría."), null, null, null, null);
        }

        if (configuracion.Cargar() is not { } actual)
        {
            return (ResultadoOperacion.Fallido("No hay configuración: termina primero la configuración inicial."), null, null, null, null);
        }

        if (string.IsNullOrWhiteSpace(carpetaNueva))
        {
            return (ResultadoOperacion.Fallido("Elige la carpeta nueva para la auditoría."), null, null, null, null);
        }

        var nueva = Path.GetFullPath(carpetaNueva);
        var anterior = archivo.CarpetaActual();
        string? problema = null;
        if (anterior is not null &&
            string.Equals(Path.GetFullPath(anterior).TrimEnd('\\'), nueva.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
        {
            problema = "La auditoría ya está en esa carpeta.";
        }
        else if (sistemaArchivos.ProblemaParaEscribir(nueva) is { } sinPermiso)
        {
            problema = sinPermiso;
        }
        else if (archivo.ExisteEn(nueva))
        {
            // Juntar dos logs mezclaría dos cadenas: se pide otra carpeta.
            problema = "Ya hay un log de auditoría en esa carpeta. Elige una carpeta sin log.";
        }

        ResultadoOperacion? resultado = null;
        if (problema is not null)
        {
            resultado = ResultadoOperacion.Fallido(problema);
        }

        return (resultado, sesion, actual, nueva, anterior);
    }
}
