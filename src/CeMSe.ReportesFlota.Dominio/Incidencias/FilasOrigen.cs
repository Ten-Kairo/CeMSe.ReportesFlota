namespace CeMSe.ReportesFlota.Dominio.Incidencias;

/// <summary>
/// Fila de la hoja "Eventos de conduccion" del reporte Lertek, con cada celda como texto.
/// Solo se leen las columnas que usa el proceso.
/// </summary>
public sealed record FilaLertek(
    int NumeroFila,
    string? Numero,
    string? Agrupacion,
    string? Infraccion,
    string? Inicio,
    string? Cantidad);

/// <summary>
/// Fila de la hoja "Lista de alarmas" de Gorila, con cada celda como texto.
/// Solo se leen las 4 columnas que usa el proceso: los datos sensibles (conductor,
/// coordenadas, enlaces de evidencia) nunca se cargan.
/// </summary>
public sealed record FilaGorila(
    int NumeroFila,
    string? TipoAlarma,
    string? Matricula,
    string? TiempoAlarma,
    string? Etiqueta);
