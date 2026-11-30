namespace CeMSe.ReportesFlota.Dominio.Viajes;

/// <summary>Fila tal como viene en la hoja "Viajes" del reporte, con cada celda como texto.</summary>
public sealed record FilaReporteViajes(
    int NumeroFila,
    string? Numero,
    string? Agrupacion,
    string? InicioMovimiento,
    string? UbicacionInicial,
    string? FinMovimiento,
    string? UbicacionFinal,
    string? Duracion,
    string? Kilometraje);
