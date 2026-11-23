using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IncidentesTrafico.Aplicacion.Seguridad;
using IncidentesTrafico.Dominio.Seguridad;
using IncidentesTrafico.Presentacion.Servicios;

namespace IncidentesTrafico.Presentacion.VistaModelos;

/// <summary>Fila de la lista de usuarios. Nunca incluye contraseñas.</summary>
public sealed record FilaUsuario(
    Guid Id, string NombreUsuario, string NombreCompleto, NivelAcceso Nivel, string NivelTexto, string Estado, string CreadoPor,
    string Creado);

/// <summary>Módulo Usuarios: el Auditor solo ve la lista; el Administrador crea y modifica (docs/01 §5.5).</summary>
public sealed partial class UsuariosVistaModelo : FormularioVistaModelo
{
    private readonly GestionUsuarios _gestion;
    private readonly IServicioDialogos _dialogos;

    public UsuariosVistaModelo(GestionUsuarios gestion, ContextoSesion contexto, IServicioDialogos dialogos)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        _gestion = gestion;
        _dialogos = dialogos;
        PuedeAdministrar = contexto.Actual?.Puede(Permiso.AdministrarUsuarios) == true;
        Recargar();
    }

    public bool PuedeAdministrar { get; }

    public IReadOnlyList<NivelAcceso> Niveles { get; } = Enum.GetValues<NivelAcceso>();

    public ObservableCollection<FilaUsuario> Filas { get; } = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CambiarNivelCommand), nameof(RestablecerContrasenaCommand), nameof(CambiarEstadoCommand))]
    private FilaUsuario? _seleccionado;

    // Alta
    [ObservableProperty]
    private string _nuevoNombreUsuario = string.Empty;

    [ObservableProperty]
    private string _nuevoNombreCompleto = string.Empty;

    [ObservableProperty]
    private NivelAcceso _nuevoNivel = NivelAcceso.Operador;

    [ObservableProperty]
    private string _nuevaContrasena = string.Empty;

    [ObservableProperty]
    private string _nuevaConfirmacion = string.Empty;

    // Acciones sobre el seleccionado
    [ObservableProperty]
    private NivelAcceso _nivelParaSeleccionado = NivelAcceso.Operador;

    [ObservableProperty]
    private string _contrasenaTemporal = string.Empty;

    [ObservableProperty]
    private string _confirmacionTemporal = string.Empty;

    [RelayCommand]
    private void Recargar()
    {
        var resultado = _gestion.Listar();
        if (!Mostrar(resultado))
        {
            return;
        }

        Filas.Clear();
        foreach (var cuenta in resultado.Valor!)
        {
            var u = cuenta.Usuario;
            Filas.Add(new FilaUsuario(
                u.Id, u.NombreUsuario, u.NombreCompleto, u.Nivel, Permisos.Nombre(u.Nivel),
                Estado(cuenta), u.CreadoPor, u.FechaCreacion.ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture)));
        }
    }

    [RelayCommand]
    private void Crear()
    {
        var resultado = _gestion.Crear(new SolicitudNuevoUsuario(
            NuevoNombreUsuario, NuevoNombreCompleto, NuevoNivel, NuevaContrasena, NuevaConfirmacion));
        NuevaContrasena = NuevaConfirmacion = string.Empty;
        if (Mostrar(resultado))
        {
            Mensaje = $"Usuario \"{NuevoNombreUsuario.Trim().ToLowerInvariant()}\" creado. Deberá cambiar la contraseña al entrar.";
            NuevoNombreUsuario = NuevoNombreCompleto = string.Empty;
            RecargarConservandoMensaje();
        }
    }

    private bool HaySeleccion() => PuedeAdministrar && Seleccionado is not null;

    [RelayCommand(CanExecute = nameof(HaySeleccion))]
    private void CambiarNivel() => Ejecutar(
        _gestion.CambiarNivel(Seleccionado!.Id, NivelParaSeleccionado),
        $"Nivel de \"{Seleccionado.NombreUsuario}\" cambiado a {Permisos.Nombre(NivelParaSeleccionado)}.");

    [RelayCommand(CanExecute = nameof(HaySeleccion))]
    private void RestablecerContrasena()
    {
        var resultado = _gestion.RestablecerContrasena(Seleccionado!.Id, ContrasenaTemporal, ConfirmacionTemporal);
        ContrasenaTemporal = ConfirmacionTemporal = string.Empty;
        Ejecutar(resultado, $"Contraseña de \"{Seleccionado.NombreUsuario}\" restablecida. Deberá cambiarla al entrar.");
    }

    [RelayCommand(CanExecute = nameof(HaySeleccion))]
    private void CambiarEstado()
    {
        var fila = Seleccionado!;
        var activar = fila.Estado != "Activo";
        var accion = activar ? "reactivar" : "desactivar";
        if (!_dialogos.Confirmar("Usuarios", $"¿Seguro que quieres {accion} a \"{fila.NombreUsuario}\"?"))
        {
            return;
        }

        Ejecutar(_gestion.CambiarEstado(fila.Id, activar), $"Usuario \"{fila.NombreUsuario}\" {(activar ? "reactivado" : "desactivado")}.");
    }

    private void Ejecutar(ResultadoOperacion resultado, string mensajeExito)
    {
        Mensaje = string.Empty;
        if (Mostrar(resultado))
        {
            Mensaje = mensajeExito;
            RecargarConservandoMensaje();
        }
    }

    private void RecargarConservandoMensaje()
    {
        var mensaje = Mensaje;
        Recargar();
        Mensaje = mensaje;
    }

    private static string Estado(CuentaUsuario cuenta) => cuenta switch
    {
        { CredencialIntegra: false } => "Credencial dañada",
        { Usuario.Activo: false } => "Inactivo",
        { DebeCambiarContrasena: true } => "Activo (contraseña temporal)",
        _ => "Activo",
    };
}
