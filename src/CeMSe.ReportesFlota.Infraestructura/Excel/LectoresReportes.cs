using ClosedXML.Excel;
using CeMSe.ReportesFlota.Aplicacion.Puertos;
using CeMSe.ReportesFlota.Dominio.Incidencias;
using CeMSe.ReportesFlota.Dominio.Viajes;

namespace CeMSe.ReportesFlota.Infraestructura.Excel;

public sealed class LectorReporteViajes : ILectorReporteViajes
{
    private const string HojaDatos = "Viajes";

    public ReporteViajes Leer(string ruta)
    {
        var nombre = Path.GetFileName(ruta);
        using var libro = LibroExcel.Abrir(ruta);
        var metadatos = LibroExcel.LeerMetadatos(libro, nombre);
        var hoja = LibroExcel.Hoja(libro, HojaDatos, nombre);
        var columnas = LibroExcel.UbicarColumnas(hoja, ColumnasViajes.Entrada, nombre);

        string? Celda(IXLRow fila, string columna) => LibroExcel.Texto(fila.Cell(columnas[columna]));

        var filas = LibroExcel.FilasDeDatos(hoja)
            .Select(f => new FilaReporteViajes(
                f.RowNumber(),
                Celda(f, ColumnasViajes.Numero),
                Celda(f, ColumnasViajes.Agrupacion),
                Celda(f, ColumnasViajes.InicioMovimiento),
                Celda(f, ColumnasViajes.UbicacionInicial),
                Celda(f, ColumnasViajes.FinMovimiento),
                Celda(f, ColumnasViajes.UbicacionFinal),
                Celda(f, ColumnasViajes.Duracion),
                Celda(f, ColumnasViajes.Kilometraje)))
            .ToList();

        return new ReporteViajes(metadatos, filas);
    }
}

public sealed class LectorReporteLertek : ILectorReporteLertek
{
    private const string HojaDatos = "Eventos de conduccion";

    private static readonly string[] Requeridas =
    [
        ColumnasIncidencias.LertekNumero, ColumnasIncidencias.LertekAgrupacion, ColumnasIncidencias.LertekInfraccion,
        ColumnasIncidencias.LertekInicio, ColumnasIncidencias.LertekCantidad,
    ];

    public ReporteLertek Leer(string ruta)
    {
        var nombre = Path.GetFileName(ruta);
        using var libro = LibroExcel.Abrir(ruta);
        var metadatos = LibroExcel.LeerMetadatos(libro, nombre);
        var hoja = LibroExcel.Hoja(libro, HojaDatos, nombre);
        var columnas = LibroExcel.UbicarColumnas(hoja, Requeridas, nombre);

        string? Celda(IXLRow fila, string columna) => LibroExcel.Texto(fila.Cell(columnas[columna]));

        var filas = LibroExcel.FilasDeDatos(hoja)
            .Select(f => new FilaLertek(
                f.RowNumber(),
                Celda(f, ColumnasIncidencias.LertekNumero),
                Celda(f, ColumnasIncidencias.LertekAgrupacion),
                Celda(f, ColumnasIncidencias.LertekInfraccion),
                Celda(f, ColumnasIncidencias.LertekInicio),
                Celda(f, ColumnasIncidencias.LertekCantidad)))
            .ToList();

        return new ReporteLertek(metadatos, filas);
    }
}

/// <summary>
/// Lee solo las 4 columnas que usa el proceso. Conductor, coordenadas y enlaces de evidencia
/// (que incluyen claves de acceso) nunca se cargan en memoria del dominio.
/// </summary>
public sealed class LectorReporteGorila : ILectorReporteGorila
{
    private const string HojaDatos = "Lista de alarmas";

    private static readonly string[] Requeridas =
    [
        ColumnasIncidencias.GorilaMatricula, ColumnasIncidencias.GorilaTiempoAlarma, ColumnasIncidencias.GorilaEtiqueta,
    ];

    public ReporteGorila Leer(string ruta)
    {
        var nombre = Path.GetFileName(ruta);
        using var libro = LibroExcel.Abrir(ruta);
        var hoja = LibroExcel.Hoja(libro, HojaDatos, nombre);
        var columnas = LibroExcel.UbicarColumnas(hoja, Requeridas, nombre);

        string? Celda(IXLRow fila, string columna) => LibroExcel.Texto(fila.Cell(columnas[columna]));

        var filas = LibroExcel.FilasDeDatos(hoja)
            .Select(f => new FilaGorila(
                f.RowNumber(),
                LibroExcel.Texto(f.Cell(ColumnasIncidencias.GorilaPosicionTipoAlarma)),
                Celda(f, ColumnasIncidencias.GorilaMatricula),
                Celda(f, ColumnasIncidencias.GorilaTiempoAlarma),
                Celda(f, ColumnasIncidencias.GorilaEtiqueta)))
            .ToList();

        return new ReporteGorila(filas);
    }
}
