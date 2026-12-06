# Dudas abiertas y riesgos de operación — CeMSe.ReportesFlota

> Estado: **v0.5** (2026-12-01). Cambios de alcance (§3b): CA-01 y CA-02 implementados el 2026-11-29; CA-03 sigue en espera. v0.4 (2026-11-23): se documentaron CA-01…CA-03. v0.3 (2026-11-22): Incluye las respuestas a D-01…D-11, D-19, D-23, D-24, D-27, D-29 y D-32.
> Prioridad: **Bloqueante** (impide avanzar en una fase) · **Alta** · **Media** · **Baja**.
> Cada duda abierta trae una **propuesta por defecto**: si no hay respuesta, se avanza con ella.

---

## 1. Dudas respondidas

| ID | Tema | Respuesta | Consecuencia en el diseño |
|---|---|---|---|
| D-01 | Plataforma | Windows 11. No se puede instalar nada | Ejecutable **autocontenido de un solo archivo** (.NET incluido) |
| D-02 | UI | WPF en lugar de WinForms, con patrón **MVVM** (cambia el requisito original de MVC) | WPF + MVVM con CommunityToolkit.Mvvm (ver plan §3) |
| D-03 | Formatos | Solo `.xlsx`. `.csv` en casos específicos | Lector `.xlsx` en v1 + lector `.csv` como opción secundaria |
| D-04 | Idioma | Español | Código del dominio y de la aplicación en español |
| D-05 | Origen/destino | SharePoint sincronizado por OneDrive. La app no se conecta; solo usa los diálogos de abrir archivo y elegir carpeta | Sin integración con SharePoint; se trabaja con rutas locales sincronizadas |
| D-06 | Permisos | Sin permisos de instalación | **Portable**: sin instalador, sin registro, sin `%ProgramData%` |
| D-07 | Máquina | Basta el nombre de la máquina | `Environment.MachineName` |
| D-08 | Alcance de la auditoría | Solo el trabajo realizado, fecha y hora de ejecución, y qué usuario/máquina lo ejecutó | Un evento por proceso y no por celda. Sin contenido de celdas en el log |
| D-09 | Protección de los logs | Contraseña guardada cifrada en el archivo de usuarios. Ese archivo tiene usuarios, contraseñas y nivel de acceso. Habrá un módulo exclusivo del admin | Se agrega un **módulo de seguridad**: login, usuarios, niveles y administración (ver plan §6) |
| D-10 | Edición manual | No se pueden editar valores | La revisión es de solo lectura |
| D-11 | Retención | Unos 6 meses. Solo el admin puede leer los logs | Retención de 6 meses; la depuración la hace solo el admin y queda auditada |
| D-19 | Cuentas | Una sola cuenta de Windows para todos | La identidad es el **usuario de la app + nombre de máquina**. La cuenta de Windows se registra solo como dato extra |
| D-23 | Archivo de usuarios | Uno central | `usuarios.sec` en una carpeta de SharePoint; la ruta va en `config.json` |
| D-24 | Logs | Un log en SharePoint | **Un solo archivo de log** en SharePoint (ver plan §7.2) |
| D-27 | Recuperación | De acuerdo con la clave de recuperación impresa | El asistente inicial genera la clave y obliga a confirmar que se guardó. Se recomienda, sin exigirlo, un segundo admin |
| D-29 | `.exe` sin firmar | Se valida más adelante; se diseña asumiendo que sí se puede | Ya no bloquea la fase 0. Queda como riesgo R-14 |
| D-32 | Distribución | **El ejecutable estará en una sola máquina**. No se quiere que se disemine | La app solo opera en la **máquina autorizada**, registrada en el archivo de usuarios firmado. En cualquier otra PC se niega a procesar (ver plan §6.4) |

---

## 2. Dudas abiertas

### 2.1 Nuevas, derivadas de las respuestas (afectan la fase de seguridad)

