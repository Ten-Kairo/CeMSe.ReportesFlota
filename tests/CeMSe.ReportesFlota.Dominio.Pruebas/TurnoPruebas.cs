using CeMSe.ReportesFlota.Dominio.Turnos;

namespace CeMSe.ReportesFlota.Dominio.Pruebas;

public class TurnoPruebas
{
    [Theory]
    [InlineData("2026-10-13 07:00:00", "2026-10-13", 1)]
    [InlineData("2026-10-13 14:59:59", "2026-10-13", 1)]
    [InlineData("2026-10-13 15:00:00", "2026-10-13", 2)]
    [InlineData("2026-10-13 22:59:59", "2026-10-13", 2)]
    [InlineData("2026-10-13 23:00:00", "2026-10-13", 3)]
    [InlineData("2026-10-14 06:59:59", "2026-10-13", 3)] // turno de noche: fecha del día en que empieza (D-T01)
    [InlineData("2026-10-14 00:00:00", "2026-10-13", 3)]
    public void DeMomento_asigna_turno_y_fecha_operativa(string momento, string fechaOperativa, int numero)
    {
        var turno = Turno.DeMomento(DateTime.Parse(momento, System.Globalization.CultureInfo.InvariantCulture));

        Assert.Equal(DateOnly.Parse(fechaOperativa, System.Globalization.CultureInfo.InvariantCulture), turno.FechaOperativa);
        Assert.Equal(numero, turno.Numero);
    }

    [Fact]
    public void DesdeIntervalo_reconoce_el_turno_de_noche_del_ejemplo()
    {
        var turno = Turno.DesdeIntervalo(new DateTime(2026, 10, 13, 23, 0, 0), new DateTime(2026, 10, 14, 6, 59, 59));

        Assert.Equal(new Turno(new DateOnly(2026, 10, 13), Turno.Nocturno), turno);
    }

    [Fact]
    public void DesdeIntervalo_rechaza_un_intervalo_que_no_es_turno()
    {
        var mensual = Turno.DesdeIntervalo(new DateTime(2026, 10, 1), new DateTime(2026, 10, 31, 23, 59, 59));

        Assert.Null(mensual);
    }

    [Fact]
    public void Limites_del_turno_vespertino()
    {
        var turno = new Turno(new DateOnly(2026, 10, 13), Turno.Vespertino);

        Assert.Equal(new DateTime(2026, 10, 13, 15, 0, 0), turno.Inicio);
        Assert.Equal(new DateTime(2026, 10, 13, 22, 59, 59), turno.UltimoSegundo);
        Assert.Equal(new DateTime(2026, 10, 13, 22, 59, 0), turno.UltimoMinuto);
        Assert.True(turno.Contiene(new DateTime(2026, 10, 13, 22, 59, 59)));
        Assert.False(turno.Contiene(new DateTime(2026, 10, 13, 23, 0, 0)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    public void Numero_de_turno_fuera_de_rango_se_rechaza(int numero) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new Turno(new DateOnly(2026, 10, 13), numero));

    [Fact]
    public void Nombre_de_salida_sigue_la_convencion()
    {
        var turno = new Turno(new DateOnly(2026, 10, 13), Turno.Nocturno);

        Assert.Equal("Viajes T3 2026-10-13 2300.xlsx", NombreArchivoSalida.DeDatos("Viajes", turno));
        Assert.Equal("Incidencias T3 2026-10-13 2300 control.xlsx", NombreArchivoSalida.DeControl("Incidencias", turno));
        Assert.Equal("Viajes T1 2026-10-13 0700.xlsx",
            NombreArchivoSalida.DeDatos("Viajes", new Turno(new DateOnly(2026, 10, 13), Turno.Matutino)));
    }
}
