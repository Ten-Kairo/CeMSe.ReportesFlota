using System.Text.Json;
using System.Text.Json.Serialization;
using CeMSe.ReportesFlota.Dominio.Seguridad;

namespace CeMSe.ReportesFlota.Infraestructura.Seguridad;

// Formato de usuarios.sec (versión 1). Ver docs/05 §4.4.
//
//   En disco:  ExteriorDto            → JSON con un SobreAes (ofuscación con clave fija de la aplicación)
//   Dentro:    ArchivoDto             → estructura firmada + credenciales firmadas
//   Estructura (firma RSA-PSS del Administrador): usuarios, niveles, máquina, claves públicas, sobres
//   Credencial (firma ECDSA del propio usuario): hash de contraseña y sus claves personales envueltas
//
// Lo firmado se guarda como el texto base64 de los bytes exactos que se firmaron, para no depender
// de cómo se serialice el JSON.

internal sealed record ExteriorDto(string Formato, int Version, SobreAes Contenido);

internal sealed record FirmadoDto(string Datos, string Firma);

internal sealed record ArchivoDto(FirmadoDto Estructura, Dictionary<string, FirmadoDto> Credenciales);

internal sealed record EstructuraDto(
    long Revision,
    DateTime Modificado,
    string ModificadoPor,
    string MaquinaAutorizada,
    string ClavePublicaFirma,
    string ClavePublicaAuditoria,
    RecuperacionDto Recuperacion,
    List<UsuarioDto> Usuarios,
    List<string>? MaquinasAutorizadas = null)
{
    /// <summary>Máquinas autorizadas (CA-01). Los archivos anteriores solo traen <see cref="MaquinaAutorizada"/>.</summary>
    public List<string> Maquinas()
    {
        if (MaquinasAutorizadas is { Count: > 0 } lista)
        {
            return lista;
        }
        else
        {
            return [MaquinaAutorizada];
        }
    }
}

/// <summary>Claves de firma y de auditoría envueltas con la clave de recuperación (D-27).</summary>
internal sealed record RecuperacionDto(string Sal, int Iteraciones, SobreAes Sobre);

internal sealed record LlavesSistemaDto(string Firma, string Auditoria);

internal sealed record UsuarioDto(
    Guid Id,
    string NombreUsuario,
    string NombreCompleto,
    NivelAcceso Nivel,
    bool Activo,
    DateTime Creado,
    string CreadoPor,
    string PublicaCifrado,
    string PublicaVerificacion,
    SobreHibrido? SobreAuditoria,
    SobreHibrido? SobreFirma);

internal sealed record CredencialDto(
    Guid IdUsuario,
    string Sal,
    int Iteraciones,
    string Verificador,
    SobreAes PrivadasPersonales,
    bool DebeCambiarContrasena,
    DateTime Fecha);

internal sealed record LlavesPersonalesDto(string Cifrado, string Verificacion);

internal static class Json
{
    public static readonly JsonSerializerOptions Opciones = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
        Converters = { new JsonStringEnumConverter() },
    };

    public static byte[] Bytes<T>(T valor) => JsonSerializer.SerializeToUtf8Bytes(valor, Opciones);

    public static T Leer<T>(byte[] datos)
    {
        var valor = JsonSerializer.Deserialize<T>(datos, Opciones);
        if (valor is null)
        {
            throw new JsonException("Contenido vacío.");
        }

        return valor;
    }
}
