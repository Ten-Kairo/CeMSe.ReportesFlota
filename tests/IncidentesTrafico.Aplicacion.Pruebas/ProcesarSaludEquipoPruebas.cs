using IncidentesTrafico.Aplicacion.Procesos;
using IncidentesTrafico.Aplicacion.Puertos;
using IncidentesTrafico.Dominio.Salud;

namespace IncidentesTrafico.Aplicacion.Pruebas;

public class ProcesarSaludEquipoPruebas
{
    private const string Carpeta = @"C:\salida";

    private sealed class Dobles(string[]? existentes = null)
        : ILectorReporteGps, ILectorReporteCamaras, IEscritorSaludEquipo, IReloj, ISistemaArchivos
    {
        public ResultadoSalud? Escrito { get; private set; }

        public string? Error { get; init; }

        public DateTime Ahora => new(2026, 11, 29, 16, 5, 30);

        public ProcesarSaludEquipo Caso() => new(this, this, this, this, this);

        IReadOnlyList<FilaGps> ILectorReporteGps.Leer(string ruta) => Error is null
            ? [new(2, "4146 MTY", "29/11/2026 10:00:00"), new(3, "860369055162505(404150)", "29/11/2026 10:00:00")]
            : throw new ArchivoEntradaInvalidoException(Error);

        IReadOnlyList<FilaCamara> ILectorReporteCamaras.Leer(string ruta) => [new(2, "ICONN-4146", "ICONN>ICONN - Monterrey", "29/11/2026 09:00:00")];

        public void Escribir(string ruta, ResultadoSalud resultado) => Escrito = resultado;

        public bool Existe(string ruta) => existentes?.Contains(ruta) == true;

        public string? ProblemaParaEscribir(string carpeta) => null;
    }

    [Fact]
    public void Genera_la_salida_con_la_hora_del_proceso_en_el_nombre_y_avisa_de_equipos_sin_numero()
    {
        var dobles = new Dobles();

        var r = dobles.Caso().Ejecutar(new SolicitudSaludEquipo("gps.xlsx", "camaras.xlsx", Carpeta, false));

        Assert.True(r.Exitoso, string.Join(" ", r.Errores));
        Assert.Equal(Path.Combine(Carpeta, "Salud de equipo 2026-11-29 1605.xlsx"), r.RutaSalida);
        Assert.Equal(2, dobles.Escrito!.Registros.Count);
        Assert.Contains("860369055162505(404150)", Assert.Single(r.Avisos), StringComparison.Ordinal);
    }

    [Fact]
    public void Una_salida_del_mismo_minuto_bloquea_salvo_que_se_reemplace()
    {
        var existente = Path.Combine(Carpeta, "Salud de equipo 2026-11-29 1605.xlsx");

        Assert.Contains("Ya existe", new Dobles([existente]).Caso().Ejecutar(new SolicitudSaludEquipo("g", "c", Carpeta, false)).Errores[0], StringComparison.Ordinal);
        Assert.True(new Dobles([existente]).Caso().Ejecutar(new SolicitudSaludEquipo("g", "c", Carpeta, true)).Exitoso);
    }

    [Fact]
    public void Un_reporte_ilegible_se_informa_sin_escribir_nada()
    {
        var dobles = new Dobles { Error = "\"gps.xlsx\" no tiene la hoja \"Últimos datos de la unidad\". ¿Es el reporte correcto?" };

        var r = dobles.Caso().Ejecutar(new SolicitudSaludEquipo("gps.xlsx", "c", Carpeta, false));

        Assert.False(r.Exitoso);
        Assert.Contains("¿Es el reporte correcto?", r.Errores[0], StringComparison.Ordinal);
        Assert.Null(dobles.Escrito);
    }
}
