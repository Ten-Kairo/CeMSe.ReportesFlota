using IncidentesTrafico.Aplicacion.Puertos;
using IncidentesTrafico.Aplicacion.Seguridad;
using IncidentesTrafico.Dominio.Seguridad;

namespace IncidentesTrafico.Aplicacion.Auditoria;

/// <summary>
/// Un evento del log ya descifrado. Si no se pudo descifrar, solo se conoce la secuencia.
/// <see cref="Integro"/> es falso si falta una línea anterior, alguien cambió una línea o no se puede descifrar.
/// </summary>
public sealed record EventoLeido(
    long Secuencia,
    bool Integro,
    DateTime? Fecha,
    string? Accion,
    string? Usuario,
    string? Maquina,
    string? CuentaWindows,
    IReadOnlyDictionary<string, string> Detalle);

/// <param name="Ruta">Ubicación del log, o null si no hay carpeta configurada.</param>
/// <param name="Pendientes">Eventos en la cola local que aún no llegan a la carpeta compartida.</param>
public sealed record LecturaAuditoria(string? Ruta, IReadOnlyList<EventoLeido> Eventos, int Pendientes)
{
    public int ConProblemas => Eventos.Count(e => !e.Integro);
}

/// <summary>Lee y verifica el log de auditoría con la clave privada de auditoría.</summary>
public interface ILectorAuditoria
{
    LecturaAuditoria Leer(byte[] privadaAuditoria);
}

/// <summary>Pantalla del Auditor: solo Auditor y Administrador, y cada consulta queda registrada.</summary>
public sealed class ConsultaAuditoria(
    ILectorAuditoria lector, ContextoSesion contexto, IRegistroAuditoria auditoria, IEquipo equipo, IReloj reloj)
{
    public ResultadoOperacion<LecturaAuditoria> Consultar()
    {
        var sesion = contexto.Actual;
        if (sesion is null || !sesion.Puede(Permiso.LeerAuditoria) || sesion.Llaves.PrivadaAuditoria is not { } clave)
        {
            return Resultado.Fallido<LecturaAuditoria>("Solo el Auditor y el Administrador pueden leer la auditoría.");
        }

        LecturaAuditoria lectura;
        try
        {
            lectura = lector.Leer(clave);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Resultado.Fallido<LecturaAuditoria>($"No se pudo leer el log de auditoría: {ex.Message}");
        }

        auditoria.Registrar(new EventoAuditoria(
            reloj.Ahora, AccionesAuditoria.AuditoriaConsultada, sesion.Usuario.NombreUsuario, equipo.NombreMaquina,
            new Dictionary<string, string>()));
        return Resultado.Con(lectura);
    }
}
