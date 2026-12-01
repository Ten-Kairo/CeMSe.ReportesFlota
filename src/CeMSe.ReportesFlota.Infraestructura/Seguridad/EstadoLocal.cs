using System.Text.Json;
using CeMSe.ReportesFlota.Aplicacion.Seguridad;
using CeMSe.ReportesFlota.Dominio.Seguridad;

namespace CeMSe.ReportesFlota.Infraestructura.Seguridad;

/// <summary>
/// Carpeta de estado propio de esta máquina: %LOCALAPPDATA%\CeMSe.ReportesFlota (se puede escribir sin
/// permisos de administrador). Guarda la huella anclada de la clave de firma y los intentos fallidos.
/// </summary>
public sealed class EstadoLocal(string carpeta)
{
    private const string ArchivoAncla = "ancla-clave-firma.txt";
    private const string ArchivoIntentos = "intentos.json";

    public const string NombreCarpeta = "CeMSe.ReportesFlota";

    // TEMPORAL (migración de nombre, 2026-11-29): NombresCarpetasAnteriores, MigrarCarpetaAnterior y MigrarDesde se eliminan
    // cuando todas las máquinas hayan abierto CeMSe.ReportesFlota.exe al menos una vez. Ver docs/05 §10.
    /// <summary>Carpetas de los nombres anteriores: IncidentesTrafico (hasta la 1.2.0) y CeMSe.ControlFlota (nombre intermedio).</summary>
    public static readonly IReadOnlyList<string> NombresCarpetasAnteriores = ["CeMSe.ControlFlota", "IncidentesTrafico"];

    /// <summary>La carpeta del usuario; si encuentra la de la versión anterior, primero mueve sus archivos.</summary>
    public static EstadoLocal DelUsuario()
    {
        var raiz = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        MigrarCarpetaAnterior(raiz);
        return new(Path.Combine(raiz, NombreCarpeta));
    }

    /// <summary>
    /// Mueve a %LOCALAPPDATA%\CeMSe.ReportesFlota cada carpeta anterior que encuentre (la más reciente primero). Si las dos existen, mueve solo los archivos
    /// que falten en la nueva (sin sobrescribir) y borra la anterior si queda vacía. Si algo falla, no detiene el arranque:
    /// la siguiente vez lo vuelve a intentar.
    /// </summary>
    /// <returns>Cuántos archivos se movieron (0 si no había carpeta anterior).</returns>
    public static int MigrarCarpetaAnterior(string raiz) => NombresCarpetasAnteriores.Sum(n => MigrarDesde(raiz, n));

    private static int MigrarDesde(string raiz, string nombreAnterior)
    {
        var anterior = Path.Combine(raiz, nombreAnterior);
        var nueva = Path.Combine(raiz, NombreCarpeta);
        if (!Directory.Exists(anterior))
        {
            return 0;
        }

        try
        {
            if (!Directory.Exists(nueva))
            {
                var total = Directory.GetFiles(anterior, "*", SearchOption.AllDirectories).Length;
                Directory.Move(anterior, nueva);
                return total;
            }

            var movidos = 0;
            foreach (var origen in Directory.GetFiles(anterior, "*", SearchOption.AllDirectories))
            {
                var destino = Path.Combine(nueva, Path.GetRelativePath(anterior, origen));
                if (!File.Exists(destino))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(destino)!);
                    File.Move(origen, destino);
                    movidos++;
                }
            }

            if (Directory.GetFiles(anterior, "*", SearchOption.AllDirectories).Length == 0)
            {
                Directory.Delete(anterior, recursive: true);
            }

