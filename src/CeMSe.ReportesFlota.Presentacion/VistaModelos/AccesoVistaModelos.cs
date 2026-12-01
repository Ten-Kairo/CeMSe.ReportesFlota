using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CeMSe.ReportesFlota.Aplicacion.Seguridad;
using CeMSe.ReportesFlota.Presentacion.Navegacion;
using CeMSe.ReportesFlota.Presentacion.Servicios;

namespace CeMSe.ReportesFlota.Presentacion.VistaModelos;

/// <summary>Asistente de primer uso: ubicación del archivo de usuarios y primer Administrador (D-28).</summary>
public sealed partial class PrimerUsoVistaModelo(
    ConfiguracionInicial configuracionInicial, IServicioDialogos dialogos, FlujoSesion flujo) : FormularioVistaModelo
{
    [ObservableProperty]
    private string _carpeta = string.Empty;

    [ObservableProperty]
    private string _nombreUsuario = string.Empty;

    [ObservableProperty]
    private string _nombreCompleto = string.Empty;

    [ObservableProperty]
    private string _contrasena = string.Empty;

    [ObservableProperty]
    private string _confirmacion = string.Empty;

    [ObservableProperty]
    private bool _confirmaReinstalacion;

    /// <summary>Opcional: carpeta de SharePoint donde se dejará el exe más reciente para que cada máquina se compare.</summary>
    [ObservableProperty]
    private string _carpetaExeReciente = string.Empty;

    [RelayCommand]
    private void ElegirCarpetaExe()
    {
        if (dialogos.SeleccionarCarpeta("Carpeta de SharePoint donde se dejará el exe más reciente") is { } elegida)
        {
            CarpetaExeReciente = elegida;
        }
    }

    [RelayCommand]
    private void VaciarCarpetaExe() => CarpetaExeReciente = string.Empty;

    /// <summary>Solo se pide la carpeta si todavía no existe config.json.</summary>
    public bool RequiereCarpeta { get; } = configuracionInicial.FaltaConfiguracion;

    /// <summary>Esta máquina ya tuvo un archivo de usuarios: se muestra el aviso y se pide confirmar.</summary>
    public bool EsReinstalacion { get; } = configuracionInicial.InstalacionPrevia is not null;

    [RelayCommand]
    private void ElegirCarpeta()
    {
        var elegida = dialogos.SeleccionarCarpeta("Carpeta de SharePoint para el archivo de usuarios");
        if (elegida is not null)
        {
            Carpeta = elegida;
        }
    }

    [RelayCommand]
    private void Crear()
    {
        string? carpeta = null;
        if (RequiereCarpeta)
        {
            carpeta = Carpeta;
        }

        string? carpetaExe = null;
        if (!string.IsNullOrWhiteSpace(CarpetaExeReciente))
        {
            carpetaExe = CarpetaExeReciente;
        }

        var resultado = configuracionInicial.CrearPrimerAdministrador(new SolicitudPrimerAdministrador(
            carpeta, NombreUsuario, NombreCompleto, Contrasena, Confirmacion, ConfirmaReinstalacion, carpetaExe));
        Contrasena = Confirmacion = string.Empty;
        if (Mostrar(resultado))
        {
            flujo.MostrarClaveRecuperacion(resultado.Valor!);
        }
    }
}

/// <summary>Se muestra una sola vez: no se puede continuar sin confirmar que la clave se guardó (D-27).</summary>
public sealed partial class ClaveRecuperacionVistaModelo(ClaveRecuperacion clave, FlujoSesion flujo) : ObservableObject
{
    public string Clave { get; } = clave.Texto;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ContinuarCommand))]
    private bool _confirmoQueLaGuarde;

    private bool PuedeContinuar() => ConfirmoQueLaGuarde;

    [RelayCommand(CanExecute = nameof(PuedeContinuar))]
    private void Continuar() => flujo.IrAlInicio();
}

/// <summary>Falta usuarios.sec en una máquina que ya tuvo uno: restaurar, o reinstalar de forma deliberada.</summary>
public sealed partial class ArchivoUsuariosFaltanteVistaModelo(string detalle, FlujoSesion flujo) : ObservableObject
{
    public string Detalle { get; } = detalle;

    [RelayCommand]
    private void Reintentar() => flujo.IrAlInicio();

    [RelayCommand]
    private void Reinstalar() => flujo.IrAReinstalacion();
}

public sealed partial class ArchivoInvalidoVistaModelo(string detalle, FlujoSesion flujo) : ObservableObject
{
    public string Detalle { get; } = detalle;

    [RelayCommand]
    private void Reintentar() => flujo.IrAlInicio();
}

