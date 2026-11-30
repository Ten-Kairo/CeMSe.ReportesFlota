using CeMSe.ReportesFlota.Aplicacion.Puertos;
using CeMSe.ReportesFlota.Aplicacion.Seguridad;
using CeMSe.ReportesFlota.Dominio.Seguridad;

namespace CeMSe.ReportesFlota.Aplicacion.Auditoria;

/// <summary>
/// Un evento del log. <see cref="Integro"/> es falso si falta una línea anterior o alguien cambió o dañó la línea.
/// <see cref="Legible"/> es falso si la línea está en su lugar pero no se puede descifrar con la clave actual:
/// por ejemplo, eventos de una instalación anterior a una reinstalación. En ese caso solo se conoce la secuencia.
/// </summary>
public sealed record EventoLeido(
    long Secuencia,
    bool Integro,
    DateTime? Fecha,
    string? Accion,
    string? Usuario,
    string? Maquina,
    string? CuentaWindows,
    IReadOnlyDictionary<string, string> Detalle,
    bool Legible = true);

/// <param name="Ruta">Ubicación del log, o null si no hay carpeta configurada.</param>
/// <param name="Pendientes">Eventos en la cola local que aún no llegan a la carpeta compartida.</param>
public sealed record LecturaAuditoria(string? Ruta, IReadOnlyList<EventoLeido> Eventos, int Pendientes)
{
    /// <summary>Líneas borradas, alteradas o dañadas: esto sí es una alerta.</summary>
    public int ConProblemas => Eventos.Count(e => !e.Integro);

    /// <summary>Líneas en su lugar que no se pueden leer con esta clave (instalación anterior). No es una alteración.</summary>
    public int NoLegibles => Eventos.Count(e => e.Integro && !e.Legible);
}

/// <summary>Lee y verifica el log de auditoría con la clave privada de auditoría.</summary>
public interface ILectorAuditoria
{
    LecturaAuditoria Leer(byte[] privadaAuditoria);
}

/// <summary>Escribe eventos ya descifrados en un .xlsx (la exportación de la pantalla de Auditoría).</summary>
public interface IEscritorBitacora
{
    void Escribir(string ruta, IReadOnlyList<EventoLeido> eventos);
}

/// <summary>
/// Exporta a Excel los eventos que se están viendo en la pantalla de Auditoría. Solo Auditor y Administrador.
/// El archivo queda descifrado: la exportación se registra con su ruta y número de eventos.
/// </summary>
public sealed class ExportacionAuditoria(
    IEscritorBitacora escritor, ContextoSesion contexto, IRegistroAuditoria auditoria, IEquipo equipo, IReloj reloj)
{
    private readonly RegistradorEventos _eventos = new(auditoria, equipo, reloj);

    public ResultadoOperacion Exportar(string ruta, IReadOnlyList<EventoLeido> eventos)
    {
        ArgumentNullException.ThrowIfNull(eventos);
        if (contexto.Actual is not { } sesion || !sesion.Puede(Permiso.LeerAuditoria))
        {
            return ResultadoOperacion.Fallido("Solo el Auditor y el Administrador pueden exportar la bitácora.");
        }

        try
        {
            escritor.Escribir(ruta, eventos);
        }
        catch (EscrituraFallidaException ex)
        {
            return ResultadoOperacion.Fallido(ex.Message);
        }

        _eventos.Registrar(AccionesAuditoria.AuditoriaExportada, sesion.Usuario.NombreUsuario,
            ("Archivo", ruta), ("Eventos", eventos.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        return ResultadoOperacion.Correcto;
    }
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
