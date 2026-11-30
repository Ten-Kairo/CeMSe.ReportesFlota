using ClosedXML.Excel;
using CeMSe.ReportesFlota.Dominio.Salud;
using CeMSe.ReportesFlota.Infraestructura.Excel;

namespace CeMSe.ReportesFlota.Infraestructura.Pruebas.Aceptacion;

/// <summary>
/// Reportes reales del 26/11/2026 (docs/06 §6): los conteos coinciden con el prototipo que revisó el solicitante.
/// </summary>
public sealed class AceptacionSaludEquipoPruebas : IDisposable
{
    private readonly string _carpeta = Directory.CreateTempSubdirectory("CeMSe.ReportesFlota.Salud").FullName;

    public void Dispose() => Directory.Delete(_carpeta, recursive: true);

    [Theory]
    [InlineData("2026-11-26 16:49", 292, 0, 30, 16, 234, 5, 63, 36, 232)]
    [InlineData("2026-11-30 04:44", 0, 292, 30, 16, 0, 231, 71, 36, 224)]
    [InlineData("2026-12-01 22:44", 0, 0, 322, 16, 0, 0, 302, 36, 0)]
    public void Los_reportes_de_ejemplo_dan_los_mismos_conteos_que_el_prototipo(
        string hora, int gF, int gR, int gS, int gN, int cF, int cR, int cS, int cN, int optimas)
    {
        if (!ArchivosDeEjemplo.SaludDisponible)
        {
            return; // datos reales fuera de git
        }

        var proceso = DateTime.Parse(hora, System.Globalization.CultureInfo.InvariantCulture);
        var r = ProcesadorSaludEquipo.Procesar(
            new LectorReporteGps().Leer(ArchivosDeEjemplo.SaludGps), new LectorReporteCamaras().Leer(ArchivosDeEjemplo.SaludCamaras), proceso);

        int Gps(EstadoEquipo e) => r.Registros.Count(x => x.EstadoGps == e);
        int Cam(EstadoEquipo e) => r.Registros.Count(x => x.EstadoCamara == e);
        Assert.Equal(338, r.Registros.Count);
        Assert.Equal((287, 35, 15), (r.EnAmbos, r.SoloGps, r.SoloCamara)); // + 1 GPS sin número de unidad
        Assert.Equal(["GPS: 860369055162505(404150)"], r.SinNumero);
        Assert.Equal((gF, gR, gS, gN), (Gps(EstadoEquipo.Funcionando), Gps(EstadoEquipo.RevisarEquipo), Gps(EstadoEquipo.SinFuncionar), Gps(EstadoEquipo.NoInstalado)));
        Assert.Equal((cF, cR, cS, cN), (Cam(EstadoEquipo.Funcionando), Cam(EstadoEquipo.RevisarEquipo), Cam(EstadoEquipo.SinFuncionar), Cam(EstadoEquipo.NoInstalado)));
        Assert.Equal(optimas, r.Registros.Count(x => x.EstadoGeneral == EstadoGeneral.Optimo));
    }

    [FactConEjemplosSalud]
    public void El_reporte_de_bodega_da_la_ubicacion_y_los_dias_dentro_de_base_del_prototipo()
    {
        var r = ProcesadorSaludEquipo.Procesar(
            new LectorReporteGps().Leer(ArchivosDeEjemplo.SaludGps), new LectorReporteCamaras().Leer(ArchivosDeEjemplo.SaludCamaras),
            new DateTime(2026, 11, 26, 18, 30, 0), bodega: new LectorReporteBodega().Leer(ArchivosDeEjemplo.SaludBodega),
            fueraDeBase: new LectorReporteBodega().LeerFueraDeBase(ArchivosDeEjemplo.SaludBodega));

        var enBodega = r.Registros.Where(x => x.Lugar == LugarUnidad.EnBodega).ToList();
        Assert.Equal(219, enBodega.Count);
        Assert.Equal(130, enBodega.Count(x => x.Unidad is not null && x.EntradaBodega is null)); // el GPS sin número tampoco tiene entrada
        Assert.All(enBodega, x => Assert.StartsWith("MByL", x.Geocerca, StringComparison.Ordinal));
        Assert.Equal(LugarUnidad.EnTaller, r.Registros.Single(x => x.Unidad == 3382).Lugar);
        Assert.Equal(LugarUnidad.EnRuta, r.Registros.Single(x => x.Unidad == 3508).Lugar); // calle "Talleres"
        Assert.All(r.Registros.Where(x => x.Lugar == LugarUnidad.EnRuta), x => Assert.Null(x.Geocerca)); // no se copian direcciones
        Assert.All(r.Registros.Where(x => x.Lugar != LugarUnidad.EnBodega), x => Assert.Null(x.EntradaBodega));
        Assert.All(enBodega, x => Assert.Null(x.SalidaBase));
        Assert.Contains(r.Registros, x => x.FueraDeBase is not null);
        Assert.Equal(EstadoVehiculo.DetenidaEnTaller, r.Registros.Single(x => x.Unidad == 3382).EstadoVehiculo);
        var conteo = string.Join(", ", r.Registros.GroupBy(x => x.EstadoVehiculo).OrderBy(g => g.Key).Select(g => $"{g.Key}={g.Count()}"));
        Console.WriteLine($"Estados de vehículo: {conteo}; más de 8 semanas fuera: {r.Registros.Count(x => x.MasDeOchoSemanasFuera)}");
    }

    [FactConEjemplosSalud]
    public void La_salida_tiene_las_columnas_acordadas_y_el_resumen()
    {
        var r = ProcesadorSaludEquipo.Procesar(
            new LectorReporteGps().Leer(ArchivosDeEjemplo.SaludGps), new LectorReporteCamaras().Leer(ArchivosDeEjemplo.SaludCamaras),
            new DateTime(2026, 11, 26, 16, 49, 0));
        var ruta = Path.Combine(_carpeta, "Salud de equipo 2026-11-26 1649.xlsx");

        new EscritorSaludEquipo().Escribir(ruta, r);

        using var libro = new XLWorkbook(ruta);
        var hoja = libro.Worksheet("Salud de equipo");
        Assert.Equal(EscritorSaludEquipo.Encabezados, Enumerable.Range(1, EscritorSaludEquipo.Encabezados.Length).Select(c => hoja.Cell(1, c).GetString()));
        Assert.Equal(339, hoja.LastRowUsed()!.RowNumber());
        Assert.Equal(new DateTime(2026, 11, 26), hoja.Cell(2, 1).GetDateTime());
        Assert.Equal(new DateTime(2026, 11, 26, 16, 49, 0), hoja.Cell(2, 2).GetDateTime());
        Assert.Contains("días,", hoja.Cell(2, 11).GetString(), StringComparison.Ordinal);
        var resumen = libro.Worksheet("Resumen");
        Assert.Contains(resumen.Column(2).CellsUsed(), c => c.GetString().Contains("860369055162505", StringComparison.Ordinal));
    }
}
