# Cambios por versión

Versionado semántico `MAYOR.MENOR.PARCHE`:

- **MAYOR**: obliga a actualizar el exe en todas las máquinas a la vez o cambia el formato de los archivos compartidos.
- **MENOR**: proceso, pantalla, columna o regla nueva, compatible con la versión anterior.
- **PARCHE**: corrección sin cambio de reglas.

Cada versión se publica con `publicar.ps1`, que agrega aquí sus notas. En GitHub cada una tiene su etiqueta `vX.Y.Z`.

<!-- versiones -->

## [1.2.0] - 2026-11-29

Versiones anteriores a este registro, todavía con el nombre IncidentesTrafico:

- Viajes e Incidencias por turno, con archivo de control y aviso si un turno ya se procesó.
- Turnos: el Operador procesa el turno recién terminado; el Auditor y el Administrador, cualquier turno terminado; el domingo en la noche se procesan los tres turnos del domingo.
- Calendario de turnos procesados.
- Salud de equipo (GPS y cámaras) con el catálogo de flotillas y su pantalla de mantenimiento.
- Usuarios con tres niveles, máquinas autorizadas (varias con la misma carpeta de SharePoint) y clave de recuperación.
- Auditoría cifrada con su pantalla, exportación a Excel y eventos de seguridad.
- Cierre de sesión por inactividad y pantalla "Archivos del programa".
