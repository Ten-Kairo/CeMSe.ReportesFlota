using CeMSe.ReportesFlota.Dominio.Incidencias;
using CeMSe.ReportesFlota.Dominio.Turnos;

namespace CeMSe.ReportesFlota.Dominio.Pruebas;

public class ProcesadorIncidenciasPruebas
{
    private static readonly Turno TurnoMatutino = new(new DateOnly(2026, 10, 12), Turno.Matutino);
    private static int _fila = 1;

    private static FilaLertek Lertek(string infraccion, string inicio, string agrupacion = "3928 MEX") =>
        new(++_fila, "1.1", agrupacion, infraccion, inicio, "1.000000");

    private static FilaGorila Gorila(string tipo, string tiempo, string matricula = "ICONN-3928", string etiqueta = "-") =>
        new(++_fila, tipo, matricula, tiempo, etiqueta);

    [Fact]
    public void Normaliza_tipos_y_descarta_los_no_validos()
    {
        var lertek = new[]
        {
            Lertek("Giro: peligroso", "12/10/2026 08:00:00"),
            Lertek("Frenado: brusco", "12/10/2026 08:10:00"),
            Lertek("Conducción brusca", "12/10/2026 08:20:00"),
        };
        var gorila = new[]
        {
            Gorila("Desaceleración rápida", "12/10/2026 09:00:00"),
            Gorila("Cinturón de seguridad no abrochado", "12/10/2026 09:10:00"),
            Gorila("Bostezo", "12/10/2026 09:20:00"),
        };

        var resultado = ProcesadorIncidencias.Procesar(lertek, gorila);

        Assert.Equal(
            [CatalogoIncidencias.GiroBrusco, CatalogoIncidencias.FrenadoBrusco, CatalogoIncidencias.FrenadoBrusco,
             CatalogoIncidencias.NoUsarCinturon],
            resultado.Registros.Select(r => r.Incidencia));
        Assert.Contains(resultado.TiposDescartados, t => t.Tipo == "Conducción brusca" && t.Cantidad == 1);
        Assert.Contains(resultado.TiposDescartados, t => t.Tipo == "Bostezo" && t.Cantidad == 1);
    }

    [Fact]
    public void Duplicado_se_elimina_de_Lertek_sin_comparar_el_tipo()
    {
        // I-D01: Lertek "Exceso" y Gorila "Giro" en la misma unidad y minuto → se borra el de Lertek.
        var lertek = new[] { Lertek("Exceso de velocidad: fuerte", "12/10/2026 08:00:10") };
        var gorila = new[] { Gorila("Giro brusco a la derecha", "12/10/2026 08:00:20") };

        var resultado = ProcesadorIncidencias.Procesar(lertek, gorila);

        var registro = Assert.Single(resultado.Registros);
        Assert.Equal(CatalogoIncidencias.GiroBrusco, registro.Incidencia);
        Assert.Equal(1, resultado.DuplicadosEliminados);
    }

    [Fact]
    public void Cinturon_y_celular_no_cuentan_para_duplicados()
    {
        var lertek = new[] { Lertek("Giro: brusco", "12/10/2026 08:00:10") };
        var gorila = new[] { Gorila("Uso de celular", "12/10/2026 08:00:20") };

        var resultado = ProcesadorIncidencias.Procesar(lertek, gorila);

        Assert.Equal(2, resultado.Registros.Count);
        Assert.Equal(0, resultado.DuplicadosEliminados);
    }

    [Fact]
    public void Los_duplicados_se_buscan_antes_de_quitar_falsas_alarmas()
    {
        // I-D02: la falsa alarma de Gorila elimina el evento de Lertek y luego se elimina ella misma.
        var lertek = new[] { Lertek("Giro: brusco", "12/10/2026 08:00:10") };
        var gorila = new[] { Gorila("Giro brusco a la izquierda", "12/10/2026 08:00:20", etiqueta: "Falsa alarma") };

        var resultado = ProcesadorIncidencias.Procesar(lertek, gorila);

        Assert.Empty(resultado.Registros);
        Assert.Equal(1, resultado.DuplicadosEliminados);
        Assert.Equal(1, resultado.FalsasAlarmasEliminadas);
    }

    [Theory]
    [InlineData("Falsa alarma", 0)]
    [InlineData("falsa alarma ", 0)] // igualdad estilo SQL: sin mayúsculas ni espacios finales
    [InlineData("Falsa alarma,Alarma atendida", 1)] // I-D03: solo la etiqueta exacta
    [InlineData("Alarma invalida", 1)]
    public void Solo_la_etiqueta_exacta_falsa_alarma_se_elimina(string etiqueta, int esperados)
    {
        var gorila = new[] { Gorila("Uso de celular", "12/10/2026 08:00:00", etiqueta: etiqueta) };

        var resultado = ProcesadorIncidencias.Procesar([], gorila);

        Assert.Equal(esperados, resultado.Registros.Count);
    }

    [Fact]
    public void Con_turno_el_redondeo_se_queda_en_el_ultimo_minuto()
    {
        var lertek = new[] { Lertek("Giro: brusco", "12/10/2026 14:59:40") };

        var resultado = ProcesadorIncidencias.Procesar(lertek, [], TurnoMatutino);

        Assert.Equal(new DateTime(2026, 10, 12, 14, 59, 0), Assert.Single(resultado.Registros).FechaHoraEvento);
    }

    [Fact]
    public void Sin_turno_el_redondeo_es_el_del_SQL_original()
    {
        var lertek = new[] { Lertek("Giro: brusco", "12/10/2026 14:59:40") };

        var resultado = ProcesadorIncidencias.Procesar(lertek, []);

        Assert.Equal(new DateTime(2026, 10, 12, 15, 0, 0), Assert.Single(resultado.Registros).FechaHoraEvento);
    }

    [Fact]
    public void Con_turno_se_excluyen_eventos_de_otro_turno()
    {
        var gorila = new[]
        {
            Gorila("Uso de celular", "12/10/2026 10:00:00"),
            Gorila("Uso de celular", "12/10/2026 15:00:05"),
        };

        var resultado = ProcesadorIncidencias.Procesar([], gorila, TurnoMatutino);

        Assert.Single(resultado.Registros);
        Assert.Single(resultado.Advertencias);
    }

    [Fact]
    public void Salida_ordenada_por_unidad_y_fecha()
    {
        var gorila = new[]
        {
            Gorila("Uso de celular", "12/10/2026 10:00:00", matricula: "ICONN-4000"),
            Gorila("Uso de celular", "12/10/2026 09:00:00", matricula: "ICONN-4000"),
            Gorila("Uso de celular", "12/10/2026 11:00:00", matricula: "ICONN-3000"),
        };

        var resultado = ProcesadorIncidencias.Procesar([], gorila);

        Assert.Equal([3000, 4000, 4000], resultado.Registros.Select(r => r.Unidad));
        Assert.True(resultado.Registros[1].FechaHoraEvento < resultado.Registros[2].FechaHoraEvento);
    }

    [Fact]
    public void Cuadre_de_Lertek_con_la_fila_total()
    {
        var lertek = new[]
        {
            Lertek("Giro: brusco", "12/10/2026 08:00:00"),
            new FilaLertek(99, "-----", "Total", "-----", "-----", "1.000000"),
        };

        var resultado = ProcesadorIncidencias.Procesar(lertek, []);

        Assert.True(resultado.CuadreLertek.Cuadra);
    }
}
