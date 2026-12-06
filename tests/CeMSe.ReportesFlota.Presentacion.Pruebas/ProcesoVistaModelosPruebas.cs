using CeMSe.ReportesFlota.Aplicacion.Auditoria;
using CeMSe.ReportesFlota.Aplicacion.Control;
using CeMSe.ReportesFlota.Aplicacion.Procesos;
using CeMSe.ReportesFlota.Aplicacion.Pruebas.Seguridad;
using CeMSe.ReportesFlota.Aplicacion.Puertos;
using CeMSe.ReportesFlota.Dominio.Incidencias;
using CeMSe.ReportesFlota.Dominio.Seguridad;
using CeMSe.ReportesFlota.Dominio.Viajes;
using CeMSe.ReportesFlota.Presentacion.Navegacion;
using CeMSe.ReportesFlota.Presentacion.VistaModelos;

namespace CeMSe.ReportesFlota.Presentacion.Pruebas;

public class ProcesoVistaModelosPruebas
{
    private const string Carpeta = @"C:\SharePoint\Salidas";

    private static readonly MetadatosReporte TurnoNoche =
        new("Viajes (Grupo)", "Nacional", new DateTime(2026, 10, 13, 23, 0, 0), new DateTime(2026, 10, 14, 6, 59, 59));

    private static readonly FilaReporteViajes[] Filas =
    [
        new(3, "1.1", "3132 REY CDC", "14/10/2026 06:17:43", "MByL Reynosa 1", "14/10/2026 06:34:05", "103 MOSCU",
            "0:16:22", "3.8892739999999999"),
        new(4, "-----", "Total", "-----", "-----", "-----", "-----", "0:16:22", "3.8892739999999999"),
    ];

    [Fact]
    public async Task Viajes_procesa_el_turno_muestra_el_resultado_y_lo_registra_en_la_auditoria()
    {
        var (vm, escenario, dobles) = Viajes();
        dobles.Dialogos.Archivos.Enqueue(@"C:\Descargas\Nacional_Viajes.xlsx");
        vm.ElegirReporteCommand.Execute(null);
        vm.ElegirCarpetaSalidaCommand.Execute(null);

        await vm.ProcesarCommand.ExecuteAsync(null);

        Assert.False(vm.HayErrores, vm.Errores);
        Assert.Contains("Viajes T3 2026-10-13 2300.xlsx", vm.Resultado, StringComparison.Ordinal);
        Assert.Empty(vm.Avisos);
        Assert.False(vm.Procesando);
        var evento = Assert.Single(escenario.Auditoria.Eventos);
        Assert.Equal(AccionesAuditoria.TurnoProcesado, evento.Accion);
        Assert.Equal("oper", evento.Usuario);
        Assert.Equal("Viajes", evento.Detalle["Proceso"]);
        Assert.Equal("Nacional_Viajes.xlsx", evento.Detalle["Entradas"]); // solo el nombre, no la ruta
        Assert.Equal("1", evento.Detalle["Registros"]);
    }

    [Fact]
    public async Task Sin_archivo_ni_carpeta_explica_que_falta_y_no_procesa()
    {
        var (vm, escenario, dobles) = Viajes();

        await vm.ProcesarCommand.ExecuteAsync(null);

        Assert.Contains("reporte de Viajes", vm.Errores, StringComparison.Ordinal);
        Assert.Contains("carpeta de salida", vm.Errores, StringComparison.Ordinal);
        Assert.False(dobles.Leido);
        Assert.Empty(escenario.Auditoria.Eventos);
    }

    [Fact]
    public async Task Un_error_bloqueante_se_muestra_y_no_se_registra_como_trabajo_hecho()
    {
        var (vm, escenario, dobles) = Viajes(existentes: [Path.Combine(Carpeta, "Viajes T3 2026-10-13 2300.xlsx")]);
        dobles.Dialogos.Archivos.Enqueue("reporte.xlsx");
        vm.ElegirReporteCommand.Execute(null);
        vm.ElegirCarpetaSalidaCommand.Execute(null);

        await vm.ProcesarCommand.ExecuteAsync(null);
        Assert.Contains("Ya existe", vm.Errores, StringComparison.Ordinal);
        Assert.False(vm.HayResultado);
        Assert.Empty(escenario.Auditoria.Eventos);

        vm.ReemplazarExistente = true;
        await vm.ProcesarCommand.ExecuteAsync(null);
        Assert.False(vm.HayErrores, vm.Errores);
        Assert.Single(escenario.Auditoria.Eventos);
    }

