using CeMSe.ReportesFlota.Dominio.Incidencias;
using CeMSe.ReportesFlota.Dominio.Viajes;

namespace CeMSe.ReportesFlota.Aplicacion.Puertos;

/// <summary>Datos de la hoja "Estadísticas" de los reportes del sistema de rastreo.</summary>
public sealed record MetadatosReporte(string? Informe, string? Grupo, DateTime? ComienzoIntervalo, DateTime? FinIntervalo);

public sealed record ReporteViajes(MetadatosReporte Metadatos, IReadOnlyList<FilaReporteViajes> Filas);

public sealed record ReporteLertek(MetadatosReporte Metadatos, IReadOnlyList<FilaLertek> Filas);

public sealed record ReporteGorila(IReadOnlyList<FilaGorila> Filas);
