# Documentación técnica — IncidentesTrafico

> Describe **el código tal como está escrito**. Los documentos 01 a 04 explican el *qué* y el *por qué*; este explica el *cómo* y el *dónde*.
>
> **Versión del código documentada:** 0.1.0 · **Última actualización:** 2026-11-22.
> Este documento se actualiza en el mismo commit que cualquier cambio de código que lo afecte.

---

## 1. Mapa de la solución

```
IncidentesTrafico.slnx
├─ src/
│  ├─ IncidentesTrafico.Dominio          net10.0   Reglas de negocio. Sin dependencias.
│  ├─ IncidentesTrafico.Aplicacion       net10.0   Casos de uso y puertos (interfaces).      → Dominio
│  ├─ IncidentesTrafico.Infraestructura  net10.0   Excel (ClosedXML), reloj, archivos.       → Aplicacion
│  ├─ IncidentesTrafico.Presentacion     net10.0   VistaModelos MVVM (CommunityToolkit).     → Aplicacion
│  └─ IncidentesTrafico.UI               net10.0-windows  WPF + arranque. Genera IncidentesTrafico.exe
│                                                          → Presentacion, Infraestructura
└─ tests/
   ├─ IncidentesTrafico.Dominio.Pruebas
   ├─ IncidentesTrafico.Aplicacion.Pruebas
   ├─ IncidentesTrafico.Infraestructura.Pruebas   (incluye las pruebas de aceptación)
   └─ IncidentesTrafico.Presentacion.Pruebas
```

Reglas de dependencia:

- **Dominio** no referencia nada: ni ClosedXML, ni archivos, ni fechas del sistema.
- **Aplicación** solo conoce Dominio y define las interfaces (`Puertos`) que Infraestructura implementa.
- **Presentación** no referencia WPF (es `net10.0`, no `net10.0-windows`). Si un VistaModelo intenta usar un control, no compila.
- **UI** es el único proyecto que conoce todo. Allí se arma la inyección de dependencias.

| Paquete | Versión | Proyecto | Uso |
|---|---|---|---|
| ClosedXML | 0.105.1 | Infraestructura | Leer y escribir `.xlsx` sin Office |
| CommunityToolkit.Mvvm | 8.4.2 | Presentación | `ObservableObject`, `[ObservableProperty]` |
| Microsoft.Extensions.DependencyInjection | 11.0.0 | UI | Contenedor de servicios |
| xunit / xunit.runner.visualstudio | 2.9.3 / 3.1.4 | Pruebas | Pruebas unitarias y de aceptación |

---

## 2. Dominio (`src/IncidentesTrafico.Dominio`)

### 2.1 Turnos — `Turnos/`

| Tipo | Responsabilidad |
|---|---|
| `Turno` (record) | Turno de 8 h: `FechaOperativa` + `Numero` (1 matutino, 2 vespertino, 3 nocturno). Expone `Inicio`, `FinExclusivo`, `UltimoSegundo`, `UltimoMinuto`, `Contiene(momento)` |
| `Turno.DeMomento(fecha)` | Turno al que pertenece un instante. Entre 00:00 y 06:59:59 devuelve el T3 **del día anterior** (D-T01) |
| `Turno.DesdeIntervalo(comienzo, fin)` | Turno cuyo intervalo coincide **exactamente** con el del reporte (`23:00:00 – 06:59:59`), o `null` |
| `NombreArchivoSalida` | `DeDatos(proceso, turno)` → `Viajes T3 2026-10-13 2300.xlsx`; `DeControl(...)` agrega ` control` |

### 2.2 Conversiones — `Conversion/`

Todas las clases son estáticas y puras. Cada método `IntentarLeer` devuelve `false` en lugar de lanzar excepciones.

