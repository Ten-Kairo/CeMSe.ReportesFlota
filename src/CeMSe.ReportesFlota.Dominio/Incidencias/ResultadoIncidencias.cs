using CeMSe.ReportesFlota.Dominio.Comun;

namespace CeMSe.ReportesFlota.Dominio.Incidencias;

public sealed record ResultadoIncidencias(
    IReadOnlyList<RegistroIncidencia> Registros,
    IReadOnlyList<PasoProceso> Pasos,
    IReadOnlyList<ErrorFila> Errores,
    IReadOnlyList<ErrorFila> Advertencias,
    IReadOnlyList<TipoDescartado> TiposDescartados,
    CuadreLertek CuadreLertek,
    int DuplicadosEliminados,
    int FalsasAlarmasEliminadas);

/// <summary>Conteo por paso, equivalente a los PRINT del script SQL (archivo de control).</summary>
public sealed record PasoProceso(string Descripcion, int Lertek, int Gorila)
{
    public int Total => Lertek + Gorila;
}

/// <summary>Tipos de alarma descartados (I-05), para revisarlos en el archivo de control (I-D09).</summary>
public sealed record TipoDescartado(string Origen, string Tipo, int Cantidad);

/// <summary>Control de Lertek: la columna "Cantidad" de la fila Total es el número de eventos de detalle.</summary>
public sealed record CuadreLertek(int FilasDetalle, int? CantidadTotalReporte)
{
    public bool Cuadra => CantidadTotalReporte == FilasDetalle;
}