            return movidos;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return 0;
        }
    }

    public string Carpeta { get; } = carpeta;

    /// <summary>Huella de la clave de firma vista la primera vez en esta máquina (anclaje, docs/01 §6.2).</summary>
    public string? LeerAncla()
    {
        var ruta = Path.Combine(Carpeta, ArchivoAncla);
        if (File.Exists(ruta))
        {
            return File.ReadAllText(ruta).Trim();
        }
        else
        {
            return null;
        }
    }

    public void GuardarAncla(string huella) => Escribir(ArchivoAncla, huella);

    private const string ArchivoInstalacion = "instalacion-anclada.json";

    /// <summary>
    /// Lo necesario para avisar a la instalación anclada aunque falte usuarios.sec: dónde estaba,
    /// la clave pública de auditoría y la ruta del log.
    /// </summary>
    internal InstalacionAnclada? LeerInstalacion()
    {
        var ruta = Path.Combine(Carpeta, ArchivoInstalacion);
        if (!File.Exists(ruta))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<InstalacionAnclada>(File.ReadAllText(ruta));
        }
        catch (JsonException)
        {
            return null;
        }
    }

    internal void GuardarInstalacion(InstalacionAnclada instalacion)
    {
        if (LeerInstalacion() != instalacion)
        {
            Escribir(ArchivoInstalacion, JsonSerializer.Serialize(instalacion));
        }
    }

    internal Dictionary<string, IntentosInicioSesion> LeerIntentos()
    {
        var ruta = Path.Combine(Carpeta, ArchivoIntentos);
        if (!File.Exists(ruta))
        {
            return [];
        }

        try
        {
            var intentos = JsonSerializer.Deserialize<Dictionary<string, IntentosInicioSesion>>(File.ReadAllText(ruta));
            if (intentos is null)
            {
                return [];
            }
            else
            {
                return intentos;
            }
        }
        catch (JsonException)
        {
            return [];
        }
    }

    internal void GuardarIntentos(Dictionary<string, IntentosInicioSesion> intentos) =>
        Escribir(ArchivoIntentos, JsonSerializer.Serialize(intentos));

    private const string ArchivoPendientes = "auditoria-pendiente.jsonl";

    /// <summary>Eventos de auditoría ya cifrados que no se pudieron escribir en SharePoint.</summary>
    internal IReadOnlyList<string> LeerPendientes()
    {
        var ruta = Path.Combine(Carpeta, ArchivoPendientes);
        if (File.Exists(ruta))
        {
            return File.ReadAllLines(ruta).Where(l => l.Length > 0).ToList();
        }
        else
        {
            return [];
        }
    }

    internal void AgregarPendiente(string sobreCifrado)
    {
        Directory.CreateDirectory(Carpeta);
        File.AppendAllLines(Path.Combine(Carpeta, ArchivoPendientes), [sobreCifrado]);
    }

    internal void BorrarPendientes() => File.Delete(Path.Combine(Carpeta, ArchivoPendientes));

    private void Escribir(string archivo, string contenido)
    {
        Directory.CreateDirectory(Carpeta);
        File.WriteAllText(Path.Combine(Carpeta, archivo), contenido);
    }
}

/// <summary>Última hora (UTC) vista al iniciar sesión, en <c>ultima-hora.txt</c> del estado local (R-05).</summary>
public sealed class RegistroHoraLocal(EstadoLocal estado) : IRegistroHora
{
    private const string Archivo = "ultima-hora.txt";

    public DateTime? UltimaVista()
    {
        var ruta = Path.Combine(estado.Carpeta, Archivo);
        if (File.Exists(ruta) &&
            DateTime.TryParse(File.ReadAllText(ruta).Trim(), System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out var hora))
        {
            return hora;
        }
        else
        {
            return null;
        }
    }

    public void Guardar(DateTime hora)
    {
        Directory.CreateDirectory(estado.Carpeta);
        File.WriteAllText(Path.Combine(estado.Carpeta, Archivo),
            hora.ToUniversalTime().ToString("O", System.Globalization.CultureInfo.InvariantCulture));
    }
}

internal sealed record InstalacionAnclada(string RutaArchivoUsuarios, string ClavePublicaAuditoria, string? RutaLog);

/// <summary>
/// Intentos fallidos por usuario en esta máquina (D-26). Quedan fuera del archivo central porque
/// un Operador no puede firmarlo; con una sola máquina autorizada, el registro local basta.
/// </summary>
public sealed class RegistroIntentosLocal(EstadoLocal estado) : IRegistroIntentos
{
    private readonly Lock _bloqueo = new();

    public IntentosInicioSesion Obtener(string nombreUsuario)
    {
        lock (_bloqueo)
        {
            var intentos = estado.LeerIntentos().GetValueOrDefault(nombreUsuario);
            if (intentos is null)
            {
                return IntentosInicioSesion.Ninguno;
            }
            else
            {
                return intentos;
            }
        }
    }

    public void Guardar(string nombreUsuario, IntentosInicioSesion intentos)
    {
        lock (_bloqueo)
        {
            var todos = estado.LeerIntentos();
            if (intentos == IntentosInicioSesion.Ninguno)
            {
                todos.Remove(nombreUsuario);
            }
            else
            {
                todos[nombreUsuario] = intentos;
            }

            estado.GuardarIntentos(todos);
        }
    }
}
