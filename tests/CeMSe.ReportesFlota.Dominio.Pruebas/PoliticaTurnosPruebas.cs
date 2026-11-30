using CeMSe.ReportesFlota.Dominio.Seguridad;
using CeMSe.ReportesFlota.Dominio.Turnos;

namespace CeMSe.ReportesFlota.Dominio.Pruebas;

public class PoliticaTurnosPruebas
{
    // 2026-11-29 es domingo; 2026-11-28, sábado.
    private static readonly DateOnly Sabado = new(2026, 11, 28);
    private static readonly DateOnly Domingo = new(2026, 11, 29);
    private static readonly DateOnly Martes = new(2026, 11, 24);

    [Fact]
    public void El_turno_anterior_de_un_T1_es_el_T3_del_dia_previo()
    {
        Assert.Equal(new Turno(Martes.AddDays(-1), Turno.Nocturno), new Turno(Martes, Turno.Matutino).Anterior());
        Assert.Equal(new Turno(Martes, Turno.Matutino), new Turno(Martes, Turno.Vespertino).Anterior());
    }

    [Fact]
    public void El_operador_solo_procesa_el_turno_recien_terminado()
    {
        var ahora = Martes.ToDateTime(new TimeOnly(15, 30)); // durante el T2
        Assert.Null(PoliticaTurnos.MotivoParaNoProcesar(NivelAcceso.Operador, new Turno(Martes, Turno.Matutino), ahora));

        var motivo = PoliticaTurnos.MotivoParaNoProcesar(NivelAcceso.Operador, new Turno(Martes.AddDays(-1), Turno.Vespertino), ahora);
        Assert.Contains("Solo puedes procesar el turno que acaba de terminar (T1 2026-11-24)", motivo, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(NivelAcceso.Auditor)]
    [InlineData(NivelAcceso.Administrador)]
    public void Auditor_y_administrador_procesan_turnos_anteriores(NivelAcceso nivel)
    {
        var ahora = Martes.ToDateTime(new TimeOnly(15, 30));
        Assert.Null(PoliticaTurnos.MotivoParaNoProcesar(nivel, new Turno(Martes.AddDays(-5), Turno.Nocturno), ahora));
        Assert.Null(PoliticaTurnos.MotivoParaNoProcesar(nivel, new BloqueDominical(Domingo.AddDays(-7)), ahora));
    }

    [Theory]
    [InlineData(23, 0)]   // domingo 23:00
    [InlineData(23, 59)]
    [InlineData(6, 59)]   // lunes 06:59, todavía el T3 del domingo
    public void Domingo_en_la_noche_cualquier_nivel_procesa_el_bloque_y_sus_tres_turnos(int hora, int minuto)
    {
        var ahora = (hora >= 23 ? Domingo : Domingo.AddDays(1)).ToDateTime(new TimeOnly(hora, minuto));
        foreach (IPeriodo periodo in new IPeriodo[]
                 {
                     new BloqueDominical(Domingo),
                     new Turno(Sabado, Turno.Nocturno),
                     new Turno(Domingo, Turno.Matutino),
                     new Turno(Domingo, Turno.Vespertino),
                 })
        {
            Assert.Null(PoliticaTurnos.MotivoParaNoProcesar(NivelAcceso.Operador, periodo, ahora));
        }

        Assert.NotNull(PoliticaTurnos.MotivoParaNoProcesar(NivelAcceso.Operador, new Turno(Sabado, Turno.Vespertino), ahora));
    }

    [Fact]
    public void Fuera_del_domingo_en_la_noche_el_operador_no_procesa_el_bloque()
    {
        var lunes = Domingo.AddDays(1).ToDateTime(new TimeOnly(7, 30)); // ya en el T1 del lunes

        var motivo = PoliticaTurnos.MotivoParaNoProcesar(NivelAcceso.Operador, new BloqueDominical(Domingo), lunes);

        Assert.Contains("solo se puede procesar el domingo en la noche", motivo, StringComparison.Ordinal);
        Assert.Null(PoliticaTurnos.MotivoParaNoProcesar(NivelAcceso.Operador, new Turno(Domingo, Turno.Nocturno), lunes));
    }

    [Fact]
    public void El_bloque_dominical_va_del_sabado_23_00_al_domingo_22_59_59()
    {
        var bloque = BloqueDominical.DesdeIntervalo(Sabado.ToDateTime(new TimeOnly(23, 0)), Domingo.ToDateTime(new TimeOnly(22, 59, 59)));

        Assert.NotNull(bloque);
        Assert.Equal(Domingo, bloque!.Domingo);
        Assert.Equal(3, bloque.Turnos.Count);
        Assert.Equal("Viajes T3-T2 2026-11-28 2300.xlsx", NombreArchivoSalida.DeDatos("Viajes", bloque));
        Assert.Null(BloqueDominical.DesdeIntervalo(Martes.ToDateTime(new TimeOnly(23, 0)), Martes.AddDays(1).ToDateTime(new TimeOnly(22, 59, 59))));
        Assert.Throws<ArgumentException>(() => new BloqueDominical(Sabado));
    }
}
