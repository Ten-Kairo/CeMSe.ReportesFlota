using CeMSe.ReportesFlota.Aplicacion.Control;
using CeMSe.ReportesFlota.Aplicacion.Procesos;
using CeMSe.ReportesFlota.Aplicacion.Puertos;
using CeMSe.ReportesFlota.Dominio.Incidencias;
using CeMSe.ReportesFlota.Dominio.Viajes;

namespace CeMSe.ReportesFlota.Aplicacion.Pruebas;

public class ProcesarTurnoViajesPruebas
{
    private static readonly DateTime DespuesDelTurno = new(2026, 10, 14, 7, 5, 0);
    private const string Carpeta = @"C:\salida";

    private static readonly MetadatosReporte TurnoNoche =
        new("Viajes (Grupo)", "Nacional", new DateTime(2026, 10, 13, 23, 0, 0), new DateTime(2026, 10, 14, 6, 59, 59));

    private static readonly FilaReporteViajes[] Filas =
    [
        new(3, "1.1", "3132 REY CDC", "14/10/2026 06:17:43", "MByL Reynosa 1", "14/10/2026 06:34:05", "103 MOSCU",
            "0:16:22", "3.8892739999999999"),
        new(4, "-----", "Total", "-----", "-----", "-----", "-----", "0:16:22", "3.8892739999999999"),
    ];

    [Fact]
    public void Turno_valido_genera_salida_y_control_con_la_convencion_de_nombre()
    {
        var dobles = new Dobles(TurnoNoche, DespuesDelTurno);

        var resultado = dobles.Caso().Ejecutar(new SolicitudProcesoViajes("entrada.xlsx", Carpeta, false));

        Assert.True(resultado.Exitoso, string.Join(" | ", resultado.ErroresBloqueantes));
        Assert.Equal(Path.Combine(Carpeta, "Viajes T3 2026-10-13 2300.xlsx"), resultado.RutaSalida);
        Assert.Equal(Path.Combine(Carpeta, "Viajes T3 2026-10-13 2300 control.xlsx"), resultado.RutaControl);
        Assert.Single(dobles.Salida.Registros!);
        Assert.Contains(dobles.Control.Resumen!.Resumen, l => l.Concepto == "¿Cuadra el kilometraje?" && l.Valor == "Sí");
        Assert.Empty(resultado.Avisos);
    }

    [Fact]
    public void Intervalo_que_no_es_turno_bloquea()
    {
        var mensual = TurnoNoche with { ComienzoIntervalo = new DateTime(2026, 10, 1), FinIntervalo = new DateTime(2026, 10, 31, 23, 59, 59) };
        var dobles = new Dobles(mensual, DespuesDelTurno);

        var resultado = dobles.Caso().Ejecutar(new SolicitudProcesoViajes("entrada.xlsx", Carpeta, false));

        Assert.False(resultado.Exitoso);
        Assert.Contains("no corresponde a un turno", Assert.Single(resultado.ErroresBloqueantes));
        Assert.Null(dobles.Salida.Registros);
    }

    [Fact]
    public void Turno_que_no_ha_terminado_bloquea()
    {
        var dobles = new Dobles(TurnoNoche, new DateTime(2026, 10, 14, 6, 30, 0));

        var resultado = dobles.Caso().Ejecutar(new SolicitudProcesoViajes("entrada.xlsx", Carpeta, false));

        Assert.False(resultado.Exitoso);
        Assert.Contains("todavía no termina", Assert.Single(resultado.ErroresBloqueantes));
    }

    [Fact]
    public void Salida_existente_bloquea_salvo_que_se_confirme_el_reemplazo()
    {
        var dobles = new Dobles(TurnoNoche, DespuesDelTurno, existentes: [Path.Combine(Carpeta, "Viajes T3 2026-10-13 2300.xlsx")]);

        var sinConfirmar = dobles.Caso().Ejecutar(new SolicitudProcesoViajes("entrada.xlsx", Carpeta, false));
        var confirmado = dobles.Caso().Ejecutar(new SolicitudProcesoViajes("entrada.xlsx", Carpeta, true));

        Assert.False(sinConfirmar.Exitoso);
        Assert.Contains("Ya existe", Assert.Single(sinConfirmar.ErroresBloqueantes));
        Assert.True(confirmado.Exitoso);
    }

