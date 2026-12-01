using System.Text.Json;
using CeMSe.ReportesFlota.Aplicacion.Seguridad;

namespace CeMSe.ReportesFlota.Infraestructura.Sistema;

/// <summary>config.json junto al ejecutable (portable: viaja con el .exe). Ver docs/01 §2.</summary>
public sealed class ConfiguracionArchivo(string ruta) : IConfiguracion
{
    private static readonly JsonSerializerOptions Opciones = new() { WriteIndented = true };

    public static ConfiguracionArchivo JuntoAlEjecutable() => new(Path.Combine(AppContext.BaseDirectory, "config.json"));

    public string Ruta { get; } = ruta;

    public ConfiguracionAplicacion? Cargar()
    {
        if (!File.Exists(Ruta))
        {
            return null;
        }

        try
        {
            var configuracion = JsonSerializer.Deserialize<ConfiguracionAplicacion>(File.ReadAllText(Ruta), Opciones);
            if (configuracion is null || string.IsNullOrWhiteSpace(configuracion.RutaArchivoUsuarios))
            {
                return null;
            }
            else
            {
                return configuracion;
            }
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public void Guardar(ConfiguracionAplicacion configuracion)
    {
        var carpeta = Path.GetDirectoryName(Path.GetFullPath(Ruta));
        if (carpeta is null)
        {
            carpeta = ".";
        }

        Directory.CreateDirectory(carpeta);
        File.WriteAllText(Ruta, JsonSerializer.Serialize(configuracion, Opciones));
    }
}

public sealed class EquipoLocal : IEquipo
{
    public string NombreMaquina => Environment.MachineName;

    public string VersionAplicacion { get; } = LeerVersion();

    /// <summary>Versión del exe (MAYOR.MENOR.PARCHE); 0.0.0 si no se puede leer.</summary>
    private static string LeerVersion()
    {
        var version = System.Reflection.Assembly.GetEntryAssembly()?.GetName().Version;
        if (version is null)
        {
            return new Version(0, 0, 0).ToString(3);
        }
        else
        {
            return version.ToString(3);
        }
    }
}
