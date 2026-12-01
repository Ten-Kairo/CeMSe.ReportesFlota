# CeMSe Reportes de Flota

Aplicación de escritorio en C# (.NET 10, WPF + MVVM) para sanitizar, validar y unir los reportes de Excel de tráfico (Viajes e Incidencias por turno) y revisar la salud de los equipos GPS y cámaras y la ubicación de cada unidad de la flota. Lleva una auditoría cifrada de quién hizo qué y cuándo. Se distribuye como un `.exe` portable, sin instalación.

## Procesos

| Proceso | Entradas | Salida | Cuándo |
|---|---|---|---|
| **Viajes** | Reporte de Viajes del turno | `Viajes T<turno> <fecha hora>.xlsx` + archivo de control | Por turno |
| **Incidencias** | Lertek + Gorila del turno | `Incidencias T<turno> <fecha hora>.xlsx` + archivo de control | Por turno |
| **Salud de equipo** | Último reporte de GPS ("Nacional … Ultima Posicion") + último reporte de cámaras ("La última información en línea") + utilización de flotilla ("Bodegas MByL", unidades sin movimiento) | `Salud de equipo <fecha hora>.xlsx`: un renglón por unidad con su flotilla, cuánto lleva cada equipo sin reportar, estado del GPS, de la cámara y estado general, ubicación (bodega, taller, corralón, en ruta), días dentro y fuera de base y estado de vehículo; hoja Resumen | En cualquier momento |

- **Turnos**: el Operador procesa el turno recién terminado; el Auditor y el Administrador, cualquier turno ya terminado. El domingo en la noche cualquier nivel procesa del sábado 23:00 al domingo 22:59, en tres archivos o en uno solo.
- **Salud de equipo**: un equipo está *Funcionando* si reportó hace 3 días o menos, *Revisar equipo* si hace más de 3 y menos de 5, *Sin funcionar* si hace 5 o más y *No instalado* si no hay datos. La unidad es *Óptima* solo si sus dos equipos reportaron hace menos de 5 días. La flotilla, dirección, región y plaza salen del catálogo de flotillas, que el Auditor y el Administrador mantienen desde la aplicación. Con el reporte de utilización de flotilla se calcula cuánto lleva cada unidad dentro o fuera de base y su **estado de vehículo**: detenida en taller o corralón, revisar equipo GPS, en bodega (ociosa si pasa de 3 días), en viaje largo (más de 2 y hasta 5 días fuera), más de 5 días fuera de base o en ruta. Los resúmenes por flotilla y región se harán en Power BI a partir del archivo de salida.

## Pantallas

| Pantalla | Quién la ve | Qué hace |
|---|---|---|
| Configuración inicial | Primer uso | Carpeta de SharePoint para `usuarios.sec`, primer Administrador y, opcional, la carpeta del exe más reciente |
| Iniciar sesión / Recuperar acceso | Todos | Entrada con usuario y contraseña; clave de recuperación si nadie recuerda la del Administrador |
| Inicio | Todos | Avisos: exe distinto del de la carpeta del exe más reciente, exe más antiguo que el que ya usó la carpeta, copias en conflicto de OneDrive (Administrador) |
| Viajes, Incidencias | Todos | Procesan un turno (o el bloque del domingo) y guardan la salida y su archivo de control |
| Salud de equipo | Todos | GPS + cámaras + utilización de flotilla → `Salud de equipo <fecha hora>.xlsx` |
| Calendario de turnos | Auditor, Administrador | Por día, un cuadro con un color por turno: procesado, faltante o por ocurrir |
| Auditoría | Auditor, Administrador | Bitácora cifrada con filtros, revisión de la cadena y exportación a Excel |
| Flotillas | Auditor, Administrador | Catálogo de flotillas; reemplazo completo desde Excel |
| Usuarios | Administrador (el Auditor solo consulta) | Altas, niveles, contraseñas temporales, activar o desactivar, máquinas autorizadas |
| Archivos del programa | Administrador | Dónde está cada archivo, carpeta de auditoría y carpeta del exe más reciente |
| Mi contraseña | Todos | Cambio de la contraseña propia |

