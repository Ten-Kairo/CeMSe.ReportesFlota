using System.Globalization;
using IncidentesTrafico.Aplicacion.Procesos;
using IncidentesTrafico.Aplicacion.Puertos;
using IncidentesTrafico.Aplicacion.Seguridad;

namespace IncidentesTrafico.Aplicacion.Auditoria;

/// <summary>
/// Registra el trabajo hecho (D-08): qué proceso, qué turno, qué archivos, quién, en qué máquina y cuándo.
/// Solo nombres de archivo y conteos: nunca el contenido de las celdas.
/// </summary>
public sealed class RegistroTrabajo(IRegistroAuditoria auditoria, ContextoSesion contexto, IEquipo equipo, IReloj reloj)
{
    public void TurnoProcesado(string proceso, ResultadoProcesoTurno resultado, IEnumerable<string> entradas)
    {
        ArgumentNullException.ThrowIfNull(resultado);
        ArgumentNullException.ThrowIfNull(entradas);
        if (!resultado.Exitoso)
        {
            return;
        }

        var detalle = new Dictionary<string, string>
        {
            ["Proceso"] = proceso,
            ["Turno"] = resultado.Turno?.ToString() ?? string.Empty,
            ["Entradas"] = string.Join(" | ", entradas.Select(Path.GetFileName)),
            ["Salida"] = resultado.RutaSalida ?? string.Empty,
            ["Control"] = resultado.RutaControl ?? string.Empty,
            ["Registros"] = resultado.Registros.ToString(CultureInfo.InvariantCulture),
            ["FilasConError"] = resultado.FilasConError.ToString(CultureInfo.InvariantCulture),
            ["Avisos"] = resultado.Avisos.Count.ToString(CultureInfo.InvariantCulture),
        };

        auditoria.Registrar(new EventoAuditoria(
            reloj.Ahora, AccionesAuditoria.TurnoProcesado, contexto.Actual?.Usuario.NombreUsuario, equipo.NombreMaquina, detalle));
    }
}
