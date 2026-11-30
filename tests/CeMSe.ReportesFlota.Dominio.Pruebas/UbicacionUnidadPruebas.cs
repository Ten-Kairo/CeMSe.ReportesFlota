using CeMSe.ReportesFlota.Dominio.Salud;

namespace CeMSe.ReportesFlota.Dominio.Pruebas;

/// <summary>Ubicación de la unidad y días dentro de base (docs/06 §6b).</summary>
public class UbicacionUnidadPruebas
{
    private static readonly DateTime Proceso = new(2026, 11, 26, 18, 30, 0);

    [Theory]
    [InlineData("MByL Monterrey", LugarUnidad.EnBodega, "MByL Monterrey")]
    [InlineData("TALLER LOS CABOS", LugarUnidad.EnTaller, "TALLER LOS CABOS")]
    [InlineData("Taller Los Cabos", LugarUnidad.EnRuta, null)]           // solo "TALLER" en mayúsculas
    [InlineData("TALLERES 12, Col. Centro", LugarUnidad.EnRuta, null)]   // otra palabra
    [InlineData("Corralón Federal", LugarUnidad.EnCorralon, "Corralón Federal")]
    [InlineData("CORRALON 3", LugarUnidad.EnCorralon, "CORRALON 3")]
    [InlineData("Calle Talleres 45, Obregón", LugarUnidad.EnRuta, null)]
    [InlineData("Cliente Juan Pérez", LugarUnidad.EnRuta, null)]         // geocerca de cliente: no se copia
    [InlineData("-----", LugarUnidad.SinUbicacion, null)]
    [InlineData("", LugarUnidad.SinUbicacion, null)]
    [InlineData(null, LugarUnidad.SinUbicacion, null)]
    public void Clasifica_por_el_inicio_de_la_ubicacion(string? ubicacion, LugarUnidad lugar, string? geocerca)
    {
        Assert.Equal((lugar, geocerca), UbicacionUnidad.Clasificar(ubicacion));
    }

    [Fact]
    public void Dias_dentro_de_base_usa_la_entrada_mas_reciente_y_solo_para_unidades_en_bodega()
    {
        FilaGps[] gps =
        [
            new(2, "4130 MEX CDC", "26/11/2026 18:00:00", "MByL Cuautitlán"),
            new(3, "4131 MEX CDC", "26/11/2026 18:00:00", "Av. Reforma 100"),
            new(4, "4132 MEX CDC", "26/11/2026 18:00:00", "MByL Cuautitlán"),
        ];
        FilaBodega[] bodega =
        [
            new(2, "4130 MEX CDC", "2026-11-20 08:00:00"),
            new(3, "4130 MEX CDC", "2026-11-24 06:15:00"), // la más reciente, aunque la estancia ya cerró
            new(4, "4131 MEX CDC", "2026-11-25 10:00:00"), // está en ruta: no cuenta
        ];

        var r = ProcesadorSaludEquipo.Procesar(gps, [new(2, "ICONN-4999", null, null)], Proceso, bodega: bodega);

        var u4130 = r.Registros.Single(x => x.Unidad == 4130);
        Assert.Equal(new DateTime(2026, 11, 24, 6, 15, 0), u4130.EntradaBodega);
        Assert.Equal("2 d, 12 h, 15 m", UbicacionUnidad.FormatoCorto(u4130.DentroDeBase!.Value));
        Assert.Null(r.Registros.Single(x => x.Unidad == 4131).EntradaBodega);
        Assert.Equal(LugarUnidad.EnBodega, r.Registros.Single(x => x.Unidad == 4132).Lugar);
        Assert.Null(r.Registros.Single(x => x.Unidad == 4132).DentroDeBase); // sin entrada en el reporte de bodega
        Assert.Equal(LugarUnidad.SinGps, r.Registros.Single(x => x.Unidad == 4999).Lugar);
    }

