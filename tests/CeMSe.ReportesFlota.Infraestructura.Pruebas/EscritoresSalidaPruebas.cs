using ClosedXML.Excel;
using CeMSe.ReportesFlota.Dominio.Incidencias;
using CeMSe.ReportesFlota.Dominio.Viajes;
using CeMSe.ReportesFlota.Infraestructura.Excel;

namespace CeMSe.ReportesFlota.Infraestructura.Pruebas;

public sealed class EscritoresSalidaPruebas : IDisposable
{
    private readonly string _carpeta = Directory.CreateTempSubdirectory("CeMSe.ReportesFlota.Pruebas").FullName;

    public void Dispose() => Directory.Delete(_carpeta, recursive: true);

    [Fact]
    public void Viajes_se_escribe_con_encabezados_originales_tipos_reales_y_tabla()
    {
        var ruta = Path.Combine(_carpeta, "Viajes T3 2026-10-13 2300.xlsx");
        var viaje = new RegistroViaje(3179, new DateTime(2026, 10, 13, 23, 1, 0), "1030 LECHERIA 1",
            new DateTime(2026, 10, 13, 23, 41, 0), "7 ELEVEN", new TimeSpan(0, 40, 14), 26.92);

        new EscritorSalidaViajes().Escribir(ruta, [viaje]);

        using var libro = new XLWorkbook(ruta);
        var hoja = libro.Worksheet("Viajes");
        Assert.Equal(ColumnasViajes.Salida, Enumerable.Range(1, 7).Select(c => hoja.Cell(1, c).GetString()));
        Assert.Equal(3179, hoja.Cell(2, 1).GetValue<int>());
        Assert.Equal(new DateTime(2026, 10, 13, 23, 1, 0), hoja.Cell(2, 2).GetDateTime());
        Assert.Equal("dd/mm/yyyy hh:mm", hoja.Cell(2, 2).Style.NumberFormat.Format);
        Assert.Equal("[h]:mm:ss", hoja.Cell(2, 6).Style.NumberFormat.Format);
        Assert.Equal(26.92, hoja.Cell(2, 7).GetDouble());
        Assert.Equal("tblViajes", Assert.Single(hoja.Tables).Name);
        Assert.Equal(2, hoja.LastRowUsed()!.RowNumber());
        Assert.DoesNotContain(Directory.GetFiles(_carpeta), f => Path.GetFileName(f).StartsWith('~'));
    }

    [Fact]
    public void Incidencias_se_escribe_con_los_encabezados_del_ejemplo()
    {
        var ruta = Path.Combine(_carpeta, "Incidencias T1 2026-10-12 0700.xlsx");

        new EscritorSalidaIncidencias().Escribir(ruta,
            [new RegistroIncidencia(3928, CatalogoIncidencias.GiroBrusco, new DateTime(2026, 10, 12, 14, 59, 0))]);

        using var libro = new XLWorkbook(ruta);
        var hoja = libro.Worksheet("Incidencias");
        Assert.Equal(["Unidad", "Incidencia", "Fecha y hora evento"], Enumerable.Range(1, 3).Select(c => hoja.Cell(1, c).GetString()));
        Assert.Equal("tblIncidencias", Assert.Single(hoja.Tables).Name);
    }

    [Fact]
    public void Sin_registros_se_escriben_solo_los_encabezados()
    {
        var ruta = Path.Combine(_carpeta, "vacio.xlsx");

        new EscritorSalidaIncidencias().Escribir(ruta, []);

        using var libro = new XLWorkbook(ruta);
        Assert.Equal(1, libro.Worksheet("Incidencias").LastRowUsed()!.RowNumber());
    }

    [Fact]
    public void Reemplazar_un_archivo_existente_no_deja_temporales()
    {
        var ruta = Path.Combine(_carpeta, "salida.xlsx");
        var escritor = new EscritorSalidaIncidencias();

        escritor.Escribir(ruta, []);
        escritor.Escribir(ruta, [new RegistroIncidencia(1, CatalogoIncidencias.Aceleracion, new DateTime(2026, 10, 12, 8, 0, 0))]);

        Assert.Single(Directory.GetFiles(_carpeta));
        using var libro = new XLWorkbook(ruta);
        Assert.Equal(2, libro.Worksheet("Incidencias").LastRowUsed()!.RowNumber());
    }
}
