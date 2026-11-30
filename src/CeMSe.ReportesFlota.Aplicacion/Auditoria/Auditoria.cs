namespace CeMSe.ReportesFlota.Aplicacion.Auditoria;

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

    /// <summary>Se generó el reporte de Salud de equipo.</summary>
    public const string SaludEquipoProcesado = "SaludEquipoProcesado";

    /// <summary>El Administrador reemplazó el catálogo de flotillas desde un Excel.</summary>
    public const string FlotillasReemplazadas = "FlotillasReemplazadas";

    /// <summary>Un Auditor o Administrador abrió la pantalla de auditoría.</summary>
    public const string AuditoriaConsultada = "AuditoriaConsultada";

    /// <summary>Se exportó la bitácora a Excel (queda descifrada en ese archivo).</summary>
    public const string AuditoriaExportada = "AuditoriaExportada";

    // Eventos de seguridad (docs/01 §7.1). Nunca llevan contraseñas.
    public const string InicioSesion = "InicioSesion";
    public const string CierreSesion = "CierreSesion";
    public const string MaquinaNoAutorizada = "MaquinaNoAutorizada";
    public const string MaquinaReautorizada = "MaquinaReautorizada"; // eventos anteriores a CA-01

    /// <summary>Se agregó una máquina a las autorizadas.</summary>
    public const string MaquinaAutorizada = "MaquinaAutorizada";

    /// <summary>Se quitó una máquina de las autorizadas.</summary>
    public const string MaquinaRetirada = "MaquinaRetirada";
    public const string AccesoConClaveRecuperacion = "AccesoConClaveRecuperacion";
    public const string UsuariosConsultados = "UsuariosConsultados";
    public const string UsuarioCreado = "UsuarioCreado";
    public const string NivelCambiado = "NivelCambiado";
    public const string ContrasenaRestablecida = "ContrasenaRestablecida";
    public const string UsuarioDesactivado = "UsuarioDesactivado";
    public const string UsuarioReactivado = "UsuarioReactivado";
    public const string ContrasenaCambiada = "ContrasenaCambiada";

    /// <summary>El Administrador movió el log de auditoría a otra carpeta.</summary>
    public const string CarpetaAuditoriaCambiada = "CarpetaAuditoriaCambiada";

    /// <summary>Al entrar, el reloj de la PC marcaba una hora anterior a la última vista (R-05).</summary>
    public const string RelojAtrasado = "RelojAtrasado";

    /// <summary>Se abrió la carpeta compartida con un exe más antiguo que el que ya la usó.</summary>
    public const string VersionAnterior = "VersionAnterior";

    /// <summary>Se estableció, cambió o vació la carpeta del exe más reciente.</summary>
    public const string CarpetaActualizacionCambiada = "CarpetaActualizacionCambiada";
}

/// <summary>Arma y registra eventos con la fecha y la máquina actuales.</summary>
public sealed class RegistradorEventos(IRegistroAuditoria auditoria, Seguridad.IEquipo equipo, Puertos.IReloj reloj)
{
    public void Registrar(string accion, string? usuario, params (string Clave, string Valor)[] detalle) =>
        auditoria.Registrar(new EventoAuditoria(
            reloj.Ahora, accion, usuario, equipo.NombreMaquina, detalle.ToDictionary(d => d.Clave, d => d.Valor)));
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
