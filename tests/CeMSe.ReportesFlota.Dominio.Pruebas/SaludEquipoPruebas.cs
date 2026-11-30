using CeMSe.ReportesFlota.Dominio.Salud;

namespace CeMSe.ReportesFlota.Dominio.Pruebas;

public class SaludEquipoPruebas
{
    private static readonly DateTime Proceso = new(2026, 11, 29, 12, 0, 45);

    [Theory]
    [InlineData("4130 MEX CDC", 4130)]
    [InlineData("4668 GDL CDC (404154)", 4668)]
    [InlineData("ICONN-4146", 4146)]
    [InlineData("ICONN - 4337", 4337)]
    [InlineData("iconn_4681", 4681)]
    [InlineData("ICON 4249", 4249)]
    [InlineData("860369055162505(404150)", null)]
    [InlineData("Sin número", null)]
    public void Extrae_el_numero_de_unidad_de_cualquier_forma_de_nombre(string nombre, int? esperado) =>
        Assert.Equal(esperado, ProcesadorSaludEquipo.NumeroUnidad(nombre));

    [Theory]
    [InlineData(0, EstadoEquipo.Funcionando)]
    [InlineData(3 * 1440, EstadoEquipo.Funcionando)]       // 3 días exactos
    [InlineData(3 * 1440 + 1, EstadoEquipo.RevisarEquipo)]
    [InlineData(5 * 1440 - 1, EstadoEquipo.RevisarEquipo)]
    [InlineData(5 * 1440, EstadoEquipo.SinFuncionar)]      // 5 días exactos
    [InlineData(40 * 1440, EstadoEquipo.SinFuncionar)]
    public void Estado_por_minutos_sin_reportar(int minutos, EstadoEquipo esperado) =>
        Assert.Equal(esperado, ProcesadorSaludEquipo.Estado(TimeSpan.FromMinutes(minutos)));

    [Theory]
    [InlineData(EstadoEquipo.Funcionando, EstadoEquipo.RevisarEquipo, EstadoGeneral.Optimo)]
    [InlineData(EstadoEquipo.RevisarEquipo, EstadoEquipo.RevisarEquipo, EstadoGeneral.Optimo)]
    [InlineData(EstadoEquipo.Funcionando, EstadoEquipo.SinFuncionar, EstadoGeneral.SujetoARevision)]
    [InlineData(EstadoEquipo.Funcionando, EstadoEquipo.NoInstalado, EstadoGeneral.SujetoARevision)] // sin cámara
    [InlineData(EstadoEquipo.NoInstalado, EstadoEquipo.Funcionando, EstadoGeneral.SujetoARevision)] // sin GPS
    public void Optimo_solo_si_ambos_equipos_reportan_hace_menos_de_cinco_dias(EstadoEquipo gps, EstadoEquipo camara, EstadoGeneral esperado) =>
        Assert.Equal(esperado, ProcesadorSaludEquipo.General(gps, camara));

    [Fact]
    public void Une_por_numero_de_unidad_y_conserva_los_que_solo_tienen_un_equipo()
    {
        FilaGps[] gps =
        [
            new(2, "4146 MTY", "29/11/2026 10:30:59"),
            new(3, "4130 MEX CDC", "-----"),
            new(4, "3651 OBR", "20/11/2026 08:00:00"),
            new(5, "860369055162505(404150)", "29/11/2026 11:00:00"),
        ];
        FilaCamara[] camaras =
        [
            new(2, "ICONN-4146", "ICONN>ICONN - Monterrey", "25/11/2026 09:00:00"),
            new(3, "ICONN 4700", "ICONN>ICONN - Mexico", "30/11/2026 08:00:00"), // posterior al proceso
        ];

        var r = ProcesadorSaludEquipo.Procesar(gps, camaras, Proceso, new CatalogoFlotillas([new Flotilla("MTY", "Monterrey", "CDI", "Noreste", "Monterrey")]));

        Assert.Equal(new DateTime(2026, 11, 29, 12, 0, 0), r.HoraProceso); // sin segundos
        Assert.Equal([3651, 4130, 4146, 4700], r.Registros.Take(4).Select(x => x.Unidad!.Value));
        Assert.Null(r.Registros[4].Unidad);
        Assert.Equal(["GPS: 860369055162505(404150)"], r.SinNumero);
        Assert.Equal((1, 2, 1), (r.EnAmbos, r.SoloGps, r.SoloCamara));

        var u4146 = r.Registros.Single(x => x.Unidad == 4146);
        Assert.Equal("Monterrey", u4146.Flotilla?.Nombre);
        Assert.Equal("0 días, 1 horas, 29 minutos", ProcesadorSaludEquipo.Formato(u4146.SinReportarGps!.Value));
        Assert.Equal(EstadoEquipo.Funcionando, u4146.EstadoGps);
        Assert.Equal("4 días, 3 horas, 0 minutos", ProcesadorSaludEquipo.Formato(u4146.SinReportarCamara!.Value));
        Assert.Equal(EstadoEquipo.RevisarEquipo, u4146.EstadoCamara);
        Assert.Equal(EstadoGeneral.Optimo, u4146.EstadoGeneral);

        var u4130 = r.Registros.Single(x => x.Unidad == 4130);
        Assert.Equal((EstadoEquipo.NoInstalado, EstadoEquipo.NoInstalado), (u4130.EstadoGps, u4130.EstadoCamara)); // "-----"
        Assert.Equal(TimeSpan.Zero, r.Registros.Single(x => x.Unidad == 4700).SinReportarCamara);
        Assert.Equal(EstadoGeneral.SujetoARevision, r.Registros.Single(x => x.Unidad == 4700).EstadoGeneral);
    }
}
