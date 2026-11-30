using ClosedXML.Excel;
using CeMSe.ReportesFlota.Aplicacion.Puertos;
using CeMSe.ReportesFlota.Infraestructura.Excel;

namespace CeMSe.ReportesFlota.Infraestructura.Pruebas;

public sealed class LectorCamarasPruebas : IDisposable
{
    private readonly string _carpeta = Directory.CreateTempSubdirectory("CeMSe.ReportesFlota.Camaras").FullName;

    public void Dispose() => Directory.Delete(_carpeta, recursive: true);

    [Fact]
    public void Con_otro_reporte_dice_que_no_parece_el_de_camaras()
    {
        var ruta = Path.Combine(_carpeta, "Nacional_Ultima_Posicion.xlsx");
        using (var libro = new XLWorkbook())
        {
            libro.AddWorksheet("Content").Cell(1, 1).Value = "Reporte de GPS";
            libro.SaveAs(ruta);
        }

        var error = Assert.Throws<ArchivoEntradaInvalidoException>(() => new LectorReporteCamaras().Leer(ruta));

        Assert.StartsWith("\"Nacional_Ultima_Posicion.xlsx\" no parece el reporte de cámaras", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("Content", error.Message, StringComparison.Ordinal);
    }
}
