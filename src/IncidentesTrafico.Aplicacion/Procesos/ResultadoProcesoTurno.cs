using IncidentesTrafico.Dominio.Turnos;

namespace IncidentesTrafico.Aplicacion.Procesos;

/// <summary>Resultado de procesar un turno. Si no es exitoso, <see cref="ErroresBloqueantes"/> explica por qué.</summary>
public sealed record ResultadoProcesoTurno(
    bool Exitoso,
    Turno? Turno,
    string? RutaSalida,
    string? RutaControl,
    int Registros,
    int FilasConError,
    IReadOnlyList<string> ErroresBloqueantes,
    IReadOnlyList<string> Avisos)
{
    public static ResultadoProcesoTurno Fallido(Turno? turno, IReadOnlyList<string> errores) =>
        new(false, turno, null, null, 0, 0, errores, []);
}

public sealed record SolicitudProcesoViajes(string RutaReporte, string CarpetaSalida, bool ReemplazarExistente);

public sealed record SolicitudProcesoIncidencias(
    string RutaLertek, string RutaGorila, string CarpetaSalida, bool ReemplazarExistente);
