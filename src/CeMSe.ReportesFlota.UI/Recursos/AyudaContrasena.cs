using System.Windows;
using System.Windows.Controls;

namespace CeMSe.ReportesFlota.UI.Recursos;

/// <summary>
/// PasswordBox no permite enlazar su contenido: esta propiedad adjunta lo sincroniza con el VistaModelo.
/// Al vaciar la propiedad en el VistaModelo (tras usarla), el cuadro también se vacía.
/// </summary>
public static class AyudaContrasena
{
    public static readonly DependencyProperty ContrasenaProperty = DependencyProperty.RegisterAttached(
        "Contrasena", typeof(string), typeof(AyudaContrasena),
        // El valor por defecto es null (no ""), para que el primer enlace a "" ya dispare AlCambiar
        // y se conecte el evento PasswordChanged. Con "" el cuadro nunca avisaba lo que se escribía.
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, AlCambiar));

    private static readonly DependencyProperty ActualizandoProperty =
        DependencyProperty.RegisterAttached("Actualizando", typeof(bool), typeof(AyudaContrasena));

    public static string? GetContrasena(DependencyObject elemento) => (string?)elemento.GetValue(ContrasenaProperty);

    public static void SetContrasena(DependencyObject elemento, string valor) => elemento.SetValue(ContrasenaProperty, valor);

    private static void AlCambiar(DependencyObject elemento, DependencyPropertyChangedEventArgs e)
    {
        if (elemento is not PasswordBox cuadro)
        {
            return;
        }

        cuadro.PasswordChanged -= AlEscribir;
        if (!(bool)cuadro.GetValue(ActualizandoProperty))
        {
            if (e.NewValue is string contrasena)
            {
                cuadro.Password = contrasena;
            }
            else
            {
                cuadro.Password = string.Empty;
            }
        }

        cuadro.PasswordChanged += AlEscribir;
    }

    private static void AlEscribir(object remitente, RoutedEventArgs e)
    {
        var cuadro = (PasswordBox)remitente;
        cuadro.SetValue(ActualizandoProperty, true);
        SetContrasena(cuadro, cuadro.Password);
        cuadro.SetValue(ActualizandoProperty, false);
    }
}
