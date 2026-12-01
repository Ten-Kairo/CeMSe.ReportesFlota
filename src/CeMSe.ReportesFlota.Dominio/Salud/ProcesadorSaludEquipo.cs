using System.Globalization;
using System.Text.RegularExpressions;
using CeMSe.ReportesFlota.Dominio.Conversion;

namespace CeMSe.ReportesFlota.Dominio.Salud;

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
/// <param name="Ubicacion">Solo para clasificar dónde está la unidad; nunca se copia a la salida si es una dirección.</param>
public sealed record FilaGps(int Fila, string Agrupacion, string? UltimoMensaje, string? Ubicacion = null);

/// <summary>Renglón del reporte de cámaras: matrícula, flota y último tiempo en línea tal como vienen.</summary>
public sealed record FilaCamara(int Fila, string Matricula, string? Flota, string? UltimoEnLinea);

/// <summary>Un renglón de la salida: una unidad con su GPS y su cámara.</summary>
/// <param name="Unidad">Número de unidad; null si el nombre no lo trae (por ejemplo, un GPS nombrado con su IMEI).</param>
public sealed record RegistroSalud(
    int? Unidad,
    string? UnidadGps,
    string? UnidadCamara,
    Flotilla? Flotilla,
    DateTime? UltimoGps,
    TimeSpan? SinReportarGps,
    EstadoEquipo EstadoGps,
    DateTime? UltimoCamara,
    TimeSpan? SinReportarCamara,
    EstadoEquipo EstadoCamara,
    EstadoGeneral EstadoGeneral,
    LugarUnidad Lugar = LugarUnidad.SinGps,
    string? Geocerca = null,
    DateTime? EntradaBodega = null,
    TimeSpan? DentroDeBase = null,
    DateTime? SalidaBase = null,
    TimeSpan? FueraDeBase = null,
    EstadoVehiculo EstadoVehiculo = EstadoVehiculo.SinGps)
{
    /// <summary>Unidad con GPS fuera de bodega cuya salida no viene en el reporte de 8 semanas.</summary>
    public bool MasDeOchoSemanasFuera => UnidadGps is not null && Lugar != LugarUnidad.EnBodega && SalidaBase is null;
}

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

    /// <param name="flotillas">Catálogo para la flotilla de cada unidad, por el nombre de su equipo GPS (null: sin flotilla).</param>
    /// <param name="bodega">Hoja "Unidades sin movimiento": la entrada a bodega más reciente de cada unidad da los días dentro de base.</param>
    public static ResultadoSalud Procesar(
        IEnumerable<FilaGps> gps, IEnumerable<FilaCamara> camaras, DateTime horaProceso, CatalogoFlotillas? flotillas = null,
        IEnumerable<FilaBodega>? bodega = null, IEnumerable<FilaFueraDeBase>? fueraDeBase = null)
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

        var entradas = Ultimas(bodega?.Select(b => (b.NumeroVehiculo, b.EntradaBodega)));
        var salidas = Ultimas(fueraDeBase?.Select(b => (b.NumeroVehiculo, b.SalidaBase)));
        var registros = porGps.Keys.Union(porCamara.Keys).Order()
            .Select(n => Registro(n, porGps.GetValueOrDefault(n), porCamara.GetValueOrDefault(n), proceso, flotillas, entradas, salidas))
            .Concat(sinNumeroGps.Select(g => Registro(null, g, null, proceso, flotillas, entradas, salidas)))
            .Concat(sinNumeroCamara.Select(c => Registro(null, null, c, proceso, flotillas, entradas, salidas)))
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
        if (m.Success)
        {
            return int.Parse(m.Value, CultureInfo.InvariantCulture);
        }
        else
        {
            return null;
        }
    }

    /// <summary>S-02: hasta 3 días Funcionando; más de 3 y menos de 5 Revisar equipo; 5 o más Sin funcionar; sin dato No instalado.</summary>
    public static EstadoEquipo Estado(TimeSpan? sinReportar)
    {
        if (sinReportar is not { } t)
        {
            return EstadoEquipo.NoInstalado;
        }
        else if (t <= LimiteFuncionando)
        {
            return EstadoEquipo.Funcionando;
        }
        else if (t < LimiteSinFuncionar)
        {
            return EstadoEquipo.RevisarEquipo;
        }
        else
        {
            return EstadoEquipo.SinFuncionar;
        }
    }

    /// <summary>S-03: Óptimo solo si los dos equipos reportaron hace menos de 5 días; si falta uno, Sujeto a revisión.</summary>
    public static EstadoGeneral General(EstadoEquipo gps, EstadoEquipo camara)
    {
        if (Reporta(gps) && Reporta(camara))
        {
            return EstadoGeneral.Optimo;
        }
        else
        {
            return EstadoGeneral.SujetoARevision;
        }
    }

    /// <summary>S-01: "n días, n horas, n minutos".</summary>
    public static string Formato(TimeSpan tiempo) =>
        string.Create(CultureInfo.InvariantCulture, $"{(int)tiempo.TotalDays} días, {tiempo.Hours} horas, {tiempo.Minutes} minutos");

    public static string Texto(EstadoEquipo estado)
    {
        switch (estado)
        {
            case EstadoEquipo.Funcionando:
                return "Funcionando";
            case EstadoEquipo.RevisarEquipo:
                return "Revisar equipo";
            case EstadoEquipo.SinFuncionar:
                return "Sin funcionar";
            default:
                return "No instalado";
        }
    }

    public static string Texto(EstadoGeneral estado)
    {
        if (estado == EstadoGeneral.Optimo)
        {
            return "Óptimo";
        }
        else
        {
            return "Sujeto a revisión";
        }
    }

    private static bool Reporta(EstadoEquipo e) => e is EstadoEquipo.Funcionando or EstadoEquipo.RevisarEquipo;

    private static RegistroSalud Registro(
        int? numero, FilaGps? gps, FilaCamara? camara, DateTime proceso, CatalogoFlotillas? flotillas,
        Dictionary<int, DateTime> entradas, Dictionary<int, DateTime> salidas)
    {
        var ultimoGps = Fecha(gps?.UltimoMensaje);
        var ultimoCamara = Fecha(camara?.UltimoEnLinea);
        var tGps = SinReportar(ultimoGps, proceso);
        var tCamara = SinReportar(ultimoCamara, proceso);
        var eGps = Estado(tGps);
        var eCamara = Estado(tCamara);
        LugarUnidad lugar;
        string? geocerca;
        if (gps is null)
        {
            lugar = LugarUnidad.SinGps;
            geocerca = null;
        }
        else
        {
            (lugar, geocerca) = UbicacionUnidad.Clasificar(gps.Ubicacion);
        }

        DateTime? entrada = null;
        if (lugar == LugarUnidad.EnBodega && numero is { } u && entradas.TryGetValue(u, out var e))
        {
            entrada = e;
        }

        // Fuera de base: cualquier unidad con GPS que no esté en bodega (en ruta, en taller, en corralón o sin ubicación).
        DateTime? salida = null;
        if (gps is not null && lugar != LugarUnidad.EnBodega && numero is { } s && salidas.TryGetValue(s, out var x))
        {
            salida = x;
        }

        return new RegistroSalud(
            numero, gps?.Agrupacion, camara?.Matricula, flotillas?.Buscar(gps?.Agrupacion),
            ultimoGps, tGps, eGps, ultimoCamara, tCamara, eCamara, General(eGps, eCamara))
        { Lugar = lugar, Geocerca = geocerca, EntradaBodega = entrada, DentroDeBase = SinReportar(entrada, proceso),
            SalidaBase = salida, FueraDeBase = SinReportar(salida, proceso),
            EstadoVehiculo = UbicacionUnidad.Estado(lugar, eGps, SinReportar(entrada, proceso), SinReportar(salida, proceso)) };
    }

    /// <summary>La fecha más reciente por unidad (entrada a bodega o salida de base), aunque esa estancia ya se haya cerrado (docs/06 §6b).</summary>
    private static Dictionary<int, DateTime> Ultimas(IEnumerable<(string Numero, string? Fecha)>? filas)
    {
        var entradas = new Dictionary<int, DateTime>();
        if (filas is null)
        {
            return entradas;
        }

        foreach (var b in filas)
        {
            if (NumeroUnidad(b.Numero) is { } n && FechaBodega(b.Fecha) is { } f
                && (!entradas.TryGetValue(n, out var actual) || f > actual))
            {
                entradas[n] = f;
            }
        }

        return entradas;
    }

    private static DateTime? FechaBodega(string? texto)
    {
        if (DateTime.TryParseExact(texto?.Trim(), ["yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd HH:mm"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var f))
        {
            return f;
        }
        else
        {
            return Fecha(texto);
        }
    }

    /// <summary>Sin segundos; si el reporte es posterior a la hora del proceso, cuenta cero (S-01).</summary>
    private static TimeSpan? SinReportar(DateTime? ultimo, DateTime proceso)
    {
        if (ultimo is not { } u)
        {
            return null;
        }

        var t = proceso - u;
        if (t < TimeSpan.Zero)
        {
            return TimeSpan.Zero;
        }
        else
        {
            return TimeSpan.FromMinutes(Math.Floor(t.TotalMinutes));
        }
    }

    private static DateTime? Fecha(string? texto)
    {
        if (ConvertidorFechaHora.IntentarLeer(texto, out var f))
        {
            return f;
        }
        else
        {
            return null;
        }
    }

    [GeneratedRegex(@"(?<!\d)\d{3,5}(?!\d)")]
    private static partial Regex Numero();

    [GeneratedRegex(@"^\s*\d{6,}")]
    private static partial Regex EmpiezaConNumeroLargo();
}
