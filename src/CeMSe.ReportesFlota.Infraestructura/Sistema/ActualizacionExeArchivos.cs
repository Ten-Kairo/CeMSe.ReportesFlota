using System.Diagnostics;
using System.Text.Json;
using CeMSe.ReportesFlota.Aplicacion.Seguridad;
using CeMSe.ReportesFlota.Infraestructura.Seguridad;

namespace CeMSe.ReportesFlota.Infraestructura.Sistema;

/// <summary>
/// "actualizacion.json" junto a usuarios.sec, compartido por todas las máquinas. Guarda la carpeta del exe más reciente
/// relativa a la carpeta de usuarios.sec, porque la ruta sincronizada de SharePoint cambia con el usuario de Windows
/// (C:\Users\&lt;usuario&gt;\…). Si está en otra unidad, se guarda completa.
/// </summary>
public sealed class ConfiguracionActualizacionArchivo(RepositorioUsuariosArchivo usuarios) : IConfiguracionActualizacion
{
    public const string NombreArchivo = "actualizacion.json";

    private sealed record Datos(string? CarpetaExe);

    public string? Carpeta()
    {
        if (Base() is not { } carpetaBase || !File.Exists(Path.Combine(carpetaBase, NombreArchivo)))
        {
            return null;
        }

        try
        {
            var datos = JsonSerializer.Deserialize<Datos>(File.ReadAllText(Path.Combine(carpetaBase, NombreArchivo)));
            if (datos is null || string.IsNullOrWhiteSpace(datos.CarpetaExe))
            {
                return null;
            }
            else
            {
                return Path.GetFullPath(Path.Combine(carpetaBase, datos.CarpetaExe));
            }
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public void Guardar(string? carpeta)
    {
        var carpetaBase = Base();
        if (carpetaBase is null)
        {
            throw new IOException("No está configurada la ubicación del archivo de usuarios.");
        }

        var ruta = Path.Combine(carpetaBase, NombreArchivo);
        if (carpeta is null)
        {
            if (File.Exists(ruta))
            {
                File.Delete(ruta);
            }

            return;
        }

        var completa = Path.GetFullPath(carpeta);
        string guardada;
        if (string.Equals(Path.GetPathRoot(completa), Path.GetPathRoot(carpetaBase), StringComparison.OrdinalIgnoreCase))
        {
            guardada = Path.GetRelativePath(carpetaBase, completa);
        }
        else
        {
            guardada = completa;
        }

        var json = JsonSerializer.Serialize(new Datos(guardada), new JsonSerializerOptions { WriteIndented = true });
        EscrituraSegura.Reemplazar(ruta, temporal => File.WriteAllText(temporal, json), ".tmp");
    }

    private string? Base() => usuarios.CarpetaArchivoUsuarios();
}

/// <summary>El exe en ejecución (<see cref="Environment.ProcessPath"/>) y la versión de archivo de otro exe.</summary>
public sealed class InspectorExe : IInspectorExe
{
    public string? RutaPropia() => Environment.ProcessPath;

    public string? Version(string ruta)
    {
        var info = FileVersionInfo.GetVersionInfo(ruta);
        if (info.FileMajorPart + info.FileMinorPart + info.FileBuildPart == 0)
        {
            return null;
        }
        else
        {
            return $"{info.FileMajorPart}.{info.FileMinorPart}.{info.FileBuildPart}";
        }
    }
}