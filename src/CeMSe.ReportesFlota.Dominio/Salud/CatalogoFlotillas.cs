using System.Text.RegularExpressions;

namespace CeMSe.ReportesFlota.Dominio.Salud;

/// <summary>Una flotilla: la clave es el texto que sigue al número de unidad en el nombre del GPS (por ejemplo "MEX CDC").</summary>
public sealed record Flotilla(string Clave, string Nombre, string Direccion, string Region, string Plaza);

/// <summary>
/// Catálogo de flotillas (docs/06). Relaciona cada unidad con su flotilla a partir del nombre del equipo en el GPS:
/// se quita el número de unidad y lo que vaya entre paréntesis, y se busca la clave más larga con que empieza el resto
/// ("4149 CIO TRACTO" → CIO, "4668 GDL CDC (404154)" → GDL CDC, "4678 GDL(404121)" → GDL).
/// </summary>
public sealed partial class CatalogoFlotillas
{
    public CatalogoFlotillas(IEnumerable<Flotilla> flotillas)
    {
        ArgumentNullException.ThrowIfNull(flotillas);
        Flotillas = flotillas.Select(Normalizar).ToList();
    }

    public IReadOnlyList<Flotilla> Flotillas { get; }

    /// <summary>Catálogo integrado al programa (archivo Flotillas.xlsx del solicitante, 2026-11-29). Se usa al crear la instalación.</summary>
    public static CatalogoFlotillas Inicial { get; } = new(
    [
        new("CAB", "Mayoreo Cabos", "Mayoreo", "Pacífico", "Cabos"),
        new("CDV", "Mayoreo Victoria", "Mayoreo", "Noreste", "Victoria"),
        new("HMO", "Mayoreo Hermosillo", "Mayoreo", "Pacífico", "Hermosillo"),
        new("LAP", "Mayoreo La Paz", "Mayoreo", "Pacífico", "La Paz"),
        new("LMM", "Mayoreo Los Mochis", "Mayoreo", "Pacífico", "Los Mochis"),
        new("MVA", "Mayoreo Monclova", "Mayoreo", "Noreste", "Monclova"),
        new("NLD", "Mayoreo Laredo", "Mayoreo", "Noreste", "Laredo"),
        new("OBR", "Mayoreo Obregón", "Mayoreo", "Pacífico", "Obregón"),
        new("PINE", "Mayoreo Piedras Negras", "Mayoreo", "Noreste", "Piedras Negras"),
        new("REY", "Mayoreo Reynosa", "Mayoreo", "Noreste", "Reynosa"),
        new("VIC", "Mayoreo Victoria", "Mayoreo", "Noreste", "Victoria"),
        new("ESC", "CDC Escobedo", "CDI", "Noreste", "Monterrey"),
        new("CIO", "CIO", "CDI", "Noreste", "Monterrey"),
        new("CUN", "Cancún", "CDI", "Centro Sur", "Cancún"),
        new("GDL", "Guadalajara", "CDI", "Pacífico", "Guadalajara"),
        new("GDL CDC", "CDC Guadalajara", "CDI", "Pacífico", "Guadalajara"),
        new("MEX", "México", "CDI", "Centro Sur", "México"),
        new("MEX CDC", "Mexico CDC", "CDI", "Centro Sur", "México"),
        new("MID", "Mérida", "CDI", "Centro Sur", "Mérida"),
        new("MLI", "Mexicali", "CDI", "Pacífico", "Mexicali"),
        new("MLI CDC", "Mexicali CDC", "CDI", "Pacífico", "Mexicali"),
        new("REY CDC", "Reynosa CDC", "CDI", "Noreste", "Reynosa CDC"),
        new("TIJ", "Tijuana", "CDI", "Pacífico", "Tijuana"),
        new("TIJ CDC", "Tijuana CDC", "CDI", "Pacífico", "Tijuana"),
        new("TXR", "Tooreón", "CDI", "Noreste", "Torreón"),
    ]);

    /// <summary>La flotilla de una unidad por el nombre de su equipo GPS; null si no hay clave que coincida.</summary>
    public Flotilla? Buscar(string? nombreEquipo)
    {
        if (string.IsNullOrWhiteSpace(nombreEquipo))
        {
            return null;
        }

        var resto = EntreParentesis().Replace(NumeroInicial().Replace(nombreEquipo, string.Empty), " ");
        var palabras = resto.ToUpperInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (var n = palabras.Length; n > 0; n--)
        {
            var clave = string.Join(' ', palabras.Take(n));
            if (Flotillas.FirstOrDefault(f => string.Equals(f.Clave, clave, StringComparison.OrdinalIgnoreCase)) is { } flotilla)
            {
                return flotilla;
            }
        }

        return null;
    }

    /// <summary>Errores que impiden usar un catálogo (por ejemplo, al reemplazarlo desde Excel).</summary>
    public static List<string> Validar(IReadOnlyList<Flotilla> flotillas)
    {
        ArgumentNullException.ThrowIfNull(flotillas);
        var errores = new List<string>();
        if (flotillas.Count == 0)
        {
            errores.Add("El catálogo no tiene flotillas.");
        }

        for (var i = 0; i < flotillas.Count; i++)
        {
            if (string.IsNullOrWhiteSpace(flotillas[i].Clave) || string.IsNullOrWhiteSpace(flotillas[i].Nombre))
            {
                errores.Add($"Renglón {i + 2}: la clave y el nombre de la flotilla son obligatorios.");
            }
        }

        errores.AddRange(flotillas
            .Where(f => !string.IsNullOrWhiteSpace(f.Clave))
            .GroupBy(f => f.Clave.Trim().ToUpperInvariant())
            .Where(g => g.Count() > 1)
            .Select(g => $"La clave \"{g.Key}\" está repetida."));
        return errores;
    }

    private static Flotilla Normalizar(Flotilla f) =>
        new(Limpio(f.Clave).ToUpperInvariant(), Limpio(f.Nombre), Limpio(f.Direccion), Limpio(f.Region), Limpio(f.Plaza));

    private static string Limpio(string? texto)
    {
        if (texto is null)
        {
            return string.Empty;
        }

        return string.Join(' ', texto.Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    [GeneratedRegex(@"^\s*\d+")]
    private static partial Regex NumeroInicial();

    [GeneratedRegex(@"\([^)]*\)")]
    private static partial Regex EntreParentesis();
}