| ID | Duda | Prioridad | Propuesta por defecto | Respuesta |
|---|---|---|---|---|
| D-25 | ¿Cuántos niveles de acceso? | Alta | **Operador** (procesa archivos), **Auditor** (además, lee logs), **Administrador** (todo, incluidos usuarios) | ✔ Los 3 niveles. El Auditor lee logs y **ve la lista de usuarios** (sin contraseñas), pero **no crea ni modifica usuarios**; eso es exclusivo del Administrador (2026-11-22) |
| D-26 | Política de contraseñas: longitud mínima, caducidad, bloqueo tras intentos fallidos | Alta | Mínimo 10 caracteres, sin caducidad, bloqueo de 15 min tras 5 intentos fallidos | ✔ Mínimo 10 caracteres y sin caducidad. **Sin bloqueo**: al quinto intento fallido seguido se registra en la auditoría que alguien intentó entrar y con qué usuario (2026-11-22) |
| D-28 | ¿Cómo se crea el **primer administrador**? | Alta | Al ejecutar por primera vez sin archivo de usuarios, un asistente crea el admin inicial y la clave de recuperación | Implementada con la propuesta por defecto (2026-11-22, fase 1); se puede cambiar |
| D-30 | ¿Se puede **borrar o desactivar** usuarios? | Media | Solo **desactivar**: nunca se borran, para conservar la trazabilidad de los logs | Implementada con la propuesta por defecto (2026-11-22, fase 1); se puede cambiar |
| D-31 | Archivos `.csv`: ¿delimitador (`,` o `;`) y codificación (UTF-8 o ANSI/Windows-1252)? | Media | Detección automática con confirmación del usuario | |
| D-33 | Si la máquina autorizada **se reemplaza o se renombra**, ¿quién autoriza la nueva? | Media | El admin, desde el módulo de Usuarios, inicia sesión en la nueva máquina y la autoriza. Si ningún admin puede, se usa la clave de recuperación | Implementada con la propuesta por defecto (2026-11-22, fase 1); se puede cambiar. La recuperación crea un Administrador nuevo, que luego reautoriza |

### 2.2 Pendientes hasta recibir los Excel de ejemplo

Se responden cuando estén los archivos de entrada y se definan las exportaciones.

| ID | Duda | Propuesta por defecto |
|---|---|---|
| D-12 | ¿Detectar **duplicados** entre archivos? ¿Con qué llave? | Solo advertir |
| D-13 | Celda **no convertible**: ¿vaciar, conservar texto o rechazar la fila? | Vaciar y registrar en "Errores" |
| D-14 | Separador decimal y de miles | Punto decimal, coma de miles |
| D-15 | Encabezados, hojas, celdas combinadas, filas de totales | Detección automática con confirmación |
| D-16 | Columnas de fecha/hora | Tipo propio, nunca número genérico |
| D-17 | ¿Perfiles de reglas distintos por fuente? | Perfiles por fuente |
| D-18 | ¿Quién modifica las reglas? ¿Se firman? | Firmadas por el admin |
| D-20 | Volumen (archivos por lote, filas por archivo) | 20 × 100 mil filas |
| D-21 | ¿Fórmulas: valor o fórmula? | Valor calculado |
| D-22 | ¿Formato o plantilla obligatoria del Excel final? | Orden según el perfil, formato simple |

---

## 3. Riesgos de operación

> Los riesgos de datos (R-04, R-08…R-10, R-16) se revisan junto con los Excel de ejemplo. R-17…R-21 son **nuevos** y salen de las respuestas.

Probabilidad (P) e Impacto (I): **A**lta · **M**edia · **B**aja.