## Documentación

- [Plan de diseño](docs/01-plan-diseno.md): arquitectura, flujo, interfaz, seguridad y auditoría.
- [Dudas y riesgos](docs/02-dudas-y-riesgos.md): decisiones, riesgos de operación y cambios de alcance (CA-01 y CA-02 implementados, CA-03 en espera).
- [Proceso Viajes](docs/03-proceso-viajes.md): reglas de Viajes, procesamiento por turno y quién procesa cada turno.
- [Proceso Incidencias](docs/04-proceso-incidencias.md): Lertek + Gorila, reglas deducidas del script SQL.
- [Documentación técnica](docs/05-documentacion-tecnica.md): cómo está construido el código, dónde vive cada regla y cómo extenderlo. Se actualiza con cada cambio de código.
- [Cambios por versión](CHANGELOG.md): qué trae cada versión del exe.
- [Proceso Salud de equipo](docs/06-proceso-salud-equipo.md): unión de GPS y cámaras, estados, catálogo de flotillas, unidades dentro y fuera de base, estado de vehículo e ideas para reportes en Power BI.

## Estado

Versión actual **2.1.2**, con 368 pruebas automáticas.

| Fase | Estado |
|---|---|
| 0. Base de la solución y publicación portable | ✔ Hecha |
| Motor de reglas de Viajes e Incidencias | ✔ Hecho, verificado contra los Excel de ejemplo |
| 1. Seguridad (usuarios, login, niveles, máquinas autorizadas) | ✔ Hecha; varias máquinas con la misma carpeta de SharePoint (CA-01) |
| 2. Auditoría cifrada (pantalla, exportación a Excel, eventos de seguridad) | ✔ Hecha; falta la depuración de más de 6 meses |
| Pantallas de proceso, calendario de turnos y archivos del programa | ✔ Hechas; reglas de turno por nivel (CA-02) |
| Salud de equipo (GPS + cámaras) y catálogo de flotillas | ✔ Hecho |
| Unidades dentro y fuera de base y estado de vehículo | ✔ Hecho, probado con el exe y los reportes del 26/11 |
| Mensajes de la interfaz | ✔ Revisados con capturas de cada error, éxito, confirmación y aviso; los cuadros de diálogo bloquean la pantalla de atrás hasta responderse |
| Versionado y actualización del exe | ✔ Hecho: script de publicación, release en GitHub con el exe de cada versión, CHANGELOG, versión en la bitácora, aviso de exe antiguo y carpeta opcional del exe más reciente |
| Depuración en Visual Studio | ✔ Botón Ejecutar (F5) con la aplicación como proyecto de inicio |
| Integración con Power BI, inventario de unidades (bajas) | Fuera de alcance por ahora; ideas en [docs/06 §6d](docs/06-proceso-salud-equipo.md) |
| Bitácora e inicio de sesión en SQL (CA-03) | En espera; faltan los casos de uso ([docs/02 §3b](docs/02-dudas-y-riesgos.md)) |
| Pendientes técnicos ([docs/05 §10](docs/05-documentacion-tecnica.md)) | Depuración de la auditoría y columna "Último acceso"; lector de CSV (en espera de ejemplos); bloqueo para administradores simultáneos; aviso si una reinstalación borra también `%LOCALAPPDATA%`; quitar el código temporal de migración de nombre cuando todas las máquinas usen el exe nuevo |
| Pruebas en el entorno real | Pendientes: el exe en la PC de la empresa con SharePoint y dos máquinas con la misma carpeta; en pantalla, la configuración inicial completa y el cierre por inactividad |
| Dudas con el solicitante | Catálogo de flotillas (`CDV` "Mayoreo Victoria", `TXR` "Tooreón"); dudas de Viajes, Incidencias y generales que hoy usan la propuesta por defecto ([docs/02](docs/02-dudas-y-riesgos.md), [docs/03](docs/03-proceso-viajes.md), [docs/04](docs/04-proceso-incidencias.md)) |

## Estructura

