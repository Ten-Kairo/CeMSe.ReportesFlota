namespace CeMSe.ReportesFlota.Dominio.Incidencias;

/// <summary>Incidencia de la salida: "Unidad", "Incidencia", "Fecha y hora evento" (I-09).</summary>
public sealed record RegistroIncidencia(int Unidad, string Incidencia, DateTime FechaHoraEvento);