    [Fact]
    public void Carpeta_de_salida_sin_permiso_bloquea_antes_de_leer_el_reporte()
    {
        var dobles = new Dobles(TurnoNoche, DespuesDelTurno) { ProblemaCarpeta = "No se puede escribir en la carpeta." };

        var resultado = dobles.Caso().Ejecutar(new SolicitudProcesoViajes("entrada.xlsx", Carpeta, false));

        Assert.False(resultado.Exitoso);
        Assert.Equal("No se puede escribir en la carpeta.", Assert.Single(resultado.ErroresBloqueantes));
        Assert.False(dobles.Leido);
        Assert.Null(dobles.Salida.Registros);
    }

    [Fact]
    public void Archivo_ilegible_se_informa_sin_excepcion()
    {
        var dobles = new Dobles(TurnoNoche, DespuesDelTurno) { ErrorLectura = "No se encontró el archivo \"x.xlsx\"." };

        var resultado = dobles.Caso().Ejecutar(new SolicitudProcesoViajes("x.xlsx", Carpeta, false));

        Assert.False(resultado.Exitoso);
        Assert.Equal("No se encontró el archivo \"x.xlsx\".", Assert.Single(resultado.ErroresBloqueantes));
    }

    [Fact]
    public void Un_turno_ya_procesado_pide_confirmar_y_la_repeticion_queda_marcada()
    {
        var dobles = new Dobles(TurnoNoche, DespuesDelTurno);
        Assert.True(dobles.Caso().Ejecutar(new SolicitudProcesoViajes("primera.xlsx", Carpeta, false)).Exitoso);
        var anotado = Assert.Single(dobles.Indice.Turnos);
        Assert.Equal("T3 2026-10-13", anotado.Turno);
        Assert.Equal("Nacional", anotado.Grupo);

        var sinConfirmar = dobles.Caso().Ejecutar(new SolicitudProcesoViajes("otra.xlsx", Carpeta, true));
        Assert.False(sinConfirmar.Exitoso);
        Assert.True(sinConfirmar.RequiereConfirmacion);
        Assert.Contains("ya se procesó", Assert.Single(sinConfirmar.ErroresBloqueantes), StringComparison.Ordinal);

        var confirmado = dobles.Caso().Ejecutar(new SolicitudProcesoViajes("otra.xlsx", Carpeta, true, ConfirmarRepetido: true));
        Assert.True(confirmado.Exitoso);
        Assert.True(confirmado.Repetido);
        Assert.Equal(2, dobles.Indice.Turnos.Count);
    }

    [Fact]
    public void El_mismo_reporte_se_detecta_aunque_sea_de_otro_turno_por_su_huella()
    {
        var dobles = new Dobles(TurnoNoche, DespuesDelTurno);
        dobles.Indice.Turnos.Add(new TurnoRegistrado(
            "Viajes", new DateTime(2026, 10, 13, 7, 0, 0), "T1 2026-10-13", null, "reporte.xlsx", "otro", DespuesDelTurno, "x.xlsx"));

        var resultado = dobles.Caso().Ejecutar(new SolicitudProcesoViajes("reporte.xlsx", Carpeta, false));

        Assert.True(resultado.RequiereConfirmacion);
    }

    [Fact]
    public void Si_el_indice_no_esta_disponible_el_turno_se_procesa_con_un_aviso()
    {
        var dobles = new Dobles(TurnoNoche, DespuesDelTurno);
        dobles.Indice.FallaAlEscribir = true;

        var resultado = dobles.Caso().Ejecutar(new SolicitudProcesoViajes("entrada.xlsx", Carpeta, false));

        Assert.True(resultado.Exitoso);
        Assert.Contains(resultado.Avisos, a => a.Contains("índice", StringComparison.Ordinal));
    }

    [Fact]
    public void El_operador_no_procesa_un_turno_anterior_al_recien_terminado()
    {
        var unDiaDespues = DespuesDelTurno.AddDays(1);
        var dobles = new Dobles(TurnoNoche, unDiaDespues) { Nivel = CeMSe.ReportesFlota.Dominio.Seguridad.NivelAcceso.Operador };

        var resultado = dobles.Caso().Ejecutar(new SolicitudProcesoViajes("entrada.xlsx", Carpeta, false));

        Assert.False(resultado.Exitoso);
        Assert.Contains("Auditor o Administrador", Assert.Single(resultado.ErroresBloqueantes), StringComparison.Ordinal);
        Assert.Null(dobles.Salida.Registros);

        var conAuditor = new Dobles(TurnoNoche, unDiaDespues) { Nivel = CeMSe.ReportesFlota.Dominio.Seguridad.NivelAcceso.Auditor };
        Assert.True(conAuditor.Caso().Ejecutar(new SolicitudProcesoViajes("entrada.xlsx", Carpeta, false)).Exitoso);
    }

