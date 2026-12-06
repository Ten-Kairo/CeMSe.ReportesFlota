# Documentación técnica — CeMSe.ReportesFlota

> Describe **el código tal como está escrito**. Los documentos 01 a 04 explican el *qué* y el *por qué*; este explica el *cómo* y el *dónde*.
>
> **Versión del código documentada:** 0.1.0 · **Última actualización:** 2026-11-22.
> Este documento se actualiza en el mismo commit que cualquier cambio de código que lo afecte.

---

## 1. Mapa de la solución

```
CeMSe.ReportesFlota.slnx
├─ src/
│  ├─ CeMSe.ReportesFlota.Dominio          net10.0   Reglas de negocio. Sin dependencias.
│  ├─ CeMSe.ReportesFlota.Aplicacion       net10.0   Casos de uso y puertos (interfaces).      → Dominio
│  ├─ CeMSe.ReportesFlota.Infraestructura  net10.0   Excel (ClosedXML), reloj, archivos.       → Aplicacion
│  ├─ CeMSe.ReportesFlota.Presentacion     net10.0   VistaModelos MVVM (CommunityToolkit).     → Aplicacion
│  └─ CeMSe.ReportesFlota.UI               net10.0-windows  WPF + arranque. Genera CeMSe.ReportesFlota.exe
│                                                          → Presentacion, Infraestructura
└─ tests/
   ├─ CeMSe.ReportesFlota.Dominio.Pruebas
   ├─ CeMSe.ReportesFlota.Aplicacion.Pruebas
   ├─ CeMSe.ReportesFlota.Infraestructura.Pruebas   (incluye las pruebas de aceptación)
   └─ CeMSe.ReportesFlota.Presentacion.Pruebas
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
| System.Security.Cryptography (incluido en .NET) | — | Infraestructura | PBKDF2, AES-GCM, RSA y ECDSA del archivo de usuarios |
| xunit / xunit.runner.visualstudio | 2.9.3 / 3.1.4 | Pruebas | Pruebas unitarias y de aceptación |

---

## 2. Dominio (`src/CeMSe.ReportesFlota.Dominio`)

### 2.1 Turnos — `Turnos/`

| Tipo | Responsabilidad |
|---|---|
| `Turno` (record) | Turno de 8 h: `FechaOperativa` + `Numero` (1 matutino, 2 vespertino, 3 nocturno). Expone `Inicio`, `FinExclusivo`, `UltimoSegundo`, `UltimoMinuto`, `Contiene(momento)` |
| `Turno.DeMomento(fecha)` | Turno al que pertenece un instante. Entre 00:00 y 06:59:59 devuelve el T3 **del día anterior** (D-T01) |
| `Turno.DesdeIntervalo(comienzo, fin)` | Turno cuyo intervalo coincide **exactamente** con el del reporte (`23:00:00 – 06:59:59`), o `null` |
| `Turno.Anterior()` | El turno inmediato anterior (el T3 del día previo para un T1) |
| `IPeriodo` | Lo que cubre un reporte: `Inicio`, `FinExclusivo`, `Turnos`, `Contiene`, `NombreBase`. Lo implementan `Turno` y `BloqueDominical`; los procesadores de Viajes e Incidencias reciben un `IPeriodo` |
| `BloqueDominical` (record) | Sábado 23:00:00 a domingo 22:59:59: T3 del sábado, T1 y T2 del domingo (CA-02). `DesdeIntervalo(comienzo, fin)` lo reconoce en el reporte; `NombreBase` = `T3-T2 <sábado> 2300` |
| `PoliticaTurnos` | `MotivoParaNoProcesar(nivel, periodo, ahora)`: null si se puede. Operador: solo `Turno.DeMomento(ahora).Anterior()`; Auditor y Administrador: cualquiera; **domingo en la noche** (`BloqueEnCurso(ahora)`, durante el T3 del domingo) cualquier nivel procesa el bloque o sus tres turnos. Que el periodo terminó se valida aparte |
| `NombreArchivoSalida` | `DeDatos(proceso, periodo)` → `Viajes T3 2026-10-13 2300.xlsx` (bloque: `Viajes T3-T2 2026-11-28 2300.xlsx`); `DeControl(...)` agrega ` control` |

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

### 2.6 Seguridad — `Seguridad/`

| Tipo | Responsabilidad |
|---|---|
| `NivelAcceso` | `Operador`, `Auditor`, `Administrador` |
| `Permiso` + `Permisos.Tiene(nivel, permiso)` | **Única** matriz de permisos (docs/01 §6.1). Todos los niveles procesan archivos, cambian su contraseña y ven el calendario de turnos (`VerCalendario`, desde el 2026-12-02); el Auditor además ve logs y la lista de usuarios; solo el Administrador administra usuarios, reautoriza la máquina, depura logs y ve los archivos del programa (`VerArchivosDelPrograma`) |
| `Permisos.RecibeClaveDeAuditoria` / `RecibeClaveDeFirma` | Qué claves se envuelven para cada nivel: Auditor y Administrador reciben la de auditoría; solo el Administrador la de firma |
| `Usuario` | Datos de la cuenta, **sin** contraseña ni hash |
| `PoliticaContrasena` | De 10 a 128 caracteres y distinta del nombre de usuario (D-26) |
| `PoliticaNombreUsuario` | De 3 a 32 caracteres `[a-z0-9._-]`; `Normalizar` recorta y pasa a minúsculas |
| `IntentosInicioSesion` | Conteo de fallos seguidos por nombre de usuario. **Sin bloqueo**: `AlcanzoElLimite` al quinto (`FallidosParaRegistrar`), para registrarlo en la auditoría |

---

### 2.7 Salud de equipo — `Salud/`

`ProcesadorSaludEquipo` (docs/06): `Procesar(gps, camaras, horaProceso)` une `FilaGps` y `FilaCamara` por `NumeroUnidad(nombre)` (3 a 5 cifras que no forman parte de un número más largo; un nombre que empieza con un número largo, como un IMEI, no tiene número) y devuelve `ResultadoSalud` (hora del proceso sin segundos, `RegistroSalud` por unidad, equipos sin número, conteos de cruce). `Estado(tiempo)` aplica S-02 (≤ 3 días `Funcionando`, < 5 `RevisarEquipo`, ≥ 5 `SinFuncionar`, sin dato `NoInstalado`); `General` aplica S-03 (`Optimo` solo si ambos reportan hace menos de 5 días); `Formato` da "n días, n horas, n minutos". Un reporte posterior a la hora del proceso cuenta 0. `Procesar` recibe el `CatalogoFlotillas` y deja en cada `RegistroSalud` su `Flotilla` (Clave, Nombre, Dirección, Región, Plaza).

`CatalogoFlotillas` (docs/06 §8): `Buscar(nombreEquipo)` quita el número de unidad y lo que va entre paréntesis y busca la clave más larga con que empieza el resto; `Validar` exige clave y nombre y claves sin repetir; `Inicial` es el catálogo integrado (25 flotillas del solicitante).
## 3. Aplicación (`src/CeMSe.ReportesFlota.Aplicacion`)

### 3.1 Puertos — `Puertos/`

| Interfaz | Implementación actual | Contrato |
|---|---|---|
| `ILectorReporteViajes` | `LectorReporteViajes` | Devuelve `ReporteViajes` (metadatos + filas). Lanza `ArchivoEntradaInvalidoException` con un mensaje apto para el usuario |
| `ILectorReporteLertek` | `LectorReporteLertek` | Igual, con `ReporteLertek` |
| `ILectorReporteGorila` | `LectorReporteGorila` | `ReporteGorila` (Gorila no trae hoja de metadatos) |
| `IEscritorSalidaViajes` / `IEscritorSalidaIncidencias` | `EscritorSalida*` | Escriben la salida de datos |
| `IEscritorArchivoControl` | `EscritorArchivoControl` | Escribe `ResumenControl` |
| `IReloj` | `RelojSistema` | `Ahora`, para validar que el turno ya terminó |
| `ISistemaArchivos` | `SistemaArchivosLocal` | `Existe(ruta)`, para no reemplazar salidas sin confirmar; `ProblemaParaEscribir(carpeta)`: null si se puede escribir, o un mensaje para el usuario |

`MetadatosReporte` contiene los datos de la hoja `Estadísticas`: informe, grupo, comienzo y fin del intervalo.

### 3.2 Casos de uso — `Procesos/`

`ProcesarTurnoViajes.Ejecutar(SolicitudProcesoViajes)` y `ProcesarTurnoIncidencias.Ejecutar(SolicitudProcesoIncidencias)` siguen el mismo esquema:

```
0. ValidarCarpetaSalida       ── carpeta inexistente, dirección web o sin permiso → Fallido (antes de leer nada)
1. Leer archivo(s)            ── ArchivoEntradaInvalidoException → Fallido(mensaje)
2. ValidadorTurno.IdentificarTurno(metadatos)
     · sin intervalo                       → Fallido
     · intervalo que no es turno exacto    → Fallido
     · el turno aún no termina (IReloj)    → Fallido
3. Rutas de salida con NombreArchivoSalida
   ValidadorTurno.ValidarSalidas           → Fallido si ya existen y ReemplazarExistente = false
3b. HistorialTurnos.Previo(proceso, turno, huella SHA-256 de las entradas)
     · mismo proceso y turno, o mismas entradas, ya en el índice
       y ConfirmarRepetido = false          → YaProcesado (RequiereConfirmacion, Previo)
4. Procesador del dominio (con el turno)
   [Incidencias] si ninguna alarma de Gorila cae en el turno → Fallido ("otro periodo")
