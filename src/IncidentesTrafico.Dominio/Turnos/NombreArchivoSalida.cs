using System.Globalization;

namespace IncidentesTrafico.Dominio.Turnos;

/// <summary>
/// Convención de nombres de salida para todos los procesos:
/// "&lt;Proceso&gt; T&lt;turno&gt; &lt;yyyy-MM-dd HHmm del inicio del turno&gt;.xlsx".
/// </summary>
public static class NombreArchivoSalida
{
    private const string Extension = ".xlsx";
    private const string SufijoControl = " control";

    public static string DeDatos(string proceso, Turno turno) => Base(proceso, turno) + Extension;

    public static string DeControl(string proceso, Turno turno) => Base(proceso, turno) + SufijoControl + Extension;

    private static string Base(string proceso, Turno turno)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(proceso);
        ArgumentNullException.ThrowIfNull(turno);
        var inicio = turno.Inicio.ToString("yyyy-MM-dd HHmm", CultureInfo.InvariantCulture);
        return $"{proceso.Trim()} T{turno.Numero} {inicio}";
    }
}
