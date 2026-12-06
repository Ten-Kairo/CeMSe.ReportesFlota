using CeMSe.ReportesFlota.Aplicacion.Procesos;
using CeMSe.ReportesFlota.Aplicacion.Puertos;
using CeMSe.ReportesFlota.Dominio.Salud;

namespace CeMSe.ReportesFlota.Aplicacion.Pruebas;

public class ProcesarSaludEquipoPruebas
{
    private const string Carpeta = @"C:\salida";

    private sealed class Dobles(string[]? existentes = null)
        : ILectorReporteGps, ILectorReporteCamaras, ILectorReporteBodega, IEscritorSaludEquipo, IReloj, ISistemaArchivos
    {
        public ResultadoSalud? Escrito { get; private set; }

        public string? Error { get; init; }

        public DateTime Ahora { get; init; } = new(2026, 11, 29, 16, 5, 30);

        public Dominio.Seguridad.NivelAcceso Nivel { get; init; } = Dominio.Seguridad.NivelAcceso.Auditor;

        public Seguridad.IndiceEnMemoria Indice { get; } = new();

        public Seguridad.FlotillasEnMemoria Flotillas { get; } = new();

        public ProcesarSaludEquipo Caso() => new(this, this, this, this, this, this, Flotillas, Indice, Seguridad.IndiceEnMemoria.SesionDe(Nivel));

        IReadOnlyList<FilaGps> ILectorReporteGps.Leer(string ruta) => Error is null
            ? [new(2, "4146 MTY", "29/11/2026 10:00:00"), new(3, "860369055162505(404150)", "29/11/2026 10:00:00")]
            : throw new ArchivoEntradaInvalidoException(Error);

        IReadOnlyList<FilaCamara> ILectorReporteCamaras.Leer(string ruta) => [new(2, "ICONN-4146", "ICONN>ICONN - Monterrey", "29/11/2026 09:00:00")];

        IReadOnlyList<FilaBodega> ILectorReporteBodega.Leer(string ruta) => [new(2, "4146 MTY", "2026-11-25 08:00:00")];

        IReadOnlyList<FilaFueraDeBase> ILectorReporteBodega.LeerFueraDeBase(string ruta) => [new(2, "4146 MTY", "2026-11-27 09:00:00")];

        public void Escribir(string ruta, ResultadoSalud resultado) => Escrito = resultado;

        public bool Existe(string ruta) => existentes?.Contains(ruta) == true;

        public string? ProblemaParaEscribir(string carpeta) => null;
    }

    [Fact]
    public void Genera_la_salida_con_la_hora_del_proceso_en_el_nombre_y_avisa_de_equipos_sin_numero()
    {
        var dobles = new Dobles();

        var r = dobles.Caso().Ejecutar(new SolicitudSaludEquipo("gps.xlsx", "camaras.xlsx", "bodega.xlsx", Carpeta, false));

        Assert.True(r.Exitoso, string.Join(" ", r.Errores));
        Assert.Equal(Path.Combine(Carpeta, "Salud de equipo 2026-11-29 1605.xlsx"), r.RutaSalida);
        Assert.Equal(2, dobles.Escrito!.Registros.Count);
        Assert.Contains(r.Avisos, a => a.Contains("860369055162505(404150)", StringComparison.Ordinal));
    }

    [Fact]
    public void Si_no_existe_el_catalogo_de_flotillas_lo_crea_con_el_integrado_y_lo_avisa()
    {
        var dobles = new Dobles();

        var r = dobles.Caso().Ejecutar(new SolicitudSaludEquipo("gps.xlsx", "camaras.xlsx", "bodega.xlsx", Carpeta, false));

        Assert.Same(CatalogoFlotillas.Inicial, dobles.Flotillas.Guardado);
        Assert.Contains(r.Avisos, a => a.Contains("catálogo de flotillas", StringComparison.Ordinal));
        Assert.Null(dobles.Escrito!.Registros.Single(x => x.Unidad == 4146).Flotilla); // "MTY" no está en el integrado
    }