| ID | Riesgo | P | I | Mitigación |
|---|---|---|---|---|
| R-01 | Alguien borra o reemplaza los archivos de log. Con una cuenta de Windows compartida y sin instalación **no hay permisos NTFS que lo impidan** | M | A | Cadena de hashes + secuencia para **detectarlo**; logs en SharePoint, cuya papelera e historial de versiones permiten recuperarlos [D-24] |
| R-02 | Se olvida la contraseña de todos los admin y los logs quedan ilegibles | B | A | Al menos 2 admins + clave de recuperación [D-27] |
| R-03 | Se copia el archivo de usuarios y se intenta adivinar las contraseñas sin conexión (fuerza bruta) | M | A | Contraseñas con hash PBKDF2-SHA256 de alto costo (≥600 mil iteraciones), sal única por usuario y longitud mínima [D-26]. En la aplicación no hay bloqueo: los intentos repetidos quedan en la auditoría |
| R-04 | Conversión numérica errónea silenciosa | A | A | *Se revisa con los ejemplos* |
| R-05 | Reloj de la PC incorrecto o manipulado | M | M | UTC + zona horaria; detección de saltos hacia atrás. **Implementado (2026-11-23):** al iniciar sesión, un atraso de más de 5 minutos respecto de la última hora vista se registra como `RelojAtrasado` (no bloquea) |
| R-06 | ~~Cuentas de Windows compartidas~~ | — | — | **Resuelto** con el login propio de la app (D-19) |
| R-07 | Archivo abierto en Excel o **aún sincronizando** en OneDrive (solo en la nube, no descargado) | A | M | Detectar el bloqueo o los archivos "solo en línea" y avisar con un mensaje claro |
| R-11 | Datos personales en los logs | B | A | Reducido por D-08: solo metadatos del proceso, sin contenido de celdas |
| R-13 | Versiones distintas del `.exe` en diferentes PCs (desde CA-01) | M | M | Distribuir el mismo `.exe` a todas las máquinas autorizadas; la versión aparece en la barra de estado |
| R-14 | Política corporativa bloquea el `.exe` portable | M | A | Se asume que se puede ejecutar (D-29); se valida antes de la entrega. Firma de código si TI la ofrece |
| R-15 | Cierre forzado a mitad del proceso | B | M | Escritura atómica de la salida; `flush` del log por evento |
| R-17 | **Conflicto de sincronización de OneDrive**: el log o el archivo de usuarios se modifican mientras OneDrive aún sube una versión anterior, o alguien los edita desde la web | B | A | Con una sola máquina y **una sola instancia de la app** (se impide abrirla dos veces) no hay escrituras concurrentes. Antes de guardar se verifica la versión; si OneDrive genera una copia en conflicto, la app la detecta y avisa al admin. **Implementado (2026-11-23):** aviso en el Inicio del Administrador |
| R-18 | **Alteración del archivo de usuarios** (por ejemplo, alguien se agrega como admin) | B | A | El archivo va **firmado digitalmente**; la app rechaza un archivo con firma inválida (ver plan §6.3) || R-19 | Un operador ve la contraseña de otro (post-it, contraseña compartida): se pierde la trazabilidad por persona | M | M | Política operativa; cambio de contraseña desde la app; el log registra la máquina |
| R-20 | Varias PCs escriben el mismo log (desde CA-01) | — | — | **Resuelto**: cada máquina escribe su propio log e índice |
| R-21 | El ejecutable se **copia a otra PC** que también tiene acceso al SharePoint | M | M | La app verifica la **lista de máquinas autorizadas** del archivo de usuarios firmado; en otra PC solo un Administrador puede entrar, para agregarla. El intento queda en el log como `MaquinaNoAutorizada` |
| R-22 | **Punto único de falla**: la única máquina se descompone, se formatea o se reemplaza | M | M | El `.exe`, el `config.json` y las reglas se respaldan en SharePoint; usuarios y log ya viven allí. El admin autoriza la máquina nueva [D-33] |
| R-23 | El **archivo de log único crece** y OneDrive tarda en sincronizarlo | B | B | Cada proceso agrega solo unos cientos de bytes (sin contenido de celdas). La depuración de 6 meses mantiene el tamaño acotado |

---

## 3b. Cambios de alcance

Propuestas de cambio de alcance y su estado. **CA-01** y **CA-02** se implementaron el 2026-11-29 (se conserva el análisis original); **CA-03** sigue en espera.

### CA-01 · Varias máquinas con la misma carpeta de SharePoint (2026-11-23) — ✔ Implementado

**Pregunta:** ¿pueden usar la aplicación varias PCs de la misma red, todas apuntando a la misma carpeta de SharePoint con los usuarios?

**Antes de implementarlo:** no. D-32 definía una sola máquina autorizada; en otra PC solo un Administrador puede entrar, y únicamente para reautorizarla.

**Decisión (2026-11-23):** se documenta como cambio de alcance; se mantiene una sola máquina.

**Implementado (2026-11-29)** a pedido del solicitante: `usuarios.sec` guarda una **lista de máquinas autorizadas**; un Administrador que entra desde una máquina nueva la **agrega** (las demás siguen autorizadas) y desde Usuarios puede **quitar** una (no la propia ni la última). La bitácora y el índice de turnos se escriben **un archivo por máquina** (`auditoria_<MÁQUINA>.alog`, `turnos-procesados_<MÁQUINA>.jsonl`) y se leen todos juntos; los archivos únicos anteriores se siguen leyendo. Eventos nuevos: `MaquinaAutorizada`, `MaquinaRetirada`. Siguen los límites de OneDrive descritos arriba; el bloqueo `.lock` entre administradores sigue pendiente.

