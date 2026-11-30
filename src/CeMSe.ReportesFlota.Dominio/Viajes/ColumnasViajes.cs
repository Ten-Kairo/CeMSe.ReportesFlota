namespace CeMSe.ReportesFlota.Dominio.Viajes;

/// <summary>Encabezados originales del reporte de Viajes. La salida conserva los mismos (V-07).</summary>
public static class ColumnasViajes
{
    public const string Numero = "№";
    public const string Agrupacion = "Agrupación";
    public const string InicioMovimiento = "Inicio movimiento";
    public const string UbicacionInicial = "Ubicación inicial";
    public const string FinMovimiento = "Fin movimiento";
    public const string UbicacionFinal = "Ubicación final";
    public const string Duracion = "Duración";
    public const string Kilometraje = "Kilometraje";

    /// <summary>Columnas de la salida, en orden. "№" no pasa a la salida (V-08).</summary>
    public static IReadOnlyList<string> Salida { get; } =
    [
        Agrupacion, InicioMovimiento, UbicacionInicial, FinMovimiento, UbicacionFinal, Duracion, Kilometraje,
    ];

    public static IReadOnlyList<string> Entrada { get; } = [Numero, .. Salida];
}