public sealed partial class InicioSesionVistaModelo(InicioSesion inicioSesion, FlujoSesion flujo, IEquipo equipo)
    : FormularioVistaModelo
{
    [ObservableProperty]
    private string _nombreUsuario = string.Empty;

    [ObservableProperty]
    private string _contrasena = string.Empty;

    public string Maquina { get; } = equipo.NombreMaquina;

    [RelayCommand]
    private void Entrar()
    {
        var resultado = inicioSesion.Iniciar(NombreUsuario, Contrasena);
        Contrasena = string.Empty;
        if (resultado.Error is not null)
        {
            Errores = resultado.Error;
        }
        else
        {
            Errores = string.Empty;
        }

        if (resultado.Exitoso)
        {
            flujo.TrasIniciarSesion(resultado);
        }
    }

    [RelayCommand]
    private void UsarClaveDeRecuperacion() => flujo.MostrarRecuperacionDeAcceso();
}

/// <summary>Crea un Administrador nuevo con la clave de recuperación impresa.</summary>
public sealed partial class RecuperacionAccesoVistaModelo(InicioSesion inicioSesion, FlujoSesion flujo) : FormularioVistaModelo
{
    [ObservableProperty]
    private string _claveRecuperacion = string.Empty;

    [ObservableProperty]
    private string _nombreUsuario = string.Empty;

    [ObservableProperty]
    private string _nombreCompleto = string.Empty;

    [ObservableProperty]
    private string _contrasena = string.Empty;

    [ObservableProperty]
    private string _confirmacion = string.Empty;

    [RelayCommand]
    private void Recuperar()
    {
        var resultado = inicioSesion.IniciarConRecuperacion(new SolicitudRecuperacion(
            ClaveRecuperacion, NombreUsuario, NombreCompleto, Contrasena, Confirmacion));
        Contrasena = Confirmacion = string.Empty;
        if (resultado.Error is not null)
        {
            Errores = resultado.Error;
        }
        else
        {
            Errores = string.Empty;
        }

        if (resultado.Exitoso)
        {
            ClaveRecuperacion = string.Empty;
            flujo.TrasIniciarSesion(resultado);
        }
    }

    [RelayCommand]
    private void Volver() => flujo.IrAlInicio();
}

/// <summary>Cambio de la contraseña propia: obligatorio tras una contraseña temporal, opcional desde el menú.</summary>
public sealed partial class CambioContrasenaVistaModelo(GestionContrasena gestion, FlujoSesion flujo) : FormularioVistaModelo
{
    [ObservableProperty]
    private string _actual = string.Empty;

    [ObservableProperty]
    private string _nueva = string.Empty;

    [ObservableProperty]
    private string _confirmacion = string.Empty;

    [ObservableProperty]
    private bool _esObligatorio;

    /// <summary>Indicación fija arriba del formulario (contraseña temporal); el resultado va junto al botón en <see cref="FormularioVistaModelo.Mensaje"/>.</summary>
    [ObservableProperty]
    private string _indicacion = string.Empty;

    public void HacerObligatorio()
    {
        EsObligatorio = true;
        Indicacion = "Tu contraseña es temporal. Elige una nueva para continuar.";
    }

    [RelayCommand]
    private void Guardar()
    {
        Limpiar();
        var resultado = gestion.CambiarPropia(Actual, Nueva, Confirmacion);
        if (!Mostrar(resultado))
        {
            // Solo se borra lo que hay que volver a escribir.
            if (resultado.Errores.Contains(GestionContrasena.MensajeActualIncorrecta))
            {
                Actual = string.Empty;
            }
            else if (resultado.Errores.Count == 1 && resultado.Errores[0] == ValidacionesUsuario.MensajeConfirmacionDistinta)
            {
                Confirmacion = string.Empty;
            }
            else
            {
                Nueva = Confirmacion = string.Empty;
            }

            return;
        }

        Actual = Nueva = Confirmacion = string.Empty;

        if (EsObligatorio)
        {
            flujo.IrAPrincipal();
        }
        else
        {
            Mensaje = "Contraseña actualizada.";
        }
    }

    [RelayCommand]
    private void CerrarSesion() => flujo.CerrarSesion();
}

/// <summary>Máquina no autorizada: un Administrador puede autorizar esta máquina (D-33, docs/01 §6.4).</summary>
public sealed partial class ReautorizarMaquinaVistaModelo(GestionUsuarios gestion, FlujoSesion flujo, IEquipo equipo)
    : FormularioVistaModelo
{
    public string Maquina { get; } = equipo.NombreMaquina;

    [RelayCommand]
    private void Autorizar()
    {
        if (Mostrar(gestion.ReautorizarEstaMaquina()))
        {
            flujo.IrAlInicio();
        }
    }

    [RelayCommand]
    private void Cancelar() => flujo.CerrarSesion();
}
