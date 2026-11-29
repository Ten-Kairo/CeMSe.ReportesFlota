using System.Globalization;
using System.Text.RegularExpressions;
using IncidentesTrafico.Dominio.Conversion;

namespace IncidentesTrafico.Dominio.Salud;

/// <summary>Estado de un equipo (S-02, docs/06).</summary>
public enum EstadoEquipo
{
    Funcionando,
    RevisarEquipo,
    SinFuncionar,
    NoInstalado,
}

/// <summary>Estado de la unidad con sus dos equipos (S-03, docs/06).</summary>
public enum EstadoGeneral
{
    Optimo,
    SujetoARevision,
}

/// <summary>Renglón del reporte de GPS: <c>Agrupación</c> y <c>Último mensaje</c> tal como vienen.</summary>
public sealed record FilaGps(int Fila, string Agrupacion, string? UltimoMensaje);

/// <summary>Renglón del reporte de cámaras: matrícula, flota y último tiempo en línea tal como vienen.</summary>
public sealed record FilaCamara(int Fila, string Matricula, string? Flota, string? UltimoEnLinea);

/// <summary>Un renglón de la salida: una unidad con su GPS y su cámara.</summary>
/// <param name="Unidad">Número de unidad; null si el nombre no lo trae (por ejemplo, un GPS nombrado con su IMEI).</param>
public sealed record RegistroSalud(
    int? Unidad,
    string? UnidadGps,
    string? UnidadCamara,
    string? Sucursal,
    DateTime? UltimoGps,
    TimeSpan? SinReportarGps,
    EstadoEquipo EstadoGps,
    DateTime? UltimoCamara,
    TimeSpan? SinReportarCamara,
    EstadoEquipo EstadoCamara,
    EstadoGeneral EstadoGeneral);

/// <param name="SinNumero">Nombres que no traen número de unidad: van en su propio renglón y se listan aparte (S-D04).</param>
public sealed record ResultadoSalud(
    DateTime HoraProceso, IReadOnlyList<RegistroSalud> Registros, IReadOnlyList<string> SinNumero, int EnAmbos, int SoloGps, int SoloCamara);

/// <summary>
/// Salud de equipo (docs/06): une el último reporte de GPS y de cámaras por número de unidad y calcula
/// cuánto tiempo lleva cada equipo sin reportar respecto de la hora del proceso.
/// </summary>
public static partial class ProcesadorSaludEquipo
{
    public static readonly TimeSpan LimiteFuncionando = TimeSpan.FromDays(3);
    public static readonly TimeSpan LimiteSinFuncionar = TimeSpan.FromDays(5);

    public static ResultadoSalud Procesar(IEnumerable<FilaGps> gps, IEnumerable<FilaCamara> camaras, DateTime horaProceso)
    {
        ArgumentNullException.ThrowIfNull(gps);
        ArgumentNullException.ThrowIfNull(camaras);
        var proceso = new DateTime(horaProceso.Year, horaProceso.Month, horaProceso.Day, horaProceso.Hour, horaProceso.Minute, 0);

        var porGps = new Dictionary<int, FilaGps>();
        var porCamara = new Dictionary<int, FilaCamara>();
        var sinNumeroGps = new List<FilaGps>();
        var sinNumeroCamara = new List<FilaCamara>();
        foreach (var g in gps)
        {
            if (NumeroUnidad(g.Agrupacion) is { } n)
            {
                porGps.TryAdd(n, g);
            }
            else
            {
                sinNumeroGps.Add(g);
            }
        }

        foreach (var c in camaras)
        {
            if (NumeroUnidad(c.Matricula) is { } n)
            {
                porCamara.TryAdd(n, c);
            }
            else
            {
                sinNumeroCamara.Add(c);
            }
        }

        var registros = porGps.Keys.Union(porCamara.Keys).Order()
            .Select(n => Registro(n, porGps.GetValueOrDefault(n), porCamara.GetValueOrDefault(n), proceso))
            .Concat(sinNumeroGps.Select(g => Registro(null, g, null, proceso)))
            .Concat(sinNumeroCamara.Select(c => Registro(null, null, c, proceso)))
            .ToList();

        return new ResultadoSalud(
            proceso,
            registros,
            [.. sinNumeroGps.Select(g => $"GPS: {g.Agrupacion}"), .. sinNumeroCamara.Select(c => $"Cámara: {c.Matricula}")],
            porGps.Keys.Count(porCamara.ContainsKey),
            porGps.Keys.Count(n => !porCamara.ContainsKey(n)),
            porCamara.Keys.Count(n => !porGps.ContainsKey(n)));
    }

