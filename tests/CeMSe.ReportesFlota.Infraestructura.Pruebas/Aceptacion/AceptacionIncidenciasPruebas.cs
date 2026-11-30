using CeMSe.ReportesFlota.Aplicacion.Puertos;
using CeMSe.ReportesFlota.Dominio.Comun;
using CeMSe.ReportesFlota.Dominio.Conversion;
using CeMSe.ReportesFlota.Dominio.Incidencias;
using CeMSe.ReportesFlota.Dominio.Turnos;
using CeMSe.ReportesFlota.Infraestructura.Excel;

namespace CeMSe.ReportesFlota.Infraestructura.Pruebas.Aceptacion;

/// <summary>Los ejemplos de Incidencias son grandes: se leen una sola vez para todas las pruebas.</summary>
public sealed class DatosIncidencias
{
    public DatosIncidencias()
    {
        if (!ArchivosDeEjemplo.IncidenciasDisponibles)
        {
            return;
        }

        Lertek = new LectorReporteLertek().Leer(ArchivosDeEjemplo.Lertek);
        Gorila = new LectorReporteGorila().Leer(ArchivosDeEjemplo.Gorila);
        Esperadas = ArchivosDeEjemplo.LeerHoja(ArchivosDeEjemplo.IncidenciasSalida, "Hoja1", 3)
            .Select(f => new RegistroIncidencia(
                (int)f[0].GetNumber(),
                f[1].GetText(),
                ConvertidorFechaHora.RedondearAlMinuto(ArchivosDeEjemplo.ComoFecha(f[2]))))
            .ToList();
    }

    public ReporteLertek Lertek { get; } = new(new MetadatosReporte(null, null, null, null), []);

    public ReporteGorila Gorila { get; } = new([]);

    public IReadOnlyList<RegistroIncidencia> Esperadas { get; } = [];
}

/// <summary>docs/04-proceso-incidencias.md §6: equivalencia con el script SQL y prueba por turnos.</summary>
public class AceptacionIncidenciasPruebas(DatosIncidencias datos) : IClassFixture<DatosIncidencias>
{
    private const int FilasEsperadas = 115_354;
    private const int DuplicadosEsperados = 7_860;

    [FactConEjemplosIncidencias]
    public void Periodo_libre_reproduce_exactamente_el_script_SQL()
    {
        var resultado = ProcesadorIncidencias.Procesar(datos.Lertek.Filas, datos.Gorila.Filas);

        Assert.Equal(FilasEsperadas, datos.Esperadas.Count);
        Assert.Equal(DuplicadosEsperados, resultado.DuplicadosEliminados);
        Assert.Equal(397, resultado.FalsasAlarmasEliminadas);
        Assert.Empty(resultado.Errores);
        Assert.True(resultado.CuadreLertek.Cuadra);
        Assert.Equal(
            [(100_190, 36_725), (100_185, 23_426), (92_325, 23_426), (92_325, 23_029)],
            resultado.Pasos.Select(p => (p.Lertek, p.Gorila)));
        Assert.Equal(Ordenar(datos.Esperadas), Ordenar(resultado.Registros));
    }

    [FactConEjemplosIncidencias]
    public void Por_turnos_cuadra_con_la_salida_salvo_en_los_minutos_de_cambio_de_turno()
    {
        var turnos = DividirEnTurnos();
        var registros = new List<RegistroIncidencia>();
        var duplicados = 0;
        foreach (var (turno, lertek, gorila) in turnos)
        {
            var resultado = ProcesadorIncidencias.Procesar(lertek, gorila, turno);
            Assert.Empty(resultado.Advertencias);
            Assert.All(resultado.Registros, r => Assert.Equal(turno, Turno.DeMomento(r.FechaHoraEvento)));
            registros.AddRange(resultado.Registros);
            duplicados += resultado.DuplicadosEliminados;
        }

        Assert.Equal(94, turnos.Count);
        Assert.Equal(FilasEsperadas, registros.Count);
        Assert.Equal(DuplicadosEsperados, duplicados);
        Assert.Equal(
            Ordenar(datos.Esperadas.Where(r => !EsMinutoDeCambioDeTurno(r.FechaHoraEvento))),
            Ordenar(registros.Where(r => !EsMinutoDeCambioDeTurno(r.FechaHoraEvento))));
    }

    /// <summary>Simula la operación real: un par Lertek + Gorila por turno, según la hora original de cada evento.</summary>
    private List<(Turno Turno, List<FilaLertek> Lertek, List<FilaGorila> Gorila)> DividirEnTurnos()
    {
        var lertek = datos.Lertek.Filas
            .Where(f => PatronNumeroFila.EsDetalle(f.Numero))
            .ToLookup(f => TurnoDe(f.Inicio));
        var gorila = datos.Gorila.Filas.ToLookup(f => TurnoDe(f.TiempoAlarma));

        return lertek.Select(g => g.Key).Union(gorila.Select(g => g.Key))
            .OrderBy(t => t.Inicio)
            .Select(t => (t, lertek[t].ToList(), gorila[t].ToList()))
            .ToList();
    }

    private static Turno TurnoDe(string? texto)
    {
        Assert.True(ConvertidorFechaHora.IntentarLeer(texto, out var fecha), $"Fecha no válida: {texto}");
        return Turno.DeMomento(fecha);
    }

    private static readonly TimeOnly[] MinutosDeCambioDeTurno =
        [new(6, 59), new(7, 0), new(14, 59), new(15, 0), new(22, 59), new(23, 0)];

    private static bool EsMinutoDeCambioDeTurno(DateTime fecha) =>
        MinutosDeCambioDeTurno.Contains(TimeOnly.FromDateTime(fecha));

    private static List<RegistroIncidencia> Ordenar(IEnumerable<RegistroIncidencia> registros) => registros
        .OrderBy(r => r.Unidad)
        .ThenBy(r => r.FechaHoraEvento)
        .ThenBy(r => r.Incidencia, StringComparer.Ordinal)
        .ToList();
}
