using System.Globalization;
using IncidentesTrafico.Aplicacion.Puertos;
using IncidentesTrafico.Dominio.Salud;

namespace IncidentesTrafico.Aplicacion.Procesos;

/// <summary>Lee el reporte "Nacional … Ultima Posicion (Grupo)" de los GPS (solo agrupación y último mensaje).</summary>
public interface ILectorReporteGps
{
    IReadOnlyList<FilaGps> Leer(string ruta);
}

/// <summary>Lee el reporte "La última información en línea" de las cámaras (solo matrícula, flota y último tiempo).</summary>
public interface ILectorReporteCamaras
{
    IReadOnlyList<FilaCamara> Leer(string ruta);
}

public interface IEscritorSaludEquipo
{
    void Escribir(string ruta, ResultadoSalud resultado);
}

public sealed record SolicitudSaludEquipo(string RutaGps, string RutaCamaras, string CarpetaSalida, bool ReemplazarExistente);

public sealed record ResultadoSaludEquipo(
    bool Exitoso,
    string? RutaSalida,
    ResultadoSalud? Datos,
    IReadOnlyList<string> Errores,
    IReadOnlyList<string> Avisos)
{
    public static ResultadoSaludEquipo Fallido(params string[] errores) => new(false, null, null, errores, []);
}

/// <summary>
/// Caso de uso: Salud de equipo (docs/06). Se ejecuta en cualquier momento y por cualquier nivel (S-D01, S-D03);
/// la salida se llama "Salud de equipo yyyy-MM-dd HHmm.xlsx" con la hora del proceso (S-D02).
/// </summary>
public sealed class ProcesarSaludEquipo(
    ILectorReporteGps lectorGps,
    ILectorReporteCamaras lectorCamaras,
    IEscritorSaludEquipo escritor,
    IReloj reloj,
    ISistemaArchivos sistemaArchivos)
{
    public const string NombreProceso = "Salud de equipo";

    public static string NombreSalida(DateTime horaProceso) =>
        $"{NombreProceso} {horaProceso.ToString("yyyy-MM-dd HHmm", CultureInfo.InvariantCulture)}.xlsx";

    public ResultadoSaludEquipo Ejecutar(SolicitudSaludEquipo solicitud)
    {
        ArgumentNullException.ThrowIfNull(solicitud);
        var errores = new List<string>();
        ValidadorTurno.ValidarCarpetaSalida(sistemaArchivos, solicitud.CarpetaSalida, errores);
        if (errores.Count > 0)
        {
            return ResultadoSaludEquipo.Fallido([.. errores]);
        }

        IReadOnlyList<FilaGps> gps;
        IReadOnlyList<FilaCamara> camaras;
        try
        {
            gps = lectorGps.Leer(solicitud.RutaGps);
            camaras = lectorCamaras.Leer(solicitud.RutaCamaras);
        }
        catch (ArchivoEntradaInvalidoException ex)
        {
            return ResultadoSaludEquipo.Fallido(ex.Message);
        }

        var ahora = reloj.Ahora;
        var ruta = Path.Combine(solicitud.CarpetaSalida, NombreSalida(ahora));
        ValidadorTurno.ValidarSalidas(sistemaArchivos, solicitud.ReemplazarExistente, errores, ruta);
        if (errores.Count > 0)
        {
            return ResultadoSaludEquipo.Fallido([.. errores]);
        }

        var datos = ProcesadorSaludEquipo.Procesar(gps, camaras, ahora);
        try
        {
            escritor.Escribir(ruta, datos);
        }
        catch (EscrituraFallidaException ex)
        {
            return ResultadoSaludEquipo.Fallido(ex.Message);
        }

        var avisos = new List<string>();
        if (datos.SinNumero.Count > 0)
        {
            avisos.Add($"{datos.SinNumero.Count} equipo(s) sin número de unidad en su nombre; van en su propio renglón y " +
                       $"se deben corregir en el sistema de origen: {string.Join(", ", datos.SinNumero)}.");
        }

        return new ResultadoSaludEquipo(true, ruta, datos, [], avisos);
    }
}
