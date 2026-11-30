namespace CeMSe.ReportesFlota.Dominio.Incidencias;

public static class ColumnasIncidencias
{
    // Lertek: "Eventos de conduccion"
    public const string LertekNumero = "№";
    public const string LertekAgrupacion = "Agrupación";
    public const string LertekInfraccion = "Infracción";
    public const string LertekInicio = "Inicio";
    public const string LertekCantidad = "Cantidad";

    // Gorila: "Lista de alarmas". La columna A se lee por posición (I-D08): su encabezado es un texto del sistema.
    public const int GorilaPosicionTipoAlarma = 1;
    public const string GorilaTipoAlarma = "Tipo de alarma (columna A)";
    public const string GorilaMatricula = "matrícula del vehículo";
    public const string GorilaTiempoAlarma = "Tiempo de alarma";
    public const string GorilaEtiqueta = "Etiqueta";

    // Salida: encabezados del ejemplo de salida (I-D04 confirmado)
    public const string SalidaUnidad = "Unidad";
    public const string SalidaIncidencia = "Incidencia";
    public const string SalidaFechaHora = "Fecha y hora evento";

    public static IReadOnlyList<string> Salida { get; } = [SalidaUnidad, SalidaIncidencia, SalidaFechaHora];
}
