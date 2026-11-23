# IncidentesTrafico

Aplicación de escritorio en C# (.NET 10, WPF + MVVM) para sanitizar, validar y unir los reportes de Excel de tráfico **por turno**. Lleva una auditoría cifrada de quién hizo qué y cuándo. Se distribuye como un `.exe` portable, sin instalación.

## Documentación

- [Plan de diseño](docs/01-plan-diseno.md): arquitectura, flujo, interfaz, seguridad y auditoría.
- [Dudas y riesgos](docs/02-dudas-y-riesgos.md): decisiones pendientes, riesgos de operación y plantilla de reglas.
- [Proceso Viajes](docs/03-proceso-viajes.md): análisis de entrada y salida, reglas deducidas y dudas.
- [Proceso Incidencias](docs/04-proceso-incidencias.md): Lertek + Gorila, reglas deducidas del script SQL y dudas.
- [Documentación técnica](docs/05-documentacion-tecnica.md): cómo está construido el código, dónde vive cada regla y cómo extenderlo. Se actualiza con cada cambio de código.

## Estado

| Fase | Estado |
|---|---|
| 0. Base de la solución y publicación portable | ✔ Hecha |
| Motor de reglas de Viajes e Incidencias (sin pantallas) | ✔ Hecho, verificado contra los Excel de ejemplo |
| 1. Seguridad (usuarios, login, niveles, máquina autorizada) | ✔ Hecha, con pantallas de acceso, usuarios y contraseña |
| 2. Auditoría cifrada | Pendiente |
| Interfaz de proceso y de auditoría | Pendiente |

## Estructura

```
src/
  IncidentesTrafico.Dominio/          Reglas de negocio (turnos, conversiones, Viajes, Incidencias, niveles y políticas). C# puro.
  IncidentesTrafico.Aplicacion/       Casos de uso por turno, inicio de sesión y usuarios; interfaces (puertos).
  IncidentesTrafico.Infraestructura/  Excel (ClosedXML), archivo de usuarios cifrado y firmado, config.json, reloj, archivos.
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

El resultado es un único `dist/IncidentesTrafico/IncidentesTrafico.exe` (autocontenido, win-x64) que se ejecuta sin instalar nada.
