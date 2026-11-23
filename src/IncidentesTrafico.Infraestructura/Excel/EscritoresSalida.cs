using ClosedXML.Excel;
using IncidentesTrafico.Aplicacion.Control;
using IncidentesTrafico.Aplicacion.Puertos;
using IncidentesTrafico.Dominio.Comun;
using IncidentesTrafico.Dominio.Incidencias;
using IncidentesTrafico.Dominio.Viajes;

namespace IncidentesTrafico.Infraestructura.Excel;

/// <summary>Formatos de salida acordados (V-D08, V-D09).</summary>
internal static class FormatosSalida
{
    public const string FechaHora = "dd/mm/yyyy hh:mm";
    public const string Duracion = "[h]:mm:ss";
}

/// <summary>
/// Escribe primero a un temporal en la misma carpeta y después lo renombra,
/// para no dejar archivos a medias en SharePoint/OneDrive.
/// </summary>
internal static class GuardadoAtomico
{
    public static void Guardar(XLWorkbook libro, string ruta)
    {
        var carpeta = Path.GetDirectoryName(Path.GetFullPath(ruta)) ?? ".";
        Directory.CreateDirectory(carpeta);
        var temporal = Path.Combine(carpeta, $"~{Guid.NewGuid():N}.xlsx");
        try
        {
            libro.SaveAs(temporal);
            File.Move(temporal, ruta, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporal))
            {
                File.Delete(temporal);
            }
        }
    }
}

/// <summary>Una hoja con encabezados en la fila 1 y los datos dentro de una Tabla de Excel con nombre fijo.</summary>
internal static class HojaDeDatos
{
    public static IXLWorksheet Crear(XLWorkbook libro, string nombreHoja, IReadOnlyList<string> encabezados)
    {
        var hoja = libro.Worksheets.Add(nombreHoja);
        for (var i = 0; i < encabezados.Count; i++)
        {
            hoja.Cell(1, i + 1).Value = encabezados[i];
        }

        return hoja;
    }

    public static void ConvertirEnTabla(IXLWorksheet hoja, string nombreTabla, int filas, int columnas)
    {
        if (filas == 0)
        {
            hoja.Row(1).Style.Font.Bold = true;
            return;
        }

        var tabla = hoja.Range(1, 1, filas + 1, columnas).CreateTable(nombreTabla);
        tabla.ShowAutoFilter = true;
    }
}

public sealed class EscritorSalidaViajes : IEscritorSalidaViajes
{
    private const string NombreHoja = "Viajes";
    private const string NombreTabla = "tblViajes";

    public void Escribir(string ruta, IReadOnlyList<RegistroViaje> registros)
    {
        ArgumentNullException.ThrowIfNull(registros);
        using var libro = new XLWorkbook();
        var hoja = HojaDeDatos.Crear(libro, NombreHoja, ColumnasViajes.Salida);

        var fila = 2;
        foreach (var viaje in registros)
        {
            hoja.Cell(fila, 1).Value = viaje.Agrupacion;
            hoja.Cell(fila, 2).Value = viaje.InicioMovimiento;
            hoja.Cell(fila, 3).Value = viaje.UbicacionInicial;
            hoja.Cell(fila, 4).Value = viaje.FinMovimiento;
            hoja.Cell(fila, 5).Value = viaje.UbicacionFinal;
            hoja.Cell(fila, 6).Value = viaje.Duracion;
            hoja.Cell(fila, 7).Value = viaje.Kilometraje;
            fila++;
        }

        hoja.Column(2).Style.NumberFormat.Format = FormatosSalida.FechaHora;
        hoja.Column(4).Style.NumberFormat.Format = FormatosSalida.FechaHora;
        hoja.Column(6).Style.NumberFormat.Format = FormatosSalida.Duracion;
        AjustarAnchos(hoja, 12, 17, 45, 17, 45, 11, 12);

        HojaDeDatos.ConvertirEnTabla(hoja, NombreTabla, registros.Count, ColumnasViajes.Salida.Count);
        GuardadoAtomico.Guardar(libro, ruta);
    }

    internal static void AjustarAnchos(IXLWorksheet hoja, params double[] anchos)
    {
        for (var i = 0; i < anchos.Length; i++)
        {
            hoja.Column(i + 1).Width = anchos[i];
        }
    }
}

public sealed class EscritorSalidaIncidencias : IEscritorSalidaIncidencias
{
    private const string NombreHoja = "Incidencias";
    private const string NombreTabla = "tblIncidencias";

    public void Escribir(string ruta, IReadOnlyList<RegistroIncidencia> registros)
    {
        ArgumentNullException.ThrowIfNull(registros);
        using var libro = new XLWorkbook();
        var hoja = HojaDeDatos.Crear(libro, NombreHoja, ColumnasIncidencias.Salida);

        var fila = 2;
        foreach (var incidencia in registros)
        {
            hoja.Cell(fila, 1).Value = incidencia.Unidad;
            hoja.Cell(fila, 2).Value = incidencia.Incidencia;
            hoja.Cell(fila, 3).Value = incidencia.FechaHoraEvento;
            fila++;
        }

        hoja.Column(3).Style.NumberFormat.Format = FormatosSalida.FechaHora;
        EscritorSalidaViajes.AjustarAnchos(hoja, 10, 22, 20);

        HojaDeDatos.ConvertirEnTabla(hoja, NombreTabla, registros.Count, ColumnasIncidencias.Salida.Count);
        GuardadoAtomico.Guardar(libro, ruta);
    }
}

/// <summary>Archivo de control: hojas Resumen, Errores y Advertencias (va aparte para que Power BI no lo lea).</summary>
public sealed class EscritorArchivoControl : IEscritorArchivoControl
{
    private static readonly string[] EncabezadosFila = ["Origen", "Fila", "Columna", "Valor", "Motivo"];

    public void Escribir(string ruta, ResumenControl resumen)
    {
        ArgumentNullException.ThrowIfNull(resumen);
        using var libro = new XLWorkbook();

        var hojaResumen = HojaDeDatos.Crear(libro, "Resumen", ["Concepto", "Valor"]);
        var fila = 2;
        foreach (var linea in resumen.Resumen)
        {
            hojaResumen.Cell(fila, 1).Value = linea.Concepto;
            hojaResumen.Cell(fila, 2).Value = linea.Valor;
            fila++;
        }

        hojaResumen.Row(1).Style.Font.Bold = true;
        EscritorSalidaViajes.AjustarAnchos(hojaResumen, 50, 60);

        EscribirFilas(libro, "Errores", resumen.Errores);
        EscribirFilas(libro, "Advertencias", resumen.Advertencias);
        GuardadoAtomico.Guardar(libro, ruta);
    }

    private static void EscribirFilas(XLWorkbook libro, string nombreHoja, IReadOnlyList<ErrorFila> errores)
    {
        var hoja = HojaDeDatos.Crear(libro, nombreHoja, EncabezadosFila);
        var fila = 2;
        foreach (var error in errores)
        {
            hoja.Cell(fila, 1).Value = error.Origen;
            hoja.Cell(fila, 2).Value = error.NumeroFila;
            hoja.Cell(fila, 3).Value = error.Columna;
            hoja.Cell(fila, 4).Value = error.Valor;
            hoja.Cell(fila, 5).Value = error.Motivo;
            fila++;
        }

        hoja.Row(1).Style.Font.Bold = true;
        EscritorSalidaViajes.AjustarAnchos(hoja, 10, 8, 25, 40, 60);
    }
}
