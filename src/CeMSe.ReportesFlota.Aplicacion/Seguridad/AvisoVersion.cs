using System.Globalization;
using CeMSe.ReportesFlota.Aplicacion.Auditoria;
using CeMSe.ReportesFlota.Aplicacion.Puertos;

namespace CeMSe.ReportesFlota.Aplicacion.Seguridad;

/// <summary>
/// Compara la versión del exe con la más reciente que ya usó la carpeta compartida. Si este exe es más nuevo, la registra;
/// si es más antiguo, avisa al usuario que lo actualice y deja el evento <c>VersionAnterior</c> en la auditoría.
/// Un exe antiguo puede no entender archivos que un exe nuevo ya convirtió (por ejemplo, usuarios.sec).
/// </summary>
public sealed class AvisoVersion(IRegistroVersiones versiones, IEquipo equipo, IRegistroAuditoria auditoria, IReloj reloj, ContextoSesion contexto)
{
    public string? Obtener()
    {
        var actual = equipo.VersionAplicacion;
        try
        {
            var registrada = versiones.MasReciente();
            var comparacion = Comparar(actual, registrada);
            if (comparacion > 0)
            {
                versiones.Registrar(actual);
                return null;
            }

            if (comparacion == 0)
            {
                return null;
            }

            new RegistradorEventos(auditoria, equipo, reloj).Registrar(AccionesAuditoria.VersionAnterior,
                contexto.Actual?.Usuario.NombreUsuario, ("Version", actual), ("VersionMasReciente", registrada!));
            return $"Estás usando la versión {actual}, pero en esta carpeta ya se usó la {registrada}. " +
                   "Pide al Administrador el exe más reciente y reemplaza este; una versión antigua puede no abrir los archivos actuales.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or EscrituraFallidaException)
        {
            return null; // el aviso es una ayuda: si no se puede leer o escribir, no impide trabajar
        }
    }

    /// <summary>Mayor que 0 si <paramref name="actual"/> es más nueva; una versión registrada ilegible o ausente cuenta como más antigua.</summary>
    public static int Comparar(string actual, string? registrada)
    {
        if (!Version.TryParse(registrada, out var r))
        {
            return 1;
        }

        if (Version.TryParse(actual, out var a))
        {
            return a.CompareTo(r);
        }
        else
        {
            return -1;
        }
    }
}