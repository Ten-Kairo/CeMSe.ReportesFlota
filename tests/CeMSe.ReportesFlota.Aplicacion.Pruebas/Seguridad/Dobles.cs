using CeMSe.ReportesFlota.Aplicacion.Auditoria;
using CeMSe.ReportesFlota.Aplicacion.Procesos;
using CeMSe.ReportesFlota.Aplicacion.Puertos;
using CeMSe.ReportesFlota.Aplicacion.Seguridad;
using CeMSe.ReportesFlota.Dominio.Seguridad;

namespace CeMSe.ReportesFlota.Aplicacion.Pruebas.Seguridad;

/// <summary>Repositorio en memoria: reproduce el contrato sin criptografía (esa se prueba en Infraestructura).</summary>
internal sealed class RepositorioFalso : IRepositorioUsuarios
{
    public const string ClaveRecuperacionValida = "ABCD-EFGH";

    private readonly Dictionary<Guid, (CuentaUsuario Cuenta, string Contrasena)> _datos = [];

    /// <summary>Máquinas autorizadas (la primera es la de la instalación).</summary>
    public List<string> Maquinas { get; } = ["PC-OPER-03"];

    public string Maquina
    {
        get => Maquinas[0];
        set
        {
            Maquinas.Clear();
            Maquinas.Add(value);
        }
    }

    public bool Inicializado { get; private set; }

    public List<CambioUsuarios> Cambios { get; } = [];

    public Usuario Agregar(string nombre, NivelAcceso nivel, string contrasena, bool activo = true, bool debeCambiar = false)
    {
        var usuario = new Usuario(Guid.NewGuid(), nombre, nombre.ToUpperInvariant(), nivel, activo, DateTime.Today, "prueba");
        _datos[usuario.Id] = (new CuentaUsuario(usuario, debeCambiar, true), contrasena);
        Inicializado = true;
        return usuario;
    }

    public bool Existe() => Inicializado;

    public ArchivoUsuarios Cargar() => Inicializado
        ? new ArchivoUsuarios(_datos.Values.Select(d => d.Cuenta).ToList(), Maquinas.ToList(), "huella", "v1")
        : throw new ArchivoUsuariosInvalidoException("No existe el archivo.");

    public LlavesUsuario? Verificar(ArchivoUsuarios archivo, Guid idUsuario, string contrasena) =>
        _datos.TryGetValue(idUsuario, out var d) && d.Contrasena == contrasena
            ? new LlavesUsuario(idUsuario, [1], [1],
                Permisos.RecibeClaveDeAuditoria(d.Cuenta.Usuario.Nivel) ? [1] : null,
                Permisos.RecibeClaveDeFirma(d.Cuenta.Usuario.Nivel) ? [1] : null)
            : null;

    /// <summary>Simula la huella anclada en la máquina; queda puesta al inicializar, como en el real.</summary>
    public InstalacionPrevia? Previa { get; set; }

    public bool ReemplazoInstalacionPrevia { get; private set; }

    /// <summary>Simula que alguien borró usuarios.sec (el ancla local sigue).</summary>
    public void BorrarArchivo()
    {
        _datos.Clear();
        Inicializado = false;
    }

    public InstalacionPrevia? InstalacionPrevia() => Previa;

    public ClaveRecuperacion Inicializar(Usuario administrador, string contrasena, string maquina, bool reemplazaInstalacionPrevia = false)
    {
        if (Previa is not null && !reemplazaInstalacionPrevia)
        {
            throw new ArchivoUsuariosInvalidoException("Esta máquina ya tuvo un archivo de usuarios.");
        }

        _datos[administrador.Id] = (new CuentaUsuario(administrador, false, true), contrasena);
        Maquina = maquina;
        Inicializado = true;
        ReemplazoInstalacionPrevia = reemplazaInstalacionPrevia;
        Previa = new InstalacionPrevia(@"C:\SharePoint\usuarios.sec");
        return new ClaveRecuperacion(ClaveRecuperacionValida);
    }

    public LlavesUsuario? DesbloquearConRecuperacion(ArchivoUsuarios archivo, string claveRecuperacion) =>
        claveRecuperacion == ClaveRecuperacionValida ? new LlavesUsuario(Guid.Empty, null, null, [1], [1]) : null;

