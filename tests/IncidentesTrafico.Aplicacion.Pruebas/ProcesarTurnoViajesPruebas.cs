using IncidentesTrafico.Aplicacion.Control;
using IncidentesTrafico.Aplicacion.Procesos;
using IncidentesTrafico.Aplicacion.Puertos;
using IncidentesTrafico.Dominio.Incidencias;
using IncidentesTrafico.Dominio.Viajes;

namespace IncidentesTrafico.Aplicacion.Pruebas;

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

    private sealed class Dobles(MetadatosReporte metadatos, DateTime ahora, string[]? existentes = null)
        : ILectorReporteViajes, IReloj, ISistemaArchivos
    {
        public string? ErrorLectura { get; init; }

        public string? ProblemaCarpeta { get; init; }

        public bool Leido { get; private set; }

        public string? ProblemaParaEscribir(string carpeta) => ProblemaCarpeta;

        public EscritorFalso Salida { get; } = new();

        public EscritorControlFalso Control { get; } = new();

        public DateTime Ahora => ahora;

        public ProcesarTurnoViajes Caso() => new(this, Salida, Control, this, this);

        public ReporteViajes Leer(string ruta)
        {
            Leido = true;
            return ErrorLectura is null
                ? new ReporteViajes(metadatos, Filas)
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
