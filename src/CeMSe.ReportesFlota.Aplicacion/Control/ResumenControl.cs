using CeMSe.ReportesFlota.Dominio.Comun;
using CeMSe.ReportesFlota.Dominio.Turnos;

namespace CeMSe.ReportesFlota.Aplicacion.Control;

/// <summary>Contenido del archivo de control que acompaña a cada salida (Resumen, Errores, Advertencias).</summary>
public sealed record ResumenControl(
    string Proceso,
    IPeriodo Turno,
    IReadOnlyList<LineaResumen> Resumen,
    IReadOnlyList<ErrorFila> Errores,
    IReadOnlyList<ErrorFila> Advertencias);

public sealed record LineaResumen(string Concepto, string Valor);
