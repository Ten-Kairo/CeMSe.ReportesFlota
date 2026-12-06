using CeMSe.ReportesFlota.Aplicacion.Procesos;
using CeMSe.ReportesFlota.Aplicacion.Pruebas.Seguridad;
using CeMSe.ReportesFlota.Dominio.Seguridad;
using CeMSe.ReportesFlota.Dominio.Turnos;

namespace CeMSe.ReportesFlota.Aplicacion.Pruebas;

public class CalendarioTurnosPruebas
{
    private sealed class Reloj(DateTime ahora) : Puertos.IReloj
    {
        public DateTime Ahora => ahora;
    }

    private static TurnoRegistrado Procesado(DateOnly fecha, int numero, string proceso = "Viajes")
    {
        var turno = new Turno(fecha, numero);
        return new TurnoRegistrado(proceso, turno.Inicio, turno.ToString(), null, "h", "oper", turno.FinExclusivo.AddMinutes(10), "x.xlsx");
    }

    [Fact]
    public void Marca_completo_incompleto_en_curso_y_sin_registro()
    {
        var indice = new IndiceEnMemoria();
        var dia10 = new DateOnly(2026, 11, 10);
        indice.Turnos.AddRange([Procesado(dia10, 1), Procesado(dia10, 2), Procesado(dia10, 3)]); // completo
        indice.Turnos.AddRange([Procesado(dia10.AddDays(1), 1), Procesado(dia10.AddDays(1), 3)]); // falta el T2
        indice.Turnos.Add(Procesado(dia10.AddDays(1), 1, "Incidencias")); // otro proceso: no cuenta
        var ahora = new DateTime(2026, 11, 12, 16, 0, 0); // día 12, durante el T2
        indice.Turnos.Add(Procesado(new DateOnly(2026, 11, 12), 1));

        var resultado = new CalendarioTurnos(indice, IndiceEnMemoria.SesionDe(NivelAcceso.Auditor), new Reloj(ahora)).Mes("Viajes", 2026, 11);

        Assert.True(resultado.Exitoso);
        var dias = resultado.Valor!;
        Assert.Equal(30, dias.Count);
        Assert.Equal(EstadoDia.SinRegistro, dias[8].Estado);  // día 9, antes del primer turno procesado
        Assert.Equal(EstadoDia.Completo, dias[9].Estado);     // día 10
        Assert.Equal(EstadoDia.Incompleto, dias[10].Estado);  // día 11
        Assert.Equal(EstadoTurno.Faltante, dias[10].Turnos[1].Estado);
        Assert.Equal(EstadoDia.EnCurso, dias[11].Estado);     // día 12: T1 hecho, T2 y T3 sin terminar
        Assert.Equal([EstadoTurno.Procesado, EstadoTurno.EnCurso, EstadoTurno.PorOcurrir], dias[11].Turnos.Select(t => t.Estado));
        Assert.Equal(EstadoTurno.SinRegistro, dias[8].Turnos[0].Estado);
        Assert.Equal(EstadoDia.SinRegistro, dias[20].Estado); // día 21, futuro
        Assert.All(dias[20].Turnos, t => Assert.Equal(EstadoTurno.PorOcurrir, t.Estado));
        Assert.Equal("oper", dias[9].Turnos[0].Registro!.Usuario);
    }

    [Fact]
    public void El_bloque_dominical_deja_completos_el_sabado_T3_y_el_domingo_T1_T2()
    {
        var indice = new IndiceEnMemoria();
        var bloque = new BloqueDominical(new DateOnly(2026, 11, 29));
        indice.Turnos.AddRange(bloque.Turnos.Select(t => Procesado(t.FechaOperativa, t.Numero)));
        indice.Turnos.AddRange([Procesado(new DateOnly(2026, 11, 28), 1), Procesado(new DateOnly(2026, 11, 28), 2)]);
        indice.Turnos.Add(Procesado(new DateOnly(2026, 11, 29), 3));

        var dias = new CalendarioTurnos(indice, IndiceEnMemoria.SesionDe(NivelAcceso.Administrador),
            new Reloj(new DateTime(2026, 11, 30, 8, 0, 0))).Mes("Viajes", 2026, 11).Valor!;

        Assert.Equal(EstadoDia.Completo, dias[27].Estado); // sábado 28
        Assert.Equal(EstadoDia.Completo, dias[28].Estado); // domingo 29
    }

