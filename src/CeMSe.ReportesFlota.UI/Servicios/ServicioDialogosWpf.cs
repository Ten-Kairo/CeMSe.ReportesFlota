using System.Diagnostics;
using System.Windows;
using CeMSe.ReportesFlota.Presentacion.Servicios;
using Microsoft.Win32;

namespace CeMSe.ReportesFlota.UI.Servicios;

/// <summary>
/// Implementación WPF de los diálogos. Los archivos se abren y guardan en las carpetas sincronizadas por OneDrive.
/// Todos los diálogos y MessageBox se abren con la ventana de la aplicación como propietaria: son modales y la pantalla de
/// atrás no responde hasta que se cierran.
/// </summary>
public sealed class ServicioDialogosWpf : IServicioDialogos
{
    /// <summary>La ventana activa de la aplicación (o la principal); null antes de que exista alguna.</summary>
    internal static Window? Propietario()
    {
        var aplicacion = Application.Current;
        if (aplicacion is null)
        {
            return null;
        }

        var ventana = aplicacion.Windows.OfType<Window>().FirstOrDefault(v => v.IsActive);
        if (ventana is null)
        {
            ventana = aplicacion.MainWindow;
        }

        if (ventana is { IsLoaded: true })
        {
            return ventana;
        }
        else
        {
            return null;
        }
    }

    /// <summary>MessageBox modal sobre la ventana de la aplicación.</summary>
    internal static MessageBoxResult Mensaje(string texto, string titulo, MessageBoxButton botones, MessageBoxImage icono)
    {
        if (Propietario() is { } propietario)
        {
            return MessageBox.Show(propietario, texto, titulo, botones, icono);
        }
        else
        {
            return MessageBox.Show(texto, titulo, botones, icono);
        }
    }

    public IReadOnlyList<string> SeleccionarArchivos(string titulo, string filtro)
    {
        var dialogo = new OpenFileDialog { Title = titulo, Filter = filtro, Multiselect = true };
        if (dialogo.ShowDialog(Propietario()) == true)
        {
            return dialogo.FileNames;
        }
        else
        {
            return [];
        }
    }

    public string? SeleccionarCarpeta(string titulo)
    {
        var dialogo = new OpenFolderDialog { Title = titulo };
        if (dialogo.ShowDialog(Propietario()) == true)
        {
            return dialogo.FolderName;
        }
        else
        {
            return null;
        }
    }

    public string? GuardarArchivo(string titulo, string filtro, string nombreSugerido)
    {
        var dialogo = new SaveFileDialog { Title = titulo, Filter = filtro, FileName = nombreSugerido, OverwritePrompt = true };
        if (dialogo.ShowDialog(Propietario()) == true)
        {
            return dialogo.FileName;
        }
        else
        {
            return null;
        }
    }

    public bool Confirmar(string titulo, string mensaje) =>
        Mensaje(mensaje, titulo, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

    public void Informar(string titulo, string mensaje) =>
        Mensaje(mensaje, titulo, MessageBoxButton.OK, MessageBoxImage.Information);

    public void AbrirCarpeta(string ruta) =>
        Process.Start(new ProcessStartInfo("explorer.exe") { ArgumentList = { ruta }, UseShellExecute = false })?.Dispose();
}
