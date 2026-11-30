using System.Globalization;
using ClosedXML.Excel;
using CeMSe.ReportesFlota.Aplicacion.Puertos;
using CeMSe.ReportesFlota.Dominio.Conversion;

namespace CeMSe.ReportesFlota.Infraestructura.Excel;

/// <summary>Utilidades de lectura comunes a todos los lectores de reportes.</summary>
internal static class LibroExcel
{
    private static readonly CultureInfo Invariante = CultureInfo.InvariantCulture;

    /// <summary>
    /// Abre el libro en modo compartido (funciona aunque esté abierto en Excel) y lo carga en memoria.
    /// Traduce los fallos a mensajes aptos para el usuario.
    /// </summary>
    public static XLWorkbook Abrir(string ruta)
    {
        var nombre = Path.GetFileName(ruta);
        if (!File.Exists(ruta))
        {
            throw new ArchivoEntradaInvalidoException($"No se encontró el archivo \"{nombre}\".");
        }

        try
        {
            var memoria = new MemoryStream();
            using (var flujo = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                flujo.CopyTo(memoria);
            }

            memoria.Position = 0;
            return new XLWorkbook(memoria);
        }
        catch (IOException ex)
        {
            throw new ArchivoEntradaInvalidoException(
                $"No se pudo leer \"{nombre}\". Verifica que no esté bloqueado y que OneDrive ya lo haya descargado.", ex);
        }
        catch (Exception ex) when (ex is InvalidDataException or FormatException or ArgumentException or InvalidOperationException)
        {
            throw new ArchivoEntradaInvalidoException($"\"{nombre}\" no es un archivo .xlsx válido.", ex);
        }
    }

    public static IXLWorksheet Hoja(XLWorkbook libro, string nombreHoja, string nombreArchivo)
    {
        if (libro.Worksheets.TryGetWorksheet(nombreHoja, out var hoja))
        {
            return hoja;
        }

        throw new ArchivoEntradaInvalidoException(
            $"\"{nombreArchivo}\" no tiene la hoja \"{nombreHoja}\". ¿Es el reporte correcto?");
    }

    /// <summary>Ubica las columnas por su encabezado en la fila 1 (sin distinguir mayúsculas ni espacios extremos).</summary>
    public static Dictionary<string, int> UbicarColumnas(
        IXLWorksheet hoja, IEnumerable<string> requeridas, string nombreArchivo)
    {
        var encabezados = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var celda in hoja.Row(1).CellsUsed())
        {
            var texto = Texto(celda)?.Trim();
            if (!string.IsNullOrEmpty(texto))
            {
                encabezados.TryAdd(texto, celda.Address.ColumnNumber);
            }
        }

        var faltantes = requeridas.Where(r => !encabezados.ContainsKey(r)).ToList();
        if (faltantes.Count > 0)
        {
            throw new ArchivoEntradaInvalidoException(
                $"A la hoja \"{hoja.Name}\" de \"{nombreArchivo}\" le faltan columnas: {string.Join(", ", faltantes)}.");
        }

        return encabezados;
    }

    /// <summary>Filas de datos (desde la fila 2 hasta la última con contenido).</summary>
    public static IEnumerable<IXLRow> FilasDeDatos(IXLWorksheet hoja)
    {
        var ultima = hoja.LastRowUsed()?.RowNumber() ?? 1;
        for (var numero = 2; numero <= ultima; numero++)
        {
            yield return hoja.Row(numero);
        }
    }

    /// <summary>Valor de la celda como texto, sin importar si Excel lo guardó como texto, número o fecha.</summary>
    public static string? Texto(IXLCell celda)
    {
        var valor = celda.Value;
        return valor.Type switch
        {
            XLDataType.Blank => null,
            XLDataType.Text => valor.GetText(),
            XLDataType.Number => valor.GetNumber().ToString("R", Invariante),
            XLDataType.DateTime => valor.GetDateTime().ToString(ConvertidorFechaHora.FormatoReportes, Invariante),
            XLDataType.TimeSpan => FormatoDuracion(valor.GetTimeSpan()),
            XLDataType.Boolean => valor.GetBoolean().ToString(Invariante),
            _ => valor.ToString(Invariante),
        };
    }

    /// <summary>Lee la hoja "Estadísticas": pares etiqueta / valor en las columnas A y B.</summary>
    public static MetadatosReporte LeerMetadatos(XLWorkbook libro, string nombreArchivo)
    {
        var hoja = Hoja(libro, "Estadísticas", nombreArchivo);
        var valores = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        var ultima = hoja.LastRowUsed()?.RowNumber() ?? 0;
        for (var numero = 1; numero <= ultima; numero++)
        {
            var etiqueta = Texto(hoja.Cell(numero, 1))?.Trim();
            if (!string.IsNullOrEmpty(etiqueta))
            {
                valores.TryAdd(etiqueta, Texto(hoja.Cell(numero, 2))?.Trim());
            }
        }

        return new MetadatosReporte(
            valores.GetValueOrDefault("Informe"),
            valores.GetValueOrDefault("Grupo"),
            Fecha(valores.GetValueOrDefault("Comienzo del intervalo")),
            Fecha(valores.GetValueOrDefault("Fin del intervalo")));
    }

    private static DateTime? Fecha(string? texto) =>
        ConvertidorFechaHora.IntentarLeer(texto, out var fecha) ? fecha : null;

    private static string FormatoDuracion(TimeSpan duracion) =>
        $"{(int)duracion.TotalHours}:{duracion.Minutes:00}:{duracion.Seconds:00}";
}
