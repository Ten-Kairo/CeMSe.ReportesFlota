using System.Globalization;
using CeMSe.ReportesFlota.Aplicacion.Puertos;
using CeMSe.ReportesFlota.Dominio.Seguridad;
using CeMSe.ReportesFlota.Dominio.Turnos;

namespace CeMSe.ReportesFlota.Aplicacion.Procesos;

/// <summary>Validaciones comunes a todos los procesos por turno (docs/03 §8.2, docs/04 §7.2).</summary>
internal static class ValidadorTurno
{
    /// <summary>
    /// El periodo del reporte: un turno exacto o el bloque del domingo (sábado 23:00 – domingo 22:59:59).
    /// Valida que ya terminó y que el nivel de quien procesa lo permite (<see cref="PoliticaTurnos"/>).
    /// </summary>
    public static IPeriodo? IdentificarPeriodo(
        MetadatosReporte metadatos, IReloj reloj, NivelAcceso? nivel, List<string> errores)
    {
        if (metadatos.ComienzoIntervalo is not { } comienzo || metadatos.FinIntervalo is not { } fin)
        {
            errores.Add("La hoja \"Estadísticas\" no trae el intervalo del reporte (comienzo y fin).");
            return null;
        }

        IPeriodo? periodo = Turno.DesdeIntervalo(comienzo, fin);
        if (periodo is null)
        {
            periodo = BloqueDominical.DesdeIntervalo(comienzo, fin);
        }

        if (periodo is null)
        {
            errores.Add($"El intervalo {Formato(comienzo)} – {Formato(fin)} no corresponde a un turno " +
                        "(07:00–14:59:59, 15:00–22:59:59 o 23:00–06:59:59) ni al domingo completo (sábado 23:00 a domingo 22:59:59).");
            return null;
        }

        if (reloj.Ahora < periodo.FinExclusivo)
        {
            errores.Add($"El turno {periodo} todavía no termina (termina a las {Formato(periodo.FinExclusivo.AddSeconds(-1))}): " +
                        "el reporte estaría incompleto.");
        }
        else if (nivel is null)
        {
            errores.Add("Inicia sesión para procesar.");
        }
        else if (PoliticaTurnos.MotivoParaNoProcesar(nivel.Value, periodo, reloj.Ahora) is { } motivo)
        {
            errores.Add(motivo);
        }

        return periodo;
    }

    /// <summary>La carpeta de salida debe aceptar escritura (se comprueba antes de leer y procesar nada).</summary>
    public static void ValidarCarpetaSalida(ISistemaArchivos sistemaArchivos, string carpeta, List<string> errores)
    {
        if (sistemaArchivos.ProblemaParaEscribir(carpeta) is { } problema)
        {
            errores.Add(problema);
        }
    }

    public static void ValidarSalidas(
        ISistemaArchivos sistemaArchivos, bool reemplazarExistente, List<string> errores, params string[] rutas)
    {
        if (reemplazarExistente)
        {
            return;
        }

        foreach (var ruta in rutas.Where(sistemaArchivos.Existe))
        {
            errores.Add($"Ya existe el archivo \"{Path.GetFileName(ruta)}\". Confirma si quieres reemplazarlo.");
        }
    }

    private static string Formato(DateTime fecha) => fecha.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture);
}