    [Fact]
    public async Task Recuerda_la_carpeta_de_salida_del_proceso_para_la_proxima_vez()
    {
        var (vm, _, dobles) = Viajes();
        dobles.Dialogos.Archivos.Enqueue("reporte.xlsx");
        vm.ElegirReporteCommand.Execute(null);
        vm.ElegirCarpetaSalidaCommand.Execute(null);
        await vm.ProcesarCommand.ExecuteAsync(null);

        var (otra, _, _) = Viajes(anteriores: dobles);

        Assert.Equal(Carpeta, otra.CarpetaSalida);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Un_turno_ya_procesado_se_confirma_antes_de_repetirlo(bool confirma)
    {
        var (primera, _, dobles) = Viajes();
        dobles.Dialogos.Archivos.Enqueue("reporte.xlsx");
        primera.ElegirReporteCommand.Execute(null);
        primera.ElegirCarpetaSalidaCommand.Execute(null);
        await primera.ProcesarCommand.ExecuteAsync(null);

        var (vm, escenario, otros) = Viajes(anteriores: dobles);
        otros.Dialogos.RespuestaConfirmar = confirma;
        otros.Dialogos.Archivos.Enqueue("reporte.xlsx");
        vm.ElegirReporteCommand.Execute(null);
        vm.ReemplazarExistente = true;
        await vm.ProcesarCommand.ExecuteAsync(null);

        Assert.Equal(confirma, vm.HayResultado);
        Assert.Equal(!confirma, vm.HayErrores);
        if (confirma)
        {
            Assert.Equal("Sí, confirmado por el usuario", Assert.Single(escenario.Auditoria.Eventos).Detalle["Repetido"]);
        }
        else
        {
            Assert.Contains("ya se procesó", vm.Errores, StringComparison.Ordinal);
            Assert.Empty(escenario.Auditoria.Eventos);
        }
    }

    [Fact]
    public async Task Incidencias_pide_los_dos_origenes()
    {
        var escenario = EscenarioConOperador();
        var dobles = new Dobles(TurnoNoche, []);
        var vm = new ProcesoIncidenciasVistaModelo(
            new ProcesarTurnoIncidencias(dobles, dobles, dobles.Salida, dobles.Control, dobles, dobles, dobles.Indice.Historial(escenario.Contexto)),
            dobles.Dialogos, Registro(escenario), new ControlInactividad(escenario.Entorno), dobles.Indice);
        dobles.Dialogos.Archivos.Enqueue("lertek.xlsx");
        vm.ElegirLertekCommand.Execute(null);
        vm.ElegirCarpetaSalidaCommand.Execute(null);

        await vm.ProcesarCommand.ExecuteAsync(null);

        Assert.Equal("Elige el reporte de Gorila (lista de alarmas).", vm.Errores);
        Assert.False(dobles.Leido);
    }

    private static (ProcesoViajesVistaModelo, Escenario, Dobles) Viajes(string[]? existentes = null, Dobles? anteriores = null)
    {
        var escenario = EscenarioConOperador();
        var dobles = new Dobles(TurnoNoche, existentes ?? [], anteriores?.Indice);
        var vm = new ProcesoViajesVistaModelo(
            new ProcesarTurnoViajes(dobles, dobles.Salida, dobles.Control, dobles, dobles, dobles.Indice.Historial(escenario.Contexto)),
            dobles.Dialogos, Registro(escenario), new ControlInactividad(escenario.Entorno), dobles.Indice);
        return (vm, escenario, dobles);
    }

    private static Escenario EscenarioConOperador()
    {
        var escenario = new Escenario();
        escenario.Repositorio.Agregar("oper", NivelAcceso.Operador, "Correcta-12345");
        escenario.EntrarComo("oper", "Correcta-12345");
        return escenario;
    }

    private static RegistroTrabajo Registro(Escenario escenario) =>
        new(escenario.Auditoria, escenario.Contexto, escenario.Entorno, escenario.Entorno);

    private sealed class Dobles(MetadatosReporte metadatos, string[] existentes, IndiceEnMemoria? indice = null)
        : ILectorReporteViajes, ILectorReporteLertek, ILectorReporteGorila, IReloj, ISistemaArchivos,
          IEscritorSalidaViajes, IEscritorSalidaIncidencias, IEscritorArchivoControl
    {
        public DialogosFalsos Dialogos { get; } = new() { Carpeta = Carpeta };

        public IndiceEnMemoria Indice { get; } = indice ?? new();

        public bool Leido { get; private set; }

        public Dobles Salida => this;

        public Dobles Control => this;

        public DateTime Ahora => new(2026, 10, 14, 7, 5, 0);

        public ReporteViajes Leer(string ruta)
        {
            Leido = true;
            return new ReporteViajes(metadatos, Filas);
        }

        ReporteLertek ILectorReporteLertek.Leer(string ruta)
        {
            Leido = true;
            return new ReporteLertek(metadatos, []);
        }

        ReporteGorila ILectorReporteGorila.Leer(string ruta)
        {
            Leido = true;
            return new ReporteGorila([]);
        }

        public bool Existe(string ruta) => existentes.Contains(ruta);

        public string? ProblemaParaEscribir(string carpeta) => null;

        public void Escribir(string ruta, IReadOnlyList<RegistroViaje> registros)
        {
        }

        public void Escribir(string ruta, IReadOnlyList<RegistroIncidencia> registros)
        {
        }

        public void Escribir(string ruta, ResumenControl resumen)
        {
        }
    }
}
