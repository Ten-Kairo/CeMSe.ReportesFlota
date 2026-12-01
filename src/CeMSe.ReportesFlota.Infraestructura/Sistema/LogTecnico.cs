using System.Globalization;
using System.Text;
using CeMSe.ReportesFlota.Infraestructura.Seguridad;

namespace CeMSe.ReportesFlota.Infraestructura.Sistema;

/// <summary>
/// Log técnico para diagnosticar fallas (no es la auditoría): errores no controlados y el arranque.
/// Va en <c>%LOCALAPPDATA%\CeMSe.ReportesFlota\logs\tecnico-AAAA-MM.log</c>, un archivo por mes, y se borra
/// lo de más de 6 meses (D-10). Solo lleva tipo, mensaje y pila de la excepción: nunca contraseñas ni
/// contenido de los reportes. Nunca lanza excepciones: si no puede escribir, se pierde la línea.
/// </summary>
public sealed class LogTecnico(EstadoLocal estado, Func<DateTime>? ahora = null)
{
    public const int MesesQueSeConservan = 6;
    private const string Prefijo = "tecnico-";

    private readonly Func<DateTime> _ahora = RelojODefecto(ahora);
    private readonly Lock _bloqueo = new();

    private static Func<DateTime> RelojODefecto(Func<DateTime>? ahora)
    {
        if (ahora is null)
        {
            return () => DateTime.Now;
        }
        else
        {
            return ahora;
        }
    }

    public string Carpeta => Path.Combine(estado.Carpeta, "logs");

    public void Informacion(string mensaje) => Escribir("INFO", mensaje);

    public void Error(string origen, Exception error)
    {
        ArgumentNullException.ThrowIfNull(error);
        var texto = new StringBuilder($"{origen}: ");
        for (var actual = error; actual is not null; actual = actual.InnerException)
        {
            if (!ReferenceEquals(actual, error))
            {
                texto.Append(" --> causa: ");
            }

            texto.AppendLine(CultureInfo.InvariantCulture, $"{actual.GetType().FullName}: {actual.Message}");
            texto.AppendLine(actual.StackTrace);
        }

        Escribir("ERROR", texto.ToString().TrimEnd());
    }

    /// <summary>Borra los archivos de más de <see cref="MesesQueSeConservan"/> meses.</summary>
    public void Depurar()
    {
        try
        {
            if (!Directory.Exists(Carpeta))
            {
                return;
            }

            var limite = new DateTime(_ahora().Year, _ahora().Month, 1).AddMonths(-MesesQueSeConservan);
            foreach (var archivo in Directory.GetFiles(Carpeta, $"{Prefijo}*.log"))
            {
                var nombre = Path.GetFileNameWithoutExtension(archivo)[Prefijo.Length..];
                if (DateTime.TryParseExact(nombre, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var mes) &&
                    mes < limite)
                {
                    File.Delete(archivo);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Se intentará en el próximo arranque.
        }
    }

    private void Escribir(string nivel, string mensaje)
    {
        var momento = _ahora();
        var linea = $"{momento.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture)} [{nivel}] {mensaje}{Environment.NewLine}";
        try
        {
            lock (_bloqueo)
            {
                Directory.CreateDirectory(Carpeta);
                File.AppendAllText(
                    Path.Combine(Carpeta, $"{Prefijo}{momento.ToString("yyyy-MM", CultureInfo.InvariantCulture)}.log"), linea);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // El log técnico nunca debe tumbar la aplicación.
        }
    }
}
