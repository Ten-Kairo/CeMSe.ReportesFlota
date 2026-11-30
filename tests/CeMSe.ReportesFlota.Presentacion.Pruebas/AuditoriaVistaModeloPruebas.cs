using CeMSe.ReportesFlota.Aplicacion.Auditoria;
using CeMSe.ReportesFlota.Aplicacion.Pruebas.Seguridad;
using CeMSe.ReportesFlota.Dominio.Seguridad;
using CeMSe.ReportesFlota.Presentacion.VistaModelos;

namespace CeMSe.ReportesFlota.Presentacion.Pruebas;

public class AuditoriaVistaModeloPruebas
{
    private static readonly Dictionary<string, string> Viajes = new() { ["Proceso"] = "Viajes", ["Turno"] = "T1 2026-10-13" };

    private sealed class EscritorFalso : IEscritorBitacora
    {
        public IReadOnlyList<EventoLeido>? Escritos { get; private set; }

        public void Escribir(string ruta, IReadOnlyList<EventoLeido> eventos) => Escritos = eventos;
    }

    private static (AuditoriaVistaModelo Vm, LectorAuditoriaFalso Lector) Crear(NivelAcceso nivel, params EventoLeido[] eventos) =>
        Crear(nivel, new EscritorFalso(), new DialogosFalsos(), out _, eventos);

    private static (AuditoriaVistaModelo Vm, LectorAuditoriaFalso Lector) Crear(
        NivelAcceso nivel, EscritorFalso escritor, DialogosFalsos dialogos, out Escenario escenario, params EventoLeido[] eventos)
    {
        escenario = new Escenario();
        escenario.Repositorio.Agregar("revisor", nivel, "Correcta-12345");
        escenario.EntrarComo("revisor", "Correcta-12345");
        var lector = new LectorAuditoriaFalso { Lectura = new LecturaAuditoria(@"C:\SharePoint\auditoria.alog", eventos, 0) };
        var exportacion = new ExportacionAuditoria(escritor, escenario.Contexto, escenario.Auditoria, escenario.Entorno, escenario.Entorno);
        return (new AuditoriaVistaModelo(escenario.ConsultaAuditoria(lector), exportacion, dialogos), lector);
    }

    [Fact]
    public void Exporta_a_Excel_lo_que_se_ve_y_lo_registra()
    {
        var escritor = new EscritorFalso();
        var (vm, _) = Crear(NivelAcceso.Auditor, escritor, new DialogosFalsos(), out var escenario,
            Evento(1, AccionesAuditoria.TurnoProcesado, "oper"), Evento(2, AccionesAuditoria.IntentosFallidosRepetidos, "intruso"));
        vm.Filtro = "intruso";

        vm.ExportarCommand.Execute(null);

        Assert.False(vm.HayErrores, vm.Errores);
        Assert.Equal([2L], escritor.Escritos!.Select(e => e.Secuencia));
        Assert.Contains("Se exportaron 1 evento(s)", vm.Mensaje, StringComparison.Ordinal);
        var evento = escenario.Auditoria.Eventos[^1];
        Assert.Equal(AccionesAuditoria.AuditoriaExportada, evento.Accion);
        Assert.Equal("1", evento.Detalle["Eventos"]);
    }

    [Fact]
    public void Cancelar_el_dialogo_no_exporta()
    {
        var escritor = new EscritorFalso();
        var (vm, _) = Crear(NivelAcceso.Administrador, escritor, new DialogosFalsos { RutaGuardar = null }, out _,
            Evento(1, AccionesAuditoria.TurnoProcesado, "oper"));

        vm.ExportarCommand.Execute(null);

        Assert.Null(escritor.Escritos);
    }

    private static EventoLeido Evento(long secuencia, string accion, string usuario, bool integro = true) =>
        new(secuencia, integro, new DateTime(2026, 11, 22, 10, 0, 0), accion, usuario, "PC-OPER-03", "turnos", Viajes);

    [Fact]
    public void Muestra_lo_mas_reciente_primero_y_la_cadena_integra()
    {
        var (vm, _) = Crear(NivelAcceso.Auditor,
            Evento(1, AccionesAuditoria.TurnoProcesado, "oper"), Evento(2, AccionesAuditoria.IntentosFallidosRepetidos, "intruso"));

        Assert.Equal([2L, 1L], vm.Filas.Select(f => f.Secuencia));
        Assert.Contains("Cadena íntegra", vm.Resumen, StringComparison.Ordinal);
        Assert.False(vm.HayProblemas);
        Assert.Contains("Proceso: Viajes", vm.Filas[1].Detalle, StringComparison.Ordinal);
    }

    [Fact]
    public void Avisa_de_problemas_y_filtra_por_texto_o_por_integridad()
    {
        var (vm, _) = Crear(NivelAcceso.Administrador,
            Evento(1, AccionesAuditoria.TurnoProcesado, "oper"),
            Evento(2, AccionesAuditoria.TurnoProcesado, "jperez", integro: false),
            Evento(3, AccionesAuditoria.IntentosFallidosRepetidos, "intruso"));

        Assert.True(vm.HayProblemas);
        Assert.Contains("1 con problemas", vm.Resumen, StringComparison.Ordinal);

        vm.Filtro = "INTRUSO";
        Assert.Equal([3L], vm.Filas.Select(f => f.Secuencia));

        vm.Filtro = string.Empty;
        vm.SoloConProblemas = true;
        Assert.Equal([2L], vm.Filas.Select(f => f.Secuencia));
    }

    [Fact]
    public void Tras_una_reinstalacion_los_eventos_anteriores_no_se_presentan_como_alteracion()
    {
        var vacio = new Dictionary<string, string>();
        var (vm, _) = Crear(NivelAcceso.Administrador,
            new EventoLeido(1, true, null, null, null, null, null, vacio, Legible: false),
            new EventoLeido(2, true, null, null, null, null, null, vacio, Legible: false),
            Evento(3, AccionesAuditoria.InicioSesion, "nuevoadmin"));

        Assert.False(vm.HayProblemas);
        Assert.Contains("Cadena íntegra", vm.Resumen, StringComparison.Ordinal);
        Assert.Contains("2 evento(s) son de una instalación anterior", vm.Resumen, StringComparison.Ordinal);
        Assert.DoesNotContain("ATENCIÓN", vm.Resumen, StringComparison.Ordinal);
        var anterior = vm.Filas.Single(f => f.Secuencia == 1);
        Assert.Equal("Otra clave", anterior.Integridad);
        Assert.Equal("(instalación anterior)", anterior.Accion);

        vm.SoloConProblemas = true;
        Assert.Empty(vm.Filas);
    }

    [Fact]
    public void El_operador_ve_el_error_y_ninguna_fila()
    {
        var (vm, lector) = Crear(NivelAcceso.Operador, Evento(1, AccionesAuditoria.TurnoProcesado, "oper"));

        Assert.True(vm.HayErrores);
        Assert.Empty(vm.Filas);
        Assert.Null(lector.ClaveRecibida);
    }
}
