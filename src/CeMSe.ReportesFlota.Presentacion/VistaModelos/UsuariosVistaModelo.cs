using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CeMSe.ReportesFlota.Aplicacion.Seguridad;
using CeMSe.ReportesFlota.Dominio.Seguridad;
using CeMSe.ReportesFlota.Presentacion.Servicios;

namespace CeMSe.ReportesFlota.Presentacion.VistaModelos;

/// <summary>Fila de la lista de usuarios. Nunca incluye contraseñas.</summary>
public sealed record FilaUsuario(
    Guid Id, string NombreUsuario, string NombreCompleto, NivelAcceso Nivel, string NivelTexto, string Estado, string CreadoPor,
    string Creado, bool Activo);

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

    private IReadOnlyList<FilaUsuario> _todas = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CambiarNivelCommand), nameof(RestablecerContrasenaCommand), nameof(CambiarEstadoCommand))]
    [NotifyPropertyChangedFor(nameof(TextoSeleccion), nameof(TextoBotonEstado))]
    private FilaUsuario? _seleccionado;

    /// <summary>Búsqueda por usuario o nombre completo.</summary>
    [ObservableProperty]
    private string _filtro = string.Empty;

    [ObservableProperty]
    private bool _mostrarInactivos = true;

    [ObservableProperty]
    private string _resumen = string.Empty;

    public string TextoSeleccion
    {
        get
        {
            if (Seleccionado is { } fila)
            {
                return $"{fila.NombreUsuario} — {fila.NombreCompleto} ({fila.NivelTexto}, {fila.Estado})";
            }
            else
            {
                return "Selecciona un usuario de la lista.";
            }
        }
    }

    public string TextoBotonEstado
    {
        get
        {
            if (Seleccionado is { Activo: false })
            {
                return "Reactivar";
            }
            else
            {
                return "Desactivar";
            }
        }
    }

    partial void OnSeleccionadoChanged(FilaUsuario? value)
    {
        if (value is not null)
        {
            NivelParaSeleccionado = value.Nivel; // se parte del nivel actual
        }
    }

    partial void OnFiltroChanged(string value) => Aplicar();

    partial void OnMostrarInactivosChanged(bool value) => Aplicar();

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

        var seleccionado = Seleccionado?.Id;
        _todas = resultado.Valor!.Select(cuenta =>
        {
            var u = cuenta.Usuario;
            return new FilaUsuario(
                u.Id, u.NombreUsuario, u.NombreCompleto, u.Nivel, Permisos.Nombre(u.Nivel),
                Estado(cuenta), u.CreadoPor, u.FechaCreacion.ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture),
                u.Activo);
        }).ToList();
        var activos = _todas.Count(f => f.Activo);
        Resumen = $"{_todas.Count} usuario(s): {activos} activo(s), {_todas.Count - activos} inactivo(s).";
        Aplicar();
        Seleccionado = Filas.FirstOrDefault(f => f.Id == seleccionado); // conserva la selección tras un cambio
        RecargarMaquinas();
    }

    private void Aplicar()
    {
        var texto = Filtro.Trim();
        Filas.Clear();
        foreach (var fila in _todas.Where(f => MostrarInactivos || f.Activo)
                     .Where(f => texto.Length == 0 ||
                                 f.NombreUsuario.Contains(texto, StringComparison.CurrentCultureIgnoreCase) ||
                                 f.NombreCompleto.Contains(texto, StringComparison.CurrentCultureIgnoreCase)))
        {
            Filas.Add(fila);
        }
    }

    /// <summary>Máquinas autorizadas para usar la aplicación con la misma carpeta compartida (CA-01).</summary>
    public ObservableCollection<string> Maquinas { get; } = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(QuitarMaquinaCommand))]
    private string? _maquinaSeleccionada;

    private bool HayMaquina() => PuedeAdministrar && MaquinaSeleccionada is not null;

    [RelayCommand(CanExecute = nameof(HayMaquina))]
    private void QuitarMaquina()
    {
        var maquina = MaquinaSeleccionada!;
        if (!_dialogos.Confirmar("Máquinas autorizadas", $"¿Quitar la máquina \"{maquina}\"? Ya no podrá usar la aplicación hasta que un Administrador la vuelva a autorizar."))
        {
            return;
        }

        Ejecutar(_gestion.QuitarMaquina(maquina), $"Máquina \"{maquina}\" quitada de las autorizadas.");
    }

    private void RecargarMaquinas()
    {
        Maquinas.Clear();
        if (_gestion.Maquinas() is { Exitoso: true } r)
        {
            foreach (var m in r.Valor!)
            {
                Maquinas.Add(m);
            }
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
        var activar = !fila.Activo;
        string accion;
        string hecho;
        if (activar)
        {
            accion = "reactivar";
            hecho = "reactivado";
        }
        else
        {
            accion = "desactivar";
            hecho = "desactivado";
        }

        if (!_dialogos.Confirmar("Usuarios", $"¿Seguro que quieres {accion} a \"{fila.NombreUsuario}\"?"))
        {
            return;
        }

        Ejecutar(_gestion.CambiarEstado(fila.Id, activar), $"Usuario \"{fila.NombreUsuario}\" {hecho}.");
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

    private static string Estado(CuentaUsuario cuenta)
    {
        if (!cuenta.CredencialIntegra)
        {
            return "Credencial dañada";
        }
        else if (!cuenta.Usuario.Activo)
        {
            return "Inactivo";
        }
        else if (cuenta.DebeCambiarContrasena)
        {
            return "Activo (contraseña temporal)";
        }
        else
        {
            return "Activo";
        }
    }
}
