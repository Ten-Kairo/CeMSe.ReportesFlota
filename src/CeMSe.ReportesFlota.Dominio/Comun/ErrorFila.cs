namespace CeMSe.ReportesFlota.Dominio.Comun;

/// <summary>Fila excluida o con advertencia, para el archivo de control (hoja "Errores").</summary>
/// <param name="Origen">Archivo u origen lógico (por ejemplo "Viajes", "Lertek", "Gorila").</param>
/// <param name="NumeroFila">Fila de Excel en el archivo original.</param>
/// <param name="Columna">Columna afectada.</param>
/// <param name="Valor">Valor original (nunca datos sensibles: solo columnas que el proceso usa).</param>
/// <param name="Motivo">Explicación legible.</param>
public sealed record ErrorFila(string Origen, int NumeroFila, string Columna, string? Valor, string Motivo);
