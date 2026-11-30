using System.Globalization;

namespace CeMSe.ReportesFlota.Dominio.Conversion;

/// <summary>Convierte duraciones de texto "H:mm:ss" (las horas pueden pasar de 24) a TimeSpan (V-04).</summary>
public static class ConvertidorDuracion
{
    public static bool IntentarLeer(string? texto, out TimeSpan duracion)
    {
        duracion = default;
        if (string.IsNullOrWhiteSpace(texto))
        {
            return false;
        }

        var partes = texto.Trim().Split(':');
        if (partes.Length != 3
            || !EsEnteroNoNegativo(partes[0], out var horas)
            || !EsEnteroNoNegativo(partes[1], out var minutos)
            || !EsEnteroNoNegativo(partes[2], out var segundos)
            || minutos > 59
            || segundos > 59)
        {
            return false;
        }

        duracion = new TimeSpan(horas, minutos, segundos);
        return true;
    }

    private static bool EsEnteroNoNegativo(string texto, out int valor) =>
        int.TryParse(texto, NumberStyles.None, CultureInfo.InvariantCulture, out valor);
}