    [Theory]
    [InlineData(LugarUnidad.EnTaller, EstadoEquipo.SinFuncionar, null, 1.0, EstadoVehiculo.DetenidaEnTaller)]
    [InlineData(LugarUnidad.EnCorralon, EstadoEquipo.Funcionando, null, 30.0, EstadoVehiculo.DetenidaEnCorralon)]
    [InlineData(LugarUnidad.EnBodega, EstadoEquipo.NoInstalado, 10.0, null, EstadoVehiculo.RevisarEquipoGps)]
    [InlineData(LugarUnidad.EnBodega, EstadoEquipo.Funcionando, 3.01, null, EstadoVehiculo.EnBodegaOciosa)]
    [InlineData(LugarUnidad.EnBodega, EstadoEquipo.Funcionando, 3.0, null, EstadoVehiculo.EnBodega)]  // exactamente 3 días: no es ociosa
    [InlineData(LugarUnidad.EnBodega, EstadoEquipo.RevisarEquipo, null, null, EstadoVehiculo.EnBodega)] // sin entrada
    [InlineData(LugarUnidad.EnRuta, EstadoEquipo.Funcionando, null, 2.01, EstadoVehiculo.EnViajeLargo)]
    [InlineData(LugarUnidad.EnRuta, EstadoEquipo.Funcionando, null, 2.0, EstadoVehiculo.EnRuta)]
    [InlineData(LugarUnidad.EnRuta, EstadoEquipo.Funcionando, null, null, EstadoVehiculo.MasDeCincoDiasFuera)] // más de 8 semanas
    [InlineData(LugarUnidad.EnRuta, EstadoEquipo.Funcionando, null, 5.0, EstadoVehiculo.EnViajeLargo)]
    [InlineData(LugarUnidad.EnRuta, EstadoEquipo.Funcionando, null, 5.01, EstadoVehiculo.MasDeCincoDiasFuera)]
    [InlineData(LugarUnidad.EnRuta, EstadoEquipo.SinFuncionar, null, 9.0, EstadoVehiculo.RevisarEquipoGps)]
    [InlineData(LugarUnidad.SinUbicacion, EstadoEquipo.Funcionando, null, null, EstadoVehiculo.SinUbicacion)]
    [InlineData(LugarUnidad.SinGps, EstadoEquipo.NoInstalado, null, null, EstadoVehiculo.SinGps)]
    public void Estado_de_vehiculo_sigue_el_orden_de_la_tabla(
        LugarUnidad lugar, EstadoEquipo gps, double? diasDentro, double? diasFuera, EstadoVehiculo esperado)
    {
        TimeSpan? Dias(double? d) => d is { } x ? TimeSpan.FromDays(x) : null;
        Assert.Equal(esperado, UbicacionUnidad.Estado(lugar, gps, Dias(diasDentro), Dias(diasFuera)));
    }

    [Fact]
    public void Dias_fuera_de_base_usa_la_salida_mas_reciente_y_sin_salida_son_mas_de_8_semanas()
    {
        FilaGps[] gps =
        [
            new(2, "4131 MEX CDC", "26/11/2026 18:00:00", "Av. Reforma 100"),
            new(3, "4133 MEX CDC", "26/11/2026 18:00:00", "TALLER NORTE"),
            new(4, "4134 MEX CDC", "26/11/2026 18:00:00", "Carretera 57 km 10"),
        ];
        FilaFueraDeBase[] fuera = [new(2, "4131 MEX CDC", "2026-11-20 08:00:00"), new(3, "4131 MEX CDC", "2026-11-25 18:00:00"), new(4, "4133", "2026-11-01 09:00:00")];

        var r = ProcesadorSaludEquipo.Procesar(gps, [], Proceso, fueraDeBase: fuera);

        var u4131 = r.Registros.Single(x => x.Unidad == 4131);
        Assert.Equal("1 d, 0 h, 30 m", UbicacionUnidad.FormatoCorto(u4131.FueraDeBase!.Value));
        Assert.Equal(EstadoVehiculo.EnRuta, u4131.EstadoVehiculo);
        Assert.Equal(EstadoVehiculo.DetenidaEnTaller, r.Registros.Single(x => x.Unidad == 4133).EstadoVehiculo);
        Assert.Equal(25, r.Registros.Single(x => x.Unidad == 4133).FueraDeBase!.Value.Days);
        var u4134 = r.Registros.Single(x => x.Unidad == 4134);
        Assert.True(u4134.MasDeOchoSemanasFuera);
        Assert.Equal(EstadoVehiculo.MasDeCincoDiasFuera, u4134.EstadoVehiculo);
    }
}