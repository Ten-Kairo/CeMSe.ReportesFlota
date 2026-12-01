using System.Text;
using System.Text.Json;
using CeMSe.ReportesFlota.Aplicacion.Procesos;
using CeMSe.ReportesFlota.Dominio.Salud;
using CeMSe.ReportesFlota.Infraestructura.Seguridad;

namespace CeMSe.ReportesFlota.Infraestructura.Sistema;

/// <summary>
/// Catálogo de flotillas en <c>flotillas.json</c>, junto a <c>usuarios.sec</c> (carpeta compartida).
/// Sin cifrar: no tiene datos sensibles. Se escribe con <see cref="EscrituraSegura"/>.
/// </summary>
public sealed class RepositorioFlotillasArchivo(RepositorioUsuariosArchivo usuarios) : IRepositorioFlotillas
{
    public const string NombreArchivo = "flotillas.json";

    private static readonly JsonSerializerOptions Opciones = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public CatalogoFlotillas? Cargar()
    {
        if (Ruta() is not { } ruta || !File.Exists(ruta))
        {
            return null;
        }

        string texto = string.Empty;
        EscrituraSegura.Reintentar(() => texto = File.ReadAllText(ruta, Encoding.UTF8));
        try
        {
            var flotillas = JsonSerializer.Deserialize<List<Flotilla>>(texto, Opciones);
            if (flotillas is { Count: > 0 })
            {
                return new CatalogoFlotillas(flotillas);
            }
            else
            {
                return null;
            }
        }
        catch (JsonException)
        {
            return null; // dañado: se vuelve a crear con el integrado
        }
    }

    public void Guardar(CatalogoFlotillas catalogo)
    {
        ArgumentNullException.ThrowIfNull(catalogo);
        var ruta = Ruta();
        if (ruta is null)
        {
            throw new DirectoryNotFoundException("No hay carpeta compartida configurada para el catálogo de flotillas.");
        }

        var json = JsonSerializer.Serialize(catalogo.Flotillas, Opciones);
        EscrituraSegura.Reemplazar(ruta, temporal => File.WriteAllText(temporal, json, new UTF8Encoding(false)), ".json");
    }

    internal string? Ruta()
    {
        if (usuarios.CarpetaArchivoUsuarios() is { } carpeta)
        {
            return Path.Combine(carpeta, NombreArchivo);
        }
        else
        {
            return null;
        }
    }
}