5. Escribir salida y archivo de control  ── EscrituraFallidaException → Fallido(mensaje)
6. HistorialTurnos.Anotar en el índice (si falla, solo agrega un aviso)
7. ResultadoProcesoTurno exitoso + Avisos (cuadre que no cuadra, filas excluidas, advertencias); Repetido si había Previo
```

**Índice de turnos procesados** — `Procesos/HistorialTurnos.cs` (docs/03 §8.3). Con un `BloqueDominical`, `Previo` revisa sus tres turnos y `Anotar` escribe una entrada por turno con el mismo archivo de salida; `NivelSesion` da el nivel para la política de turnos. Puertos `IIndiceTurnos` (`Leer`, `Agregar`) y `IHuellaArchivos`. Cada `TurnoRegistrado` guarda proceso, inicio y texto del turno, grupo, huella de las entradas, usuario, fecha y archivo de salida. Si el índice no se puede leer, no hay aviso; si no se puede escribir, el turno se procesa igual con un aviso. Es una ayuda operativa: la evidencia formal es la auditoría, donde `TurnoProcesado` lleva `Repetido` y `ProcesadoAntes` cuando el usuario confirmó repetir.

| Tipo | Contenido |
|---|---|
| `ResultadoProcesoTurno` | `Exitoso`, `Turno`, rutas generadas, conteos, `ErroresBloqueantes` y `Avisos`. Los errores esperables **nunca** salen como excepción |
| `SolicitudProcesoViajes` / `SolicitudProcesoIncidencias` | Rutas de entrada, carpeta de salida, `ReemplazarExistente` y `ConfirmarRepetido` |
| `ResumenControl` + `LineaResumen` | Lo que va al archivo de control: líneas concepto/valor, errores y advertencias |

Constantes de nombre de proceso: `ProcesarTurnoViajes.NombreProceso = "Viajes"` y `ProcesarTurnoIncidencias.NombreProceso = "Incidencias"`.

**Registro del trabajo** — `Auditoria/RegistroTrabajo.cs`. `TurnoProcesado(proceso, resultado, entradas)` registra el evento `TurnoProcesado` solo si el resultado es exitoso, con el usuario de la sesión y la máquina. Detalle: proceso, turno, **nombres** de los archivos de entrada (sin carpeta), rutas de salida y de control, registros, filas con error y número de avisos. Nunca lleva contenido de celdas (D-08). Lo invoca la pantalla de proceso después de un turno exitoso. `SaludEquipoProcesado(resultado, entradas)` registra `SaludEquipoProcesado` (entradas, salida, unidades, óptimas, sujetas a revisión).

**Salud de equipo** — `Procesos/ProcesarSaludEquipo.cs` (docs/06). Puertos `ILectorReporteGps`, `ILectorReporteCamaras`, `ILectorReporteBodega`, `IEscritorSaludEquipo`. `Ejecutar(SolicitudSaludEquipo)`: valida la carpeta, lee los tres reportes (GPS, cámaras y utilización de flotilla) (`ArchivoEntradaInvalidoException` → fallido), arma la ruta `Salud de equipo <yyyy-MM-dd HHmm>.xlsx` con la hora del reloj (si existe y no se pide reemplazar → fallido), procesa con `ProcesadorSaludEquipo`, escribe y devuelve `ResultadoSaludEquipo` con un aviso si hay equipos sin número de unidad. Sin turnos ni índice; cualquier nivel. **Horario (2026-12-05):** `HorarioSaludEquipo.Permite(nivel, ahora)` deja al Operador solo de 11:00 a 15:59 (Auditor y Administrador, siempre); cada ejecución exitosa se anota en `IIndiceTurnos` con `InicioTurno` = medianoche del día, para el calendario (si no se puede, solo lo avisa). El constructor recibe además `IIndiceTurnos` y `ContextoSesion`.

**Flotillas** — `Procesos/GestionFlotillas.cs`. Puertos `IRepositorioFlotillas` (`Cargar`/`Guardar`) e `ILectorFlotillas`. `Listar` (permiso `VerFlotillas`), `LeerArchivo` (vista previa validada) y `Reemplazar` (permiso `AdministrarFlotillas`, registra `FlotillasReemplazadas`); ambos permisos son de Auditor y Administrador. `Asegurar(repositorio)` guarda el integrado si no existe; lo usan `ConfiguracionInicial` al crear la instalación y `ProcesarSaludEquipo` antes de cada reporte (con aviso si lo tuvo que crear).

**Exportación de la bitácora** — `Auditoria/ConsultaAuditoria.cs`: `ExportacionAuditoria.Exportar(ruta, eventos)` con el puerto `IEscritorBitacora`. Solo Auditor y Administrador; registra `AuditoriaExportada` (archivo y número de eventos) porque el archivo queda descifrado.

**Calendario de turnos** — `Procesos/CalendarioTurnos.cs` (CA-02). `Mes(proceso, año, mes)` → un `DiaCalendario` por día con sus tres `TurnoDelDia`. Cada `TurnoDelDia` es un **turno de trabajo** y `Datos` es el turno anterior, cuyos datos ejecuta; su registro se busca por `Datos.Inicio`. `TurnoDeEjecucion(datos)` da el turno en que se ejecutan unos datos: el siguiente, salvo sábado T3 y domingo T1 y T2, que van al T3 del domingo. Estados: `Procesado` (con su `TurnoRegistrado`), `PorOcurrir` (el turno no empieza), `EnCurso` (el domingo, datos que esperan al T3), `PorEjecutar` (el turno de ejecución es el actual), `SinRegistro` (datos anteriores al primer turno procesado) y `Faltante` (pasó el turno de ejecución). Estado del día: `Completo` verde, `Incompleto` rojo, `EnCurso`, `SinRegistro`. Lo ven todos los niveles (`Permiso.VerCalendario`); sin sesión devuelve un error. **Salud de equipo** (`MesDiario`) va por día con una sola sección (el T1 del día): `Procesado` si hay ejecución ese día (se muestra la última), `PorOcurrir` antes de las 10:00, `PorEjecutar` hasta las 17:00, luego `Faltante` (o `SinRegistro` antes de la primera ejecución).

**Consulta de la auditoría** — `Auditoria/ConsultaAuditoria.cs`. `Consultar()` exige `Permiso.LeerAuditoria` y la clave privada de auditoría de la sesión, lee con `ILectorAuditoria` y registra `AuditoriaConsultada`. Un error de E/S se devuelve como resultado fallido. `LecturaAuditoria.ConProblemas` cuenta los eventos no íntegros (borrados, alterados o dañados); `NoLegibles`, los que están en su lugar pero no se pueden descifrar con la clave actual (`EventoLeido.Legible = false`), como los de antes de una reinstalación.

### 3.3 Seguridad — `Seguridad/`

**Puertos** (`Puertos.cs`):

| Interfaz | Implementación | Contrato |
|---|---|---|
| `IRepositorioUsuarios` | `RepositorioUsuariosArchivo` | `Cargar` (verifica firmas y huella), `Verificar` (contraseña → claves desbloqueadas), `Inicializar`, `DesbloquearConRecuperacion`, `CambiarContrasenaPropia`, `Aplicar(cambio)`. Lanza `ArchivoUsuariosInvalidoException` (archivo no confiable) o `ConflictoArchivoUsuariosException` (cambió desde que se leyó) |
| `IRegistroIntentos` | `RegistroIntentosLocal` | Intentos fallidos por usuario en esta máquina |
| `IEquipo` | `EquipoLocal` | `Environment.MachineName` |
| `IConfiguracion` | `ConfiguracionArchivo` | `config.json` junto al `.exe` |
| `IRegistroAuditoria` (en `Auditoria/`) | `RegistroAuditoriaArchivo` | `Registrar(EventoAuditoria)`. No lanza por fallas de escritura: usa la cola local. Acciones en `AccionesAuditoria` (hoy solo `IntentosFallidosRepetidos`) |

**Modelo** (`Modelo.cs`): `ArchivoUsuarios` (cuentas ya verificadas, máquina autorizada, huella de la clave de firma y `Version`, que es el SHA-256 del archivo leído), `CuentaUsuario` (usuario, `DebeCambiarContrasena`, `CredencialIntegra`), `LlavesUsuario` (claves privadas en memoria, se borran con `Dispose`), `ClaveRecuperacion`, `ConfiguracionAplicacion` y los cambios administrativos `CrearUsuario`, `CambiarNivel`, `RestablecerContrasena`, `CambiarEstado` y `AutorizarMaquina`.

**Sesión** (`ContextoSesion.cs`): `ContextoSesion` guarda la única `Sesion` activa. Al cerrar sesión se borran las claves de memoria. `Sesion.Puede(permiso)` devuelve `false` para todo cuando la sesión es `SoloReautorizacion`.

**Casos de uso:**

| Clase | Operaciones | Reglas |
|---|---|---|
| `ConfiguracionInicial` | `Diagnosticar()` → `SinConfiguracion`, `SinArchivoUsuarios`, `FaltaArchivoUsuarios`, `ArchivoInvalido` o `Listo`; `CrearPrimerAdministrador` | Pide la carpeta solo si no hay `config.json`; guarda `config.json` con `<carpeta>\usuarios.sec`; no reemplaza un archivo existente; autoriza la máquina actual. **Si la máquina ya tuvo una instalación** (`InstalacionPrevia()`, por la huella anclada) y falta `usuarios.sec` o `config.json`, el estado es `FaltaArchivoUsuarios`: no se ofrece el primer uso. Crear otro Administrador exige `ConfirmaReinstalacion` y, **antes** de crear el archivo, registra `ReinstalacionUsuarios` (usuario nuevo, archivo anterior y nuevo) en el log anterior |
| `InicioSesion` | `Iniciar(usuario, contraseña)`, `IniciarConRecuperacion(...)` | No bloquea. Cada fallo suma al conteo del nombre escrito; al quinto seguido registra `IntentosFallidosRepetidos` con el usuario **tal como se escribió** (recortado a 64 caracteres, nunca la contraseña), la máquina y el número de intentos, y el conteo vuelve a cero. Entrar bien también lo reinicia. El mensaje de error es el mismo si el usuario no existe, está inactivo o la contraseña es incorrecta. En otra máquina, un Operador o Auditor no entra y un Administrador entra solo para reautorizar (`SoloReautorizacion`). La recuperación crea un Administrador nuevo (sin contraseña temporal) y entra con él |
| `GestionUsuarios` | `Listar`, `Crear`, `CambiarNivel`, `RestablecerContrasena`, `CambiarEstado`, `ReautorizarEstaMaquina` | `Listar` requiere `VerUsuarios` (Auditor y Administrador); lo demás, `AdministrarUsuarios`. Nombres únicos. **El Administrador no se modifica a sí mismo**, así siempre queda al menos uno activo. Reautorizar cierra la sesión para volver a entrar |
| `GestionContrasena` | `CambiarPropia(actual, nueva, confirmación)` | Verifica la actual; la nueva debe cumplir la política y ser distinta |
| `CambioCarpetaAuditoria` | `Validar(carpeta)` (solo revisa, no cambia ni registra nada) y `Cambiar(carpeta)`, con el puerto `IArchivoAuditoria` (`CarpetaActual`, `ExisteEn`, `MoverA`) | Solo Administrador. Rechaza la misma carpeta, una sin permiso de escritura o una que ya tiene `auditoria.alog` (no se mezclan cadenas). Registra `CarpetaAuditoriaCambiada` **antes** de mover, así el aviso viaja dentro de la misma cadena; luego mueve el log completo y guarda `CarpetaAuditoria` en `config.json`. Si mover falla, la configuración no cambia |
| `AvisosAdministrador` | `Obtener()` → textos para el Inicio del Administrador. Hoy: copias en conflicto de OneDrive (`ICopiasEnConflicto`, R-17). A otros niveles no les muestra nada; si la carpeta no está disponible, no avisa | Solo Administrador |
| `ConsultaUbicaciones` | `Listar()` → `UbicacionArchivos` (nombre, contenido, ruta, si existe) con el puerto `IUbicacionesArchivos` | Requiere `VerArchivosDelPrograma` (solo Administrador) |

Resultados (`Resultados.cs`): `ResultadoOperacion` / `ResultadoOperacion<T>` (las fábricas están en `Resultado.Con` y `Resultado.Fallido<T>`), `DiagnosticoArranque` y `ResultadoInicioSesion`.

**Eventos de seguridad** (`AccionesAuditoria`; se arman con `RegistradorEventos`, que agrega fecha y máquina). Solo se registra lo que se hizo con éxito, nunca contraseñas:

| Acción | Dónde | Usuario | Detalle |
|---|---|---|---|
| `InicioSesion` | `InicioSesion` en máquina autorizada | Quien entra | `Nivel` |
| `RelojAtrasado` | `InicioSesion`, si el reloj marca más de 5 min antes de la última hora vista (en UTC, `IRegistroHora`). No bloquea | Quien entra | `UltimaHoraVistaUtc`, `HoraActualUtc` |
| `CierreSesion` | `SalidaSesion.Cerrar(MotivoCierre)` | Quien sale | `Motivo`: "Cerrada por el usuario", "Inactividad" o "Se cerró la aplicación" |
| `MaquinaNoAutorizada` | `InicioSesion` desde otra máquina | Quien intenta | `MaquinaAutorizada`; `Resultado` ("Acceso rechazado" o, para el Administrador, "Solo puede reautorizar la máquina") |
| `IntentosFallidosRepetidos` | `InicioSesion`, al 5.º fallo seguido | Lo que se escribió | `intentos`, `motivo` |
| `AccesoConClaveRecuperacion` | `IniciarConRecuperacion` | Administrador nuevo | `NuevoAdministrador` (le sigue `InicioSesion`) |
| `UsuariosConsultados` | `GestionUsuarios.Listar` | Quien consulta | — |
| `UsuarioCreado` | `Crear` | Administrador | `UsuarioAfectado`, `Nivel` |
| `NivelCambiado` | `CambiarNivel` | Administrador | `UsuarioAfectado`, `NivelAnterior`, `NivelNuevo` |
| `ContrasenaRestablecida` | `RestablecerContrasena` | Administrador | `UsuarioAfectado` |
| `UsuarioDesactivado` / `UsuarioReactivado` | `CambiarEstado` | Administrador | `UsuarioAfectado` |
| `MaquinaReautorizada` | `ReautorizarEstaMaquina` | Administrador | `MaquinaAnterior`, `MaquinaNueva` |
| `ContrasenaCambiada` | `GestionContrasena.CambiarPropia` | El propio usuario | — |
| `ReinstalacionUsuarios`, `TurnoProcesado`, `SaludEquipoProcesado`, `AuditoriaConsultada`, `AuditoriaExportada` | Ver §3.2 y arriba | | |

---

## 4. Infraestructura (`src/CeMSe.ReportesFlota.Infraestructura`)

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
| `GuardadoAtomico` | Guarda el libro con `EscrituraSegura` (§4.3) |
| `EscritorSalidaViajes` | Hoja `Viajes`, tabla `tblViajes`, 7 columnas originales |
| `EscritorSalidaIncidencias` | Hoja `Incidencias`, tabla `tblIncidencias`, 3 columnas |
| `EscritorArchivoControl` | Hojas `Resumen` (Concepto, Valor), `Errores` y `Advertencias` (Origen, Fila, Columna, Valor, Motivo) |
| `EscritorSaludEquipo` (`Excel/SaludEquipoExcel.cs`) | Hoja "Salud de equipo" (tabla `tblSaludEquipo`, 23 columnas, incluidas ubicación de la unidad, bodega/taller/corralón, entrada a bodega, días dentro de base, salida de base, días fuera de base y estado de vehículo; estados con color, encabezado fijo) y hoja "Resumen" con conteos y equipos sin número. `LectorReporteBodega` lee de "Unidades sin movimiento" solo `Numero vehiculo` y `Fecha de entrada a bodega`, y de "Unidades fuera de base" (`LeerFueraDeBase`) solo `Numero vehiculo` y `Salida de base`. `LectorReporteGps` lee solo `Agrupación`, `Ubicación` (para clasificar) y `Último mensaje` de la hoja "Últimos datos de la unidad"; `LectorReporteCamaras`, solo matrícula, flota y último tiempo en línea de la primera hoja |
| `RepositorioFlotillasArchivo` (`Sistema/RepositorioFlotillas.cs`) | `flotillas.json` junto a `usuarios.sec`, con `EscrituraSegura`; si está dañado, `Cargar` devuelve null y se vuelve a crear. `LectorFlotillasExcel` lee la hoja "Flotillas" |
| `EscritorBitacoraExcel` (`Excel/EscritorBitacora.cs`) | Exportación de la bitácora: tabla `tblBitacora` con secuencia, fecha y hora, acción, usuario, máquina, cuenta de Windows, detalle e integridad |

### 4.3 Sistema — `Sistema/`

| Clase | Responsabilidad |
|---|---|
| `RelojSistema` | Hora local |
| `SistemaArchivosLocal` | `File.Exists` y `ProblemaParaEscribir`. Rechaza direcciones `http(s)://` de SharePoint y explica cómo usar la carpeta sincronizada; revisa que la carpeta exista y crea y borra un archivo de prueba `~$….tmp` para confirmar el permiso de escritura |
| `EscrituraSegura` | La usan **todas** las escrituras: salidas, control y `usuarios.sec`. Escribe un temporal `~$<guid>` en la misma carpeta (OneDrive no sincroniza ese prefijo) y luego hace `File.Move`, que es atómico. Si OneDrive o el antivirus bloquean el archivo un instante, reintenta hasta 6 veces con espera creciente. Si aun así falla, borra el temporal y lanza `EscrituraFallidaException` con un mensaje para el usuario. El log de auditoría reintenta igual al abrir su archivo |
| `EquipoLocal` | Nombre de la máquina |
| `ConfiguracionArchivo` | Lee y escribe `config.json` junto al ejecutable (`RutaArchivoUsuarios`, `CarpetaAuditoria`). Si falta o está dañado, devuelve `null` y la app abre el asistente |
| `IndiceTurnosArchivo` | `IIndiceTurnos` en `turnos-procesados.jsonl`, **junto a `usuarios.sec`** (carpeta compartida). Una línea JSON por turno, sin cifrar (solo metadatos). Agrega al final con reintentos; al leer, ignora las líneas dañadas |
| `HuellaArchivosSha256` | `IHuellaArchivos`: SHA-256 del contenido de cada archivo y luego del conjunto, en orden. No depende del nombre del archivo |
| `PreferenciasLocales` | `IPreferencias` en `preferencias.json` del estado local (§4.5) |
| `CopiasEnConflictoOneDrive` | `ICopiasEnConflicto`: en las carpetas de `usuarios.sec` y de la auditoría busca `usuarios-*.sec`, `auditoria-*.alog` y `turnos-procesados-*.jsonl`, que es como OneDrive nombra la versión que perdió un conflicto (con el nombre del equipo) |
| `UbicacionesLocales` | `IUbicacionesArchivos`: carpeta del ejecutable (y `config.json`), de `usuarios.sec` e índice, del log de auditoría y del estado local `%LOCALAPPDATA%\CeMSe.ReportesFlota`. La app no usa `%APPDATA%` (Roaming) |