    [Fact]
    public void El_turno_que_acaba_de_terminar_esta_por_ejecutar_y_los_anteriores_sin_procesar_faltan()
    {
        var indice = new IndiceEnMemoria();
        var dia = new DateOnly(2026, 11, 10);
        indice.Turnos.Add(Procesado(dia, 1));
        var ahora = new DateTime(2026, 11, 11, 8, 0, 0); // miércoles 11, durante el T1: se procesa el T3 del día 10

        var dias = new CalendarioTurnos(indice, IndiceEnMemoria.SesionDe(NivelAcceso.Operador), new Reloj(ahora)).Mes("Viajes", 2026, 11).Valor!;

        Assert.Equal(
            [EstadoTurno.Procesado, EstadoTurno.Faltante, EstadoTurno.PorEjecutar],
            dias[9].Turnos.Select(t => t.Estado)); // T1 hecho, T2 se debió procesar en el T3 (rojo), T3 se procesa ahora (amarillo)
        Assert.Equal([EstadoTurno.EnCurso, EstadoTurno.PorOcurrir, EstadoTurno.PorOcurrir], dias[10].Turnos.Select(t => t.Estado));
        Assert.Equal(EstadoDia.Incompleto, dias[9].Estado);
    }

    [Fact]
    public void Sin_turnos_procesados_el_que_acaba_de_terminar_tambien_esta_por_ejecutar()
    {
        var dias = new CalendarioTurnos(new IndiceEnMemoria(), IndiceEnMemoria.SesionDe(NivelAcceso.Operador),
            new Reloj(new DateTime(2026, 11, 11, 16, 0, 0))).Mes("Viajes", 2026, 11).Valor!;

        Assert.Equal([EstadoTurno.PorEjecutar, EstadoTurno.EnCurso, EstadoTurno.PorOcurrir], dias[10].Turnos.Select(t => t.Estado));
        Assert.Equal(EstadoTurno.SinRegistro, dias[9].Turnos[2].Estado); // antes del primer turno procesado no se exige
        Assert.Equal(EstadoDia.EnCurso, dias[10].Estado);
    }

    [Fact]
    public void El_domingo_en_la_noche_el_bloque_del_fin_de_semana_esta_por_ejecutar()
    {
        var indice = new IndiceEnMemoria();
        indice.Turnos.Add(Procesado(new DateOnly(2026, 11, 28), 1));
        var ahora = new DateTime(2026, 11, 29, 23, 30, 0); // T3 del domingo 29

        var dias = new CalendarioTurnos(indice, IndiceEnMemoria.SesionDe(NivelAcceso.Operador), new Reloj(ahora)).Mes("Viajes", 2026, 11).Valor!;

        Assert.Equal(EstadoTurno.Faltante, dias[27].Turnos[1].Estado);    // sábado T2: ya pasó su turno
        Assert.Equal(EstadoTurno.PorEjecutar, dias[27].Turnos[2].Estado); // sábado T3
        Assert.Equal([EstadoTurno.PorEjecutar, EstadoTurno.PorEjecutar, EstadoTurno.EnCurso], dias[28].Turnos.Select(t => t.Estado));
    }

    [Theory]
    [InlineData(NivelAcceso.Operador)]
    [InlineData(NivelAcceso.Auditor)]
    [InlineData(NivelAcceso.Administrador)]
    public void Cualquier_nivel_ve_el_calendario(NivelAcceso nivel)
    {
        var resultado = new CalendarioTurnos(new IndiceEnMemoria(), IndiceEnMemoria.SesionDe(nivel),
            new Reloj(DateTime.Now)).Mes("Viajes", 2026, 11);

        Assert.True(resultado.Exitoso);
    }

    [Fact]
    public void Sin_sesion_no_se_ve_el_calendario()
    {
        var resultado = new CalendarioTurnos(new IndiceEnMemoria(), new global::CeMSe.ReportesFlota.Aplicacion.Seguridad.ContextoSesion(), new Reloj(DateTime.Now)).Mes("Viajes", 2026, 11);

        Assert.False(resultado.Exitoso);
    }
}