| Clase · método | Regla | Detalle |
|---|---|---|
| `ConvertidorFechaHora.IntentarLeer` | V-03, I-03 | Formato exacto `dd/MM/yyyy HH:mm:ss`, cultura invariante |
| `ConvertidorFechaHora.RedondearAlMinuto` | V-03, I-03 | Minuto más cercano; 30 s redondean hacia arriba (igual que `smalldatetime`) |
| `ConvertidorFechaHora.RedondearAlMinutoDentroDelTurno` | I-03 (I-D12) | Si el redondeo cae en el turno siguiente, trunca al minuto. **Solo Incidencias** |
| `ConvertidorDuracion.IntentarLeer` | V-04 | `H:mm:ss`; las horas pueden pasar de 24 (`353:22:06`) |
| `ConvertidorNumero.NumeroInicial` | V-02, I-02 Lertek | `^\s*(\d+)` → `3563 MEX NP300…` = 3563 |
| `ConvertidorNumero.PrimerNumero` | I-02 Gorila | Primer `(\d+)` → `ICONN-4238 stock` = 4238 |
| `ConvertidorNumero.IntentarLeerDecimal` / `Redondear` | V-05 | `MidpointRounding.AwayFromZero`, igual que `REDONDEAR` de Excel |
| `SanitizadorTexto.ReemplazarCaracterInvalido` | V-06 | `U+FFFD` → `?` |

### 2.3 Común — `Comun/`

| Tipo | Uso |
|---|---|
| `ErrorFila` | Fila excluida o con advertencia: origen, número de fila de Excel, columna, valor y motivo. Va al archivo de control |
| `PatronNumeroFila` | `EsDetalle("2.1")` y `EsResumen("2")` para la columna `№` de los reportes jerárquicos |

### 2.4 Viajes — `Viajes/`

| Tipo | Responsabilidad |
|---|---|
| `FilaReporteViajes` | Fila cruda: las 8 columnas como `string?` más el número de fila |
| `RegistroViaje` | Viaje sanitizado con tipos reales (`int`, `DateTime`, `TimeSpan`, `double`) |
| `ColumnasViajes` | Encabezados originales. `Entrada` (8, incluye `№`) y `Salida` (7, sin `№`, V-07/V-08) |
| `ResultadoViajes` | Registros, `Errores`, `Advertencias`, conteos y `CuadreKilometraje` |
| `CuadreKilometraje` | Suma del detalle frente a la fila `Total`; cuadra si la diferencia es menor a 0.01 km |
| `ProcesadorViajes.Procesar(filas, turno?)` | Aplica V-01 a V-08 |

Flujo de `ProcesadorViajes.Procesar`. Cada fila se clasifica en:

```
№ = "n.m"   → detalle: convertir campos ──┬─ algún error → ErrorFila (se excluye)
            │                              └─ ok → RegistroViaje (+ advertencia si está fuera del turno)
№ = "n"     → resumen: solo se cuenta
Agrupación = "Total" → se guarda el kilometraje total para el cuadre
vacía       → se ignora
otra        → ErrorFila "Fila no reconocida"
```

Los viajes fuera del turno **se conservan** con advertencia. El orden de salida es el de la entrada (V-D01).

### 2.5 Incidencias — `Incidencias/`

| Tipo | Responsabilidad |
|---|---|
| `FilaLertek` | Fila cruda de Lertek: `№`, `Agrupación`, `Infracción`, `Inicio`, `Cantidad` |
| `FilaGorila` | Fila cruda de Gorila con **solo** 4 campos: tipo (columna A), matrícula, tiempo de alarma, etiqueta |
| `RegistroIncidencia` | Salida: `Unidad`, `Incidencia`, `FechaHoraEvento` |
| `ColumnasIncidencias` | Encabezados de origen y de salida (`Unidad`, `Incidencia`, `Fecha y hora evento`) |
| `CatalogoIncidencias` | Normalización por prefijo, tipos válidos, tipos que no cuentan para duplicados y la etiqueta `Falsa alarma`. Compara como SQL Server: sin mayúsculas e ignorando espacios finales |
| `ResultadoIncidencias` | Registros, `Pasos` (conteo por paso), errores, advertencias, `TiposDescartados`, `CuadreLertek`, duplicados y falsas alarmas eliminadas |
| `ProcesadorIncidencias.Procesar(lertek, gorila, turno?)` | Reemplaza el script SQL |

