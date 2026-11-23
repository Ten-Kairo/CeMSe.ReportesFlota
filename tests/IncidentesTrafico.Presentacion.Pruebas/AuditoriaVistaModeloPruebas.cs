using IncidentesTrafico.Aplicacion.Auditoria;
using IncidentesTrafico.Aplicacion.Pruebas.Seguridad;
using IncidentesTrafico.Dominio.Seguridad;
using IncidentesTrafico.Presentacion.VistaModelos;

namespace IncidentesTrafico.Presentacion.Pruebas;

public class AuditoriaVistaModeloPruebas
{
    private static readonly Dictionary<string, string> Viajes = new() { ["Proceso"] = "Viajes", ["Turno"] = "T1 2026-10-13" };

    private static (AuditoriaVistaModelo Vm, LectorAuditoriaFalso Lector) Crear(NivelAcceso nivel, params EventoLeido[] eventos)
    {
        var escenario = new Escenario();
        escenario.Repositorio.Agregar("revisor", nivel, "Correcta-12345");
        escenario.EntrarComo("revisor", "Correcta-12345");
        var lector = new LectorAuditoriaFalso { Lectura = new LecturaAuditoria(@"C:\SharePoint\auditoria.alog", eventos, 0) };
        return (new AuditoriaVistaModelo(escenario.ConsultaAuditoria(lector)), lector);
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
    public void El_operador_ve_el_error_y_ninguna_fila()
    {
        var (vm, lector) = Crear(NivelAcceso.Operador, Evento(1, AccionesAuditoria.TurnoProcesado, "oper"));

        Assert.True(vm.HayErrores);
        Assert.Empty(vm.Filas);
        Assert.Null(lector.ClaveRecibida);
    }
}