Análisis original. Se implementó todo, salvo el bloqueo `.lock`, que sigue pendiente (docs/05 §10):

| Pieza | Problema con varias máquinas | Cambio necesario |
|---|---|---|
| Máquina autorizada | `usuarios.sec` guarda una sola máquina | Lista de máquinas autorizadas administrada por el Administrador (agregar o quitar), con evento en la auditoría |
| Log de auditoría | Todas escribirían el mismo `auditoria.alog`. OneDrive no mezcla líneas: crea copias en conflicto y se rompe la cadena | Un log por máquina (`auditoria-<PC>.alog`), cada uno con su cadena; la pantalla de Auditoría los junta y ordena por fecha. Migrar el log actual sin perder su cadena |
| Índice de turnos | Mismo problema: un solo archivo al que todas agregan | Un índice por máquina, leídos juntos al revisar repeticiones |
| Cambios de usuarios | Dos administradores editando a la vez en equipos distintos; OneDrive tarda en sincronizar | Bloqueo `.lock` (hoy pendiente) y aviso de cambios sin sincronizar |

Ya funciona igual en varias máquinas: usuarios y niveles compartidos, y el estado local de cada equipo (huella anclada, intentos, hora vista, preferencias, log técnico, instancia única).

Límites que no se eliminan: OneDrive tarda de segundos a minutos en llevar un cambio a otra PC; y si dos personas procesan el mismo turno casi a la vez, el aviso de repetición puede no llegar a tiempo (queda en la auditoría, pero no se impide).

Esfuerzo estimado: mediano. Lo más delicado es el log por máquina. Implica revisar D-32, R-13, R-20 y R-21.

### CA-02 · Qué turnos puede procesar cada nivel (2026-11-23) — ✔ Implementado

**Pedido:** que Administradores y Auditores puedan procesar registros fuera de turno, y que el usuario del turno 3 del domingo pueda procesar los tres turnos del domingo.

**Antes de implementarlo:** no había restricción por turno. Cualquier nivel procesa cualquier turno que ya haya terminado; la app no sabe qué usuario trabaja qué día ni qué turno.

**Decisión (2026-11-23):** queda como propuesta futura; faltan definir casos de uso.

**Implementado (2026-11-29)**, con estas definiciones del solicitante: Operador solo el turno recién terminado; Auditor y Administrador cualquier turno ya terminado; el domingo en la noche (T3 del domingo) cualquier nivel procesa del sábado 23:00 al domingo 22:59, en tres archivos o en **uno solo con una sola salida**. Sin sesión paralela de supervisión: el Operador cierra la sesión y entra el Auditor o el Administrador. Nuevo **Calendario de turnos** (verde/rojo por día) para Auditor y Administrador; desde el 2026-12-02 lo ven todos los niveles. Detalle en [docs/03 §8.8](03-proceso-viajes.md).

Propuesta analizada (recomendada: A + C). Se implementó A + C, con el bloque del domingo de sábado 23:00 a domingo 22:59:

| Punto | Opción | Regla |
|---|---|---|
| Base | — | El Operador solo procesa el turno que acaba de terminar (el inmediato anterior a la hora en que procesa) |
| Fuera de turno (Administrador y Auditor) | **A** | Cualquier turno ya terminado, aunque no sea el inmediato anterior |
| | B | Además, reportes cuyo periodo no es un turno (por ejemplo, el mensual) o turnos que aún no terminan |
| Domingo, turno 3 | **C** | Quien procesa durante el T3 del domingo (dom 23:00 – lun 06:59) puede procesar también T1 y T2 del domingo; el T3 lo procesa el turno del lunes, porque termina a las 06:59:59 |
| | D | Además, una ventana de gracia el lunes de 07:00 a 07:59 para que el usuario del T3 procese su propio turno |

Resuelto al implementarlo: el bloque del domingo se deduce de la hora en que se procesa (no se asigna por usuario), y el Calendario de turnos muestra qué turnos faltan.

### CA-03 · Bitácora e inicio de sesión en SQL (2026-11-23) — En espera

**Contexto:** la empresa se interesa en el programa y podría extender su uso, integrando la auditoría (bitácora) y el inicio de sesión con SQL. Esto revisa D-09 ("sin SQL"), D-23 y D-24.

**Decisión (2026-11-23):** a futuro; faltan definir los casos de uso nuevos.

