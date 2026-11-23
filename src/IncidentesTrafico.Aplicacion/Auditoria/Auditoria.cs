namespace IncidentesTrafico.Aplicacion.Auditoria;

/// <summary>Acciones que se registran en la auditoría (docs/01 §7.1).</summary>
public static class AccionesAuditoria
{
    /// <summary>5 intentos fallidos seguidos con el mismo nombre de usuario (D-26).</summary>
    public const string IntentosFallidosRepetidos = "IntentosFallidosRepetidos";

    /// <summary>
    /// Se creó un archivo de usuarios nuevo en una máquina que ya tenía uno. Se escribe en el log anterior,
    /// cifrado con la clave de auditoría anterior, para que el Auditor original lo vea.
    /// </summary>
    public const string ReinstalacionUsuarios = "ReinstalacionUsuarios";

    /// <summary>Se generó la salida de un turno (Viajes, Incidencias, …).</summary>
    public const string TurnoProcesado = "TurnoProcesado";

    /// <summary>Un Auditor o Administrador abrió la pantalla de auditoría.</summary>
    public const string AuditoriaConsultada = "AuditoriaConsultada";
}

/// <summary>
/// Evento de auditoría. Nunca lleva contraseñas ni contenido de las celdas (D-08):
/// solo quién, dónde, cuándo y qué.
/// </summary>
/// <param name="Usuario">Usuario de la app que hizo la acción, o el nombre que se intentó usar.</param>
public sealed record EventoAuditoria(
    DateTime Fecha,
    string Accion,
    string? Usuario,
    string Maquina,
    IReadOnlyDictionary<string, string> Detalle);

/// <summary>
/// Log de auditoría cifrado. Cualquiera puede escribir; solo el Auditor y el Administrador pueden leer.
/// No debe lanzar excepciones por fallas de escritura: guarda el evento en una cola local y lo reintenta.
/// </summary>
public interface IRegistroAuditoria
{
    void Registrar(EventoAuditoria evento);
}