Pasos de `ProcesadorIncidencias.Procesar`, en el mismo orden que el script (I-D02):

| # | Paso en el código | Regla |
|---|---|---|
| 1 | `LeerLertek` / `LeerGorila` → `Evento` común (unidad, tipo normalizado, fecha redondeada, etiqueta) | I-01 a I-04 |
| 2 | `DescartarNoValidos` (y cuenta los tipos descartados) | I-05 |
| 3 | `EliminarDuplicadosDeLertek`: llave `(Unidad, FechaHora)` de Gorila, sin cinturón ni celular, **sin comparar tipo** | I-06 (I-D01) |
| 4 | Quitar de Gorila las etiquetas iguales a `Falsa alarma` | I-07 (I-D03) |
| 5 | Unir y ordenar por `Unidad` y luego `FechaHora` | I-08, I-09 |

El parámetro `turno` cambia dos cosas:

| `turno` | Redondeo | Eventos fuera del intervalo |
|---|---|---|
| `null` (periodo libre) | `RedondearAlMinuto`, como el SQL original | No se filtran |
| un `Turno` | `RedondearAlMinutoDentroDelTurno` | Se excluyen con advertencia |

---

## 3. Aplicación (`src/IncidentesTrafico.Aplicacion`)

### 3.1 Puertos — `Puertos/`

| Interfaz | Implementación actual | Contrato |
|---|---|---|
| `ILectorReporteViajes` | `LectorReporteViajes` | Devuelve `ReporteViajes` (metadatos + filas). Lanza `ArchivoEntradaInvalidoException` con un mensaje apto para el usuario |
| `ILectorReporteLertek` | `LectorReporteLertek` | Igual, con `ReporteLertek` |
| `ILectorReporteGorila` | `LectorReporteGorila` | `ReporteGorila` (Gorila no trae hoja de metadatos) |
| `IEscritorSalidaViajes` / `IEscritorSalidaIncidencias` | `EscritorSalida*` | Escriben la salida de datos |
| `IEscritorArchivoControl` | `EscritorArchivoControl` | Escribe `ResumenControl` |
| `IReloj` | `RelojSistema` | `Ahora`, para validar que el turno ya terminó |
| `ISistemaArchivos` | `SistemaArchivosLocal` | `Existe(ruta)`, para no reemplazar salidas sin confirmar |

`MetadatosReporte` contiene los datos de la hoja `Estadísticas`: informe, grupo, comienzo y fin del intervalo.

### 3.2 Casos de uso — `Procesos/`

`ProcesarTurnoViajes.Ejecutar(SolicitudProcesoViajes)` y `ProcesarTurnoIncidencias.Ejecutar(SolicitudProcesoIncidencias)` siguen el mismo esquema:

```
1. Leer archivo(s)            ── ArchivoEntradaInvalidoException → Fallido(mensaje)
2. ValidadorTurno.IdentificarTurno(metadatos)
     · sin intervalo                       → Fallido
     · intervalo que no es turno exacto    → Fallido
     · el turno aún no termina (IReloj)    → Fallido
3. Rutas de salida con NombreArchivoSalida
   ValidadorTurno.ValidarSalidas           → Fallido si ya existen y ReemplazarExistente = false
4. Procesador del dominio (con el turno)
   [Incidencias] si ninguna alarma de Gorila cae en el turno → Fallido ("otro periodo")
5. Escribir salida y archivo de control
6. ResultadoProcesoTurno exitoso + Avisos (cuadre que no cuadra, filas excluidas, advertencias)
```

| Tipo | Contenido |
|---|---|
| `ResultadoProcesoTurno` | `Exitoso`, `Turno`, rutas generadas, conteos, `ErroresBloqueantes` y `Avisos`. Los errores esperables **nunca** salen como excepción |
| `SolicitudProcesoViajes` / `SolicitudProcesoIncidencias` | Rutas de entrada, carpeta de salida y `ReemplazarExistente` |
| `ResumenControl` + `LineaResumen` | Lo que va al archivo de control: líneas concepto/valor, errores y advertencias |