### 4.4 Archivo de usuarios — `Seguridad/`

`Cripto` reúne las primitivas, todas de `System.Security.Cryptography` (sin librerías externas):

| Uso | Algoritmo |
|---|---|
| Contraseñas | PBKDF2-SHA256, sal de 16 bytes, **600 000 iteraciones** (configurable solo para pruebas). Deriva 64 bytes: 32 se guardan como verificador y 32 son la clave que envuelve las claves personales (no se guarda) |
| Envolver datos | AES-256-GCM (nonce de 12 bytes, etiqueta de 16): detecta cualquier alteración |
| Entregar claves a un usuario | Híbrido: clave AES aleatoria envuelta con RSA-OAEP-SHA256 de 3072 bits |
| Firma del archivo | RSA-PSS-SHA256 de 3072 bits (clave de firma del Administrador) |
| Firma de cada credencial | ECDSA P-256 (clave personal del usuario) |
| Huella | SHA-256 de la clave pública, en hexadecimal y grupos de 4 |

**Formato de `usuarios.sec`** (`FormatoArchivoUsuarios.cs`):

```
ExteriorDto { formato: "CeMSe.ReportesFlota.Usuarios", version: 1, contenido: AES-GCM(clave fija) }
  (se lee también el formato anterior "IncidentesTrafico.Usuarios", con su clave, y se reescribe en el nuevo al abrirlo)
  └─ ArchivoDto
       ├─ estructura:   { datos: base64(EstructuraDto), firma: RSA-PSS del Administrador }
       │     EstructuraDto: revision, modificado, modificadoPor, maquinaAutorizada,
       │                    clavePublicaFirma, clavePublicaAuditoria,
       │                    recuperacion { sal, iteraciones, sobre(AES-GCM: firma + auditoría) },
       │                    usuarios[] { id, nombre, nivel, activo, creado, creadoPor,
       │                                 publicaCifrado (RSA), publicaVerificacion (ECDSA),
       │                                 sobreAuditoria?, sobreFirma? (híbridos para ese usuario) }
       └─ credenciales: { "<id>": { datos: base64(CredencialDto), firma: ECDSA del propio usuario } }
             CredencialDto: sal, iteraciones, verificador, privadasPersonales (AES-GCM con la clave
                            derivada de la contraseña; datos asociados = id), debeCambiarContrasena, fecha
```

