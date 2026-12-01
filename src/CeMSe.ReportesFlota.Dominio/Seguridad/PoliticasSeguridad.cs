using System.Text.RegularExpressions;

namespace CeMSe.ReportesFlota.Dominio.Seguridad;

/// <summary>Política de contraseñas (D-26): mínimo 10 caracteres y distinta del nombre de usuario.</summary>
public static class PoliticaContrasena
{
    public const int LongitudMinima = 10;
    public const int LongitudMaxima = 128;

    public static IReadOnlyList<string> Validar(string? contrasena, string? nombreUsuario)
    {
        var errores = new List<string>();
        if (string.IsNullOrWhiteSpace(contrasena))
        {
            errores.Add("Escribe una contraseña.");
            return errores;
        }

        if (contrasena.Length < LongitudMinima)
        {
            errores.Add($"La contraseña debe tener al menos {LongitudMinima} caracteres.");
        }

        if (contrasena.Length > LongitudMaxima)
        {
            errores.Add($"La contraseña no puede pasar de {LongitudMaxima} caracteres.");
        }

        if (!string.IsNullOrWhiteSpace(nombreUsuario)
            && string.Equals(contrasena.Trim(), nombreUsuario.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            errores.Add("La contraseña no puede ser igual al nombre de usuario.");
        }

        return errores;
    }
}

/// <summary>Nombres de usuario: 3 a 32 caracteres, minúsculas, números, punto, guion o guion bajo.</summary>
public static partial class PoliticaNombreUsuario
{
    public static string Normalizar(string? nombreUsuario)
    {
        if (nombreUsuario is null)
        {
            return string.Empty;
        }

        return nombreUsuario.Trim().ToLowerInvariant();
    }

    public static IReadOnlyList<string> Validar(string? nombreUsuario)
    {
        var normalizado = Normalizar(nombreUsuario);
        if (RegexNombreValido().IsMatch(normalizado))
        {
            return [];
        }
        else
        {
            return ["El usuario debe tener de 3 a 32 caracteres: letras sin acento, números, punto, guion o guion bajo."];
        }
    }

    [GeneratedRegex(@"^[a-z0-9._-]{3,32}$", RegexOptions.CultureInvariant)]
    private static partial Regex RegexNombreValido();
}

/// <summary>
/// Intentos fallidos seguidos con un mismo nombre de usuario (D-26). No hay bloqueo: al llegar a 5
/// se registra en la auditoría quién intentó entrar y el conteo vuelve a empezar.
/// </summary>
public sealed record IntentosInicioSesion(int Fallidos)
{
    public const int FallidosParaRegistrar = 5;

    public static IntentosInicioSesion Ninguno { get; } = new(0);

    public bool AlcanzoElLimite => Fallidos >= FallidosParaRegistrar;

    public IntentosInicioSesion RegistrarFallo() => new(Fallidos + 1);
}