Constantes de nombre de proceso: `ProcesarTurnoViajes.NombreProceso = "Viajes"` y `ProcesarTurnoIncidencias.NombreProceso = "Incidencias"`.

---

## 4. Infraestructura (`src/IncidentesTrafico.Infraestructura`)

### 4.1 Lectura — `Excel/LibroExcel.cs`, `Excel/LectoresReportes.cs`

| Función | Comportamiento |
|---|---|
| `LibroExcel.Abrir` | Copia el archivo a memoria con `FileShare.ReadWrite` (funciona aunque esté abierto en Excel). Traduce los errores: no existe, bloqueado o no descargado de OneDrive, `.xlsx` no válido |
| `LibroExcel.Hoja` | Exige la hoja por nombre; si falta: "¿Es el reporte correcto?" |
| `LibroExcel.UbicarColumnas` | Busca encabezados en la fila 1 sin distinguir mayúsculas ni espacios extremos. Si falta alguno, lista los que faltan |
| `LibroExcel.Texto` | Convierte cualquier celda a texto (texto, número `R` invariante, fecha `dd/MM/yyyy HH:mm:ss`, duración `H:mm:ss`). El dominio recibe siempre texto y es quien convierte |
| `LibroExcel.LeerMetadatos` | Hoja `Estadísticas`: pares etiqueta/valor en A y B (etiquetas recortadas, porque Lertek trae `"Comienzo del intervalo "` con espacio final) |

| Lector | Hoja | Columnas |
|---|---|---|
| `LectorReporteViajes` | `Viajes` + `Estadísticas` | Las 8 de `ColumnasViajes.Entrada`, por nombre |
| `LectorReporteLertek` | `Eventos de conduccion` + `Estadísticas` | `№`, `Agrupación`, `Infracción`, `Inicio`, `Cantidad` |
| `LectorReporteGorila` | `Lista de alarmas` | Columna **A por posición** (I-D08), más `matrícula del vehículo`, `Tiempo de alarma` y `Etiqueta` por nombre. El resto, que incluye datos sensibles, no se lee |

### 4.2 Escritura — `Excel/EscritoresSalida.cs`

| Elemento | Detalle |
|---|---|
| `FormatosSalida` | Fecha `dd/mm/yyyy hh:mm` (V-D08), duración `[h]:mm:ss` (V-D09) |
| `HojaDeDatos` | Encabezados en la fila 1, datos desde la 2 y **Tabla de Excel** con nombre fijo. Sin registros, solo deja los encabezados |
| `GuardadoAtomico` | Guarda en `~<guid>.xlsx` en la misma carpeta y luego `File.Move(..., overwrite: true)`. Si algo falla, borra el temporal |
| `EscritorSalidaViajes` | Hoja `Viajes`, tabla `tblViajes`, 7 columnas originales |
| `EscritorSalidaIncidencias` | Hoja `Incidencias`, tabla `tblIncidencias`, 3 columnas |
| `EscritorArchivoControl` | Hojas `Resumen` (Concepto, Valor), `Errores` y `Advertencias` (Origen, Fila, Columna, Valor, Motivo) |

### 4.3 Sistema — `Sistema/ServiciosSistema.cs`

`RelojSistema` (hora local) y `SistemaArchivosLocal` (`File.Exists`).

---

## 5. Presentación y UI

### 5.1 Presentación (`src/IncidentesTrafico.Presentacion`)

| Tipo | Estado |
|---|---|
| `ShellVistaModelo` | Título, máquina, versión y `VistaModeloActual` (observable, para la navegación) |
| `InicioVistaModelo` | Pantalla provisional con un mensaje |
| `IServicioDialogos` | Abrir archivos, elegir carpeta, confirmar e informar. Interfaz lista; todavía no la usa ningún VistaModelo |

### 5.2 UI (`src/IncidentesTrafico.UI`)

