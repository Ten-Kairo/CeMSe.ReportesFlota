using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using IncidentesTrafico.Aplicacion.Procesos;
using IncidentesTrafico.Aplicacion.Puertos;
using IncidentesTrafico.Infraestructura.Seguridad;

namespace IncidentesTrafico.Infraestructura.Sistema;

/// <summary>
/// Índice de turnos procesados: <c>turnos-procesados.jsonl</c> junto a <c>usuarios.sec</c> (carpeta compartida),
/// una línea JSON por turno. Sin cifrar: solo metadatos (docs/03 §8.3). Si alguien lo altera, la auditoría conserva el registro real.
/// </summary>
public sealed class IndiceTurnosArchivo(RepositorioUsuariosArchivo usuarios) : IIndiceTurnos
{
    public const string NombreArchivo = "turnos-procesados.jsonl";

    private static readonly JsonSerializerOptions Opciones = new(JsonSerializerDefaults.Web);

    private readonly Lock _bloqueo = new();

    public IReadOnlyList<TurnoRegistrado> Leer()
    {
        if (Ruta() is not { } ruta || !File.Exists(ruta))
        {
            return [];
        }

        string[] lineas = [];
        EscrituraSegura.Reintentar(() =>
        {
            using var flujo = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var lector = new StreamReader(flujo, Encoding.UTF8);
            lineas = lector.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        });

        var turnos = new List<TurnoRegistrado>();
        foreach (var linea in lineas)
        {
            try
            {
                if (JsonSerializer.Deserialize<TurnoRegistrado>(linea, Opciones) is { } turno)
                {
                    turnos.Add(turno);
                }
            }
            catch (JsonException)
            {
                // Una línea dañada no impide leer las demás.
            }
        }

        return turnos;
    }

    public void Agregar(TurnoRegistrado turno)
    {
        var ruta = Ruta() ?? throw new DirectoryNotFoundException("No hay carpeta compartida configurada para el índice.");
        var linea = JsonSerializer.Serialize(turno, Opciones) + "\n";
        lock (_bloqueo)
        {
            EscrituraSegura.Reintentar(() =>
            {
                using var flujo = new FileStream(ruta, FileMode.Append, FileAccess.Write, FileShare.Read);
                var bytes = Encoding.UTF8.GetBytes(linea);
                flujo.Write(bytes);
                flujo.Flush(flushToDisk: true);
            });
        }
    }

    internal string? Ruta() => usuarios.CarpetaArchivoUsuarios() is { } carpeta ? Path.Combine(carpeta, NombreArchivo) : null;
}

/// <summary>SHA-256 del contenido de los archivos, en orden (para varios archivos, del conjunto).</summary>
public sealed class HuellaArchivosSha256 : IHuellaArchivos
{
    public string Calcular(IReadOnlyList<string> rutas)
    {
        ArgumentNullException.ThrowIfNull(rutas);
        using var total = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var ruta in rutas)
        {
            byte[] hash = [];
            EscrituraSegura.Reintentar(() =>
            {
                using var flujo = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                hash = SHA256.HashData(flujo);
            });
            total.AppendData(hash);
        }

        return Convert.ToHexString(total.GetHashAndReset());
    }
}

/// <summary>Preferencias en <c>%LOCALAPPDATA%\IncidentesTrafico\preferencias.json</c> (solo de esta máquina).</summary>
public sealed class PreferenciasLocales(EstadoLocal estado) : IPreferencias
{
    private const string Archivo = "preferencias.json";

    private readonly Lock _bloqueo = new();

    public string? CarpetaSalida(string proceso)
    {
        lock (_bloqueo)
        {
            return Leer().GetValueOrDefault(proceso);
        }
    }

    public void GuardarCarpetaSalida(string proceso, string carpeta)
    {
        lock (_bloqueo)
        {
            var carpetas = Leer();
            carpetas[proceso] = carpeta;
            Directory.CreateDirectory(estado.Carpeta);
            File.WriteAllText(Path.Combine(estado.Carpeta, Archivo), JsonSerializer.Serialize(carpetas));
        }
    }

    private Dictionary<string, string> Leer()
    {
        var ruta = Path.Combine(estado.Carpeta, Archivo);
        try
        {
            return File.Exists(ruta)
                ? JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(ruta)) ?? []
                : [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