```
src/
  CeMSe.ReportesFlota.Dominio/          Reglas de negocio (turnos, conversiones, Viajes, Incidencias, Salud de equipo, flotillas, niveles). C# puro.
  CeMSe.ReportesFlota.Aplicacion/       Casos de uso (procesos, calendario, flotillas, usuarios, auditoría); interfaces (puertos).
  CeMSe.ReportesFlota.Infraestructura/  Excel (ClosedXML), archivo de usuarios cifrado y firmado, auditoría, catálogos, config.json.
  CeMSe.ReportesFlota.Presentacion/     VistaModelos (CommunityToolkit.Mvvm), sin referencia a WPF.
  CeMSe.ReportesFlota.UI/               WPF: vistas y arranque. Genera CeMSe.ReportesFlota.exe.
tests/                                Pruebas xUnit por proyecto.
```

## Compilar, probar y publicar

Requiere el SDK de .NET 10. Las pruebas de aceptación usan la carpeta `Ejemplos/`, que **no está en git** porque contiene datos operativos reales. Si no está, esas pruebas se marcan como omitidas. También se puede indicar su ubicación con la variable `INCIDENTES_EJEMPLOS`.

```powershell
dotnet test
```

En Visual Studio se abre `CeMSe.ReportesFlota.slnx` y se depura con el botón Ejecutar (F5): el proyecto de inicio es `CeMSe.ReportesFlota.UI`. Al depurar, el exe corre desde `src/CeMSe.ReportesFlota.UI/bin/Debug/net10.0-windows/`, que tiene su propio `config.json`.

```powershell
dotnet publish src/CeMSe.ReportesFlota.UI -c Release -o dist/CeMSe.ReportesFlota
```

Para entregar una versión nueva se usa el script, que corre las pruebas, sube el número, actualiza el [CHANGELOG](CHANGELOG.md), publica el exe, crea la etiqueta `vX.Y.Z` y el release en GitHub con el exe descargable (Mayor: obliga a actualizar todas las máquinas; Menor: algo nuevo compatible; Parche: corrección):

```powershell
.\publicar.ps1 -Incremento Menor -Notas "Cambio 1", "Cambio 2"
```

El resultado es un único `dist/CeMSe.ReportesFlota/CeMSe.ReportesFlota.exe` (autocontenido, win-x64) que se ejecuta sin instalar nada. Al publicar también se copia a `Ejecutable/CeMSe.ReportesFlota.exe` en la raíz del repositorio (carpeta fuera de git).

## Versiones y actualización del exe

- Versión actual: **2.1.2** (`Directory.Build.props`; cambios en el [CHANGELOG](CHANGELOG.md)).
- **Descarga:** cada versión tiene su `CeMSe.ReportesFlota.exe` y su código fuente en [Releases](https://github.com/Ten-Kairo/CeMSe.ReportesFlota/releases). `publicar.ps1` crea el release al publicar; para crear o actualizar el de una versión ya publicada: `.\publicar-release.ps1 -Version X.Y.Z`.
- La Auditoría registra qué versión usa cada máquina al iniciar sesión. Un exe más antiguo que el que ya usó la carpeta compartida avisa que se debe actualizar.
- Opcional: el Administrador establece una carpeta de SharePoint donde deja el exe más reciente (en la configuración inicial o en "Archivos del programa"). Al entrar, cada máquina compara su exe con ese por SHA-256 y avisa si es distinto. Si se vacía, no se compara.
- Para actualizar una máquina: cerrar la aplicación y reemplazar el exe junto a `config.json`.

> Hasta la versión 1.2.0 la aplicación se llamaba **IncidentesTrafico** (`IncidentesTrafico.exe`). El exe nuevo conserva el `config.json` y los archivos de la carpeta compartida; convierte `usuarios.sec` al formato nuevo al abrirlo (por eso hay que actualizar el exe en todas las máquinas a la vez) y al arrancar mueve solo `%LOCALAPPDATA%\IncidentesTrafico` (y `CeMSe.ControlFlota`, un nombre intermedio que duró unas horas) a `%LOCALAPPDATA%\CeMSe.ReportesFlota`.
