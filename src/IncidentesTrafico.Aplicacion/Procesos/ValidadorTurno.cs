using System.Globalization;
using IncidentesTrafico.Aplicacion.Puertos;
using IncidentesTrafico.Dominio.Turnos;

namespace IncidentesTrafico.Aplicacion.Procesos;

/// <summary>Validaciones comunes a todos los procesos por turno (docs/03 §8.2, docs/04 §7.2).</summary>
internal static class ValidadorTurno
{
    public static Turno? IdentificarTurno(MetadatosReporte metadatos, IReloj reloj, List<string> errores)
    {
        if (metadatos.ComienzoIntervalo is not { } comienzo || metadatos.FinIntervalo is not { } fin)
        {
            errores.Add("La hoja \"Estadísticas\" no trae el intervalo del reporte (comienzo y fin).");
            return null;
        }

        var turno = Turno.DesdeIntervalo(comienzo, fin);
        if (turno is null)
        {
            errores.Add($"El intervalo {Formato(comienzo)} – {Formato(fin)} no corresponde a un turno " +
                        "(07:00–14:59:59, 15:00–22:59:59 o 23:00–06:59:59).");
            return null;
        }

        if (reloj.Ahora < turno.FinExclusivo)
        {
            errores.Add($"El turno {turno} todavía no termina (termina a las {Formato(turno.UltimoSegundo)}): " +
                        "el reporte estaría incompleto.");
        }

        return turno;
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
