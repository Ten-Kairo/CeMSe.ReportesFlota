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

    /// <summary>Ver el calendario de turnos procesados (todos los niveles).</summary>
    VerCalendario,
}

/// <summary>Matriz de permisos por nivel. Única fuente de verdad: la UI y los casos de uso la consultan.</summary>
public static class Permisos
{
    public static bool Tiene(NivelAcceso nivel, Permiso permiso)
    {
        switch (permiso)
        {
            case Permiso.ProcesarArchivos:
            case Permiso.CambiarContrasenaPropia:
            case Permiso.VerCalendario:
                return true;
            case Permiso.LeerAuditoria:
            case Permiso.VerUsuarios:
            case Permiso.VerFlotillas:
            case Permiso.AdministrarFlotillas:
                return nivel >= NivelAcceso.Auditor;
            case Permiso.AdministrarUsuarios:
            case Permiso.ReautorizarMaquina:
            case Permiso.DepurarAuditoria:
            case Permiso.VerArchivosDelPrograma:
                return nivel == NivelAcceso.Administrador;
            default:
                return false;
        }
    }

    /// <summary>El Auditor y el Administrador reciben la clave que abre los logs.</summary>
    public static bool RecibeClaveDeAuditoria(NivelAcceso nivel) => Tiene(nivel, Permiso.LeerAuditoria);

    /// <summary>Solo el Administrador recibe la clave de firma del archivo de usuarios.</summary>
    public static bool RecibeClaveDeFirma(NivelAcceso nivel) => Tiene(nivel, Permiso.AdministrarUsuarios);

    public static string Nombre(NivelAcceso nivel)
    {
        switch (nivel)
        {
            case NivelAcceso.Operador:
                return "Operador";
            case NivelAcceso.Auditor:
                return "Auditor";
            case NivelAcceso.Administrador:
                return "Administrador";
            default:
                return nivel.ToString();
        }
    }
}
