using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CeMSe.ReportesFlota.Aplicacion.Seguridad;

namespace CeMSe.ReportesFlota.Presentacion.VistaModelos;

/// <summary>
/// Pantalla de inicio dentro de la sesión. A todos les avisa si su exe es más antiguo que el que ya usó la carpeta;
/// al Administrador, además, los avisos pendientes.
/// </summary>
public sealed class InicioVistaModelo : ObservableObject
{
    public InicioVistaModelo(AvisosAdministrador avisos, AvisoVersion? version = null, ActualizacionExe? actualizacion = null)
    {
        ArgumentNullException.ThrowIfNull(avisos);
        if (actualizacion?.Revisar().Aviso is { } avisoExe)
        {
            Avisos.Add(avisoExe);
        }

        if (version?.Obtener() is { } avisoVersion)
        {
            Avisos.Add(avisoVersion);
        }

        foreach (var aviso in avisos.Obtener())
        {
            Avisos.Add(aviso);
        }
    }

    public string Mensaje { get; } =
        "Elige un proceso en el menú para generar su salida: Viajes o Incidencias por turno, o Salud de equipo en cualquier momento.";

    public ObservableCollection<string> Avisos { get; } = [];

    public bool HayAvisos => Avisos.Count > 0;
}