    /// <summary>
    /// Número de unidad: un número de 3 a 5 cifras que no forma parte de uno más largo, en un nombre que no empieza
    /// con un número largo ("4130 MEX CDC", "ICONN-4146", "iconn_4681" sí; "860369055162505(404150)" no).
    /// </summary>
    public static int? NumeroUnidad(string? nombre)
    {
        if (string.IsNullOrWhiteSpace(nombre) || EmpiezaConNumeroLargo().IsMatch(nombre))
        {
            return null;
        }

        var m = Numero().Match(nombre);
        return m.Success ? int.Parse(m.Value, CultureInfo.InvariantCulture) : null;
    }

    /// <summary>S-02: hasta 3 días Funcionando; más de 3 y menos de 5 Revisar equipo; 5 o más Sin funcionar; sin dato No instalado.</summary>
    public static EstadoEquipo Estado(TimeSpan? sinReportar) => sinReportar switch
    {
        null => EstadoEquipo.NoInstalado,
        { } t when t <= LimiteFuncionando => EstadoEquipo.Funcionando,
        { } t when t < LimiteSinFuncionar => EstadoEquipo.RevisarEquipo,
        _ => EstadoEquipo.SinFuncionar,
    };

    /// <summary>S-03: Óptimo solo si los dos equipos reportaron hace menos de 5 días; si falta uno, Sujeto a revisión.</summary>
    public static EstadoGeneral General(EstadoEquipo gps, EstadoEquipo camara) =>
        Reporta(gps) && Reporta(camara) ? EstadoGeneral.Optimo : EstadoGeneral.SujetoARevision;

    /// <summary>S-01: "n días, n horas, n minutos".</summary>
    public static string Formato(TimeSpan tiempo) =>
        string.Create(CultureInfo.InvariantCulture, $"{(int)tiempo.TotalDays} días, {tiempo.Hours} horas, {tiempo.Minutes} minutos");

    public static string Texto(EstadoEquipo estado) => estado switch
    {
        EstadoEquipo.Funcionando => "Funcionando",
        EstadoEquipo.RevisarEquipo => "Revisar equipo",
        EstadoEquipo.SinFuncionar => "Sin funcionar",
        _ => "No instalado",
    };

    public static string Texto(EstadoGeneral estado) => estado == EstadoGeneral.Optimo ? "Óptimo" : "Sujeto a revisión";

    private static bool Reporta(EstadoEquipo e) => e is EstadoEquipo.Funcionando or EstadoEquipo.RevisarEquipo;

    private static RegistroSalud Registro(int? numero, FilaGps? gps, FilaCamara? camara, DateTime proceso)
    {
        var ultimoGps = Fecha(gps?.UltimoMensaje);
        var ultimoCamara = Fecha(camara?.UltimoEnLinea);
        var tGps = SinReportar(ultimoGps, proceso);
        var tCamara = SinReportar(ultimoCamara, proceso);
        var eGps = Estado(tGps);
        var eCamara = Estado(tCamara);
        return new RegistroSalud(
            numero, gps?.Agrupacion, camara?.Matricula, Sucursal(camara?.Flota),
            ultimoGps, tGps, eGps, ultimoCamara, tCamara, eCamara, General(eGps, eCamara));
    }

    /// <summary>Sin segundos; si el reporte es posterior a la hora del proceso, cuenta cero (S-01).</summary>
    private static TimeSpan? SinReportar(DateTime? ultimo, DateTime proceso)
    {
        if (ultimo is not { } u)
        {
            return null;
        }

        var t = proceso - u;
        return t < TimeSpan.Zero ? TimeSpan.Zero : TimeSpan.FromMinutes(Math.Floor(t.TotalMinutes));
    }

    private static DateTime? Fecha(string? texto) => ConvertidorFechaHora.IntentarLeer(texto, out var f) ? f : null;

    /// <summary>"ICONN>ICONN - Monterrey" → "Monterrey".</summary>
    private static string? Sucursal(string? flota)
    {
        if (string.IsNullOrWhiteSpace(flota))
        {
            return null;
        }

        var ultimo = flota.Split('>')[^1].Trim();
        var guion = ultimo.LastIndexOf(" - ", StringComparison.Ordinal);
        return guion >= 0 ? ultimo[(guion + 3)..].Trim() : ultimo;
    }

    [GeneratedRegex(@"(?<!\d)\d{3,5}(?!\d)")]
    private static partial Regex Numero();

    [GeneratedRegex(@"^\s*\d{6,}")]
    private static partial Regex EmpiezaConNumeroLargo();
}