    [Fact]
    public void El_domingo_en_la_noche_el_operador_procesa_el_dia_completo_en_una_sola_salida()
    {
        // Reporte del sábado 28 a las 23:00 al domingo 29 a las 22:59:59, procesado el domingo a las 23:10.
        var domingo = new MetadatosReporte("Viajes (Grupo)", "Nacional",
            new DateTime(2026, 11, 28, 23, 0, 0), new DateTime(2026, 11, 29, 22, 59, 59));
        FilaReporteViajes[] filas =
        [
            new(3, "1.1", "3132 REY CDC", "29/11/2026 10:17:43", "MByL Reynosa 1", "29/11/2026 10:34:05", "103 MOSCU", "0:16:22", "3.5"),
            new(4, "-----", "Total", "-----", "-----", "-----", "-----", "0:16:22", "3.5"),
        ];
        var dobles = new Dobles(domingo, new DateTime(2026, 11, 29, 23, 10, 0), filas: filas)
        {
            Nivel = CeMSe.ReportesFlota.Dominio.Seguridad.NivelAcceso.Operador,
        };

        var resultado = dobles.Caso().Ejecutar(new SolicitudProcesoViajes("domingo.xlsx", Carpeta, false));

        Assert.True(resultado.Exitoso, string.Join(" | ", resultado.ErroresBloqueantes));
        Assert.Equal(Path.Combine(Carpeta, "Viajes T3-T2 2026-11-28 2300.xlsx"), resultado.RutaSalida);
        Assert.Empty(resultado.Avisos); // el viaje de las 10:17 cae dentro del bloque
        Assert.Equal(["T3 2026-11-28", "T1 2026-11-29", "T2 2026-11-29"], dobles.Indice.Turnos.Select(t => t.Turno));
        Assert.All(dobles.Indice.Turnos, t => Assert.Equal(resultado.RutaSalida, t.ArchivoSalida));
    }

    private sealed class Dobles(MetadatosReporte metadatos, DateTime ahora, string[]? existentes = null, FilaReporteViajes[]? filas = null)
        : ILectorReporteViajes, IReloj, ISistemaArchivos
    {
        public string? ErrorLectura { get; init; }

        public string? ProblemaCarpeta { get; init; }

        public bool Leido { get; private set; }

        public string? ProblemaParaEscribir(string carpeta) => ProblemaCarpeta;

        public EscritorFalso Salida { get; } = new();

        public EscritorControlFalso Control { get; } = new();

        public DateTime Ahora => ahora;

        public Seguridad.IndiceEnMemoria Indice { get; } = new();

        public CeMSe.ReportesFlota.Dominio.Seguridad.NivelAcceso Nivel { get; init; } = CeMSe.ReportesFlota.Dominio.Seguridad.NivelAcceso.Administrador;

        public ProcesarTurnoViajes Caso() => new(this, Salida, Control, this, this, Indice.Historial(Seguridad.IndiceEnMemoria.SesionDe(Nivel)));

        public ReporteViajes Leer(string ruta)
        {
            Leido = true;
            return ErrorLectura is null
                ? new ReporteViajes(metadatos, filas ?? Filas)
                : throw new ArchivoEntradaInvalidoException(ErrorLectura);
        }

        public bool Existe(string ruta) => existentes?.Contains(ruta) == true;
    }

    internal sealed class EscritorFalso : IEscritorSalidaViajes, IEscritorSalidaIncidencias
    {
        public IReadOnlyList<RegistroViaje>? Registros { get; private set; }

        public IReadOnlyList<RegistroIncidencia>? Incidencias { get; private set; }

        public void Escribir(string ruta, IReadOnlyList<RegistroViaje> registros) => Registros = registros;

        public void Escribir(string ruta, IReadOnlyList<RegistroIncidencia> registros) => Incidencias = registros;
    }

    internal sealed class EscritorControlFalso : IEscritorArchivoControl
    {
        public ResumenControl? Resumen { get; private set; }

        public void Escribir(string ruta, ResumenControl resumen) => Resumen = resumen;
    }
}