Lo firmado se guarda como el **texto base64 de los bytes exactos** que se firmaron, así la verificación no depende de cómo se serialice el JSON.

Por qué cada usuario tiene **dos claves personales** (RSA y ECDSA):

- **Cambiar la contraseña propia no necesita al Administrador.** Solo se reenvuelven las claves personales y el usuario firma su nueva credencial con su clave ECDSA. Nadie puede reemplazar la credencial de otro, porque no tiene su clave privada.
- **Cambiar el nivel no necesita la contraseña del usuario.** El Administrador cifra las claves de nivel para la clave pública RSA del usuario.

Verificaciones de `Cargar()`:

1. Abre el contenido con la clave de ofuscación. Si fue alterado, AES-GCM falla y el archivo se declara dañado.
2. Verifica la firma RSA-PSS de la estructura. Si alguien la editó (por ejemplo, para agregarse como admin), falla.
3. Compara la huella de la clave de firma con la **anclada** en esta máquina. La primera vez la ancla; si después cambia, rechaza el archivo.
4. Verifica la firma ECDSA de cada credencial con la clave pública de su usuario. Si falla, solo esa cuenta queda con `CredencialIntegra = false` y no puede entrar.

| Operación | Cómo |
|---|---|
| `Inicializar` | Genera las claves de firma y de auditoría y las claves personales del admin; envuelve firma y auditoría para el admin y para la clave de recuperación; firma, guarda y ancla la huella |
| `Verificar` | Compara el verificador en tiempo constante (`FixedTimeEquals`), abre las claves personales y, con la RSA personal, las de su nivel |
| `Aplicar` | Exige `PrivadaFirma`. Alta y restablecimiento generan claves personales nuevas (y por lo tanto invalidan la contraseña anterior); el cambio de nivel reenvuelve o quita los sobres; incrementa `revision` y vuelve a firmar |
| `CambiarContrasenaPropia` | Nueva sal y verificador, reenvuelve las claves personales, `debeCambiarContrasena = false` y firma con la ECDSA del usuario. La estructura no cambia |
| Clave de recuperación | 20 bytes aleatorios en Base32, en 8 grupos de 4 (`ABCD-EFGH-…`). Al leerla se ignoran guiones, espacios y mayúsculas |
| Concurrencia | Cada operación vuelve a leer el archivo y compara su SHA-256 con `ArchivoUsuarios.Version`; si difiere, lanza `ConflictoArchivoUsuariosException`. La escritura es atómica (temporal + `File.Move`) |

> La clave de ofuscación es fija y está en el ejecutable: **solo evita que el archivo se lea a simple vista**. La protección real son los hashes, las firmas y las claves envueltas.

### 4.5 Estado local — `Seguridad/EstadoLocal.cs`

Carpeta `%LOCALAPPDATA%\CeMSe.ReportesFlota`, que se puede escribir sin permisos de administrador:

| Archivo | Contenido |
|---|---|
| `ancla-clave-firma.txt` | Huella de la clave de firma vista por primera vez en esta máquina. Si existe, hay `InstalacionPrevia` y `Inicializar` se niega salvo con `reemplazaInstalacionPrevia` |
| `instalacion-anclada.json` | Ruta de `usuarios.sec`, clave pública de auditoría y ruta del log de la instalación verificada. Se actualiza al inicializar y al verificar el archivo; sirve para avisar de una reinstalación aunque falte `usuarios.sec` |
| `ultima-hora.txt` | Hora UTC más reciente vista al iniciar sesión (`RegistroHoraLocal : IRegistroHora`, R-05). Si el reloj se atrasa, no se sobrescribe |
| `preferencias.json` | Última carpeta de salida por proceso (`PreferenciasLocales : IPreferencias`). No es de seguridad |
| `logs\tecnico-AAAA-MM.log` | Log técnico (`LogTecnico`): arranque y errores no controlados con tipo, mensaje, causa y pila. Un archivo por mes; al arrancar se borran los de más de 6 meses. Nunca contraseñas ni contenido de reportes. No es la auditoría |
| `intentos.json` | Conteo de fallos seguidos por usuario (`RegistroIntentosLocal`, protegido con un `Lock` entre hilos) |
| `auditoria-pendiente.jsonl` | Eventos ya cifrados que no se pudieron escribir en SharePoint; se agregan al log en el siguiente evento |

Los intentos se guardan en la máquina porque un Operador no puede firmar el archivo central. Con una sola máquina autorizada, el registro local basta.

### 4.6 Log de auditoría — `Auditoria/RegistroAuditoriaArchivo.cs`

Escribe el log y lo lee para la pantalla de Auditoría (`LectorAuditoriaArchivo`).

| Aspecto | Detalle |
|---|---|
| Ubicación | **Un archivo por máquina** `auditoria_<MÁQUINA>.alog` (CA-01; antes un solo `auditoria.alog`, que se sigue leyendo), en `CarpetaAuditoria` de `config.json` o, si no está configurada, **junto a `usuarios.sec`** en SharePoint |
| Formato | Una línea JSON por evento: `{ secuencia, hashAnterior, evento }`. `hashAnterior` es el SHA-256 de la línea previa, vacío en la primera |
| Cifrado | Cada evento (`EventoDto`: fecha UTC y local, zona horaria, acción, usuario, máquina, cuenta de Windows, detalle) se cifra en un `SobreHibrido` para la **clave pública de auditoría**, verificada con la firma y la huella de `usuarios.sec`. Cualquiera puede escribir; solo el Auditor y el Administrador pueden leer |
| Sin conexión | Si la carpeta no está disponible (`IOException` o `UnauthorizedAccessException`), el sobre cifrado va a `auditoria-pendiente.jsonl` en el estado local. En el siguiente evento se agregan primero los pendientes y luego el nuevo, en orden y encadenados |
| Concurrencia | `Lock` entre hilos y una sola instancia de la app. Se lee la última línea para continuar secuencia y cadena |
| Lectura | `LectorAuditoria.Leer(ruta, privadaAuditoria)` lee con `FileShare.ReadWrite` y reintentos, descifra y marca `CadenaValida = false` si falta una secuencia o cambió una línea. **No poder descifrar no rompe la cadena**: un evento cifrado con la clave de una instalación anterior queda con `Evento = null` pero en su lugar. Una línea que no es JSON válido no hace fallar la lectura: se muestra como problema y la cadena sigue desde ella |
| Puerto | `LectorAuditoriaArchivo : ILectorAuditoria` convierte a `LecturaAuditoria` (ruta, `EventoLeido` con fecha local, acción, usuario, máquina, cuenta de Windows, detalle e `Integro`, y número de pendientes locales). Sin log todavía, devuelve una lista vacía |

> Si `usuarios.sec` no es confiable, no hay clave verificada para cifrar y el evento no se registra. En ese caso la aplicación tampoco deja iniciar sesión.
>
> Si `usuarios.sec` **no existe**, se usan la clave y el log de `instalacion-anclada.json`. Así el evento `ReinstalacionUsuarios` queda cifrado para el Auditor anterior: el nuevo Administrador no puede leerlo. Límite conocido: quien borre también `%LOCALAPPDATA%\CeMSe.ReportesFlota` evita el aviso; para eso, quitar permiso de borrado en la carpeta de SharePoint y conservar su historial de versiones.

---

## 5. Presentación y UI

### 5.1 Presentación (`src/CeMSe.ReportesFlota.Presentacion`)

**Navegación** (`Navegacion/Navegacion.cs`):

| Tipo | Responsabilidad |
|---|---|
| `Navegador` | Guarda la pantalla actual y avisa con `Cambio`; el Shell lo observa |
| `IFabricaVistaModelos` | Crea VistaModelos con sus dependencias (la UI la implementa con el contenedor) |
| `FlujoSesion` | Decide la pantalla siguiente: `IrAlInicio` (según `Diagnosticar`), `TrasIniciarSesion` (reautorizar → cambio obligatorio → principal), `MostrarClaveRecuperacion`, `MostrarRecuperacionDeAcceso` y `CerrarSesion`. `RevisarInactividad` cierra la sesión vencida y muestra el inicio de sesión con `MensajeInactividad`; `AlSalir` registra el cierre al salir de la app. Todos los cierres pasan por `SalidaSesion` |
| `ControlInactividad` | Límite de **15 minutos** (docs/01 §5.2). `RegistrarActividad()` (cada tecla o clic), `Ocupado()` (mientras un proceso corre, la sesión no vence; al terminar cuenta como actividad) y `Vencio()` |

**VistaModelos** (`VistaModelos/`). Los formularios heredan de `FormularioVistaModelo`, que tiene `Errores`, `HayErrores` y `Mensaje`. **Toda contraseña se vacía en el VistaModelo después de usarse.**

