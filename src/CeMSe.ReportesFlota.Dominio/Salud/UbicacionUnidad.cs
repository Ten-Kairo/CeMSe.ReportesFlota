using System.Globalization;
using System.Text;

namespace CeMSe.ReportesFlota.Dominio.Salud;

/// <summary>Dónde está la unidad según la última posición de su GPS (docs/06 §6b).</summary>
public enum LugarUnidad
{
    EnBodega,
    EnTaller,
    EnCorralon,
    EnRuta,
    SinUbicacion,
    SinGps,
}

/// <summary>Estado de vehículo (docs/06 §6c).</summary>
public enum EstadoVehiculo
{
    DetenidaEnTaller,
    DetenidaEnCorralon,
    RevisarEquipoGps,
    EnBodegaOciosa,
    EnBodega,
    EnViajeLargo,
    MasDeCincoDiasFuera,
    EnRuta,
    SinUbicacion,
    SinGps,
}

/// <summary>Renglón de la hoja "Unidades sin movimiento" del reporte de utilización de flotilla: una estancia en bodega.</summary>
public sealed record FilaBodega(int Fila, string NumeroVehiculo, string? EntradaBodega);

/// <summary>Renglón de la hoja "Unidades fuera de base": una salida de base (inicio de un viaje o de una estancia fuera).</summary>
public sealed record FilaFueraDeBase(int Fila, string NumeroVehiculo, string? SalidaBase);

/// <summary>
/// Clasifica la columna "Ubicación" del GPS. Solo se conserva la clasificación y, si es bodega, taller o corralón, el nombre
/// de la geocerca: las direcciones y las geocercas de clientes (traen nombres de personas) nunca salen de aquí.
/// </summary>
public static class UbicacionUnidad
{
    public const string SinEntradaEnBodega = "Sin entrada en el reporte de bodega";
    /// <summary>El reporte de utilización cubre 8 semanas: si no trae la salida, la unidad lleva más tiempo fuera.</summary>
    public const string SinSalidaEnReporte = "Más de 8 semanas fuera de base";

    public static readonly TimeSpan LimiteOciosa = TimeSpan.FromDays(3);
    public static readonly TimeSpan LimiteViajeLargo = TimeSpan.FromDays(2);
    public static readonly TimeSpan LimiteFueraDeBase = TimeSpan.FromDays(5);

    /// <summary>Estado de vehículo (docs/06 §6c), en el orden de la tabla.</summary>
    public static EstadoVehiculo Estado(LugarUnidad lugar, EstadoEquipo gps, TimeSpan? dentroDeBase, TimeSpan? fueraDeBase)
    {
        switch (lugar)
        {
            case LugarUnidad.EnTaller:
                return EstadoVehiculo.DetenidaEnTaller;
            case LugarUnidad.EnCorralon:
                return EstadoVehiculo.DetenidaEnCorralon;
            case LugarUnidad.SinGps:
                return EstadoVehiculo.SinGps;
        }

        if (gps is EstadoEquipo.SinFuncionar or EstadoEquipo.NoInstalado)
        {
            return EstadoVehiculo.RevisarEquipoGps;
        }

        if (lugar == LugarUnidad.EnBodega)
        {
            if (dentroDeBase > LimiteOciosa)
            {
                return EstadoVehiculo.EnBodegaOciosa;
            }
            else
            {
                return EstadoVehiculo.EnBodega;
            }
        }

        if (lugar == LugarUnidad.EnRuta)
        {
            if (fueraDeBase is null || fueraDeBase > LimiteFueraDeBase)
            {
                return EstadoVehiculo.MasDeCincoDiasFuera;
            }
            else if (fueraDeBase > LimiteViajeLargo)
            {
                return EstadoVehiculo.EnViajeLargo;
            }
            else
            {
                return EstadoVehiculo.EnRuta;
            }
        }

        return EstadoVehiculo.SinUbicacion;
    }

    public static string Texto(EstadoVehiculo estado)
    {
        switch (estado)
        {
            case EstadoVehiculo.DetenidaEnTaller:
                return "Detenida en taller";
            case EstadoVehiculo.DetenidaEnCorralon:
                return "Detenida en corralón";
            case EstadoVehiculo.RevisarEquipoGps:
                return "Revisar equipo GPS";
            case EstadoVehiculo.EnBodegaOciosa:
                return "En bodega, ociosa";
            case EstadoVehiculo.EnBodega:
                return "En bodega";
            case EstadoVehiculo.EnViajeLargo:
                return "En viaje largo";
            case EstadoVehiculo.MasDeCincoDiasFuera:
                return "Más de 5 días fuera de base";
            case EstadoVehiculo.EnRuta:
                return "En ruta";
            case EstadoVehiculo.SinUbicacion:
                return "Sin ubicación";
            default:
                return "Sin GPS";
        }
    }

    /// <returns>El lugar y la geocerca que se puede mostrar (null si es una dirección o geocerca de cliente).</returns>
    public static (LugarUnidad Lugar, string? Geocerca) Clasificar(string? ubicacion)
    {
        string texto;
        if (ubicacion is null)
        {
            texto = string.Empty;
        }
        else
        {
            texto = ubicacion.Trim();
        }

        if (texto.Trim('-', ' ').Length == 0)
        {
            return (LugarUnidad.SinUbicacion, null);
        }

        if (texto.StartsWith("MByL", StringComparison.Ordinal))
        {
            return (LugarUnidad.EnBodega, texto);
        }

        // La palabra "TALLER" en mayúsculas al inicio; "Talleres" en una dirección es En ruta.
        if (texto.StartsWith("TALLER", StringComparison.Ordinal) && (texto.Length == 6 || !char.IsLetter(texto[6])))
        {
            return (LugarUnidad.EnTaller, texto);
        }

        if (SinAcentos(texto).StartsWith("corralon", StringComparison.OrdinalIgnoreCase))
        {
            return (LugarUnidad.EnCorralon, texto);
        }

        return (LugarUnidad.EnRuta, null);
    }

    public static string Texto(LugarUnidad lugar)
    {
        switch (lugar)
        {
            case LugarUnidad.EnBodega:
                return "En bodega";
            case LugarUnidad.EnTaller:
                return "En taller";
            case LugarUnidad.EnCorralon:
                return "En corralón";
            case LugarUnidad.EnRuta:
                return "En ruta";
            case LugarUnidad.SinUbicacion:
                return "Sin ubicación";
            default:
                return "Sin GPS";
        }
    }

    /// <summary>"n d, n h, n m".</summary>
    public static string FormatoCorto(TimeSpan tiempo) =>
        string.Create(CultureInfo.InvariantCulture, $"{(int)tiempo.TotalDays} d, {tiempo.Hours} h, {tiempo.Minutes} m");

    private static string SinAcentos(string texto)
    {
        var sb = new StringBuilder(texto.Length);
        foreach (var c in texto.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(c);
            }
        }

        return sb.ToString();
    }
}
