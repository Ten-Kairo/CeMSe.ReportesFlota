using System.Globalization;
using CeMSe.ReportesFlota.Aplicacion.Control;
using CeMSe.ReportesFlota.Aplicacion.Puertos;
using CeMSe.ReportesFlota.Dominio.Incidencias;
using CeMSe.ReportesFlota.Dominio.Turnos;

namespace CeMSe.ReportesFlota.Aplicacion.Procesos;

/// <summary>Caso de uso: unir Lertek y Gorila de un turno (docs/04-proceso-incidencias.md §7).</summary>
public sealed class ProcesarTurnoIncidencias(
    ILectorReporteLertek lectorLertek,
    ILectorReporteGorila lectorGorila,
    IEscritorSalidaIncidencias escritorSalida,
    IEscritorArchivoControl escritorControl,
    IReloj reloj,
    ISistemaArchivos sistemaArchivos,
    HistorialTurnos historial)
{
    public const string NombreProceso = "Incidencias";

    public ResultadoProcesoTurno Ejecutar(SolicitudProcesoIncidencias solicitud)
    {
        ArgumentNullException.ThrowIfNull(solicitud);

        var problemasCarpeta = new List<string>();
        ValidadorTurno.ValidarCarpetaSalida(sistemaArchivos, solicitud.CarpetaSalida, problemasCarpeta);
        if (problemasCarpeta.Count > 0)
        {
            return ResultadoProcesoTurno.Fallido(null, problemasCarpeta);
        }

        ReporteLertek lertek;
        ReporteGorila gorila;
        try
        {
            lertek = lectorLertek.Leer(solicitud.RutaLertek);
            gorila = lectorGorila.Leer(solicitud.RutaGorila);
        }
        catch (ArchivoEntradaInvalidoException ex)
        {
            return ResultadoProcesoTurno.Fallido(null, [ex.Message]);
        }

        var errores = new List<string>();
        var turno = ValidadorTurno.IdentificarPeriodo(lertek.Metadatos, reloj, historial.NivelSesion, errores);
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

        var huella = historial.Huella([solicitud.RutaLertek, solicitud.RutaGorila]);
        var previo = historial.Previo(NombreProceso, turno, huella);
        if (previo is not null && !solicitud.ConfirmarRepetido)
        {
            return ResultadoProcesoTurno.YaProcesado(turno, previo);
        }

        var resultado = ProcesadorIncidencias.Procesar(lertek.Filas, gorila.Filas, turno);
        if (GorilaEsDeOtroTurno(gorila, resultado))
        {
            return ResultadoProcesoTurno.Fallido(turno,
                [$"Ninguna alarma de Gorila cae dentro del turno {turno}: el archivo de Gorila es de otro periodo."]);
        }

        try
        {
            escritorSalida.Escribir(rutaSalida, resultado.Registros);
            escritorControl.Escribir(rutaControl, CrearResumen(turno, lertek.Metadatos, resultado));
        }
        catch (EscrituraFallidaException ex)
        {
            return ResultadoProcesoTurno.Fallido(turno, [ex.Message]);
        }

        var avisos = Avisos(resultado);
        historial.Anotar(NombreProceso, turno, lertek.Metadatos.Grupo, huella, reloj.Ahora, rutaSalida, avisos);
        return new ResultadoProcesoTurno(
            true, turno, rutaSalida, rutaControl, resultado.Registros.Count, resultado.Errores.Count, [],
            avisos, previo, Repetido: previo is not null);
    }

    private static bool GorilaEsDeOtroTurno(ReporteGorila gorila, ResultadoIncidencias resultado) =>
        gorila.Filas.Count > 0 && resultado.Pasos[0].Gorila == 0;

    private static List<string> Avisos(ResultadoIncidencias resultado)
    {
        var avisos = new List<string>();
        if (!resultado.CuadreLertek.Cuadra)
        {
            avisos.Add("Los eventos de Lertek no cuadran con la fila Total del reporte. Revisa el archivo de control.");
        }

        if (resultado.Errores.Count > 0)
        {
            avisos.Add($"{resultado.Errores.Count} fila(s) se excluyeron por datos no válidos. Revisa el archivo de control.");
        }

        if (resultado.Advertencias.Count > 0)
        {
            avisos.Add($"{resultado.Advertencias.Count} evento(s) fuera del turno se excluyeron.");
        }

        return avisos;
    }

    private static ResumenControl CrearResumen(IPeriodo turno, MetadatosReporte metadatos, ResultadoIncidencias resultado)
    {
        var grupo = "—";
        if (metadatos.Grupo is not null)
        {
            grupo = metadatos.Grupo;
        }

        var cantidadTotal = "No encontrada";
        if (resultado.CuadreLertek.CantidadTotalReporte is { } cantidad)
        {
            cantidadTotal = cantidad.ToString(CultureInfo.InvariantCulture);
        }

        var lineas = new List<LineaResumen>
        {
            new("Proceso", NombreProceso),
            new("Turno", $"{turno}"),
            new("Grupo", grupo),
        };

        lineas.AddRange(resultado.Pasos.Select(p => new LineaResumen(
            p.Descripcion, $"Lertek {Numero(p.Lertek)} · Gorila {Numero(p.Gorila)} · Total {Numero(p.Total)}")));
        lineas.Add(new("Duplicados eliminados de Lertek", Numero(resultado.DuplicadosEliminados)));
        lineas.Add(new("Falsas alarmas eliminadas de Gorila", Numero(resultado.FalsasAlarmasEliminadas)));
        lineas.Add(new("Incidencias en la salida", Numero(resultado.Registros.Count)));
        lineas.Add(new("Eventos de detalle Lertek / Cantidad en fila Total",
            $"{Numero(resultado.CuadreLertek.FilasDetalle)} / {cantidadTotal}"));
        lineas.AddRange(resultado.TiposDescartados.Select(t => new LineaResumen(
            $"Tipo descartado ({t.Origen})", $"{t.Tipo}: {Numero(t.Cantidad)}")));

        return new ResumenControl(NombreProceso, turno, lineas, resultado.Errores, resultado.Advertencias);
    }

    private static string Numero(int valor) => valor.ToString("N0", CultureInfo.InvariantCulture);
}
