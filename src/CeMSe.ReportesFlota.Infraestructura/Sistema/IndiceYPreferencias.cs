using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CeMSe.ReportesFlota.Aplicacion.Procesos;
using CeMSe.ReportesFlota.Aplicacion.Puertos;
using CeMSe.ReportesFlota.Infraestructura.Seguridad;

namespace CeMSe.ReportesFlota.Infraestructura.Sistema;

/// <summary>
/// Índice de turnos procesados: <c>turnos-procesados.jsonl</c> junto a <c>usuarios.sec</c> (carpeta compartida),
/// una línea JSON por turno. Sin cifrar: solo metadatos (docs/03 §8.3). Si alguien lo altera, la auditoría conserva el registro real.
/// </summary>
public sealed class IndiceTurnosArchivo(RepositorioUsuariosArchivo usuarios, string? maquina = null) : IIndiceTurnos
{
    /// <summary>Índice único de antes de CA-01; se sigue leyendo. Cada máquina escribe el suyo (turnos-procesados_&lt;MÁQUINA&gt;.jsonl).</summary>
    public const string NombreArchivo = "turnos-procesados.jsonl";

    private readonly string _maquina = MaquinaODefecto(maquina);

    private static readonly JsonSerializerOptions Opciones = new(JsonSerializerDefaults.Web);

    private readonly Lock _bloqueo = new();

    /// <summary>Lee los índices de todas las máquinas.</summary>
    public IReadOnlyList<TurnoRegistrado> Leer()
    {
        if (usuarios.CarpetaArchivoUsuarios() is not { } carpeta || !Directory.Exists(carpeta))
        {
            return [];
        }

        var lineas = new List<string>();
        foreach (var ruta in Directory.GetFiles(carpeta, "turnos-procesados_*.jsonl")
                     .Concat(new[] { Path.Combine(carpeta, NombreArchivo) }.Where(File.Exists)))
        {
            EscrituraSegura.Reintentar(() =>
            {
                using var flujo = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var lector = new StreamReader(flujo, Encoding.UTF8);
                lineas.AddRange(lector.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
            });
        }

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
        var ruta = Ruta();
        if (ruta is null)
        {
            throw new DirectoryNotFoundException("No hay carpeta compartida configurada para el índice.");
        }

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

    /// <summary>El índice que escribe esta máquina.</summary>
    internal string? Ruta()
    {
        if (usuarios.CarpetaArchivoUsuarios() is { } carpeta)
        {
            return Path.Combine(carpeta, $"turnos-procesados_{string.Concat(_maquina.Select(CaracterParaArchivo))}.jsonl");
        }
        else
        {
            return null;
        }
    }

    private static string MaquinaODefecto(string? maquina)
    {
        if (maquina is null)
        {
            return Environment.MachineName;
        }
        else
        {
            return maquina;
        }
    }

    /// <summary>Los caracteres no válidos en un nombre de archivo se cambian por "_".</summary>
    private static char CaracterParaArchivo(char c)
    {
        if (Path.GetInvalidFileNameChars().Contains(c))
        {
            return '_';
        }
        else
        {
            return c;
        }
    }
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

/// <summary>Preferencias en <c>%LOCALAPPDATA%\CeMSe.ReportesFlota\preferencias.json</c> (solo de esta máquina).</summary>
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
            if (!File.Exists(ruta))
            {
                return [];
            }

            var carpetas = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(ruta));
            if (carpetas is null)
            {
                return [];
            }
            else
            {
                return carpetas;
            }
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
