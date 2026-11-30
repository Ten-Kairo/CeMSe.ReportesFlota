using System.Security.Cryptography;
using System.Text;

namespace CeMSe.ReportesFlota.Infraestructura.Seguridad;

/// <summary>AES-256-GCM: nonce de 12 bytes y etiqueta de 16. Detecta cualquier alteración.</summary>
internal sealed record SobreAes(string Nonce, string Cifrado, string Etiqueta);

/// <summary>Cifrado híbrido: clave AES aleatoria envuelta con RSA-OAEP-SHA256 para el destinatario.</summary>
internal sealed record SobreHibrido(string ClaveEnvuelta, SobreAes Datos);

internal sealed record ParClaves(byte[] Privada, byte[] Publica);

/// <summary>
/// Primitivas criptográficas de .NET (sin librerías externas). Ver docs/05 §4.4.
/// </summary>
internal static class Cripto
{
    public const int BytesSal = 16;
    public const int BytesClave = 32;
    private const int BytesNonce = 12;
    private const int BytesEtiqueta = 16;
    private const int BitsRsa = 3072;

    /// <summary>PBKDF2-SHA256 de 64 bytes: los primeros 32 verifican la contraseña, los últimos 32 son la clave que envuelve.</summary>
    public static (byte[] Verificador, byte[] ClaveEnvoltura) DerivarDeContrasena(string contrasena, byte[] sal, int iteraciones)
    {
        var derivado = Rfc2898DeriveBytes.Pbkdf2(
            Encoding.UTF8.GetBytes(contrasena), sal, iteraciones, HashAlgorithmName.SHA256, BytesClave * 2);
        var resultado = (derivado[..BytesClave], derivado[BytesClave..]);
        CryptographicOperations.ZeroMemory(derivado);
        return resultado;
    }

    public static byte[] Aleatorio(int bytes) => RandomNumberGenerator.GetBytes(bytes);

    public static SobreAes Sellar(byte[] clave, byte[] datos, byte[]? asociados = null)
    {
        var nonce = Aleatorio(BytesNonce);
        var cifrado = new byte[datos.Length];
        var etiqueta = new byte[BytesEtiqueta];
        using var aes = new AesGcm(clave, BytesEtiqueta);
        aes.Encrypt(nonce, datos, cifrado, etiqueta, asociados);
        return new SobreAes(B64(nonce), B64(cifrado), B64(etiqueta));
    }

    /// <summary>Abre un sobre AES-GCM; null si la clave no es la correcta o el contenido fue alterado.</summary>
    public static byte[]? Abrir(byte[] clave, SobreAes sobre, byte[]? asociados = null)
    {
        var cifrado = Convert.FromBase64String(sobre.Cifrado);
        var datos = new byte[cifrado.Length];
        try
        {
            using var aes = new AesGcm(clave, BytesEtiqueta);
            aes.Decrypt(Convert.FromBase64String(sobre.Nonce), cifrado, Convert.FromBase64String(sobre.Etiqueta), datos, asociados);
            return datos;
        }
        catch (AuthenticationTagMismatchException)
        {
            return null;
        }
    }

    public static SobreHibrido CifrarPara(byte[] publicaRsa, byte[] datos)
    {
        var clave = Aleatorio(BytesClave);
        try
        {
            using var rsa = RSA.Create();
            rsa.ImportSubjectPublicKeyInfo(publicaRsa, out _);
            var envuelta = rsa.Encrypt(clave, RSAEncryptionPadding.OaepSHA256);
            return new SobreHibrido(B64(envuelta), Sellar(clave, datos));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(clave);
        }
    }

    public static byte[]? Descifrar(byte[] privadaRsa, SobreHibrido sobre)
    {
        using var rsa = RSA.Create();
        rsa.ImportPkcs8PrivateKey(privadaRsa, out _);
        byte[] clave;
        try
        {
            clave = rsa.Decrypt(Convert.FromBase64String(sobre.ClaveEnvuelta), RSAEncryptionPadding.OaepSHA256);
        }
        catch (CryptographicException)
        {
            return null;
        }

        try
        {
            return Abrir(clave, sobre.Datos);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(clave);
        }
    }

    public static ParClaves NuevoRsa()
    {
        using var rsa = RSA.Create(BitsRsa);
        return new ParClaves(rsa.ExportPkcs8PrivateKey(), rsa.ExportSubjectPublicKeyInfo());
    }

    public static ParClaves NuevoEcdsa()
    {
        using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        return new ParClaves(ecdsa.ExportPkcs8PrivateKey(), ecdsa.ExportSubjectPublicKeyInfo());
    }

    /// <summary>Firma RSA-PSS-SHA256 (clave de firma del archivo de usuarios).</summary>
    public static byte[] FirmarRsa(byte[] privada, byte[] datos)
    {
        using var rsa = RSA.Create();
        rsa.ImportPkcs8PrivateKey(privada, out _);
        return rsa.SignData(datos, HashAlgorithmName.SHA256, RSASignaturePadding.Pss);
    }

    public static bool VerificarRsa(byte[] publica, byte[] datos, byte[] firma)
    {
        using var rsa = RSA.Create();
        rsa.ImportSubjectPublicKeyInfo(publica, out _);
        return rsa.VerifyData(datos, firma, HashAlgorithmName.SHA256, RSASignaturePadding.Pss);
    }

    /// <summary>Firma ECDSA P-256 (cada usuario firma su propia credencial).</summary>
    public static byte[] FirmarEcdsa(byte[] privada, byte[] datos)
    {
        using var ecdsa = ECDsa.Create();
        ecdsa.ImportPkcs8PrivateKey(privada, out _);
        return ecdsa.SignData(datos, HashAlgorithmName.SHA256);
    }

    public static bool VerificarEcdsa(byte[] publica, byte[] datos, byte[] firma)
    {
        using var ecdsa = ECDsa.Create();
        ecdsa.ImportSubjectPublicKeyInfo(publica, out _);
        return ecdsa.VerifyData(datos, firma, HashAlgorithmName.SHA256);
    }

    /// <summary>Huella legible de una clave pública: SHA-256 en hexadecimal, en grupos de 4.</summary>
    public static string Huella(byte[] publica)
    {
        var hex = Convert.ToHexString(SHA256.HashData(publica));
        return string.Join(' ', Enumerable.Range(0, hex.Length / 4).Select(i => hex.Substring(i * 4, 4)));
    }

    public static string B64(byte[] datos) => Convert.ToBase64String(datos);

    public static byte[] DeB64(string texto) => Convert.FromBase64String(texto);
}
