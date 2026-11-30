# IncidentesTrafico

Aplicación de escritorio en C# (.NET 10, WPF + MVVM) para sanitizar, validar y unir los reportes de Excel de tráfico. Lleva una auditoría cifrada de quién hizo qué y cuándo. Se distribuye como un `.exe` portable, sin instalación.

## Procesos

| Proceso | Entradas | Salida | Cuándo |
|---|---|---|---|
| **Viajes** | Reporte de Viajes del turno | `Viajes T<turno> <fecha hora>.xlsx` + archivo de control | Por turno |
| **Incidencias** | Lertek + Gorila del turno | `Incidencias T<turno> <fecha hora>.xlsx` + archivo de control | Por turno |
| **Salud de equipo** | Último reporte de GPS ("Nacional … Ultima Posicion") + último reporte de cámaras ("La última información en línea") + utilización de flotilla ("Bodegas MByL", unidades sin movimiento) | `Salud de equipo <fecha hora>.xlsx`: un renglón por unidad con su flotilla, cuánto lleva cada equipo sin reportar, estado del GPS, de la cámara y estado general, ubicación (bodega, taller, corralón, en ruta) y días dentro de base; hoja Resumen | En cualquier momento |

- **Turnos**: el Operador procesa el turno recién terminado; el Auditor y el Administrador, cualquier turno ya terminado. El domingo en la noche cualquier nivel procesa del sábado 23:00 al domingo 22:59, en tres archivos o en uno solo.
- **Salud de equipo**: un equipo está *Funcionando* si reportó hace 3 días o menos, *Revisar equipo* si hace más de 3 y menos de 5, *Sin funcionar* si hace 5 o más y *No instalado* si no hay datos. La unidad es *Óptima* solo si sus dos equipos reportaron hace menos de 5 días. La flotilla, dirección, región y plaza salen del catálogo de flotillas, que el Auditor y el Administrador mantienen desde la aplicación. Pendiente: el estado de vehículo.

## Documentación

- [Plan de diseño](docs/01-plan-diseno.md): arquitectura, flujo, interfaz, seguridad y auditoría.
- [Dudas y riesgos](docs/02-dudas-y-riesgos.md): decisiones, riesgos de operación y cambios de alcance en espera.
- [Proceso Viajes](docs/03-proceso-viajes.md): reglas de Viajes, procesamiento por turno y quién procesa cada turno.
- [Proceso Incidencias](docs/04-proceso-incidencias.md): Lertek + Gorila, reglas deducidas del script SQL.
- [Documentación técnica](docs/05-documentacion-tecnica.md): cómo está construido el código, dónde vive cada regla y cómo extenderlo. Se actualiza con cada cambio de código.
- [Proceso Salud de equipo](docs/06-proceso-salud-equipo.md): unión de GPS y cámaras, estados, catálogo de flotillas, unidades dentro y fuera de base, estado de vehículo e ideas para reportes en Power BI.

## Estado

| Fase | Estado |
|---|---|
| 0. Base de la solución y publicación portable | ✔ Hecha |
| Motor de reglas de Viajes e Incidencias | ✔ Hecho, verificado contra los Excel de ejemplo |
| 1. Seguridad (usuarios, login, niveles, máquinas autorizadas) | ✔ Hecha; varias máquinas con la misma carpeta de SharePoint |
| 2. Auditoría cifrada (pantalla, exportación a Excel, eventos de seguridad) | ✔ Hecha; falta la depuración de más de 6 meses |
| Pantallas de proceso, calendario de turnos y archivos del programa | ✔ Hechas |
| Salud de equipo (GPS + cámaras) y catálogo de flotillas | ✔ Hecho |
| Unidades sin movimiento (bodega): ubicación y días dentro de base | ✔ Hecho; el estado de vehículo, en definición |

## Estructura

```
src/
  IncidentesTrafico.Dominio/          Reglas de negocio (turnos, conversiones, Viajes, Incidencias, Salud de equipo, flotillas, niveles). C# puro.
  IncidentesTrafico.Aplicacion/       Casos de uso (procesos, calendario, flotillas, usuarios, auditoría); interfaces (puertos).
  IncidentesTrafico.Infraestructura/  Excel (ClosedXML), archivo de usuarios cifrado y firmado, auditoría, catálogos, config.json.
  IncidentesTrafico.Presentacion/     VistaModelos (CommunityToolkit.Mvvm), sin referencia a WPF.
  IncidentesTrafico.UI/               WPF: vistas y arranque. Genera IncidentesTrafico.exe.
tests/                                Pruebas xUnit por proyecto.
```

## Compilar, probar y publicar

Requiere el SDK de .NET 10. Las pruebas de aceptación usan la carpeta `Ejemplos/`, que **no está en git** porque contiene datos operativos reales. Si no está, esas pruebas se marcan como omitidas. También se puede indicar su ubicación con la variable `INCIDENTES_EJEMPLOS`.

```powershell
dotnet test
```

```powershell
dotnet publish src/IncidentesTrafico.UI -c Release -o dist/IncidentesTrafico
```

El resultado es un único `dist/IncidentesTrafico/IncidentesTrafico.exe` (autocontenido, win-x64) que se ejecuta sin instalar nada. Al publicar también se copia a `Ejecutable/IncidentesTrafico.exe` en la raíz del repositorio (carpeta fuera de git). Versión actual: **1.2.0** (`Directory.Build.props`).
