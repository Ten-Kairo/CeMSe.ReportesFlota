using System.Globalization;
using CeMSe.ReportesFlota.Aplicacion.Seguridad;
using CeMSe.ReportesFlota.Dominio.Seguridad;
using CeMSe.ReportesFlota.Dominio.Turnos;

namespace CeMSe.ReportesFlota.Aplicacion.Procesos;

/// <summary>
/// Una entrada del índice de turnos procesados (docs/03 §8.3). Solo metadatos: nunca contenido de celdas.
/// </summary>
/// <param name="HashEntradas">SHA-256 de los archivos de entrada, para detectar el mismo reporte procesado otra vez.</param>
public sealed record TurnoRegistrado(
    string Proceso,
    DateTime InicioTurno,
    string Turno,
    string? Grupo,
    string HashEntradas,
    string? Usuario,
    DateTime Procesado,
    string ArchivoSalida)
{
    public string Describir()
    {
        var usuario = "(desconocido)";
        if (Usuario is not null)
        {
            usuario = Usuario;
        }

        return $"{Proceso} {Turno} ya se procesó el {Procesado.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture)}" +
               $" por {usuario} y generó \"{Path.GetFileName(ArchivoSalida)}\".";
    }
}

/// <summary>
/// Índice de turnos procesados, en la carpeta compartida. Es una ayuda operativa:
/// la evidencia formal sigue siendo la auditoría.
/// </summary>
public interface IIndiceTurnos
{
    IReadOnlyList<TurnoRegistrado> Leer();

    void Agregar(TurnoRegistrado turno);
}

/// <summary>Huella SHA-256 del contenido de uno o varios archivos.</summary>
public interface IHuellaArchivos
{
    string Calcular(IReadOnlyList<string> rutas);
}

/// <summary>
/// Avisa si un turno (o el mismo reporte) ya se procesó y anota cada turno nuevo en el índice.
/// Si el índice no está disponible, el proceso sigue: solo se pierde el aviso.
/// </summary>
public sealed class HistorialTurnos(IIndiceTurnos indice, IHuellaArchivos huellas, ContextoSesion contexto)
{
    public string Huella(IReadOnlyList<string> entradas) => huellas.Calcular(entradas);

    /// <summary>Nivel de quien procesa, para la política de turnos (null sin sesión).</summary>
    public NivelAcceso? NivelSesion => contexto.Actual?.Usuario.Nivel;

    /// <summary>El registro anterior del mismo proceso y turno, o del mismo archivo de entrada; null si no hay.</summary>
    public TurnoRegistrado? Previo(string proceso, IPeriodo turno, string huella)
    {
        ArgumentNullException.ThrowIfNull(turno);
        try
        {
            return indice.Leer()
                .Where(t => string.Equals(t.Proceso, proceso, StringComparison.OrdinalIgnoreCase))
                .Where(t => turno.Turnos.Any(x => x.Inicio == t.InicioTurno) || string.Equals(t.HashEntradas, huella, StringComparison.Ordinal))
                .OrderByDescending(t => t.Procesado)
                .FirstOrDefault();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Anota el turno; si no se puede, lo dice en los avisos sin hacer fallar el proceso.</summary>
    public void Anotar(
        string proceso, IPeriodo turno, string? grupo, string huella, DateTime ahora, string rutaSalida, List<string> avisos)
    {
        ArgumentNullException.ThrowIfNull(turno);
        ArgumentNullException.ThrowIfNull(avisos);
        try
        {
            // El bloque del domingo anota sus tres turnos, con el mismo archivo de salida.
            foreach (var cubierto in turno.Turnos)
            {
                indice.Agregar(new TurnoRegistrado(
                    proceso, cubierto.Inicio, cubierto.ToString(), grupo, huella, contexto.Actual?.Usuario.NombreUsuario, ahora, rutaSalida));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            avisos.Add("No se pudo anotar el turno en el índice de turnos procesados; la próxima vez no habrá aviso de repetición.");
        }
    }
}
