using System.Globalization;
using System.Text.RegularExpressions;

namespace CeMSe.ReportesFlota.Dominio.Conversion;

/// <summary>Extrae y convierte números que vienen como texto o mezclados con texto.</summary>
public static partial class ConvertidorNumero
{
    /// <summary>Número al inicio del texto: "3563 MEX NP300 CONAGRA" → 3563 (V-02, I-02 Lertek).</summary>
    public static int? NumeroInicial(string? texto) => Convertir(RegexNumeroInicial().Match(texto ?? string.Empty));

    /// <summary>Primer número dentro del texto: "ICONN - 4132" o "ICONN-4238 stock" → 4132 / 4238 (I-02 Gorila).</summary>
    public static int? PrimerNumero(string? texto) => Convertir(RegexPrimerNumero().Match(texto ?? string.Empty));

    public static bool IntentarLeerDecimal(string? texto, out double valor)
    {
        valor = default;
        return !string.IsNullOrWhiteSpace(texto)
            && double.TryParse(texto.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out valor);
    }

    /// <summary>Redondea el valor (no solo el formato) igual que REDONDEAR de Excel (V-05).</summary>
    public static double Redondear(double valor, int decimales) =>
        Math.Round(valor, decimales, MidpointRounding.AwayFromZero);

    private static int? Convertir(Match coincidencia) =>
        coincidencia.Success
        && int.TryParse(coincidencia.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var numero)
            ? numero
            : null;

    [GeneratedRegex(@"^\s*(\d+)", RegexOptions.CultureInvariant)]
    private static partial Regex RegexNumeroInicial();

    [GeneratedRegex(@"(\d+)", RegexOptions.CultureInvariant)]
    private static partial Regex RegexPrimerNumero();
}
