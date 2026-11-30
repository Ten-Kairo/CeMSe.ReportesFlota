using System.Globalization;
using CeMSe.ReportesFlota.Aplicacion.Puertos;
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
/// Caso de uso: Salud de equipo (docs/06). Se ejecuta en cualquier momento y por cualquier nivel (S-D01, S-D03);
/// la salida se llama "Salud de equipo yyyy-MM-dd HHmm.xlsx" con la hora del proceso (S-D02).
/// </summary>
public sealed class ProcesarSaludEquipo(
    ILectorReporteGps lectorGps,
    ILectorReporteCamaras lectorCamaras,
    ILectorReporteBodega lectorBodega,
    IEscritorSaludEquipo escritor,
    IReloj reloj,
    ISistemaArchivos sistemaArchivos,
    IRepositorioFlotillas flotillas)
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

        return new ResultadoSaludEquipo(true, ruta, datos, [], avisos);
    }
}
