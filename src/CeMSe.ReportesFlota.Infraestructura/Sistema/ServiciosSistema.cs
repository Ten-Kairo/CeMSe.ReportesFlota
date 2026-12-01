using CeMSe.ReportesFlota.Aplicacion.Puertos;

namespace CeMSe.ReportesFlota.Infraestructura.Sistema;

public sealed class RelojSistema : IReloj
{
    public DateTime Ahora => DateTime.Now;
}

/// <summary>
/// Archivos en cualquier carpeta del sistema: local, de red (\\servidor\carpeta) o sincronizada de
/// SharePoint/OneDrive. La app no se conecta a SharePoint directamente (D-05): usa la carpeta que OneDrive sincroniza.
/// </summary>
public sealed class SistemaArchivosLocal : ISistemaArchivos
{
    public bool Existe(string ruta) => File.Exists(ruta);

    public string? ProblemaParaEscribir(string carpeta)
    {
        if (string.IsNullOrWhiteSpace(carpeta))
        {
            return "Elige la carpeta donde se guardarán los archivos.";
        }

        if (EsDireccionWeb(carpeta))
        {
            return "La carpeta es una dirección web de SharePoint. Usa la carpeta sincronizada por OneDrive " +
                   "(botón \"Sincronizar\" o \"Agregar acceso directo a Mis archivos\" en SharePoint).";
        }

        if (!Directory.Exists(carpeta))
        {
            return $"No existe la carpeta \"{carpeta}\" o no está disponible (¿OneDrive o la red están desconectados?).";
        }

        if (PuedeCrearArchivo(carpeta))
        {
            return null;
        }
        else
        {
            return $"No se puede escribir en \"{carpeta}\". Revisa que tengas permiso de edición en esa carpeta de SharePoint.";
        }
    }

    private static bool EsDireccionWeb(string carpeta) =>
        Uri.TryCreate(carpeta.Trim(), UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    /// <summary>Crea y borra un archivo de prueba "~$…": OneDrive no sincroniza ese prefijo.</summary>
    private static bool PuedeCrearArchivo(string carpeta)
    {
        var prueba = Path.Combine(carpeta, $"{EscrituraSegura.PrefijoTemporal}{Guid.NewGuid():N}.tmp");
        try
        {
            EscrituraSegura.Reintentar(() => File.WriteAllBytes(prueba, []));
            File.Delete(prueba);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
