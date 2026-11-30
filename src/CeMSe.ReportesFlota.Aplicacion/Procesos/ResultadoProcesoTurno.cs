using CeMSe.ReportesFlota.Dominio.Turnos;

namespace CeMSe.ReportesFlota.Aplicacion.Procesos;

/// <summary>Resultado de procesar un turno. Si no es exitoso, <see cref="ErroresBloqueantes"/> explica por qué.</summary>
public sealed record ResultadoProcesoTurno(
    bool Exitoso,
    IPeriodo? Turno,
    string? RutaSalida,
    string? RutaControl,
    int Registros,
    int FilasConError,
    IReadOnlyList<string> ErroresBloqueantes,
    IReadOnlyList<string> Avisos,
    TurnoRegistrado? Previo = null,
    bool Repetido = false)
{
    /// <summary>El turno o el mismo reporte ya se procesó: hay que confirmar para repetirlo.</summary>
    public bool RequiereConfirmacion => !Exitoso && Previo is not null;

    public static ResultadoProcesoTurno Fallido(IPeriodo? turno, IReadOnlyList<string> errores) =>
        new(false, turno, null, null, 0, 0, errores, []);

    public static ResultadoProcesoTurno YaProcesado(IPeriodo turno, TurnoRegistrado previo) =>
        new(false, turno, null, null, 0, 0, [previo.Describir()], [], previo);
}

/// <param name="ConfirmarRepetido">El usuario confirmó procesar un turno que ya aparece en el índice.</param>
public sealed record SolicitudProcesoViajes(
    string RutaReporte, string CarpetaSalida, bool ReemplazarExistente, bool ConfirmarRepetido = false);

/// <param name="ConfirmarRepetido">El usuario confirmó procesar un turno que ya aparece en el índice.</param>
public sealed record SolicitudProcesoIncidencias(
    string RutaLertek, string RutaGorila, string CarpetaSalida, bool ReemplazarExistente, bool ConfirmarRepetido = false);