| VistaModelo | Pantalla |
|---|---|
| `ShellVistaModelo` | Ventana: pantalla actual, usuario y nivel, máquina y versión |
| `PrimerUsoVistaModelo` | Asistente inicial (carpeta solo si falta `config.json`, usuario, nombre y contraseña). Con `EsReinstalacion` muestra el aviso y la casilla `ConfirmaReinstalacion` |
| `ArchivoUsuariosFaltanteVistaModelo` | Falta `usuarios.sec` de una instalación previa: `Reintentar` (tras restaurarlo) o `Reinstalar` (`FlujoSesion.IrAReinstalacion`) |
| `ClaveRecuperacionVistaModelo` | Muestra la clave; `Continuar` se habilita solo al marcar "Ya la guardé" |
| `ArchivoInvalidoVistaModelo` | Mensaje del archivo no confiable y `Reintentar` |
| `InicioSesionVistaModelo` | Usuario, contraseña, máquina y enlace a recuperación |
| `RecuperacionAccesoVistaModelo` | Clave de recuperación y datos del Administrador nuevo |
| `CambioContrasenaVistaModelo` | Obligatorio tras una contraseña temporal (`HacerObligatorio`) u opcional desde el menú |
| `ReautorizarMaquinaVistaModelo` | Autorizar esta máquina o cancelar (cierra sesión) |
| `PrincipalVistaModelo` | Menú según el nivel: Inicio, Usuarios (Auditor y Administrador) y Mi contraseña; botón Cerrar sesión |
| `UsuariosVistaModelo` | Lista (`FilaUsuario`, sin contraseñas) con resumen de activos e inactivos, búsqueda por usuario o nombre y casilla "Mostrar inactivos". Con `PuedeAdministrar`: alta, cambio de nivel (parte del nivel actual del seleccionado), restablecimiento y desactivación o reactivación con confirmación; el botón dice "Desactivar" o "Reactivar" según `FilaUsuario.Activo`. Tras un cambio conserva la selección |
| `ArchivosProgramaVistaModelo` | Menú "Archivos del programa" (solo Administrador). Una `FilaUbicacion` por carpeta con "Abrir carpeta" (`IServicioDialogos.AbrirCarpeta`, que abre el Explorador). Si la carpeta no existe o no está configurada, el botón se deshabilita y se explica. "Cambiar carpeta de auditoría…" elige la carpeta, la revisa con `CambioCarpetaAuditoria.Validar` (si no sirve, lo explica sin preguntar), pide confirmación y llama a `Cambiar` |
| `InicioVistaModelo` | Pantalla de inicio dentro de la sesión (indica elegir un proceso en el menú). Al Administrador le muestra los avisos de `AvisosAdministrador` en un recuadro |
| `ProcesoTurnoVistaModelo` (base) | Carpeta de salida, `ReemplazarExistente`, `ProcesarCommand` asíncrono (`Task.Run`, `Procesando` deshabilita el botón), errores bloqueantes con el turno, resultado con rutas y `Avisos`. Si falta algo, lo explica sin llamar al caso de uso. La carpeta de salida empieza con la última usada en ese proceso (`IPreferencias`), que se guarda tras cada éxito. Si el resultado `RequiereConfirmacion`, pregunta con `IServicioDialogos.Confirmar` y, si se acepta, repite con `ConfirmarRepetido`. Tras un éxito llama a `RegistroTrabajo`. `IOException` o `UnauthorizedAccessException` (por ejemplo, un archivo abierto en Excel) se muestran como error |
| `ProcesoViajesVistaModelo` | Menú "Viajes": elige el reporte del turno y ejecuta `ProcesarTurnoViajes` |
| `ProcesoIncidenciasVistaModelo` | Menú "Incidencias": elige Lertek y Gorila y ejecuta `ProcesarTurnoIncidencias` |
| `CalendarioVistaModelo` | Menú "Calendario de turnos" (todos los niveles): calendario **compacto** del tamaño del de la barra de tareas de Windows 11 (300 px de ancho): mes con flechas, proceso (Viajes, Incidencias o Salud de equipo; este último con una sola sección por día), días de lunes a domingo en cuadros con tres secciones de color, una por turno (`CeldaCalendario.Turnos`; `T1 ✓  T2 ✗  T3 ✓` va en la información sobre herramientas), cada sección es un turno de trabajo que ejecuta los datos del turno anterior; resumen con los datos sin procesar y los por ejecutar, y detalle del día elegido (datos de qué turno, quién, cuándo, archivo). Verde = ejecutado, rojo = el turno terminó sin ejecutar, amarillo = turno actual que todavía no ejecuta (`PorEjecutar`), gris = el turno todavía no empieza; leyenda a un lado del calendario |
| `AuditoriaVistaModelo` | Menú "Auditoría" (Auditor y Administrador). Solo lectura: eventos del más reciente al más antiguo (`FilaAuditoria`), resumen de integridad (en rojo solo si hay líneas borradas, alteradas o dañadas; los eventos de una instalación anterior se cuentan aparte, sin alarma, y su fila dice "Otra clave"), pendientes locales y ruta del log, búsqueda por texto, casilla "Solo con problemas", `Recargar` y **"Exportar a Excel…"** (exporta lo que se ve, con la búsqueda y el filtro aplicados, a la ruta que elige el usuario con `IServicioDialogos.GuardarArchivo`). Las filas no íntegras se resaltan |
| `FlotillasVistaModelo` | Menú "Flotillas" (Auditor y Administrador): tabla del catálogo, "Recargar" y "Reemplazar desde Excel…" (valida, muestra cuántas flotillas trae y pide confirmación) |
| `SaludEquipoVistaModelo` | Menú "Salud de equipo" (todos los niveles): reporte de GPS, reporte de cámaras, carpeta de salida (recordada en `IPreferencias`), "Reemplazar", ejecución en segundo plano, resultado (unidades, óptimas, sujetas a revisión, ruta) y avisos |

El menú muestra "Viajes" e "Incidencias" a todo nivel con `Permiso.ProcesarArchivos`. En la UI, ambas pantallas comparten la plantilla `SalidaYResultadoProceso` de `PrincipalVistas.xaml`.

`IServicioDialogos` abre archivos, elige carpetas, confirma e informa.

### 5.2 UI (`src/CeMSe.ReportesFlota.UI`)

| Archivo | Responsabilidad |
|---|---|
| `App.xaml` | Une `Recursos/Estilos.xaml` y los diccionarios de vistas |
| `App.xaml.cs` | **Instancia única** con el mutex `Local\CeMSe.ReportesFlota.InstanciaUnica`; registro de servicios (DI); **errores no previstos**: `DispatcherUnhandledException` se guarda en el log técnico, se marca como manejado y se avisa con la ruta del log (la app sigue abierta); `AppDomain.UnhandledException` y `TaskScheduler.UnobservedTaskException` también van al log; `FlujoSesion.IrAlInicio()`. **Inactividad**: `InputManager.PreProcessInput` avisa a `ControlInactividad` con cada tecla, clic o rueda del ratón, y un `DispatcherTimer` de 30 s llama a `FlujoSesion.RevisarInactividad()`. Al salir, `FlujoSesion.AlSalir()` registra el cierre y borra las claves de memoria |
| `Vistas/AccesoVistas.xaml` (inicio de sesión) | Muestra `Mensaje` arriba del formulario, por ejemplo el aviso de cierre por inactividad |
| `MainWindow.xaml` | Barra de estado (usuario, máquina y versión) y un `ContentControl` enlazado a `VistaModeloActual` |
| `Vistas/AccesoVistas.xaml` | `DataTemplate` de primer uso, clave de recuperación, archivo inválido, inicio de sesión, recuperación, cambio de contraseña y reautorización |
| `Vistas/PrincipalVistas.xaml` | `DataTemplate` de principal, inicio y usuarios |
| `Recursos/Estilos.xaml` | Estilos comunes y el convertidor `VisibleSi` |
| `Recursos/AyudaContrasena` | Propiedad adjunta que enlaza `PasswordBox` con el VistaModelo. **Su valor por defecto es `null`**: con `""`, el primer enlace no disparaba el cambio y lo escrito nunca llegaba al VistaModelo |
| `Servicios/ServicioDialogosWpf` | `OpenFileDialog`, `OpenFolderDialog` y `MessageBox` |
| `Servicios/FabricaVistaModelos` | `IFabricaVistaModelos` sobre el contenedor |

Registro de dependencias (`App.ConfigurarServicios`):

- **Singleton:** infraestructura, `ContextoSesion`, `Navegador`, `FlujoSesion` y `ShellVistaModelo`.
- **Transient:** casos de uso y VistaModelos de pantalla.
- `RepositorioUsuariosArchivo` usa las 600 000 iteraciones por defecto.

---

## 6. Pruebas

| Proyecto | Qué cubre |
|---|---|
| `Dominio.Pruebas` | `TurnoPruebas` (turnos, intervalos, nombres de salida), `ConversionPruebas` (fechas, redondeos, duraciones, números, sanitizado), `ProcesadorViajesPruebas`, `ProcesadorIncidenciasPruebas` (normalización, duplicados sin tipo, orden duplicados → falsas alarmas, etiqueta exacta, redondeo con y sin turno, exclusión fuera de turno, orden, cuadre), `SeguridadPruebas` (matriz de permisos, claves por nivel, políticas, límite de intentos) |
| `Aplicacion.Pruebas` | Procesos por turno con dobles (camino exitoso, intervalo que no es turno, turno sin terminar, salida existente, archivo ilegible, Gorila de otro turno). `Seguridad/`, con un repositorio en memoria (`Dobles.cs`): inicio de sesión (mensaje único, inactivo, registro al quinto fallo con el usuario escrito, sin bloqueo, conteo que reinicia, usuario inexistente, máquina no autorizada, contraseña temporal, recuperación), usuarios (Auditor solo lista, Operador sin lista, alta, nombres únicos, política, no modificarse a sí mismo), contraseña propia y configuración inicial |
| `Infraestructura.Pruebas` | `EscritoresSalidaPruebas`, `CarpetasDeSalidaPruebas` (carpeta válida sin rastro, dirección web rechazada, carpeta inexistente, nombres al estilo SharePoint y ruta de más de 260 caracteres, bloqueo momentáneo que se reintenta, bloqueo permanente con mensaje y sin temporales), `Seguridad/RepositorioUsuariosArchivoPruebas` con **criptografía real** (1 000 iteraciones): archivo ilegible a simple vista, claves por nivel, cambio de contraseña sin clave de firma, subir y bajar de nivel, restablecer, desactivar, autorizar máquina, archivo alterado, archivo reemplazado por otro firmado con otra clave, credencial copiada de otra cuenta, estructura editada, conflicto de versión, recuperación. `Seguridad/RegistroAuditoriaArchivoPruebas` (eventos cifrados y encadenados, línea borrada detectada, cola local cuando no hay acceso), `Seguridad/EstadoLocalPruebas` y `Aceptacion/` |
| `Presentacion.Pruebas` | `ShellVistaModeloPruebas`, `FlujoAccesoPruebas` (asistente → clave → inicio de sesión, errores del asistente, menú por nivel, credenciales incorrectas, cambio obligatorio, reautorización, cerrar sesión) y `UsuariosVistaModeloPruebas`. Reutiliza `Dobles.cs` de Aplicación mediante un `<Compile Include … Link>` |

