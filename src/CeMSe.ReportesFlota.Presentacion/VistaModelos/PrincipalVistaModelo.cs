using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CeMSe.ReportesFlota.Aplicacion.Seguridad;
using CeMSe.ReportesFlota.Dominio.Seguridad;
using CeMSe.ReportesFlota.Presentacion.Navegacion;

namespace CeMSe.ReportesFlota.Presentacion.VistaModelos;

public sealed record ModuloMenu(string Titulo, Func<ObservableObject> Crear);

/// <summary>Pantalla principal: menú según el nivel del usuario (docs/01 §5.2).</summary>
public sealed partial class PrincipalVistaModelo : ObservableObject
{
    private readonly FlujoSesion _flujo;

    public PrincipalVistaModelo(ContextoSesion contexto, FlujoSesion flujo, IFabricaVistaModelos fabrica)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        ArgumentNullException.ThrowIfNull(fabrica);
        _flujo = flujo;
        var sesion = contexto.Actual;
        if (sesion is null)
        {
            throw new InvalidOperationException("No hay sesión iniciada.");
        }

        Usuario = $"{sesion.Usuario.NombreCompleto} ({Permisos.Nombre(sesion.Usuario.Nivel)})";

        Modulos.Add(new ModuloMenu("Inicio", fabrica.Crear<InicioVistaModelo>));
        if (sesion.Puede(Permiso.ProcesarArchivos))
        {
            Modulos.Add(new ModuloMenu("Viajes", fabrica.Crear<ProcesoViajesVistaModelo>));
            Modulos.Add(new ModuloMenu("Incidencias", fabrica.Crear<ProcesoIncidenciasVistaModelo>));
            Modulos.Add(new ModuloMenu("Salud de equipo", fabrica.Crear<SaludEquipoVistaModelo>));
        }

        if (sesion.Puede(Permiso.VerCalendario))
        {
            Modulos.Add(new ModuloMenu("Calendario de turnos", fabrica.Crear<CalendarioVistaModelo>));
        }

        if (sesion.Puede(Permiso.LeerAuditoria))
        {
            Modulos.Add(new ModuloMenu("Auditoría", fabrica.Crear<AuditoriaVistaModelo>));
        }

        if (sesion.Puede(Permiso.VerUsuarios))
        {
            Modulos.Add(new ModuloMenu("Usuarios", fabrica.Crear<UsuariosVistaModelo>));
        }

        if (sesion.Puede(Permiso.VerFlotillas))
        {
            Modulos.Add(new ModuloMenu("Flotillas", fabrica.Crear<FlotillasVistaModelo>));
        }

        if (sesion.Puede(Permiso.VerArchivosDelPrograma))
        {
            Modulos.Add(new ModuloMenu("Archivos del programa", fabrica.Crear<ArchivosProgramaVistaModelo>));
        }

        Modulos.Add(new ModuloMenu("Mi contraseña", fabrica.Crear<CambioContrasenaVistaModelo>));
        ModuloSeleccionado = Modulos[0];
    }

    public string Usuario { get; }

    public ObservableCollection<ModuloMenu> Modulos { get; } = [];

    [ObservableProperty]
    private ModuloMenu? _moduloSeleccionado;

    [ObservableProperty]
    private ObservableObject? _contenido;

    partial void OnModuloSeleccionadoChanged(ModuloMenu? value) => Contenido = value?.Crear();

    [RelayCommand]
    private void CerrarSesion() => _flujo.CerrarSesion();
}
