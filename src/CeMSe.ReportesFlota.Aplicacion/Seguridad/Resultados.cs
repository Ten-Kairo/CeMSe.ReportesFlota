namespace CeMSe.ReportesFlota.Aplicacion.Seguridad;

/// <summary>Resultado de una operación de seguridad: los errores esperables se devuelven, no se lanzan.</summary>
public record ResultadoOperacion(bool Exitoso, IReadOnlyList<string> Errores)
{
    public static ResultadoOperacion Correcto { get; } = new(true, []);

    public static ResultadoOperacion Fallido(params string[] errores) => new(false, errores);

    public static ResultadoOperacion Fallido(IReadOnlyList<string> errores) => new(false, errores);
}

public sealed record ResultadoOperacion<T>(bool Exitoso, IReadOnlyList<string> Errores, T? Valor)
    : ResultadoOperacion(Exitoso, Errores);

/// <summary>Fábricas de <see cref="ResultadoOperacion{T}"/>.</summary>
public static class Resultado
{
    public static ResultadoOperacion<T> Con<T>(T valor) => new(true, [], valor);

    public static ResultadoOperacion<T> Fallido<T>(params string[] errores) => new(false, errores, default);

    public static ResultadoOperacion<T> Fallido<T>(IReadOnlyList<string> errores) => new(false, errores, default);
}

/// <summary>Qué tiene que mostrar la aplicación al arrancar.</summary>
public enum EstadoArranque
{
    /// <summary>No hay config.json: hay que elegir dónde va el archivo de usuarios y crear el primer Administrador.</summary>
    SinConfiguracion,

    /// <summary>Hay configuración, pero no existe el archivo de usuarios: asistente inicial.</summary>
    SinArchivoUsuarios,

    /// <summary>
    /// Esta máquina ya tuvo un archivo de usuarios y ahora falta (o falta config.json). No se ofrece el primer uso:
    /// hay que restaurarlo o reinstalar de forma deliberada, lo que queda en la auditoría anterior.
    /// </summary>
    FaltaArchivoUsuarios,

    /// <summary>El archivo existe pero no es confiable (firma inválida, dañado, otra clave de firma).</summary>
    ArchivoInvalido,

    /// <summary>Todo listo: pantalla de inicio de sesión.</summary>
    Listo,
}

public sealed record DiagnosticoArranque(EstadoArranque Estado, string? Detalle);

/// <param name="SoloReautorizacion">
/// La máquina no es la autorizada y quien entró es Administrador: solo puede reautorizar esta máquina (docs/01 §6.4).
/// </param>
public sealed record ResultadoInicioSesion(
    bool Exitoso,
    string? Error,
    bool DebeCambiarContrasena,
    bool SoloReautorizacion)
{
    public static ResultadoInicioSesion Fallido(string error) => new(false, error, false, false);
}
