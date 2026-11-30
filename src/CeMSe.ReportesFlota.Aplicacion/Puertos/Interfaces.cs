using CeMSe.ReportesFlota.Aplicacion.Control;
using CeMSe.ReportesFlota.Dominio.Incidencias;
using CeMSe.ReportesFlota.Dominio.Viajes;

namespace CeMSe.ReportesFlota.Aplicacion.Puertos;

/// <summary>Lee el reporte de Viajes. Lanza <see cref="ArchivoEntradaInvalidoException"/> si no se puede leer.</summary>
public interface ILectorReporteViajes
{
    ReporteViajes Leer(string ruta);
}

/// <summary>Lee el reporte Lertek "Conducción Eficiente (Grupo)".</summary>
public interface ILectorReporteLertek
{
    ReporteLertek Leer(string ruta);
}

/// <summary>Lee la "Lista de alarmas" de Gorila (solo las columnas que usa el proceso).</summary>
public interface ILectorReporteGorila
{
    ReporteGorila Leer(string ruta);
}

public interface IEscritorSalidaViajes
{
    void Escribir(string ruta, IReadOnlyList<RegistroViaje> registros);
}

public interface IEscritorSalidaIncidencias
{
    void Escribir(string ruta, IReadOnlyList<RegistroIncidencia> registros);
}

public interface IEscritorArchivoControl
{
    void Escribir(string ruta, ResumenControl resumen);
}

public interface IReloj
{
    DateTime Ahora { get; }
}

/// <summary>Preferencias de esta máquina que no son de seguridad (por ejemplo, la última carpeta de salida).</summary>
public interface IPreferencias
{
    string? CarpetaSalida(string proceso);

    void GuardarCarpetaSalida(string proceso, string carpeta);
}

public interface ISistemaArchivos
{
    bool Existe(string ruta);

    /// <summary>
    /// Comprueba que se pueda escribir en la carpeta: local, de red o sincronizada de SharePoint/OneDrive.
    /// Devuelve null si se puede, o un mensaje para el usuario si no.
    /// </summary>
    string? ProblemaParaEscribir(string carpeta);
}
