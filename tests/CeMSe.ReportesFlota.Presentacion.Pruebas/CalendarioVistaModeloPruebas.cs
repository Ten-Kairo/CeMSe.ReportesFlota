using CeMSe.ReportesFlota.Aplicacion.Procesos;
using CeMSe.ReportesFlota.Aplicacion.Pruebas.Seguridad;
using CeMSe.ReportesFlota.Dominio.Seguridad;
using CeMSe.ReportesFlota.Dominio.Turnos;
using CeMSe.ReportesFlota.Presentacion.VistaModelos;

namespace CeMSe.ReportesFlota.Presentacion.Pruebas;

public class CalendarioVistaModeloPruebas
{
    [Fact]
    public void Arma_el_mes_desde_el_lunes_resume_los_faltantes_y_muestra_el_detalle_del_dia()
    {
        var escenario = new Escenario();
        escenario.Repositorio.Agregar("auditor", NivelAcceso.Auditor, "Correcta-12345");
        escenario.EntrarComo("auditor", "Correcta-12345");
        escenario.Entorno.Ahora = new DateTime(2026, 11, 20, 10, 0, 0);
        var indice = new IndiceEnMemoria();
        var dia = new DateOnly(2026, 11, 2); // lunes
        foreach (var numero in new[] { 1, 3 })
        {
            var t = new Turno(dia, numero);
            indice.Turnos.Add(new TurnoRegistrado("Viajes", t.Inicio, t.ToString(), null, "h", "oper", t.FinExclusivo, "Viajes.xlsx"));
        }

        var vm = new CalendarioVistaModelo(new CalendarioTurnos(indice, escenario.Contexto, escenario.Entorno), escenario.Entorno);

        Assert.Equal("Noviembre 2026", vm.TituloMes);
        Assert.Equal(6, vm.Celdas.Count(c => c.Dia is null)); // 1 de noviembre de 2026 es domingo
        var lunes2 = vm.Celdas.Single(c => c.Numero == "2");
        Assert.Equal(EstadoDia.Incompleto, lunes2.Estado);
        Assert.Equal("T1 ✓  T2 ✗  T3 ✓", lunes2.Marcas);
        Assert.Contains("T2 2026-11-02", vm.Resumen, StringComparison.Ordinal);

        vm.CeldaSeleccionada = lunes2;
        Assert.Equal(3, vm.Detalle.Count);
        Assert.Contains("procesado por oper", vm.Detalle[0], StringComparison.Ordinal);
        Assert.Contains("no se procesó", vm.Detalle[1], StringComparison.Ordinal);

        vm.MesSiguienteCommand.Execute(null);
        Assert.Equal("Diciembre 2026", vm.TituloMes);
    }
}
