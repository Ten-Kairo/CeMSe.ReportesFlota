using System.Security.Cryptography;
using CeMSe.ReportesFlota.Dominio.Seguridad;

namespace CeMSe.ReportesFlota.Aplicacion.Seguridad;

/// <summary>Contenido ya verificado (firmas y huella) del archivo central de usuarios.</summary>
/// <param name="Version">Identifica la versión leída; al guardar se rechaza si el archivo cambió desde entonces (R-17).</param>
public sealed record ArchivoUsuarios(
    IReadOnlyList<CuentaUsuario> Cuentas,
    IReadOnlyList<string> MaquinasAutorizadas,
    string HuellaClaveFirma,
    string Version)
{
    /// <summary>Si la máquina está en la lista de autorizadas (CA-01: varias máquinas con la misma carpeta compartida).</summary>
    public bool EstaAutorizada(string maquina) =>
        MaquinasAutorizadas.Any(m => string.Equals(m, maquina, StringComparison.OrdinalIgnoreCase));

    public CuentaUsuario? BuscarPorNombre(string nombreUsuario) => Cuentas.FirstOrDefault(c =>
        string.Equals(c.Usuario.NombreUsuario, PoliticaNombreUsuario.Normalizar(nombreUsuario), StringComparison.Ordinal));

    public CuentaUsuario? BuscarPorId(Guid id) => Cuentas.FirstOrDefault(c => c.Usuario.Id == id);
}

/// <param name="CredencialIntegra">False si la credencial no pasa la verificación de firma: esa cuenta no puede entrar.</param>
public sealed record CuentaUsuario(Usuario Usuario, bool DebeCambiarContrasena, bool CredencialIntegra);

/// <summary>
/// Claves privadas desbloqueadas al iniciar sesión (o con la clave de recuperación).
/// Viven solo en memoria y se borran al cerrar sesión.
/// </summary>
public sealed class LlavesUsuario : IDisposable
{
    public LlavesUsuario(
        Guid idUsuario, byte[]? privadaCifrado, byte[]? privadaVerificacion, byte[]? privadaAuditoria, byte[]? privadaFirma)
    {
        IdUsuario = idUsuario;
        PrivadaCifrado = privadaCifrado;
        PrivadaVerificacion = privadaVerificacion;
        PrivadaAuditoria = privadaAuditoria;
        PrivadaFirma = privadaFirma;
    }

    public Guid IdUsuario { get; }

    /// <summary>Clave RSA del usuario para recibir las claves de su nivel (null con recuperación).</summary>
    public byte[]? PrivadaCifrado { get; }

    /// <summary>Clave ECDSA del usuario con la que firma su propia credencial (null con recuperación).</summary>
    public byte[]? PrivadaVerificacion { get; }

    /// <summary>Clave que abre los logs (Auditor y Administrador).</summary>
    public byte[]? PrivadaAuditoria { get; }

    /// <summary>Clave que firma el archivo de usuarios (solo Administrador).</summary>
    public byte[]? PrivadaFirma { get; }

    public void Dispose()
    {
        Borrar(PrivadaCifrado);
        Borrar(PrivadaVerificacion);
        Borrar(PrivadaAuditoria);
        Borrar(PrivadaFirma);
    }

    private static void Borrar(byte[]? datos)
    {
        if (datos is not null)
        {
            CryptographicOperations.ZeroMemory(datos);
        }
    }
}

/// <summary>Clave de recuperación impresa (D-27). Se muestra una sola vez en el asistente inicial.</summary>
public sealed record ClaveRecuperacion(string Texto);

/// <summary>Cambios que solo puede aplicar quien tiene la clave de firma (Administrador o recuperación).</summary>
public abstract record CambioUsuarios(string Autor);

/// <param name="DebeCambiarContrasena">True cuando la contraseña la puso otra persona (alta por el Administrador).</param>
public sealed record CrearUsuario(string Autor, Usuario Usuario, string ContrasenaTemporal, bool DebeCambiarContrasena = true)
    : CambioUsuarios(Autor);

public sealed record CambiarNivel(string Autor, Guid IdUsuario, NivelAcceso Nivel) : CambioUsuarios(Autor);

public sealed record RestablecerContrasena(string Autor, Guid IdUsuario, string ContrasenaTemporal) : CambioUsuarios(Autor);

public sealed record CambiarEstado(string Autor, Guid IdUsuario, bool Activo) : CambioUsuarios(Autor);

/// <summary>Agrega la máquina a las autorizadas (antes reemplazaba a la única).</summary>
public sealed record AutorizarMaquina(string Autor, string Maquina) : CambioUsuarios(Autor);

/// <summary>Quita una máquina de las autorizadas.</summary>
public sealed record QuitarMaquina(string Autor, string Maquina) : CambioUsuarios(Autor);

/// <summary>Rutas que la aplicación guarda en config.json junto al ejecutable.</summary>
public sealed record ConfiguracionAplicacion(string RutaArchivoUsuarios, string? CarpetaAuditoria);
