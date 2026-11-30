namespace CeMSe.ReportesFlota.Dominio.Seguridad;

/// <summary>
/// Usuario de la aplicación. No contiene la contraseña ni su hash: la credencial vive aparte
/// y ninguna pantalla puede mostrarla (docs/01 §5.5).
/// </summary>
public sealed record Usuario(
    Guid Id,
    string NombreUsuario,
    string NombreCompleto,
    NivelAcceso Nivel,
    bool Activo,
    DateTime FechaCreacion,
    string CreadoPor);