    [Fact]
    public void Usa_el_catalogo_guardado_para_la_flotilla_de_cada_unidad()
    {
        var dobles = new Dobles();
        dobles.Flotillas.Guardado = new CatalogoFlotillas([new Flotilla("MTY", "Monterrey Centro", "CDI", "Noreste", "Monterrey")]);

        var r = dobles.Caso().Ejecutar(new SolicitudSaludEquipo("gps.xlsx", "camaras.xlsx", "bodega.xlsx", Carpeta, false));

        Assert.DoesNotContain(r.Avisos, a => a.Contains("catálogo de flotillas", StringComparison.Ordinal));
        Assert.Equal("Monterrey Centro", dobles.Escrito!.Registros.Single(x => x.Unidad == 4146).Flotilla!.Nombre);
    }

    [Fact]
    public void Una_salida_del_mismo_minuto_bloquea_salvo_que_se_reemplace()
    {
        var existente = Path.Combine(Carpeta, "Salud de equipo 2026-11-29 1605.xlsx");

        Assert.Contains("Ya existe", new Dobles([existente]).Caso().Ejecutar(new SolicitudSaludEquipo("g", "c", "bodega.xlsx", Carpeta, false)).Errores[0], StringComparison.Ordinal);
        Assert.True(new Dobles([existente]).Caso().Ejecutar(new SolicitudSaludEquipo("g", "c", "bodega.xlsx", Carpeta, true)).Exitoso);
    }

    [Fact]
    public void Un_reporte_ilegible_se_informa_sin_escribir_nada()
    {
        var dobles = new Dobles { Error = "\"gps.xlsx\" no tiene la hoja \"Últimos datos de la unidad\". ¿Es el reporte correcto?" };

        var r = dobles.Caso().Ejecutar(new SolicitudSaludEquipo("gps.xlsx", "c", "bodega.xlsx", Carpeta, false));

        Assert.False(r.Exitoso);
        Assert.Contains("¿Es el reporte correcto?", r.Errores[0], StringComparison.Ordinal);
        Assert.Null(dobles.Escrito);
    }

    [Theory]
    [InlineData(10, 59, false)]
    [InlineData(11, 0, true)]
    [InlineData(15, 59, true)]
    [InlineData(16, 0, false)]
    public void El_operador_solo_lo_ejecuta_de_11_a_16(int hora, int minuto, bool permitido)
    {
        var dobles = new Dobles { Nivel = Dominio.Seguridad.NivelAcceso.Operador, Ahora = new DateTime(2026, 12, 5, hora, minuto, 0) };

        var r = dobles.Caso().Ejecutar(new SolicitudSaludEquipo("gps.xlsx", "camaras.xlsx", "bodega.xlsx", Carpeta, false));

        Assert.Equal(permitido, r.Exitoso);
    }

    [Theory]
    [InlineData(Dominio.Seguridad.NivelAcceso.Auditor)]
    [InlineData(Dominio.Seguridad.NivelAcceso.Administrador)]
    public void Auditor_y_administrador_lo_ejecutan_fuera_de_horario_y_queda_anotado_con_el_dia(Dominio.Seguridad.NivelAcceso nivel)
    {
        var dobles = new Dobles { Nivel = nivel, Ahora = new DateTime(2026, 12, 5, 8, 30, 0) };

        var r = dobles.Caso().Ejecutar(new SolicitudSaludEquipo("gps.xlsx", "camaras.xlsx", "bodega.xlsx", Carpeta, false));

        Assert.True(r.Exitoso, string.Join(" ", r.Errores));
        var anotado = Assert.Single(dobles.Indice.Turnos);
        Assert.Equal(ProcesarSaludEquipo.NombreProceso, anotado.Proceso);
        Assert.Equal(new DateTime(2026, 12, 5), anotado.InicioTurno);
    }
}