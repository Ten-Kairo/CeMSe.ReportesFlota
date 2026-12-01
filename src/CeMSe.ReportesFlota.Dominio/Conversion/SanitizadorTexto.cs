namespace CeMSe.ReportesFlota.Dominio.Conversion;

public static class SanitizadorTexto
{
    /// <summary>Carácter que el sistema de origen deja cuando pierde una letra (por ejemplo "DAR�O").</summary>
    public const char CaracterInvalido = '�';

    public const char Reemplazo = '?';

    /// <summary>V-06: el carácter de reemplazo U+FFFD pasa a '?'.</summary>
    public static string ReemplazarCaracterInvalido(string? texto)
    {
        if (texto is null)
        {
            return string.Empty;
        }

        return texto.Replace(CaracterInvalido, Reemplazo);
    }
}