    public void CambiarContrasenaPropia(ArchivoUsuarios archivo, LlavesUsuario llaves, string nuevaContrasena)
    {
        var d = _datos[llaves.IdUsuario];
        _datos[llaves.IdUsuario] = (d.Cuenta with { DebeCambiarContrasena = false }, nuevaContrasena);
    }

    public void Aplicar(ArchivoUsuarios archivo, LlavesUsuario llavesAdministrador, CambioUsuarios cambio)
    {
        if (llavesAdministrador.PrivadaFirma is null)
        {
            throw new InvalidOperationException("Sin clave de firma.");
        }

        Cambios.Add(cambio);
        switch (cambio)
        {
            case CrearUsuario c:
                _datos[c.Usuario.Id] = (new CuentaUsuario(c.Usuario, c.DebeCambiarContrasena, true), c.ContrasenaTemporal);
                break;
            case CambiarNivel n:
                Modificar(n.IdUsuario, u => u with { Nivel = n.Nivel });
                break;
            case CambiarEstado e:
                Modificar(e.IdUsuario, u => u with { Activo = e.Activo });
                break;
            case RestablecerContrasena r:
                var d = _datos[r.IdUsuario];
                _datos[r.IdUsuario] = (d.Cuenta with { DebeCambiarContrasena = true }, r.ContrasenaTemporal);
                break;
            case AutorizarMaquina m:
                if (!Maquinas.Contains(m.Maquina))
                {
                    Maquinas.Add(m.Maquina);
                }

                break;
            case QuitarMaquina q:
                Maquinas.Remove(q.Maquina);
                break;
        }
    }

    private void Modificar(Guid id, Func<Usuario, Usuario> cambio)
    {
        var d = _datos[id];
        _datos[id] = (d.Cuenta with { Usuario = cambio(d.Cuenta.Usuario) }, d.Contrasena);
    }
}

internal sealed class AuditoriaEnMemoria : IRegistroAuditoria
{
    public List<EventoAuditoria> Eventos { get; } = [];

    public void Registrar(EventoAuditoria evento) => Eventos.Add(evento);
}

/// <summary>Lector falso: devuelve la lectura indicada y recuerda la clave que recibió.</summary>
internal sealed class LectorAuditoriaFalso : ILectorAuditoria
{
    public LecturaAuditoria Lectura { get; set; } = new(@"C:\SharePoint\auditoria.alog", [], 0);

    public byte[]? ClaveRecibida { get; private set; }

    public LecturaAuditoria Leer(byte[] privadaAuditoria)
    {
        ClaveRecibida = privadaAuditoria;
        return Lectura;
    }
}

/// <summary>Índice de turnos y huellas en memoria. La huella es el nombre de los archivos, para poder controlarla.</summary>
internal sealed class IndiceEnMemoria : IIndiceTurnos, IHuellaArchivos, IPreferencias
{
    public List<TurnoRegistrado> Turnos { get; } = [];

    public bool FallaAlEscribir { get; set; }

    public Dictionary<string, string> Carpetas { get; } = [];

    public IReadOnlyList<TurnoRegistrado> Leer() => Turnos;

    public void Agregar(TurnoRegistrado turno)
    {
        if (FallaAlEscribir)
        {
            throw new IOException("OneDrive no disponible.");
        }

        Turnos.Add(turno);
    }

    public string Calcular(IReadOnlyList<string> rutas) => string.Join("|", rutas);

    public string? CarpetaSalida(string proceso) => Carpetas.GetValueOrDefault(proceso);

    public void GuardarCarpetaSalida(string proceso, string carpeta) => Carpetas[proceso] = carpeta;

    /// <summary>Sin contexto, procesa un Administrador (puede cualquier turno ya terminado).</summary>
    public HistorialTurnos Historial(ContextoSesion? contexto = null) => new(this, this, contexto ?? SesionDe(NivelAcceso.Administrador));

    public static ContextoSesion SesionDe(NivelAcceso nivel)
    {
        var escenario = new Escenario();
        escenario.Repositorio.Agregar("usuario", nivel, "Correcta-12345");
        escenario.EntrarComo("usuario", "Correcta-12345");
        return escenario.Contexto;
    }
}

/// <summary>Catálogo de flotillas en memoria; también hace de lector de Excel (devuelve <see cref="ArchivoLeido"/>).</summary>
internal sealed class FlotillasEnMemoria : IRepositorioFlotillas, ILectorFlotillas
{
    public CeMSe.ReportesFlota.Dominio.Salud.CatalogoFlotillas? Guardado { get; set; }

