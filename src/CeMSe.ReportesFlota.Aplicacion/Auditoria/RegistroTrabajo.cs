using System.Globalization;
using CeMSe.ReportesFlota.Aplicacion.Procesos;
using CeMSe.ReportesFlota.Aplicacion.Puertos;
using CeMSe.ReportesFlota.Aplicacion.Seguridad;

namespace CeMSe.ReportesFlota.Aplicacion.Auditoria;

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

        var turno = string.Empty;
        if (resultado.Turno is not null)
        {
            turno = resultado.Turno.ToString()!;
        }

        var detalle = new Dictionary<string, string>
        {
            ["Proceso"] = proceso,
            ["Turno"] = turno,
            ["Entradas"] = string.Join(" | ", entradas.Select(Path.GetFileName)),
            ["Salida"] = TextoOVacio(resultado.RutaSalida),
            ["Control"] = TextoOVacio(resultado.RutaControl),
            ["Registros"] = resultado.Registros.ToString(CultureInfo.InvariantCulture),
            ["FilasConError"] = resultado.FilasConError.ToString(CultureInfo.InvariantCulture),
            ["Avisos"] = resultado.Avisos.Count.ToString(CultureInfo.InvariantCulture),
        };
        if (resultado.Repetido)
        {
            // El turno o el mismo reporte ya estaba en el índice y el usuario confirmó repetirlo (docs/03 §8.2).
            detalle["Repetido"] = "Sí, confirmado por el usuario";
            if (resultado.Previo is not null)
            {
                detalle["ProcesadoAntes"] = resultado.Previo.Describir();
            }
            else
            {
                detalle["ProcesadoAntes"] = string.Empty;
            }
        }

        auditoria.Registrar(new EventoAuditoria(
            reloj.Ahora, AccionesAuditoria.TurnoProcesado, contexto.Actual?.Usuario.NombreUsuario, equipo.NombreMaquina, detalle));
    }

    /// <summary>Salud de equipo generada: archivos, salida y conteos por estado general.</summary>
    public void SaludEquipoProcesado(ResultadoSaludEquipo resultado, IEnumerable<string> entradas)
    {
        ArgumentNullException.ThrowIfNull(resultado);
        ArgumentNullException.ThrowIfNull(entradas);
        if (!resultado.Exitoso || resultado.Datos is not { } datos)
        {
            return;
        }

        var optimas = datos.Registros.Count(r => r.EstadoGeneral == Dominio.Salud.EstadoGeneral.Optimo);
        auditoria.Registrar(new EventoAuditoria(
            reloj.Ahora, AccionesAuditoria.SaludEquipoProcesado, contexto.Actual?.Usuario.NombreUsuario, equipo.NombreMaquina,
            new Dictionary<string, string>
            {
                ["Entradas"] = string.Join(" | ", entradas.Select(Path.GetFileName)),
                ["Salida"] = TextoOVacio(resultado.RutaSalida),
                ["Unidades"] = datos.Registros.Count.ToString(CultureInfo.InvariantCulture),
                ["Optimas"] = optimas.ToString(CultureInfo.InvariantCulture),
                ["SujetasARevision"] = (datos.Registros.Count - optimas).ToString(CultureInfo.InvariantCulture),
            }));
    }

    private static string TextoOVacio(string? texto)
    {
        if (texto is null)
        {
            return string.Empty;
        }
        else
        {
            return texto;
        }
    }
}
