using CeMSe.ReportesFlota.Aplicacion.Procesos;
using CeMSe.ReportesFlota.Aplicacion.Pruebas.Seguridad;
using CeMSe.ReportesFlota.Dominio.Seguridad;
using CeMSe.ReportesFlota.Dominio.Turnos;

namespace CeMSe.ReportesFlota.Aplicacion.Pruebas;

/// <summary>Cada sección del calendario es un turno de trabajo, que ejecuta los datos del turno anterior.</summary>
public class CalendarioTurnosPruebas
{
    private sealed class Reloj(DateTime ahora) : Puertos.IReloj
    {
        public DateTime Ahora => ahora;
    }

    /// <summary>Registro de los datos del turno (fecha, número) ya procesados.</summary>
    private static TurnoRegistrado Procesado(DateOnly fecha, int numero, string proceso = "Viajes")
    {
        var turno = new Turno(fecha, numero);
        return new TurnoRegistrado(proceso, turno.Inicio, turno.ToString(), null, "h", "oper", turno.FinExclusivo.AddMinutes(10), "x.xlsx");
    }

    private static IReadOnlyList<DiaCalendario> Mes(IndiceEnMemoria indice, DateTime ahora, int mes = 11) =>
        new CalendarioTurnos(indice, IndiceEnMemoria.SesionDe(NivelAcceso.Operador), new Reloj(ahora)).Mes("Viajes", 2026, mes).Valor!;

    [Fact]
    public void A_las_20_horas_el_T1_que_ejecuto_el_T3_de_ayer_esta_en_verde_el_T2_en_amarillo_y_el_T3_en_gris()
    {
        var indice = new IndiceEnMemoria();
        indice.Turnos.Add(Procesado(new DateOnly(2026, 12, 4), Turno.Nocturno)); // datos de 23:00 del 4 a 06:59 del 5

        var dias = Mes(indice, new DateTime(2026, 12, 5, 20, 0, 0), 12);

        Assert.Equal([EstadoTurno.Procesado, EstadoTurno.PorEjecutar, EstadoTurno.PorOcurrir], dias[4].Turnos.Select(t => t.Estado));
        Assert.Equal(new Turno(new DateOnly(2026, 12, 4), Turno.Nocturno), dias[4].Turnos[0].Datos);
        Assert.Equal(EstadoDia.EnCurso, dias[4].Estado);
    }

    [Fact]
    public void Marca_completo_incompleto_en_curso_y_sin_registro()
    {
        var indice = new IndiceEnMemoria();
        indice.Turnos.AddRange([Procesado(new(2026, 11, 9), 3), Procesado(new(2026, 11, 10), 1), Procesado(new(2026, 11, 10), 2)]); // día 10 completo
        indice.Turnos.AddRange([Procesado(new(2026, 11, 10), 3), Procesado(new(2026, 11, 11), 2), Procesado(new(2026, 11, 11), 3)]); // día 11: el T2 no ejecutó el T1
        indice.Turnos.Add(Procesado(new(2026, 11, 11), 1, "Incidencias")); // otro proceso: no cuenta

        var resultado = new CalendarioTurnos(indice, IndiceEnMemoria.SesionDe(NivelAcceso.Auditor),
            new Reloj(new DateTime(2026, 11, 12, 16, 0, 0))).Mes("Viajes", 2026, 11);

        Assert.True(resultado.Exitoso);
        var dias = resultado.Valor!;
        Assert.Equal(30, dias.Count);
        Assert.Equal(EstadoDia.SinRegistro, dias[8].Estado); // día 9: datos anteriores al primero procesado
        Assert.Equal(EstadoTurno.SinRegistro, dias[8].Turnos[0].Estado);
        Assert.Equal(EstadoDia.Completo, dias[9].Estado);
        Assert.Equal(EstadoDia.Incompleto, dias[10].Estado);
        Assert.Equal(EstadoTurno.Faltante, dias[10].Turnos[1].Estado);
        Assert.Equal(EstadoDia.EnCurso, dias[11].Estado);
        Assert.Equal([EstadoTurno.Procesado, EstadoTurno.PorEjecutar, EstadoTurno.PorOcurrir], dias[11].Turnos.Select(t => t.Estado));
        Assert.All(dias[20].Turnos, t => Assert.Equal(EstadoTurno.PorOcurrir, t.Estado));
        Assert.Equal(EstadoDia.SinRegistro, dias[20].Estado);
        Assert.Equal("oper", dias[9].Turnos[0].Registro!.Usuario);
    }

    [Fact]
    public void El_turno_que_termino_sin_ejecutar_falta_y_el_actual_esta_por_ejecutar()
    {
        var indice = new IndiceEnMemoria();
        indice.Turnos.Add(Procesado(new(2026, 11, 10), 1));

        var dias = Mes(indice, new DateTime(2026, 11, 11, 8, 0, 0)); // miércoles 11, durante el T1

        // Día 10: el T1 ejecuta datos previos al primero (sin registro), el T2 ejecutó el T1 y el T3 no ejecutó el T2.
        Assert.Equal([EstadoTurno.SinRegistro, EstadoTurno.Procesado, EstadoTurno.Faltante], dias[9].Turnos.Select(t => t.Estado));
        Assert.Equal([EstadoTurno.PorEjecutar, EstadoTurno.PorOcurrir, EstadoTurno.PorOcurrir], dias[10].Turnos.Select(t => t.Estado));
        Assert.Equal(EstadoDia.Incompleto, dias[9].Estado);
    }

