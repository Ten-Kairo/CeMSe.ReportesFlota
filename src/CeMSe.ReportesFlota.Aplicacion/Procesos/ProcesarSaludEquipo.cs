using System.Globalization;
using CeMSe.ReportesFlota.Aplicacion.Puertos;
using CeMSe.ReportesFlota.Aplicacion.Seguridad;
using CeMSe.ReportesFlota.Dominio.Seguridad;
using CeMSe.ReportesFlota.Dominio.Salud;

namespace CeMSe.ReportesFlota.Aplicacion.Procesos;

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

/// <summary>
/// Lee el reporte de utilización de flotilla: hoja "Unidades sin movimiento" (número de vehículo y entrada a bodega) y hoja
/// "Unidades fuera de base" (número de vehículo y salida de base).
/// </summary>
public interface ILectorReporteBodega
{
    IReadOnlyList<FilaBodega> Leer(string ruta);

    IReadOnlyList<FilaFueraDeBase> LeerFueraDeBase(string ruta);
}

public interface IEscritorSaludEquipo
{
    void Escribir(string ruta, ResultadoSalud resultado);
}

public sealed record SolicitudSaludEquipo(string RutaGps, string RutaCamaras, string RutaBodega, string CarpetaSalida, bool ReemplazarExistente);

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
/// Horario de Salud de equipo (2026-12-05): el Operador lo ejecuta de 11:00 a 15:59; el Auditor y el Administrador, a
/// cualquier hora (por ejemplo, si urge para una junta). En el calendario el día está en gris antes de las 10:00, en
/// amarillo desde las 10:00 si no se ha ejecutado y en rojo si a las 17:00 no se ejecutó.
/// </summary>
public static class HorarioSaludEquipo
{
    public static readonly TimeOnly Inicio = new(11, 0);
    public static readonly TimeOnly Fin = new(16, 0);
    public static readonly TimeOnly Aviso = new(10, 0);
    public static readonly TimeOnly Limite = new(17, 0);

    /// <summary>Si ese nivel puede ejecutar Salud de equipo a esa hora.</summary>
    public static bool Permite(NivelAcceso nivel, DateTime ahora)
    {
        if (nivel != NivelAcceso.Operador)
        {
            return true;
        }

        var hora = TimeOnly.FromDateTime(ahora);
        return hora >= Inicio && hora < Fin;
    }
}

/// <summary>
/// Caso de uso: Salud de equipo (docs/06). Cualquier nivel lo ejecuta, el Operador solo en su horario
/// (<see cref="HorarioSaludEquipo"/>); la salida se llama "Salud de equipo yyyy-MM-dd HHmm.xlsx" con la hora del proceso
/// (S-D02). Cada ejecución se anota en el índice de turnos con el día, para el calendario; se puede ejecutar otra vez el
/// mismo día (por ejemplo, para reemplazar un reporte adelantado por el completo) y el calendario muestra la última.
/// </summary>
public sealed class ProcesarSaludEquipo(
    ILectorReporteGps lectorGps,
    ILectorReporteCamaras lectorCamaras,
    ILectorReporteBodega lectorBodega,
    IEscritorSaludEquipo escritor,
    IReloj reloj,
    ISistemaArchivos sistemaArchivos,
    IRepositorioFlotillas flotillas,
    IIndiceTurnos indice,
    ContextoSesion contexto)
{
    public const string NombreProceso = "Salud de equipo";

    public static string NombreSalida(DateTime horaProceso) =>
        $"{NombreProceso} {horaProceso.ToString("yyyy-MM-dd HHmm", CultureInfo.InvariantCulture)}.xlsx";

    public ResultadoSaludEquipo Ejecutar(SolicitudSaludEquipo solicitud)
    {
        ArgumentNullException.ThrowIfNull(solicitud);
        if (contexto.Actual is { } sesion && !HorarioSaludEquipo.Permite(sesion.Usuario.Nivel, reloj.Ahora))
        {
            return ResultadoSaludEquipo.Fallido(
                "Salud de equipo se ejecuta de 11:00 a 16:00. Fuera de ese horario lo ejecuta un Auditor o Administrador.");
        }

        var errores = new List<string>();
        ValidadorTurno.ValidarCarpetaSalida(sistemaArchivos, solicitud.CarpetaSalida, errores);
        if (errores.Count > 0)
        {
            return ResultadoSaludEquipo.Fallido([.. errores]);
        }

        IReadOnlyList<FilaGps> gps;
        IReadOnlyList<FilaCamara> camaras;
        IReadOnlyList<FilaBodega> bodega;
        IReadOnlyList<FilaFueraDeBase> fuera;
        try
        {
            gps = lectorGps.Leer(solicitud.RutaGps);
            camaras = lectorCamaras.Leer(solicitud.RutaCamaras);
            bodega = lectorBodega.Leer(solicitud.RutaBodega);
            fuera = lectorBodega.LeerFueraDeBase(solicitud.RutaBodega);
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

        var avisos = new List<string>();
        CatalogoFlotillas catalogo;
        try
        {
            var (guardado, restaurado) = GestionFlotillas.Asegurar(flotillas);
            catalogo = guardado;
            if (restaurado)
            {
                avisos.Add("No existía el catálogo de flotillas: se creó con el integrado al programa.");
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or EscrituraFallidaException)
        {
            catalogo = CatalogoFlotillas.Inicial;
            avisos.Add($"No se pudo leer el catálogo de flotillas; se usó el integrado al programa. {ex.Message}");
        }

        var datos = ProcesadorSaludEquipo.Procesar(gps, camaras, ahora, catalogo, bodega, fuera);
        try
        {
            escritor.Escribir(ruta, datos);
        }
        catch (EscrituraFallidaException ex)
        {
            return ResultadoSaludEquipo.Fallido(ex.Message);
        }

        if (datos.SinNumero.Count > 0)
        {
            avisos.Add($"{datos.SinNumero.Count} equipo(s) sin número de unidad en su nombre; van en su propio renglón y " +
                       $"se deben corregir en el sistema de origen: {string.Join(", ", datos.SinNumero)}.");
        }

        Anotar(ahora, ruta, avisos);
        return new ResultadoSaludEquipo(true, ruta, datos, [], avisos);
    }

    /// <summary>Anota la ejecución con el día (InicioTurno = medianoche); si no se puede, solo lo avisa.</summary>
    private void Anotar(DateTime ahora, string ruta, List<string> avisos)
    {
        try
        {
            indice.Agregar(new TurnoRegistrado(NombreProceso, ahora.Date, ahora.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                null, string.Empty, contexto.Actual?.Usuario.NombreUsuario, ahora, ruta));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            avisos.Add("No se pudo anotar la ejecución en el índice; el calendario no la mostrará.");
        }
    }
}
