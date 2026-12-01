using System.Globalization;
using CeMSe.ReportesFlota.Aplicacion.Control;
using CeMSe.ReportesFlota.Aplicacion.Puertos;
using CeMSe.ReportesFlota.Dominio.Turnos;
using CeMSe.ReportesFlota.Dominio.Viajes;

namespace CeMSe.ReportesFlota.Aplicacion.Procesos;

/// <summary>Caso de uso: sanitizar el reporte de Viajes de un turno (docs/03-proceso-viajes.md §8).</summary>
public sealed class ProcesarTurnoViajes(
    ILectorReporteViajes lector,
    IEscritorSalidaViajes escritorSalida,
    IEscritorArchivoControl escritorControl,
    IReloj reloj,
    ISistemaArchivos sistemaArchivos,
    HistorialTurnos historial)
{
    public const string NombreProceso = "Viajes";

    public ResultadoProcesoTurno Ejecutar(SolicitudProcesoViajes solicitud)
    {
        ArgumentNullException.ThrowIfNull(solicitud);

        var problemasCarpeta = new List<string>();
        ValidadorTurno.ValidarCarpetaSalida(sistemaArchivos, solicitud.CarpetaSalida, problemasCarpeta);
        if (problemasCarpeta.Count > 0)
        {
            return ResultadoProcesoTurno.Fallido(null, problemasCarpeta);
        }

        ReporteViajes reporte;
        try
        {
            reporte = lector.Leer(solicitud.RutaReporte);
        }
        catch (ArchivoEntradaInvalidoException ex)
        {
            return ResultadoProcesoTurno.Fallido(null, [ex.Message]);
        }

        var errores = new List<string>();
        var turno = ValidadorTurno.IdentificarPeriodo(reporte.Metadatos, reloj, historial.NivelSesion, errores);
        if (turno is null)
        {
            return ResultadoProcesoTurno.Fallido(null, errores);
        }

        var rutaSalida = Path.Combine(solicitud.CarpetaSalida, NombreArchivoSalida.DeDatos(NombreProceso, turno));
        var rutaControl = Path.Combine(solicitud.CarpetaSalida, NombreArchivoSalida.DeControl(NombreProceso, turno));
        ValidadorTurno.ValidarSalidas(sistemaArchivos, solicitud.ReemplazarExistente, errores, rutaSalida, rutaControl);
        if (errores.Count > 0)
        {
            return ResultadoProcesoTurno.Fallido(turno, errores);
        }

        var huella = historial.Huella([solicitud.RutaReporte]);
        var previo = historial.Previo(NombreProceso, turno, huella);
        if (previo is not null && !solicitud.ConfirmarRepetido)
        {
            return ResultadoProcesoTurno.YaProcesado(turno, previo);
        }

        var resultado = ProcesadorViajes.Procesar(reporte.Filas, turno);
        try
        {
            escritorSalida.Escribir(rutaSalida, resultado.Registros);
            escritorControl.Escribir(rutaControl, CrearResumen(turno, reporte.Metadatos, resultado));
        }
        catch (EscrituraFallidaException ex)
        {
            return ResultadoProcesoTurno.Fallido(turno, [ex.Message]);
        }

        var avisos = Avisos(resultado);
        historial.Anotar(NombreProceso, turno, reporte.Metadatos.Grupo, huella, reloj.Ahora, rutaSalida, avisos);
        return new ResultadoProcesoTurno(
            true, turno, rutaSalida, rutaControl, resultado.Registros.Count, resultado.Errores.Count, [],
            avisos, previo, Repetido: previo is not null);
    }

    private static List<string> Avisos(ResultadoViajes resultado)
    {
        var avisos = new List<string>();
        if (!resultado.Cuadre.Cuadra)
        {
            avisos.Add("El kilometraje de los viajes no cuadra con la fila Total del reporte. Revisa el archivo de control.");
        }

        if (resultado.Errores.Count > 0)
        {
            avisos.Add($"{resultado.Errores.Count} fila(s) se excluyeron por datos no válidos. Revisa el archivo de control.");
        }

        if (resultado.Advertencias.Count > 0)
        {
            avisos.Add($"{resultado.Advertencias.Count} advertencia(s) de viajes fuera del turno.");
        }

        return avisos;
    }

    private static ResumenControl CrearResumen(IPeriodo turno, MetadatosReporte metadatos, ResultadoViajes resultado)
    {
        var cuadre = resultado.Cuadre;
        var grupo = "—";
        if (metadatos.Grupo is not null)
        {
            grupo = metadatos.Grupo;
        }

        string kilometrajeTotal;
        if (cuadre.TotalReporte is { } total)
        {
            kilometrajeTotal = Decimal(total);
        }
        else
        {
            kilometrajeTotal = "No encontrado";
        }

        string cuadra;
        if (cuadre.Cuadra)
        {
            cuadra = "Sí";
        }
        else
        {
            cuadra = "No";
        }

        var lineas = new List<LineaResumen>
        {
            new("Proceso", NombreProceso),
            new("Turno", $"{turno}"),
            new("Grupo", grupo),
            new("Filas de detalle en el reporte", Numero(resultado.FilasDetalle)),
            new("Filas resumen descartadas", Numero(resultado.FilasResumen)),
            new("Viajes en la salida", Numero(resultado.Registros.Count)),
            new("Filas excluidas por error", Numero(resultado.Errores.Count)),
            new("Kilometraje de los viajes (sin redondear)", Decimal(cuadre.SumaDetalle)),
            new("Kilometraje de la fila Total", kilometrajeTotal),
            new("¿Cuadra el kilometraje?", cuadra),
        };
        return new ResumenControl(NombreProceso, turno, lineas, resultado.Errores, resultado.Advertencias);
    }

    private static string Numero(int valor) => valor.ToString("N0", CultureInfo.InvariantCulture);

    private static string Decimal(double valor) => valor.ToString("N2", CultureInfo.InvariantCulture);
}
