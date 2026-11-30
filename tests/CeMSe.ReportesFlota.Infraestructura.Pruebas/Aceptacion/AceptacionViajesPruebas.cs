using System.Globalization;
using CeMSe.ReportesFlota.Dominio.Turnos;
using CeMSe.ReportesFlota.Dominio.Viajes;
using CeMSe.ReportesFlota.Infraestructura.Excel;

namespace CeMSe.ReportesFlota.Infraestructura.Pruebas.Aceptacion;

/// <summary>docs/03-proceso-viajes.md §7: la entrada de ejemplo debe dar exactamente las filas de la salida de ejemplo.</summary>
public class AceptacionViajesPruebas
{
    [FactConEjemplosViajes]
    public void El_reporte_de_ejemplo_produce_exactamente_la_salida_de_ejemplo()
    {
        var reporte = new LectorReporteViajes().Leer(ArchivosDeEjemplo.ViajesEntrada);
        var turno = Turno.DesdeIntervalo(reporte.Metadatos.ComienzoIntervalo!.Value, reporte.Metadatos.FinIntervalo!.Value);
        Assert.Equal(new Turno(new DateOnly(2026, 10, 13), Turno.Nocturno), turno);

        var resultado = ProcesadorViajes.Procesar(reporte.Filas, turno);

        var esperadas = ArchivosDeEjemplo.LeerHoja(ArchivosDeEjemplo.ViajesSalida, "Hoja1", 7)
            .Select(f => Llave(
                (int)f[0].GetNumber(),
                ArchivosDeEjemplo.ComoFecha(f[1]),
                f[2].GetText(),
                ArchivosDeEjemplo.ComoFecha(f[3]),
                f[4].GetText(),
                ArchivosDeEjemplo.ComoDuracion(f[5]),
                f[6].GetNumber()))
            .Order(StringComparer.Ordinal)
            .ToList();
        var obtenidas = resultado.Registros
            .Select(v => Llave(v.Agrupacion, v.InicioMovimiento, v.UbicacionInicial, v.FinMovimiento, v.UbicacionFinal,
                v.Duracion, v.Kilometraje))
            .Order(StringComparer.Ordinal)
            .ToList();

        Assert.Equal(1641, esperadas.Count);
        Assert.Empty(resultado.Errores);
        Assert.Equal(161, resultado.FilasResumen);
        Assert.True(resultado.Cuadre.Cuadra);
        Assert.Equal(esperadas, obtenidas);
    }

    private static string Llave(
        int agrupacion, DateTime inicio, string ubicacionInicial, DateTime fin, string ubicacionFinal,
        TimeSpan duracion, double km) =>
        string.Join("|",
            agrupacion.ToString(CultureInfo.InvariantCulture),
            RedondearAlSegundo(inicio).ToString("s", CultureInfo.InvariantCulture),
            ubicacionInicial,
            RedondearAlSegundo(fin).ToString("s", CultureInfo.InvariantCulture),
            ubicacionFinal,
            duracion.ToString("c", CultureInfo.InvariantCulture),
            km.ToString("F2", CultureInfo.InvariantCulture));

    // Excel guarda fechas como número de días: se compara al segundo para evitar ruido de punto flotante.
    private static DateTime RedondearAlSegundo(DateTime fecha) =>
        new(fecha.Ticks / TimeSpan.TicksPerSecond * TimeSpan.TicksPerSecond
            + (fecha.Ticks % TimeSpan.TicksPerSecond >= TimeSpan.TicksPerSecond / 2 ? TimeSpan.TicksPerSecond : 0));
}
