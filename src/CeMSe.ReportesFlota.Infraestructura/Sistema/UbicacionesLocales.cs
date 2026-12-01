using CeMSe.ReportesFlota.Aplicacion.Seguridad;
using CeMSe.ReportesFlota.Infraestructura.Auditoria;
using CeMSe.ReportesFlota.Infraestructura.Seguridad;

namespace CeMSe.ReportesFlota.Infraestructura.Sistema;

/// <summary>
/// Las cuatro carpetas que usa la aplicación. No usa %APPDATA% (Roaming): su estado local está en
/// %LOCALAPPDATA%\CeMSe.ReportesFlota, que no viaja con el perfil.
/// </summary>
public sealed class UbicacionesLocales(
    RepositorioUsuariosArchivo usuarios, RegistroAuditoriaArchivo auditoria, EstadoLocal estadoLocal) : IUbicacionesArchivos
{
    public IReadOnlyList<UbicacionArchivos> Listar()
    {
        string? carpetaLog = null;
        if (auditoria.RutaLog() is { } log)
        {
            carpetaLog = Path.GetDirectoryName(log);
        }

        var carpetaPrograma = Path.GetDirectoryName(Environment.ProcessPath);
        if (carpetaPrograma is null)
        {
            carpetaPrograma = AppContext.BaseDirectory;
        }

        return
        [
            Ubicacion("Programa", "El ejecutable y config.json (ubicación de usuarios.sec y de la auditoría).", carpetaPrograma),
            Ubicacion("Archivo de usuarios", "usuarios.sec, los índices de turnos procesados (uno por máquina) y el catálogo de flotillas (flotillas.json). Carpeta compartida.",
                usuarios.CarpetaArchivoUsuarios()),
            Ubicacion("Auditoría", "Los logs cifrados, uno por máquina (auditoria_<MÁQUINA>.alog).", carpetaLog),
            Ubicacion("Datos locales (%LOCALAPPDATA%)",
                "Solo de esta máquina: huella anclada, instalación anclada, intentos fallidos, eventos de auditoría pendientes, " +
                "preferencias y el log técnico de errores (carpeta logs).",
                estadoLocal.Carpeta),
        ];
    }

    private static UbicacionArchivos Ubicacion(string nombre, string contenido, string? ruta) =>
        new(nombre, contenido, ruta, ruta is not null && Directory.Exists(ruta));
}