### 6.1 Pruebas de aceptación — `tests/CeMSe.ReportesFlota.Infraestructura.Pruebas/Aceptacion/`

| Prueba | Verifica |
|---|---|
| `AceptacionViajesPruebas` | El reporte de ejemplo da las 1,641 filas de `Salida Viajes.xlsx` (comparadas como conjunto), con 161 resúmenes, 0 errores y cuadre correcto |
| `AceptacionIncidenciasPruebas.Periodo_libre_…` | Sin turno, igual al SQL: 115,354 filas, 7,860 duplicados, 397 falsas alarmas y los conteos de cada paso |
| `AceptacionIncidenciasPruebas.Por_turnos_…` | Dividido en 94 turnos: 115,354 filas, 7,860 duplicados, ningún registro fuera de su turno, e idéntico a la salida salvo en los minutos 06:59/07:00, 14:59/15:00 y 22:59/23:00 |

- `ArchivosDeEjemplo` busca la carpeta `Ejemplos` hacia arriba desde la carpeta de las pruebas, o en la variable `INCIDENTES_EJEMPLOS`. La reconoce porque contiene `Viajes/Salida Viajes.xlsx` o `Incidencias/Salida Incidencias/Salida incidencias.xlsx`. Estructura: `Ejemplos/Viajes/` (entrada y salida de Viajes) y `Ejemplos/Incidencias/` (`Origenes Incidencias/`, `Proceso SQL/`, `Salida Incidencias/`).
- `[FactConEjemplosViajes]` y `[FactConEjemplosIncidencias]` marcan la prueba como **omitida** si faltan sus archivos. Cada grupo se revisa por separado, así que faltar `Ejemplos/Incidencias` no rompe las pruebas de Viajes. `Ejemplos/` está fuera de git porque contiene datos reales.

### 6.2 Prueba manual de punta a punta

El flujo de seguridad se probó con el `.exe` publicado y la criptografía real (600 000 iteraciones), manejando la ventana con UI Automation:

1. Asistente inicial y clave de recuperación.
2. Contraseña incorrecta rechazada.
3. Inicio de sesión del Administrador (≈0.2 s).
4. Alta de un Operador (≈0.4 s).
5. Cambio obligatorio de la contraseña temporal.
6. El Operador entra y no ve el módulo de Usuarios.

Crear el archivo tarda ≈1 s y `usuarios.sec` pesa ≈50 KB con dos usuarios.
- `DatosIncidencias` (*class fixture*) lee Lertek, Gorila y la salida una sola vez para las dos pruebas.

---

## 7. Configuración de compilación