| Archivo | Responsabilidad |
|---|---|
| `App.xaml` | `DataTemplate` por tipo de VistaModelo (`InicioVistaModelo` → `InicioVista`) |
| `App.xaml.cs` | **Instancia única** con el mutex `Local\IncidentesTrafico.InstanciaUnica`; registro de servicios (DI); abre `MainWindow` con `ShellVistaModelo` |
| `MainWindow.xaml` | Barra de estado (máquina y versión) y un `ContentControl` enlazado a `VistaModeloActual` |
| `Vistas/InicioVista.xaml` | Vista de inicio |
| `Servicios/ServicioDialogosWpf` | Implementación con `OpenFileDialog`, `OpenFolderDialog` y `MessageBox` |

Registro de dependencias (`App.ConfigurarServicios`): lectores, escritores, reloj, sistema de archivos y diálogos como *singleton*; casos de uso e `InicioVistaModelo` como *transient*; `ShellVistaModelo` como *singleton*.

---

## 6. Pruebas

| Proyecto | Qué cubre |
|---|---|
| `Dominio.Pruebas` | `TurnoPruebas` (turnos, intervalos, nombres de salida), `ConversionPruebas` (fechas, redondeos, duraciones, números, sanitizado), `ProcesadorViajesPruebas`, `ProcesadorIncidenciasPruebas` (normalización, duplicados sin tipo, orden duplicados → falsas alarmas, etiqueta exacta, redondeo con y sin turno, exclusión fuera de turno, orden, cuadre) |
| `Aplicacion.Pruebas` | Casos de uso con dobles: camino exitoso y nombres, intervalo que no es turno, turno sin terminar, salida existente y reemplazo, archivo ilegible, Gorila de otro turno, alarmas parcialmente fuera del turno |
| `Infraestructura.Pruebas` | `EscritoresSalidaPruebas` (encabezados, tipos, formatos, tabla, salida vacía, reemplazo sin temporales) y `Aceptacion/` |
| `Presentacion.Pruebas` | `ShellVistaModelo`: datos iniciales y notificación de cambio de módulo |

### 6.1 Pruebas de aceptación — `tests/IncidentesTrafico.Infraestructura.Pruebas/Aceptacion/`

| Prueba | Verifica |
|---|---|
| `AceptacionViajesPruebas` | El reporte de ejemplo da las 1,641 filas de `Salida Viajes.xlsx` (comparadas como conjunto), con 161 resúmenes, 0 errores y cuadre correcto |
| `AceptacionIncidenciasPruebas.Periodo_libre_…` | Sin turno, igual al SQL: 115,354 filas, 7,860 duplicados, 397 falsas alarmas y los conteos de cada paso |
| `AceptacionIncidenciasPruebas.Por_turnos_…` | Dividido en 94 turnos: 115,354 filas, 7,860 duplicados, ningún registro fuera de su turno, e idéntico a la salida salvo en los minutos 06:59/07:00, 14:59/15:00 y 22:59/23:00 |

- `ArchivosDeEjemplo` busca la carpeta `Ejemplos` hacia arriba desde la carpeta de las pruebas, o en la variable `INCIDENTES_EJEMPLOS`. La reconoce porque contiene `Salida Viajes.xlsx`.
- `[FactConEjemplos]` marca la prueba como **omitida** si no encuentra la carpeta. `Ejemplos/` está fuera de git porque contiene datos reales.
- `DatosIncidencias` (*class fixture*) lee Lertek, Gorila y la salida una sola vez para las dos pruebas.

---

## 7. Configuración de compilación

| Archivo | Contenido |
|---|---|
| `Directory.Build.props` | `Nullable`, `ImplicitUsings`, `LangVersion latest`, `AnalysisLevel latest-recommended`, versión 0.1.0; en Release, `DebugType embedded` |
| `global.json` | SDK 10.0.100 con `rollForward: latestFeature` |
| `.editorconfig` | UTF-8, 4 espacios, `namespace` de archivo, `I` para interfaces, `_camelCase` para campos privados. En `tests/`, se permiten guiones bajos en los nombres (CA1707) |
| `Dominio.csproj`, `Aplicacion.csproj` | `TreatWarningsAsErrors`: cualquier aviso del analizador rompe la compilación |
| `UI.csproj` (Release) | `win-x64`, `SelfContained`, `PublishSingleFile`, `IncludeNativeLibrariesForSelfExtract`, `EnableCompressionInSingleFile` |

