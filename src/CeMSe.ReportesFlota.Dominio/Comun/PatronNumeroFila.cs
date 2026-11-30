using System.Text.RegularExpressions;

namespace CeMSe.ReportesFlota.Dominio.Comun;

/// <summary>Clasifica la columna "№" de los reportes jerárquicos (Viajes, Lertek).</summary>
public static partial class PatronNumeroFila
{
    /// <summary>Fila de detalle: "2.1", "161.4".</summary>
    public static bool EsDetalle(string? numero) => numero is not null && RegexDetalle().IsMatch(numero.Trim());

    /// <summary>Fila resumen por unidad: "1", "2".</summary>
    public static bool EsResumen(string? numero) => numero is not null && RegexResumen().IsMatch(numero.Trim());

    [GeneratedRegex(@"^\d+\.\d+$", RegexOptions.CultureInvariant)]
    private static partial Regex RegexDetalle();

    [GeneratedRegex(@"^\d+$", RegexOptions.CultureInvariant)]
    private static partial Regex RegexResumen();
}
