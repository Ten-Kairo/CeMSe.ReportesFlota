using CeMSe.ReportesFlota.Dominio.Seguridad;

namespace CeMSe.ReportesFlota.Aplicacion.Seguridad;

/// <summary>
/// Archivo central de usuarios (usuarios.sec). La implementación se encarga de la criptografía:
/// hash de contraseñas, firmas y claves envueltas. Las reglas de quién puede hacer qué viven en los casos de uso.
/// </summary>
public interface IRepositorioUsuarios
{
    bool Existe();

    /// <summary>Lee y verifica el archivo. Lanza <see cref="ArchivoUsuariosInvalidoException"/> si no es confiable.</summary>
    ArchivoUsuarios Cargar();

    /// <summary>Verifica la contraseña y desbloquea las claves del usuario; null si la contraseña no coincide.</summary>
    LlavesUsuario? Verificar(ArchivoUsuarios archivo, Guid idUsuario, string contrasena);

    /// <summary>
    /// Instalación anterior conocida en esta máquina (huella anclada), o null si nunca hubo una.
    /// Si existe, el primer uso no se ofrece en silencio: borrar usuarios.sec no basta para empezar de cero.
    /// </summary>
    InstalacionPrevia? InstalacionPrevia();

    /// <summary>
    /// Crea el archivo con el primer Administrador, genera las claves y la clave de recuperación.
    /// Si hay <see cref="InstalacionPrevia"/> y <paramref name="reemplazaInstalacionPrevia"/> es falso, lanza
    /// <see cref="ArchivoUsuariosInvalidoException"/>.
    /// </summary>
    ClaveRecuperacion Inicializar(Usuario administrador, string contrasena, string maquina, bool reemplazaInstalacionPrevia = false);

    /// <summary>Desbloquea las claves de firma y de auditoría con la clave de recuperación; null si no coincide.</summary>
    LlavesUsuario? DesbloquearConRecuperacion(ArchivoUsuarios archivo, string claveRecuperacion);

    /// <summary>El propio usuario cambia su contraseña (no necesita la clave de firma).</summary>
    void CambiarContrasenaPropia(ArchivoUsuarios archivo, LlavesUsuario llaves, string nuevaContrasena);

    /// <summary>Aplica un cambio administrativo. Requiere <see cref="LlavesUsuario.PrivadaFirma"/>.</summary>
    void Aplicar(ArchivoUsuarios archivo, LlavesUsuario llavesAdministrador, CambioUsuarios cambio);
}

/// <param name="RutaArchivoUsuarios">Dónde estaba usuarios.sec la última vez que se verificó, si se conoce.</param>
public sealed record InstalacionPrevia(string? RutaArchivoUsuarios);

/// <summary>Intentos fallidos por usuario, guardados en la máquina (D-26).</summary>
public interface IRegistroIntentos
{
    IntentosInicioSesion Obtener(string nombreUsuario);

    void Guardar(string nombreUsuario, IntentosInicioSesion intentos);
}

/// <summary>La hora más reciente que vio la aplicación en esta máquina (R-05: reloj atrasado o manipulado).</summary>
public interface IRegistroHora
{
    DateTime? UltimaVista();

    void Guardar(DateTime hora);
}

public interface IEquipo
{
    string NombreMaquina { get; }

    /// <summary>Versión del exe que se está usando (MAYOR.MENOR.PARCHE).</summary>
    string VersionAplicacion => "0.0.0";
}

/// <summary>La versión más reciente del exe que ha usado la carpeta compartida (archivo junto a usuarios.sec).</summary>
public interface IRegistroVersiones
{
    string? MasReciente();

    void Registrar(string version);
}

public interface IConfiguracion
{
    ConfiguracionAplicacion? Cargar();

    void Guardar(ConfiguracionAplicacion configuracion);
}

/// <summary>El archivo de usuarios no existe, está dañado o su firma no es válida. El mensaje es apto para el usuario.</summary>
public sealed class ArchivoUsuariosInvalidoException : Exception
{
    public ArchivoUsuariosInvalidoException()
    {
    }

    public ArchivoUsuariosInvalidoException(string message)
        : base(message)
    {
    }

    public ArchivoUsuariosInvalidoException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>El archivo cambió desde que se leyó (por ejemplo, lo sincronizó OneDrive). Hay que recargar y repetir.</summary>
public sealed class ConflictoArchivoUsuariosException : Exception
{
    public ConflictoArchivoUsuariosException()
        : base("El archivo de usuarios cambió mientras lo editabas. Se recargó; repite la operación.")
    {
    }

    public ConflictoArchivoUsuariosException(string message)
        : base(message)
    {
    }

    public ConflictoArchivoUsuariosException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
