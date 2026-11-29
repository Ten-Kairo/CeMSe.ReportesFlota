using IncidentesTrafico.Dominio.Comun;
using IncidentesTrafico.Dominio.Turnos;

namespace IncidentesTrafico.Aplicacion.Control;

/// <summary>Contenido del archivo de control que acompaña a cada salida (Resumen, Errores, Advertencias).</summary>
public sealed record ResumenControl(
    string Proceso,
    IPeriodo Turno,
    IReadOnlyList<LineaResumen> Resumen,
    IReadOnlyList<ErrorFila> Errores,
    IReadOnlyList<ErrorFila> Advertencias);

public sealed record LineaResumen(string Concepto, string Valor);
