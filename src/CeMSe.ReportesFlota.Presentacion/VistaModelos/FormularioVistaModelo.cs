using CommunityToolkit.Mvvm.ComponentModel;
using CeMSe.ReportesFlota.Aplicacion.Seguridad;

namespace CeMSe.ReportesFlota.Presentacion.VistaModelos;

/// <summary>Base de las pantallas con formulario: muestra los errores de la última operación.</summary>
public abstract partial class FormularioVistaModelo : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayErrores))]
    private string _errores = string.Empty;

    [ObservableProperty]
    private string _mensaje = string.Empty;

    public bool HayErrores => Errores.Length > 0;

    /// <summary>Muestra los errores y devuelve si la operación fue exitosa.</summary>
    protected bool Mostrar(ResultadoOperacion resultado)
    {
        ArgumentNullException.ThrowIfNull(resultado);
        Errores = string.Join(Environment.NewLine, resultado.Errores);
        return resultado.Exitoso;
    }

    protected void Limpiar()
    {
        Errores = string.Empty;
        Mensaje = string.Empty;
    }
}
