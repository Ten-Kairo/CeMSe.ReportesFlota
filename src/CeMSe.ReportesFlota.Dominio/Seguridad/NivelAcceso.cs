namespace CeMSe.ReportesFlota.Dominio.Seguridad;

/// <summary>Niveles de acceso (D-25, docs/01-plan-diseno.md §6.1).</summary>
public enum NivelAcceso
{
    Operador = 1,
    Auditor = 2,
    Administrador = 3,
}

public enum Permiso
{
    ProcesarArchivos,
    CambiarContrasenaPropia,
    LeerAuditoria,
    VerUsuarios,
    AdministrarUsuarios,
    ReautorizarMaquina,
    DepurarAuditoria,

    /// <summary>Ver y abrir las carpetas de la aplicación (programa, usuarios, auditoría, datos locales).</summary>
    VerArchivosDelPrograma,

    /// <summary>Ver el catálogo de flotillas (Auditor y Administrador).</summary>
    VerFlotillas,

    /// <summary>Reemplazar el catálogo de flotillas (Auditor y Administrador).</summary>
    AdministrarFlotillas,
}

/// <summary>Matriz de permisos por nivel. Única fuente de verdad: la UI y los casos de uso la consultan.</summary>
public static class Permisos
{
    public static bool Tiene(NivelAcceso nivel, Permiso permiso) => permiso switch
    {
        Permiso.ProcesarArchivos or Permiso.CambiarContrasenaPropia => true,
        Permiso.LeerAuditoria or Permiso.VerUsuarios or Permiso.VerFlotillas or Permiso.AdministrarFlotillas => nivel >= NivelAcceso.Auditor,
        Permiso.AdministrarUsuarios or Permiso.ReautorizarMaquina or Permiso.DepurarAuditoria or Permiso.VerArchivosDelPrograma =>
            nivel == NivelAcceso.Administrador,
        _ => false,
    };

    /// <summary>El Auditor y el Administrador reciben la clave que abre los logs.</summary>
    public static bool RecibeClaveDeAuditoria(NivelAcceso nivel) => Tiene(nivel, Permiso.LeerAuditoria);

    /// <summary>Solo el Administrador recibe la clave de firma del archivo de usuarios.</summary>
    public static bool RecibeClaveDeFirma(NivelAcceso nivel) => Tiene(nivel, Permiso.AdministrarUsuarios);

    public static string Nombre(NivelAcceso nivel) => nivel switch
    {
        NivelAcceso.Operador => "Operador",
        NivelAcceso.Auditor => "Auditor",
        NivelAcceso.Administrador => "Administrador",
        _ => nivel.ToString(),
    };
}
