using CeMSe.ReportesFlota.Aplicacion.Procesos;
using CeMSe.ReportesFlota.Aplicacion.Puertos;
using CeMSe.ReportesFlota.Dominio.Incidencias;

namespace CeMSe.ReportesFlota.Aplicacion.Pruebas;

public class ProcesarTurnoIncidenciasPruebas
{
    private const string Carpeta = @"C:\salida";

    private static readonly MetadatosReporte TurnoMatutino =
        new("Conducción Eficiente (Grupo)", "Nacional", new DateTime(2026, 10, 12, 7, 0, 0), new DateTime(2026, 10, 12, 14, 59, 59));

    private static readonly FilaLertek[] Lertek =
    [
        new(3, "1.1", "3928 MEX", "Giro: brusco", "12/10/2026 10:00:00", "1.000000"),
        new(4, "-----", "Total", "-----", "-----", "1.000000"),
    ];

    [Fact]
    public void Turno_valido_genera_salida_con_nombre_de_incidencias()
    {
        var dobles = new Dobles([new FilaGorila(2, "Uso de celular", "ICONN-3928", "12/10/2026 11:00:00", "-")]);

        var resultado = dobles.Caso().Ejecutar(new SolicitudProcesoIncidencias("l.xlsx", "g.xlsx", Carpeta, false));

        Assert.True(resultado.Exitoso, string.Join(" | ", resultado.ErroresBloqueantes));
        Assert.Equal(Path.Combine(Carpeta, "Incidencias T1 2026-10-12 0700.xlsx"), resultado.RutaSalida);
        Assert.Equal(2, dobles.Salida.Incidencias!.Count);
    }

    [Fact]
    public void Gorila_de_otro_turno_bloquea()
    {
        var dobles = new Dobles([new FilaGorila(2, "Uso de celular", "ICONN-3928", "12/10/2026 16:00:00", "-")]);

        var resultado = dobles.Caso().Ejecutar(new SolicitudProcesoIncidencias("l.xlsx", "g.xlsx", Carpeta, false));

        Assert.False(resultado.Exitoso);
        Assert.Contains("otro periodo", Assert.Single(resultado.ErroresBloqueantes));
        Assert.Null(dobles.Salida.Incidencias);
    }

    [Fact]
    public void Algunas_alarmas_fuera_del_turno_se_excluyen_con_aviso()
    {
        var dobles = new Dobles(
        [
            new FilaGorila(2, "Uso de celular", "ICONN-3928", "12/10/2026 11:00:00", "-"),
            new FilaGorila(3, "Uso de celular", "ICONN-3928", "12/10/2026 16:00:00", "-"),
        ]);

        var resultado = dobles.Caso().Ejecutar(new SolicitudProcesoIncidencias("l.xlsx", "g.xlsx", Carpeta, false));

        Assert.True(resultado.Exitoso);
        Assert.Contains(resultado.Avisos, a => a.Contains("fuera del turno", StringComparison.Ordinal));
        Assert.Single(dobles.Control.Resumen!.Advertencias);
    }

    private sealed class Dobles(FilaGorila[] gorila) : ILectorReporteLertek, ILectorReporteGorila, IReloj, ISistemaArchivos
    {
        public ProcesarTurnoViajesPruebas.EscritorFalso Salida { get; } = new();

        public ProcesarTurnoViajesPruebas.EscritorControlFalso Control { get; } = new();

        public DateTime Ahora => new(2026, 10, 12, 15, 30, 0);

        public Seguridad.IndiceEnMemoria Indice { get; } = new();

        public ProcesarTurnoIncidencias Caso() => new(this, this, Salida, Control, this, this, Indice.Historial());

        ReporteLertek ILectorReporteLertek.Leer(string ruta) => new(TurnoMatutino, Lertek);

        ReporteGorila ILectorReporteGorila.Leer(string ruta) => new(gorila);

        public bool Existe(string ruta) => false;

        public string? ProblemaParaEscribir(string carpeta) => null;
    }
}
