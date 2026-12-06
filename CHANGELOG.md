# Cambios por versión

Versionado semántico `MAYOR.MENOR.PARCHE`:

- **MAYOR**: obliga a actualizar el exe en todas las máquinas a la vez o cambia el formato de los archivos compartidos.
- **MENOR**: proceso, pantalla, columna o regla nueva, compatible con la versión anterior.
- **PARCHE**: corrección sin cambio de reglas.

Cada versión se publica con `publicar.ps1`, que agrega aquí sus notas. En GitHub cada una tiene su etiqueta `vX.Y.Z`.

<!-- versiones -->

## [2.4.0] - 2026-12-05

- Calendario: Salud de equipo por día (gris antes de las 10:00, amarillo desde las 10:00, verde ejecutado, rojo si a las 17:00 no se ejecutó).
- Salud de equipo: el Operador lo ejecuta de 11:00 a 16:00; Auditor y Administrador a cualquier hora. Se puede ejecutar otra vez el mismo día para reemplazar un reporte adelantado.

## [2.3.1] - 2026-12-05

- Calendario: cada sección es el turno de trabajo que ejecuta los datos del turno anterior; el turno que ya los ejecutó sale en verde.

## [2.3.0] - 2026-12-05

- Calendario de turnos con semáforo: verde ejecutado, rojo no se ejecutó, amarillo se debe ejecutar en el turno actual y gris todavía no empieza. Leyenda a un lado del calendario.

## [2.2.0] - 2026-12-05

- El Calendario de turnos lo ven todos los niveles (Operador, Auditor y Administrador).
- Etiquetas nuevas: Reporte de viajes (nacional_viajes), Reporte de Lertek (nacional_conduccion_eficiente) y Reporte de Gorila (Lista de alarmas).

## [2.1.3] - 2026-12-01

- Código más legible: las condiciones se escriben con if / else y switch en lugar de formas abreviadas. Sin cambios de funcionamiento.

## [2.1.2] - 2026-11-29

- Visual Studio: la aplicación es el proyecto de inicio, así se depura con el botón Ejecutar (F5).

## [2.1.1] - 2026-11-29

- Los cuadros de mensaje bloquean la pantalla de atrás hasta que se responden.
- Mi contraseña: el resultado sale junto al botón y tras un error solo se borra lo que hay que volver a escribir.
- Usuarios y Archivos del programa: los mensajes salen junto a la sección que los provocó.
- Inicio: el recuadro de avisos se titula Avisos; Flotillas avisa al cancelar el reemplazo; Salud de equipo explica mejor un reporte de cámaras equivocado.

## [2.1.0] - 2026-11-29

- Carpeta opcional del exe más reciente: el Administrador la establece en la configuración inicial o en Archivos del programa, y la puede vaciar.
- Con la carpeta establecida, cada máquina compara su exe con el de la carpeta (SHA-256) al entrar y avisa si debe reemplazarlo.

## [2.0.0] - 2026-11-29

- Nombre nuevo: CeMSe Reportes de Flota (CeMSe.ReportesFlota.exe). Al abrir, mueve los archivos locales del nombre anterior.
- usuarios.sec cambia de formato: hay que reemplazar el exe en todas las máquinas el mismo día.
- Salud de equipo pide el reporte de utilización de flotilla y agrega ubicación de la unidad, días dentro y fuera de base y estado de vehículo.
- Calendario: cada día muestra un cuadro con tres secciones, una por turno (verde, rojo o gris).
- La Auditoría registra la versión del exe al iniciar sesión, y un exe más antiguo que el que ya usó la carpeta avisa que debe actualizarse.

## [1.2.0] - 2026-11-29

Versiones anteriores a este registro, todavía con el nombre IncidentesTrafico:

- Viajes e Incidencias por turno, con archivo de control y aviso si un turno ya se procesó.
- Turnos: el Operador procesa el turno recién terminado; el Auditor y el Administrador, cualquier turno terminado; el domingo en la noche se procesan los tres turnos del domingo.
- Calendario de turnos procesados.
- Salud de equipo (GPS y cámaras) con el catálogo de flotillas y su pantalla de mantenimiento.
- Usuarios con tres niveles, máquinas autorizadas (varias con la misma carpeta de SharePoint) y clave de recuperación.
- Auditoría cifrada con su pantalla, exportación a Excel y eventos de seguridad.
- Cierre de sesión por inactividad y pantalla "Archivos del programa".