```powershell
dotnet test
```

```powershell
dotnet publish src/IncidentesTrafico.UI -c Release -o dist/IncidentesTrafico
```

---

## 8. Cómo extender

### 8.1 Agregar un proceso nuevo (por ejemplo, infracciones)

1. **Dominio** — carpeta `NuevoProceso/` con:
   - fila(s) crudas como `record` de `string?`;
   - registro de salida con tipos reales;
   - constantes de columnas;
   - `ProcesadorNuevoProceso.Procesar(filas, Turno? turno)` que devuelva un resultado con registros, `ErrorFila` y conteos.
   Reutiliza `Conversion/` y `PatronNumeroFila`.
2. **Pruebas de dominio** — un caso por regla, con filas sintéticas.
3. **Aplicación**:
   - puerto de lectura en `Puertos/Interfaces.cs` (y su reporte en `Reportes.cs`) y puerto de escritura;
   - caso de uso `ProcesarTurnoNuevoProceso` con el mismo esquema que §3.2, reutilizando `ValidadorTurno` y `NombreArchivoSalida`.
4. **Infraestructura** — lector con `LibroExcel` y escritor con `HojaDeDatos`, `FormatosSalida` y `GuardadoAtomico`.
5. **UI** — registrar los servicios en `App.ConfigurarServicios`.
6. **Aceptación** — si hay ejemplos, agregar sus rutas en `ArchivosDeEjemplo` y una prueba en `Aceptacion/`.
7. **Documentación** — un `docs/0X-proceso-….md` con el análisis, y las secciones correspondientes de este documento.

### 8.2 Cambiar o agregar una regla

- **Conversión general** (fecha, número, texto): en `Conversion/`, con su prueba en `ConversionPruebas`.
- **Regla de un proceso**: en su `Procesador…` o en `CatalogoIncidencias`, con una prueba en `Procesador…Pruebas`.
- Si la regla cambia el resultado de los ejemplos, **hay que actualizar la prueba de aceptación** y anotar en el documento del proceso por qué cambia.

---

## 9. Decisiones de implementación

| Decisión | Motivo |
|---|---|
| Reglas **en código**, no en JSON (difiere del plan §4) | Con dos procesos muy distintos, el código es más simple y está cubierto por pruebas. El JSON se reevalúa con el tercer proceso |
| Procesadores **estáticos y puros** | No tienen estado. Se prueban sin dobles y sin inyección |
| Los lectores entregan **todo como texto** | La conversión de texto a tipo es justo la regla de negocio, así que vive en el Dominio |
| Errores esperables como **resultado**, no como excepción | La UI muestra `ErroresBloqueantes` y `Avisos` tal cual. `ArchivoEntradaInvalidoException` solo cruza de Infraestructura a Aplicación |
| Gorila solo carga 4 columnas | Los datos sensibles no entran al dominio ni a los archivos de control |
| Comparaciones de texto `OrdinalIgnoreCase` + `TrimEnd` | Imitan la intercalación de SQL Server del proceso original |
| Ordenamiento estable (`OrderBy` + `ThenBy`) | Con la misma unidad y hora, se conserva el orden Lertek → Gorila |

---

## 10. Pendiente en el código

| Tema | Referencia |
|---|---|
| Seguridad: `usuarios.sec`, login, niveles, máquina autorizada, asistente inicial | Plan §6, fase 1 |
| Auditoría cifrada y pantalla del Auditor | Plan §7, fase 2 |
| Índice de turnos procesados (advertir si se repite un turno) | docs/03 §8.3 |
| `config.json` con rutas (usuarios, log, carpetas) | Plan §2 |
| Pantallas: asistente de proceso, auditoría y usuarios | Plan §5, fase 5 |
| Lector `.csv` | D-03, D-31 |
| Log técnico (Serilog) | Plan §2 |

---

## 11. Historial de este documento

| Fecha | Cambio |
|---|---|
| 2026-11-22 | Primera versión: base de la solución y motor de Viajes e Incidencias |