| Archivo | Contenido |
|---|---|
| `Directory.Build.props` | `Nullable`, `ImplicitUsings`, `LangVersion latest`, `AnalysisLevel latest-recommended`, `<Version>` (la única fuente del número de versión; la sube `publicar.ps1`); en Release, `DebugType embedded` |
| `publicar.ps1` | Publica una versión: árbol limpio, pruebas, sube `<Version>` (`-Incremento Mayor/Menor/Parche` o `-Version X.Y.Z`), agrega las notas a `CHANGELOG.md` y una línea al §11, publica el exe, comprueba su versión, hace el commit "Versión X.Y.Z", la etiqueta `vX.Y.Z` y los sube (salvo `-SinSubir`) |
| `publicar-release.ps1` | Crea el release `vX.Y.Z` en GitHub (GitHub CLI) con `Ejecutable\CeMSe.ReportesFlota.exe` adjunto, después de comprobar que el exe es de esa versión; las notas salen de la sección de la versión en `CHANGELOG.md`. Si el release ya existe, reemplaza el exe. `publicar.ps1` lo llama al final, salvo con `-SinSubir`. GitHub agrega el código fuente de la etiqueta |
| `CHANGELOG.md` | Cambios por versión en palabras del solicitante; el script inserta cada versión debajo de la marca `<!-- versiones -->` |
| `global.json` | SDK 10.0.100 con `rollForward: latestFeature` |
| `.editorconfig` | UTF-8, 4 espacios, `namespace` de archivo, `I` para interfaces, `_camelCase` para campos privados. En `tests/`, se permiten guiones bajos en los nombres (CA1707) |
| `Dominio.csproj`, `Aplicacion.csproj` | `TreatWarningsAsErrors`: cualquier aviso del analizador rompe la compilación |
| `UI.csproj` (Release) | `win-x64`, `SelfContained`, `PublishSingleFile`, `IncludeNativeLibrariesForSelfExtract`, `EnableCompressionInSingleFile`; target `CopiarAEjecutable` (copia el exe a `Ejecutable\`) |

**Versionado semántico.** MAYOR: obliga a actualizar todas las máquinas a la vez o cambia el formato de archivos compartidos (por ejemplo, `usuarios.sec`). MENOR: proceso, pantalla, columna o regla nueva compatible. PARCHE: corrección sin cambio de reglas.

**Versión en uso.** `IEquipo.VersionAplicacion` (`EquipoLocal`: versión del exe, MAYOR.MENOR.PARCHE) va en el detalle `Version` de cada `InicioSesion`, así la Auditoría muestra qué versión usa cada máquina. `AvisoVersion` (Aplicacion/Seguridad) la compara con `version-mas-reciente.txt` junto a `usuarios.sec` (`IRegistroVersiones`, `RegistroVersionesArchivo`): si el exe es más nuevo la registra; si es más antiguo, Inicio muestra a cualquier nivel que debe actualizarlo y queda el evento `VersionAnterior` (`Version`, `VersionMasReciente`). Un problema al leer o escribir ese archivo no impide trabajar.

**Carpeta del exe más reciente (opcional).** `ActualizacionExe` (Aplicacion/Seguridad). El Administrador la establece en la configuración inicial (`SolicitudPrimerAdministrador.CarpetaExeReciente`) o en "Archivos del programa" (botones Elegir carpeta… y Vaciar); cada cambio queda como `CarpetaActualizacionCambiada` (`CarpetaAnterior`, `CarpetaNueva`). Se guarda compartida en `actualizacion.json` junto a `usuarios.sec` (`IConfiguracionActualizacion`, `ConfiguracionActualizacionArchivo`), **relativa** a esa carpeta para que sirva en todas las máquinas aunque la ruta sincronizada de SharePoint cambie con el usuario de Windows (completa si está en otra unidad). Vaciar borra el archivo. Al entrar, `Revisar()` compara el SHA-256 del exe propio (`IInspectorExe.RutaPropia`, `Environment.ProcessPath`) con el de `CeMSe.ReportesFlota.exe` en la carpeta (`IHuellaArchivos`): `SinConfigurar` (no compara, como antes), `AlDia`, `Distinto` (Inicio avisa a cualquier nivel con la versión del exe de la carpeta y su ruta) o `SinExeEnCarpeta` (solo avisa al Administrador). Se compara por huella y no por número, así también detecta dos compilaciones con la misma versión. Un error de lectura no impide trabajar.

```powershell
dotnet test
```

```powershell
dotnet publish src/CeMSe.ReportesFlota.UI -c Release -o dist/CeMSe.ReportesFlota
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
| Condiciones en **forma normal**: `if / else` y `switch` con `case`; sin operador ternario (`? :`), sin `??` / `?? throw` y sin `switch` de expresión (2026-12-01, a pedido del solicitante) | Se leen paso a paso. Donde un valor por defecto se usa como inicializador de campo, va en un método privado con `if / else` (por ejemplo `MaquinaODefecto`, `CarpetaGuardada`). El `.editorconfig` desactiva las sugerencias del IDE que proponen las formas abreviadas. Siguen permitidos `?.` y los métodos de una línea con `=>` |
| Comparaciones de texto `OrdinalIgnoreCase` + `TrimEnd` | Imitan la intercalación de SQL Server del proceso original |
| Ordenamiento estable (`OrderBy` + `ThenBy`) | Con la misma unidad y hora, se conserva el orden Lertek → Gorila |
| Cada usuario tiene claves personales RSA y ECDSA (no estaba en el plan) | Permite cambiar la contraseña propia sin la clave de firma, y cambiar de nivel sin conocer la contraseña del usuario (§4.4) |
| Intentos fallidos guardados en la máquina, no en el archivo central | Un Operador no puede firmar el archivo central |
| Se quitó la columna "Último acceso" de la pantalla de Usuarios (docs/01 §5.5) | Registrarlo exigiría que cualquier usuario escriba en el archivo firmado. Saldrá del log de auditoría (fase 2) |
| El Administrador no puede modificarse a sí mismo | Garantiza que siempre quede al menos un Administrador activo |
| Recuperar el acceso crea un Administrador nuevo | No toca las cuentas existentes y queda con autor `(clave de recuperación)` |
| Las operaciones criptográficas corren en el hilo de la interfaz | Duran menos de 1 s en el equipo de prueba; si en la máquina real se nota, se pasan a segundo plano |

---

## 10. Pendiente en el código

| Tema | Referencia |
|---|---|
| Una reinstalación también borrando `%LOCALAPPDATA%\CeMSe.ReportesFlota` no deja aviso (se mitiga con permisos y versiones en SharePoint) | §4.6 |
| **Retención de la auditoría (no prioritario; próximas fases de entrega).** Exportar y depurar los eventos de más de 6 meses (D-10), solo Administrador (`Permiso.DepurarAuditoria`, ya definido). A considerar al diseñarlo: borrar líneas rompe la cadena de hashes, así que la depuración debe dejar un evento de corte (por ejemplo `AuditoriaDepurada`, con la última secuencia y el hash eliminados) para que la pantalla siga mostrando la cadena como íntegra; la exportación debe quedar cifrada igual que el log | Plan §7, fase 2 |
| Bloqueo `.lock` para dos administradores que editen a la vez | R-17. Hoy se detecta el conflicto por versión y se pide repetir |
| Columna "Último acceso" en Usuarios (docs/01 §5.5, sale del log de auditoría). No se hizo todavía: descifrar todo el log en cada recarga sería lento con meses de eventos; conviene resolverla junto con la retención | Plan §5.5 |
| **Código temporal de migración de nombre (2026-11-29).** Cuando todas las máquinas hayan abierto `CeMSe.ReportesFlota.exe` al menos una vez, se elimina y solo se manejan las rutas y el formato nuevos: `EstadoLocal.NombresCarpetasAnteriores`, `MigrarCarpetaAnterior` y `MigrarDesde` (y su llamada en `DelUsuario`), `RepositorioUsuariosArchivo.FormatoAnterior`, `ClaveOfuscacionAnterior` y `Convertir`, y sus pruebas (`MigracionCarpetaLocalPruebas`, `Un_archivo_del_formato_IncidentesTrafico_se_abre_y_se_convierte_al_formato_nuevo`). Antes de cada implementación grande se pregunta al solicitante si ya se puede quitar. Están marcados en el código con `TEMPORAL` | §4.4, §4.6 |
| Lector `.csv`. **En espera de ejemplos reales en `.csv`** (decisión del 2026-11-23): sin ellos no se sabe qué reportes llegan así ni con qué separador, codificación y formato de fechas | D-03, D-31 |

---

## 11. Historial de este documento

| Fecha | Cambio |
|---|---|
| 2026-11-22 | Primera versión: base de la solución y motor de Viajes e Incidencias |
| 2026-11-22 | Fase 1 de seguridad: dominio (§2.6), casos de uso (§3.3), archivo de usuarios y criptografía (§4.4), estado local (§4.5), navegación y pantallas de acceso y usuarios (§5), pruebas (§6) y decisiones (§9). Las pruebas de aceptación se omiten por grupo si faltan sus archivos |
| 2026-11-22 | Salidas en cualquier carpeta, incluida una de SharePoint sincronizada: `ProblemaParaEscribir`, `EscrituraSegura` y `EscrituraFallidaException` (§3.1, §3.2, §4.3) |
| 2026-11-22 | Sin bloqueo por intentos fallidos: al quinto fallo seguido se registra `IntentosFallidosRepetidos` con el usuario escrito (§2.6, §3.3). Primer escritor del log de auditoría cifrado y encadenado, con cola local (§4.6) |
| 2026-11-22 | Borrar `usuarios.sec` o `config.json` ya no abre el primer uso en una máquina con instalación previa: estado `FaltaArchivoUsuarios`, reinstalación confirmada y evento `ReinstalacionUsuarios` en el log anterior (§3.3, §4.5, §4.6, §5.1, §10) |
| 2026-11-22 | Ejemplos reorganizados en `Ejemplos/Viajes/` y `Ejemplos/Incidencias/` (antes `Inicidencias`); `ArchivosDeEjemplo` usa las rutas nuevas (§6.1) |
| 2026-11-22 | Pantallas de proceso de Viajes e Incidencias (§5.1) y evento `TurnoProcesado` con `RegistroTrabajo` (§3.2). Subcarpeta de ejemplos renombrada a `Origenes Incidencias` (§6.1) |
| 2026-11-22 | Pantalla de Auditoría: `ConsultaAuditoria` con `ILectorAuditoria` (§3.2), `LectorAuditoriaArchivo` y lectura tolerante a líneas alteradas (§4.6), `AuditoriaVistaModelo` (§5.1) y evento `AuditoriaConsultada` |
| 2026-11-22 | Eventos de seguridad: inicio de sesión, máquina no autorizada o reautorizada, acceso con clave de recuperación, consulta de usuarios, alta, cambio de nivel, restablecimiento, desactivación y reactivación, y cambio de contraseña propia (§3.3, §10). `GestionUsuarios` y `GestionContrasena` reciben `IRegistroAuditoria` |
| 2026-11-22 | §10: la retención de la auditoría (exportar y depurar más de 6 meses) queda como pendiente no prioritario para próximas fases, con notas de diseño; el cierre de sesión, como pendiente aparte |
| 2026-11-22 | Cierre de sesión registrado (`SalidaSesion`, `CierreSesion` con motivo) y cierre automático por 15 minutos de inactividad (`ControlInactividad`, `FlujoSesion.RevisarInactividad`), sin vencer durante un proceso (§3.3, §5.1, §5.2, §10) |
| 2026-11-23 | Índice de turnos procesados (`HistorialTurnos`, `IndiceTurnosArchivo`, `HuellaArchivosSha256`): aviso y confirmación antes de repetir un turno o un reporte, auditado como `Repetido`. La pantalla de proceso recuerda la última carpeta de salida (`PreferenciasLocales`) (§3.2, §4.3, §4.5, §5.1, §10) |
| 2026-11-23 | Usuarios: búsqueda, "Mostrar inactivos", resumen, texto de la selección y botón "Desactivar"/"Reactivar" según el estado real (antes un usuario activo con contraseña temporal se trataba como inactivo). Nueva pantalla "Archivos del programa" (solo Administrador, `Permiso.VerArchivosDelPrograma`) para abrir cada carpeta (§2.6, §3.3, §4.3, §5.1, §10) |
| 2026-11-23 | Auditoría: un evento que no se puede descifrar con la clave actual (instalación anterior) ya no se presenta como alteración. `EventoLeido.Legible`, `LecturaAuditoria.NoLegibles` y nuevo mensaje en la pantalla (§3.2, §4.6, §5.1). Hallado en la prueba manual de punta a punta |
| 2026-11-23 | Log técnico propio (`LogTecnico`, sin Serilog: no agrega dependencias) en `%LOCALAPPDATA%\CeMSe.ReportesFlota\logs`, con retención de 6 meses, y captura global de errores no previstos en la UI (§4.5, §5.2, §10) |
| 2026-11-23 | Carpeta de auditoría configurable desde "Archivos del programa" (`CambioCarpetaAuditoria`, `IArchivoAuditoria` en `RegistroAuditoriaArchivo`): mueve el log completo y registra `CarpetaAuditoriaCambiada`. El lector `.csv` queda en espera de ejemplos (§3.3, §5.1, §10) |
| 2026-11-23 | `CambioCarpetaAuditoria.Validar`: la pantalla revisa la carpeta antes de pedir confirmación y explica de inmediato por qué no sirve (§3.3, §5.1) |
| 2026-11-23 | R-17: el Inicio del Administrador avisa de copias en conflicto de OneDrive (`AvisosAdministrador`, `CopiasEnConflictoOneDrive`) (§3.3, §4.3, §5.1) |
| 2026-11-23 | R-05: al iniciar sesión se compara el reloj con la última hora vista y un atraso de más de 5 minutos queda en la auditoría como `RelojAtrasado` (`IRegistroHora`, `RegistroHoraLocal`) (§3.3, §4.5) |
| 2026-11-29 | CA-02: qué turno puede procesar cada nivel (`PoliticaTurnos`), reporte del domingo completo en una sola salida (`IPeriodo`, `BloqueDominical`) y Calendario de turnos (`CalendarioTurnos`, `CalendarioVistaModelo`) (§2.1, §3.2, §5.1) |
| 2026-11-29 | Calendario de turnos compacto, del tamaño del calendario de la barra de tareas de Windows 11, a pedido del solicitante (§5.1) |
| 2026-11-29 | Nuevo proceso "Salud de equipo" definido en docs/06 (reglas S-01 a S-04, prueba fuera de la aplicación). Aún sin código |
| 2026-11-29 | Proceso Salud de equipo integrado (`ProcesadorSaludEquipo` en Dominio/Salud, `ProcesarSaludEquipo`, lectores y escritor, `SaludEquipoVistaModelo`); exportación de la bitácora a Excel (`ExportacionAuditoria`, `EscritorBitacoraExcel`, `AuditoriaExportada`); la pantalla ya no le dice al usuario que sus acciones se registran en la bitácora (Inicio y confirmación de turno repetido) (§3.2, §4.2, §5.1) |
| 2026-11-29 | Catálogo de flotillas: `CatalogoFlotillas` (integrado), `GestionFlotillas`, `RepositorioFlotillasArchivo` (`flotillas.json`), `LectorFlotillasExcel`, pantalla Flotillas (Auditor y Administrador, permisos `VerFlotillas` y `AdministrarFlotillas`) y evento `FlotillasReemplazadas`; Salud de equipo cambia "Sucursal" por Flotilla, Dirección, Región y Plaza (§2.7, §3.2, §4.3, §5.1) |
| 2026-11-29 | CA-01, varias máquinas con la misma carpeta: `ArchivoUsuarios.MaquinasAutorizadas` y `EstaAutorizada` (formato: `EstructuraDto.MaquinasAutorizadas`, compatible con archivos anteriores), `AutorizarMaquina` agrega y `QuitarMaquina` quita (`GestionUsuarios.Maquinas`/`QuitarMaquina`, eventos `MaquinaAutorizada`/`MaquinaRetirada`); bitácora por máquina (`RegistroAuditoriaArchivo.ArchivoDeMaquina`, `Logs`, `LectorAuditoriaArchivo` lee todos, orden por fecha en la pantalla) e índice de turnos por máquina (`IndiceTurnosArchivo`); sección "Máquinas autorizadas" en Usuarios |
| 2026-11-29 | Versión 1.2.0 (`Directory.Build.props`). El proyecto UI tiene el target `CopiarAEjecutable`: después de `dotnet publish -c Release` copia el .exe a `Ejecutable\` en la raíz del repositorio (ignorada en git) |
| 2026-11-29 | Calendario: cada día es un cuadro con tres secciones (T1, T2, T3) del color de su turno; nuevo `EstadoTurno.PorOcurrir` para los turnos que todavía no empiezan (gris) (§3.2, §5.1) |
| 2026-11-29 | Salud de equipo lee el tercer reporte (utilización de flotilla, hoja "Unidades sin movimiento"): `LectorReporteBodega` / `ILectorReporteBodega`, `FilaBodega`, `UbicacionUnidad.Clasificar` y `LugarUnidad` (En bodega, En taller, En corralón, En ruta, Sin ubicación, Sin GPS); `FilaGps.Ubicacion`; `RegistroSalud` gana `Lugar`, `Geocerca`, `EntradaBodega` y `DentroDeBase`; `SolicitudSaludEquipo.RutaBodega`; la salida agrega 4 columnas y conteos por ubicación en el Resumen; la pantalla pide el reporte de bodega (§2.7, §3.2, §4.3, §5.1) |
| 2026-11-29 | Fuera de base y estado de vehículo (docs/06 §6b, §6c): `FilaFueraDeBase`, `ILectorReporteBodega.LeerFueraDeBase`, `RegistroSalud.SalidaBase`/`FueraDeBase`/`MasDeOchoSemanasFuera`/`EstadoVehiculo`, `UbicacionUnidad.Estado` con `LimiteOciosa` (3 días) y `LimiteViajeLargo` (2 días); 3 columnas más en la salida y conteos en el Resumen (§2.7, §4.3) |
| 2026-11-29 | Estado de vehículo: `EnViajeLargo` solo de más de 2 a 5 días fuera de base; más de 5 días (o sin salida en el reporte) es `MasDeCincoDiasFuera` (`UbicacionUnidad.LimiteFueraDeBase`) |
| 2026-11-29 | La pantalla de Salud de equipo resume también unidades en bodega, ociosas y con más de 5 días fuera de base (`SaludEquipoVistaModelo`) |
| 2026-11-29 | La aplicación se renombra **CeMSe Reportes de Flota**: carpetas, proyectos, namespaces y solución pasan de `IncidentesTrafico.*` a `CeMSe.ReportesFlota.*`; el exe es `CeMSe.ReportesFlota.exe` y el título "CeMSe Reportes de Flota v…". `EstadoLocal.DelUsuario` llama a `MigrarCarpetaAnterior`, que mueve `%LOCALAPPDATA%\IncidentesTrafico` a `%LOCALAPPDATA%\CeMSe.ReportesFlota` (o solo los archivos que falten, sin sobrescribir). El formato y la clave de ofuscación de `usuarios.sec` conservan el texto "IncidentesTrafico" para que los archivos existentes sigan abriendo |
| 2026-11-29 | Nombre definitivo **CeMSe Reportes de Flota** (`CeMSe.ReportesFlota.*`, exe `CeMSe.ReportesFlota.exe`), en lugar del intermedio CeMSe Control de Flota. `EstadoLocal.NombresCarpetasAnteriores` = `CeMSe.ControlFlota` e `IncidentesTrafico`: `MigrarCarpetaAnterior` mueve las dos a `%LOCALAPPDATA%\CeMSe.ReportesFlota` |
| 2026-11-29 | `usuarios.sec` pasa al formato `CeMSe.ReportesFlota.Usuarios` con su propia clave de ofuscación. `RepositorioUsuariosArchivo` sigue leyendo `IncidentesTrafico.Usuarios` (`FormatoAnterior`, `ClaveOfuscacionAnterior`) y lo reescribe en el nuevo al abrirlo (`Convertir`, con la misma comprobación de conflictos); el contenido firmado no cambia. Riesgo: un `IncidentesTrafico.exe` ya no abre el archivo convertido, así que hay que actualizar el exe en todas las máquinas a la vez (docs/02) |
| 2026-11-29 | El código de migración de nombre (carpetas de `%LOCALAPPDATA%` y formato anterior de `usuarios.sec`) queda marcado como `TEMPORAL` y anotado en §10 para eliminarlo cuando todas las máquinas usen el exe nuevo |
| 2026-11-29 | Versionado: `publicar.ps1` y `CHANGELOG.md` (§7); versión del exe en el evento `InicioSesion` (`IEquipo.VersionAplicacion`); aviso de exe más antiguo (`AvisoVersion`, `IRegistroVersiones`, `RegistroVersionesArchivo`, `version-mas-reciente.txt`, evento `VersionAnterior`) en Inicio (`InicioVistaModelo`) |
| 2026-11-29 | Versión **2.0.0** publicada con `publicar.ps1` (cambios en CHANGELOG.md) |
| 2026-11-29 | Carpeta opcional del exe más reciente: `ActualizacionExe`, `IConfiguracionActualizacion`/`ConfiguracionActualizacionArchivo` (`actualizacion.json`, ruta relativa a `usuarios.sec`), `IInspectorExe`/`InspectorExe`, evento `CarpetaActualizacionCambiada`; campo en la configuración inicial (`PrimerUsoVistaModelo.CarpetaExeReciente`) y sección en Archivos del programa; aviso en Inicio si el exe es distinto (SHA-256) (§7) |
| 2026-11-29 | Versión **2.1.0** publicada con `publicar.ps1` (cambios en CHANGELOG.md) |
| 2026-11-29 | Mensajes: `ServicioDialogosWpf` abre todos los diálogos y MessageBox con la ventana de la aplicación como propietaria (`Propietario`, `Mensaje`), así la pantalla de atrás no responde hasta cerrarlos, también el de error inesperado de `App`. Mi contraseña: el resultado va junto al botón (`Mensaje`) y la indicación de contraseña temporal arriba (`Indicacion`); tras un error solo se borra lo que hay que volver a escribir (`GestionContrasena.MensajeActualIncorrecta`, `ValidacionesUsuario.MensajeConfirmacionDistinta`). Usuarios: errores y resultados arriba, debajo del título. Archivos del programa: la carpeta del exe tiene sus propios mensajes (`ErroresExe`, `MensajeExe`). Inicio: el recuadro se titula "Avisos". Flotillas: avisa al cancelar el reemplazo. `LectorReporteCamaras`: con otro archivo dice que no parece el reporte de cámaras |
| 2026-11-29 | Versión **2.1.1** publicada con `publicar.ps1` (cambios en CHANGELOG.md) |
| 2026-11-29 | Depuración en Visual Studio: `CeMSe.ReportesFlota.UI` va primero en `CeMSe.ReportesFlota.slnx` (proyecto de inicio para Ejecutar/F5) y tiene `Properties\launchSettings.json` con el perfil "CeMSe Reportes de Flota" (§7) |
| 2026-11-29 | Versión **2.1.2** publicada con `publicar.ps1` (cambios en CHANGELOG.md) |
| 2026-11-29 | Releases en GitHub: `publicar-release.ps1` (exe descargable y notas del CHANGELOG por versión) y `publicar.ps1` lo llama al final; release `v2.1.2` creado sin cambiar la versión (§7) |
| 2026-12-01 | Refactorización de estilo en todo `src`: los 78 operadores ternarios, los 76 `??` (incluidos `?? throw`) y los 19 `switch` de expresión pasan a `if / else` y `switch` con `case`, sin cambiar el comportamiento (368 pruebas en verde y prueba del exe). Métodos auxiliares nuevos para inicializadores de campo y lambdas (`MaquinaODefecto`, `CaracterParaArchivo`, `CarpetaGuardada`, `TextoOVacio`, `UltimaFila`, `DebeCambiarContrasena`, etc.). Regla en §9 y en `.editorconfig` |
| 2026-12-01 | Versión **2.1.3** publicada con `publicar.ps1` (cambios en CHANGELOG.md) |
| 2026-12-02 | El Calendario de turnos lo ven todos los niveles: permiso nuevo `Permiso.VerCalendario` (todos), que usan `CalendarioTurnos.Mes` y el menú de `PrincipalVistaModelo`; la Auditoría sigue con `LeerAuditoria`. Pruebas: matriz de permisos, calendario por nivel y sin sesión, menú del Operador (§2, §3.2, §5.1) |
| 2026-12-05 | Etiquetas de las pantallas de proceso, a pedido del solicitante: "Reporte de viajes (nacional_viajes)", "Reporte de Lertek (nacional_conduccion_eficiente)" y "Reporte de Gorila (Lista de alarmas)". Mismos nombres en los títulos de los diálogos para elegir archivo, en la explicación de Incidencias y en el aviso de archivo faltante de Gorila (`ProcesoVistaModelos`) (§5.1) |
| 2026-12-05 | Versión **2.2.0** publicada con `publicar.ps1` (cambios en CHANGELOG.md) |
| 2026-12-05 | Semáforo del calendario según la regla de que cada turno se procesa en el turno siguiente: nuevo `EstadoTurno.PorEjecutar` (amarillo) para el turno que acaba de terminar y, el domingo en la noche, el bloque del fin de semana; `Faltante` (rojo) queda para los turnos cuyo turno de ejecución ya pasó. Leyenda a un lado del calendario y aviso de los turnos por ejecutar en el resumen (`CalendarioTurnos`, `CalendarioVistaModelo`) (§3.2, §5.1) |
| 2026-12-05 | Versión **2.3.0** publicada con `publicar.ps1` (cambios en CHANGELOG.md) |
| 2026-12-05 | Calendario por turno de trabajo: cada sección es el turno que ejecuta los datos del turno anterior (`TurnoDelDia.Datos`, `CalendarioTurnos.TurnoDeEjecucion`); el registro se busca por los datos del turno anterior, así el T1 que ejecutó el T3 de ayer sale en verde. `EnCurso` queda para el domingo (datos que esperan al T3). Pruebas reescritas, con el caso del 5 a las 20:00 (§3.2, §5.1) |
| 2026-12-05 | Versión **2.3.0** publicada con `publicar.ps1` (cambios en CHANGELOG.md) |
| 2026-12-05 | Versión **2.3.1** (cambios en CHANGELOG.md) |
| 2026-12-05 | Salud de equipo: horario del Operador de 11:00 a 16:00 (`HorarioSaludEquipo`), anotación de cada ejecución en el índice de turnos y calendario por día (`CalendarioTurnos.MesDiario`, `CalendarioVistaModelo`, celdas con `UniformGrid Rows="1"`). Pruebas de horario por nivel y del semáforo diario (§3.2, §5.1) |
| 2026-12-05 | Versión **2.4.0** (cambios en CHANGELOG.md) |
