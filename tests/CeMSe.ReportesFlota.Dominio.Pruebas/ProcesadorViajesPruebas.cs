using CeMSe.ReportesFlota.Dominio.Turnos;
using CeMSe.ReportesFlota.Dominio.Viajes;

namespace CeMSe.ReportesFlota.Dominio.Pruebas;

public class ProcesadorViajesPruebas
{
    private static readonly Turno TurnoNoche = new(new DateOnly(2026, 10, 13), Turno.Nocturno);

    private static FilaReporteViajes Fila(
        int fila, string numero, string agrupacion = "3179 MEX", string inicio = "13/10/2026 23:00:56",
        string fin = "13/10/2026 23:41:10", string duracion = "0:40:14", string km = "26.916070000000001") =>
        new(fila, numero, agrupacion, inicio, "1030 LECHERIA 1", fin, "7 ELEVEN BOSQUE DE MINAS", duracion, km);

    [Fact]
    public void Solo_las_filas_de_detalle_pasan_a_la_salida()
    {
        var filas = new[]
        {
            Fila(2, "2"),
            Fila(3, "2.1"),
            new FilaReporteViajes(4, "-----", "Total", "-----", "-----", "-----", "-----", "353:22:06", "26.91607"),
        };

        var resultado = ProcesadorViajes.Procesar(filas, TurnoNoche);

        var viaje = Assert.Single(resultado.Registros);
        Assert.Equal(3179, viaje.Agrupacion);
        Assert.Equal(new DateTime(2026, 10, 13, 23, 1, 0), viaje.InicioMovimiento);
        Assert.Equal(new DateTime(2026, 10, 13, 23, 41, 0), viaje.FinMovimiento);
        Assert.Equal(new TimeSpan(0, 40, 14), viaje.Duracion);
        Assert.Equal(26.92, viaje.Kilometraje);
        Assert.Equal(1, resultado.FilasResumen);
        Assert.Empty(resultado.Errores);
        Assert.True(resultado.Cuadre.Cuadra);
    }

    [Fact]
    public void Caracter_invalido_en_ubicaciones()
    {
        var fila = Fila(3, "2.1") with { UbicacionFinal = "739 RUBEN DAR�O" };

        var viaje = Assert.Single(ProcesadorViajes.Procesar([fila]).Registros);

        Assert.Equal("739 RUBEN DAR?O", viaje.UbicacionFinal);
    }

    [Fact]
    public void Fila_con_datos_no_validos_se_excluye_y_se_registra()
    {
        var filas = new[] { Fila(3, "2.1", agrupacion: "SIN NUMERO"), Fila(4, "2.2", duracion: "abc") };

        var resultado = ProcesadorViajes.Procesar(filas);

        Assert.Empty(resultado.Registros);
        Assert.Equal(2, resultado.Errores.Count);
        Assert.Contains(resultado.Errores, e => e.NumeroFila == 3 && e.Columna == ColumnasViajes.Agrupacion);
        Assert.Contains(resultado.Errores, e => e.NumeroFila == 4 && e.Columna == ColumnasViajes.Duracion);
    }

    [Fact]
    public void Viaje_fuera_del_turno_se_conserva_con_advertencia()
    {
        var fila = Fila(3, "2.1", inicio: "13/10/2026 22:50:00");

        var resultado = ProcesadorViajes.Procesar([fila], TurnoNoche);

        Assert.Single(resultado.Registros);
        Assert.Single(resultado.Advertencias);
    }

    [Fact]
    public void Sin_fila_total_el_cuadre_no_se_da_por_bueno()
    {
        var resultado = ProcesadorViajes.Procesar([Fila(3, "2.1")]);

        Assert.False(resultado.Cuadre.Cuadra);
        Assert.Null(resultado.Cuadre.TotalReporte);
    }
}