    [Fact]
    public void Sin_turnos_procesados_el_turno_actual_esta_por_ejecutar()
    {
        var dias = Mes(new IndiceEnMemoria(), new DateTime(2026, 11, 11, 16, 0, 0));

        Assert.Equal([EstadoTurno.SinRegistro, EstadoTurno.PorEjecutar, EstadoTurno.PorOcurrir], dias[10].Turnos.Select(t => t.Estado));
        Assert.Equal(EstadoDia.EnCurso, dias[10].Estado);
    }

    [Fact]
    public void El_bloque_dominical_deja_completos_el_sabado_y_el_domingo()
    {
        var indice = new IndiceEnMemoria();
        var bloque = new BloqueDominical(new DateOnly(2026, 11, 29));
        indice.Turnos.AddRange(bloque.Turnos.Select(t => Procesado(t.FechaOperativa, t.Numero)));
        indice.Turnos.AddRange([Procesado(new(2026, 11, 27), 3), Procesado(new(2026, 11, 28), 1), Procesado(new(2026, 11, 28), 2)]);

        var dias = Mes(indice, new DateTime(2026, 11, 30, 8, 0, 0));

        Assert.Equal(EstadoDia.Completo, dias[27].Estado); // sábado 28
        Assert.Equal(EstadoDia.Completo, dias[28].Estado); // domingo 29
    }

    [Fact]
    public void El_domingo_de_dia_los_datos_esperan_al_T3_y_en_la_noche_estan_por_ejecutar()
    {
        var indice = new IndiceEnMemoria();
        indice.Turnos.Add(Procesado(new(2026, 11, 28), 1));

        var mediodia = Mes(indice, new DateTime(2026, 11, 29, 12, 0, 0));
        Assert.Equal([EstadoTurno.EnCurso, EstadoTurno.PorOcurrir, EstadoTurno.PorOcurrir], mediodia[28].Turnos.Select(t => t.Estado));
        Assert.Equal(EstadoTurno.Faltante, mediodia[27].Turnos[2].Estado); // sábado: el T3 no ejecutó el T2

        var noche = Mes(indice, new DateTime(2026, 11, 29, 23, 30, 0));
        Assert.All(noche[28].Turnos, t => Assert.Equal(EstadoTurno.PorEjecutar, t.Estado));
    }

    private static TurnoRegistrado Salud(DateTime cuando, string usuario = "oper") =>
        new(ProcesarSaludEquipo.NombreProceso, cuando.Date, cuando.ToString("yyyy-MM-dd"), null, string.Empty, usuario, cuando, "s.xlsx");

    [Theory]
    [InlineData(9, 59, EstadoTurno.PorOcurrir)]
    [InlineData(10, 0, EstadoTurno.PorEjecutar)]
    [InlineData(16, 59, EstadoTurno.PorEjecutar)]
    [InlineData(17, 0, EstadoTurno.Faltante)]
    public void Salud_de_equipo_va_por_dia_segun_su_horario(int hora, int minuto, EstadoTurno esperado)
    {
        var indice = new IndiceEnMemoria();
        indice.Turnos.Add(Salud(new DateTime(2026, 12, 3, 12, 0, 0)));

        var dias = new CalendarioTurnos(indice, IndiceEnMemoria.SesionDe(NivelAcceso.Operador),
            new Reloj(new DateTime(2026, 12, 5, hora, minuto, 0))).Mes(ProcesarSaludEquipo.NombreProceso, 2026, 12).Valor!;

        Assert.Equal(esperado, Assert.Single(dias[4].Turnos).Estado);
        Assert.Equal(EstadoTurno.Procesado, dias[2].Turnos[0].Estado);
        Assert.Equal(EstadoTurno.Faltante, dias[3].Turnos[0].Estado); // día 4 sin ejecutar
        Assert.Equal(EstadoTurno.SinRegistro, dias[1].Turnos[0].Estado); // antes de la primera ejecución
        Assert.Equal(EstadoTurno.PorOcurrir, dias[5].Turnos[0].Estado);
    }

    [Fact]
    public void Salud_de_equipo_ejecutado_temprano_queda_en_verde_y_muestra_la_ultima_ejecucion()
    {
        var indice = new IndiceEnMemoria();
        indice.Turnos.Add(Salud(new DateTime(2026, 12, 5, 8, 0, 0), "admin")); // adelantado para una junta
        indice.Turnos.Add(Salud(new DateTime(2026, 12, 5, 15, 30, 0), "oper")); // el completo, al final del turno

        var dias = new CalendarioTurnos(indice, IndiceEnMemoria.SesionDe(NivelAcceso.Operador),
            new Reloj(new DateTime(2026, 12, 5, 9, 0, 0))).Mes(ProcesarSaludEquipo.NombreProceso, 2026, 12).Valor!;

        Assert.Equal(EstadoTurno.Procesado, dias[4].Turnos[0].Estado);
        Assert.Equal("oper", dias[4].Turnos[0].Registro!.Usuario);
        Assert.Equal(EstadoDia.Completo, dias[4].Estado);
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
