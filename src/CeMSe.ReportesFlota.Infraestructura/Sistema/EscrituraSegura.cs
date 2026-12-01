using CeMSe.ReportesFlota.Aplicacion.Puertos;

namespace CeMSe.ReportesFlota.Infraestructura.Sistema;

/// <summary>
/// Escritura que funciona igual en una carpeta local, de red o sincronizada de SharePoint/OneDrive:
/// <list type="bullet">
/// <item>Escribe primero un temporal en la misma carpeta y lo renombra al final: nunca queda un archivo a medias.</item>
/// <item>El temporal empieza con "~$", el mismo prefijo de los temporales de Office, que OneDrive no sincroniza.</item>
/// <item>Si OneDrive o el antivirus bloquean el archivo un instante, reintenta antes de rendirse.</item>
/// <item>Si aun así no puede, lanza <see cref="EscrituraFallidaException"/> con un mensaje para el usuario.</item>
/// </list>
/// </summary>
internal static class EscrituraSegura
{
    public const string PrefijoTemporal = "~$";
    private const int Intentos = 6;
    private static readonly TimeSpan EsperaBase = TimeSpan.FromMilliseconds(250);

    /// <param name="escribirTemporal">Escribe el contenido completo en la ruta temporal recibida.</param>
    /// <param name="extensionTemporal">Extensión del temporal (por ejemplo ".xlsx", que ClosedXML exige).</param>
    public static void Reemplazar(string rutaDestino, Action<string> escribirTemporal, string extensionTemporal)
    {
        ArgumentNullException.ThrowIfNull(escribirTemporal);
        var carpeta = Path.GetDirectoryName(Path.GetFullPath(rutaDestino));
        if (carpeta is null)
        {
            carpeta = ".";
        }

        Directory.CreateDirectory(carpeta);
        var temporal = Path.Combine(carpeta, $"{PrefijoTemporal}{Guid.NewGuid():N}{extensionTemporal}");
        try
        {
            escribirTemporal(temporal);
            Reintentar(() => File.Move(temporal, rutaDestino, overwrite: true));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new EscrituraFallidaException(
                $"No se pudo guardar \"{Path.GetFileName(rutaDestino)}\". Ciérralo si está abierto en Excel y " +
                "revisa que la carpeta siga disponible (OneDrive o la red conectados) y que tengas permiso de edición.", ex);
        }
        finally
        {
            BorrarSiQueda(temporal);
        }
    }

    /// <summary>Ejecuta una operación de archivo y la reintenta si el archivo está bloqueado momentáneamente.</summary>
    public static void Reintentar(Action operacion)
    {
        ArgumentNullException.ThrowIfNull(operacion);
        for (var intento = 1; ; intento++)
        {
            try
            {
                operacion();
                return;
            }
            catch (Exception ex) when (EsBloqueoTemporal(ex) && intento < Intentos)
            {
                Thread.Sleep(EsperaBase * intento);
            }
        }
    }

    private static bool EsBloqueoTemporal(Exception ex) =>
        ex is UnauthorizedAccessException || (ex is IOException && ex is not FileNotFoundException and not DirectoryNotFoundException);

    private static void BorrarSiQueda(string temporal)
    {
        try
        {
            if (File.Exists(temporal))
            {
                File.Delete(temporal);
            }
        }
        catch (IOException)
        {
            // Si OneDrive lo tiene tomado, el "~$" evita que se sincronice; se puede borrar después.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