El diseño ya lo permite sin rehacer la lógica: usuarios, auditoría, índice de turnos y lectura de la auditoría son **puertos** de la capa de Aplicación (`IRepositorioUsuarios`, `IRegistroAuditoria`, `ILectorAuditoria`, `IIndiceTurnos`). Pasar a SQL es escribir implementaciones nuevas en Infraestructura y elegirlas en la UI; las reglas y las pantallas no cambian.

Por definir cuando se retome: motor y quién lo administra; si el login usa cuentas propias o las de la empresa (Active Directory / Entra ID); qué pasa sin conexión a la base (hoy hay cola local); cómo se conserva la integridad de la bitácora en SQL (cadena de hashes, permisos de solo inserción); migración de `usuarios.sec` y de `auditoria.alog` existentes. Con SQL también se resolverían de forma natural CA-01 (varias máquinas) y el bloqueo entre administradores.

---

## 4. Plantilla para especificar reglas (para cuando envíes los ejemplos)

```
Columna: <nombre como aparece en el Excel>
Otros nombres posibles: <alias, si los hay>
¿Obligatoria?: sí / no
Tipo final: entero / decimal / fecha / texto
Casos:
  Entrada            → Salida esperada
  "125"              → 125
  "km 45.5"          → 45.5
  "N/A"              → (vacío)
  "dos"              → ¿error? ¿vacío?
Si no se puede convertir: vaciar / conservar texto / rechazar fila
Notas:
```

---

## 5. Registro de decisiones

| Fecha | ID | Decisión |
|---|---|---|
| 2026-11-22 | D-01, D-06 | Ejecutable portable autocontenido, sin instalación |
| 2026-11-22 | D-02 | WPF con MVVM (reemplaza MVC) |
| 2026-11-22 | D-03 | `.xlsx` principal, `.csv` ocasional |
| 2026-11-22 | D-04 | Código en español |
| 2026-11-22 | D-05 | SharePoint vía OneDrive, solo con diálogos de archivo y carpeta |
| 2026-11-22 | D-07 | Solo nombre de máquina |
| 2026-11-22 | D-08 | Auditoría a nivel de proceso |
| 2026-11-22 | D-09, D-19 | Login propio con usuarios, contraseñas y niveles en un archivo cifrado; módulo de admin |
| 2026-11-22 | D-10 | Sin edición manual |
| 2026-11-22 | D-11 | Retención de 6 meses, lectura solo admin |
| 2026-11-22 | D-23 | Archivo de usuarios central en SharePoint |
| 2026-11-22 | D-24 | Un solo log en SharePoint |
| 2026-11-22 | D-27 | Clave de recuperación impresa |
| 2026-11-22 | D-29 | Se asume que el `.exe` portable se puede ejecutar; se valida después |
| 2026-11-22 | D-32 | El ejecutable opera en una sola máquina autorizada (reemplazada por CA-01 el 2026-11-29) |
| 2026-11-23 | CA-01 | Varias máquinas con la misma carpeta de SharePoint: documentado como cambio de alcance; por ahora se mantiene una sola máquina |
| 2026-11-23 | CA-02 | Turnos que puede procesar cada nivel (fuera de turno, domingo T3): propuesta futura, sin implementar |
| 2026-11-23 | CA-03 | Bitácora e inicio de sesión en SQL: posible extensión futura; faltan casos de uso |
| 2026-11-29 | CA-01 | Implementado: varias máquinas autorizadas con la misma carpeta; bitácora e índice por máquina |
| 2026-11-29 | CA-02 | Implementado: Operador solo el turno recién terminado; Auditor/Administrador cualquier turno terminado; domingo en la noche el bloque del fin de semana en uno o tres archivos; Calendario de turnos |

## Cambio de nombre a CeMSe Reportes de Flota (2026-11-29)

El primer `CeMSe.ReportesFlota.exe` que abre `usuarios.sec` lo convierte al formato nuevo. Desde ese momento las máquinas que sigan con `IncidentesTrafico.exe` muestran "formato desconocido" y no pueden entrar. **Se debe reemplazar el exe en todas las máquinas el mismo día.** `config.json` no cambia (no contiene el nombre de la aplicación).

La lectura del formato y de las carpetas anteriores es **temporal**: se elimina cuando todas las máquinas hayan abierto el exe nuevo (docs/05 §10). Antes de cada implementación grande se pregunta si ya se puede quitar.
