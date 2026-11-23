using System.Text.Json;
using IncidentesTrafico.Aplicacion.Seguridad;
using IncidentesTrafico.Dominio.Seguridad;

namespace IncidentesTrafico.Infraestructura.Seguridad;

/// <summary>
/// Carpeta de estado propio de esta máquina: %LOCALAPPDATA%\IncidentesTrafico (se puede escribir sin
/// permisos de administrador). Guarda la huella anclada de la clave de firma y los intentos fallidos.
/// </summary>
public sealed class EstadoLocal(string carpeta)
{
    private const string ArchivoAncla = "ancla-clave-firma.txt";
    private const string ArchivoIntentos = "intentos.json";

    public static EstadoLocal DelUsuario() => new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "IncidentesTrafico"));

    public string Carpeta { get; } = carpeta;

    /// <summary>Huella de la clave de firma vista la primera vez en esta máquina (anclaje, docs/01 §6.2).</summary>
    public string? LeerAncla()
    {
        var ruta = Path.Combine(Carpeta, ArchivoAncla);
        return File.Exists(ruta) ? File.ReadAllText(ruta).Trim() : null;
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
            return JsonSerializer.Deserialize<Dictionary<string, IntentosInicioSesion>>(File.ReadAllText(ruta)) ?? [];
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
        return File.Exists(ruta) ? File.ReadAllLines(ruta).Where(l => l.Length > 0).ToList() : [];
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
        return File.Exists(ruta) &&
               DateTime.TryParse(File.ReadAllText(ruta).Trim(), System.Globalization.CultureInfo.InvariantCulture,
                   System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out var hora)
            ? hora
            : null;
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
            return estado.LeerIntentos().GetValueOrDefault(nombreUsuario) ?? IntentosInicioSesion.Ninguno;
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