    public IReadOnlyList<CeMSe.ReportesFlota.Dominio.Salud.Flotilla> ArchivoLeido { get; set; } = [];

    public CeMSe.ReportesFlota.Dominio.Salud.CatalogoFlotillas? Cargar() => Guardado;

    public void Guardar(CeMSe.ReportesFlota.Dominio.Salud.CatalogoFlotillas catalogo) => Guardado = catalogo;

    public IReadOnlyList<CeMSe.ReportesFlota.Dominio.Salud.Flotilla> Leer(string ruta) => ArchivoLeido;
}

internal sealed class HoraEnMemoria : IRegistroHora
{
    public DateTime? Ultima { get; set; }

    public DateTime? UltimaVista() => Ultima;

    public void Guardar(DateTime hora) => Ultima = hora;
}

internal sealed class IntentosEnMemoria : IRegistroIntentos
{
    private readonly Dictionary<string, IntentosInicioSesion> _intentos = [];

    public IntentosInicioSesion Obtener(string nombreUsuario) =>
        _intentos.GetValueOrDefault(nombreUsuario) ?? IntentosInicioSesion.Ninguno;

    public void Guardar(string nombreUsuario, IntentosInicioSesion intentos) => _intentos[nombreUsuario] = intentos;
}

internal sealed class EntornoFalso : IEquipo, IReloj, IConfiguracion, ISistemaArchivos
{
    public string NombreMaquina { get; set; } = "PC-OPER-03";

    public string VersionAplicacion { get; set; } = "2.0.0";

    public DateTime Ahora { get; set; } = new(2026, 11, 22, 10, 0, 0);

    public ConfiguracionAplicacion? Configuracion { get; set; } = new(@"C:\SharePoint\usuarios.sec", null);

    public ConfiguracionAplicacion? Cargar() => Configuracion;

    public void Guardar(ConfiguracionAplicacion configuracion) => Configuracion = configuracion;

    public string? ProblemaCarpeta { get; set; }

    public bool Existe(string ruta) => false;

    public string? ProblemaParaEscribir(string carpeta) => ProblemaCarpeta;
}

/// <summary>Arma los casos de uso con los mismos dobles.</summary>
internal sealed class Escenario
{
    public RepositorioFalso Repositorio { get; } = new();

    public IntentosEnMemoria Intentos { get; } = new();

    public AuditoriaEnMemoria Auditoria { get; } = new();

    public EntornoFalso Entorno { get; } = new();

    public ContextoSesion Contexto { get; } = new();

    public InicioSesion InicioSesion => new(Repositorio, Intentos, Auditoria, Entorno, Entorno, Contexto, Hora);

    public HoraEnMemoria Hora { get; } = new();

    public GestionUsuarios Usuarios => new(Repositorio, Contexto, Entorno, Entorno, Auditoria);

    public GestionContrasena Contrasena => new(Repositorio, Contexto, Auditoria, Entorno, Entorno);

    public SalidaSesion Salida => new(Contexto, Auditoria, Entorno, Entorno);

    /// <summary>Acciones registradas, en orden.</summary>
    public IEnumerable<string> Acciones => Auditoria.Eventos.Select(e => e.Accion);

    public FlotillasEnMemoria Flotillas { get; } = new();

    public ConfiguracionInicial ConfiguracionInicial => new(Entorno, Repositorio, Entorno, Entorno, Entorno, Auditoria, Flotillas);

    public GestionFlotillas GestionFlotillas => new(Flotillas, Flotillas, Contexto, Auditoria, Entorno, Entorno);

    public ConsultaAuditoria ConsultaAuditoria(ILectorAuditoria lector) => new(lector, Contexto, Auditoria, Entorno, Entorno);

    /// <summary>Entra y descarta el evento de inicio de sesión, para que cada prueba vea solo lo que hace después.</summary>
    public void EntrarComo(string nombre, string contrasena)
    {
        var eventos = Auditoria.Eventos.Count;
        Assert.True(InicioSesion.Iniciar(nombre, contrasena).Exitoso);
        Auditoria.Eventos.RemoveRange(eventos, Auditoria.Eventos.Count - eventos);
    }
}
