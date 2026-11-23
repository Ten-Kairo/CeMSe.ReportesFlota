# Dudas abiertas y riesgos de operación — IncidentesTrafico

> Estado: **v0.3** (2026-11-22). Incluye las respuestas a D-01…D-11, D-19, D-23, D-24, D-27, D-29 y D-32.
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
| R-13 | ~~Versiones distintas del `.exe` en diferentes PCs~~ | — | — | **Resuelto** por D-32: una sola máquina |
| R-14 | Política corporativa bloquea el `.exe` portable | M | A | Se asume que se puede ejecutar (D-29); se valida antes de la entrega. Firma de código si TI la ofrece |
| R-15 | Cierre forzado a mitad del proceso | B | M | Escritura atómica de la salida; `flush` del log por evento |
| R-17 | **Conflicto de sincronización de OneDrive**: el log o el archivo de usuarios se modifican mientras OneDrive aún sube una versión anterior, o alguien los edita desde la web | B | A | Con una sola máquina y **una sola instancia de la app** (se impide abrirla dos veces) no hay escrituras concurrentes. Antes de guardar se verifica la versión; si OneDrive genera una copia en conflicto, la app la detecta y avisa al admin. **Implementado (2026-11-23):** aviso en el Inicio del Administrador |
| R-18 | **Alteración del archivo de usuarios** (por ejemplo, alguien se agrega como admin) | B | A | El archivo va **firmado digitalmente**; la app rechaza un archivo con firma inválida (ver plan §6.3) || R-19 | Un operador ve la contraseña de otro (post-it, contraseña compartida): se pierde la trazabilidad por persona | M | M | Política operativa; cambio de contraseña desde la app; el log registra la máquina |
| R-20 | ~~Varias PCs escriben el mismo log~~ | — | — | **Resuelto** por D-32: una sola máquina |
| R-21 | El ejecutable se **copia a otra PC** que también tiene acceso al SharePoint | M | M | La app verifica la **máquina autorizada** del archivo de usuarios firmado y se niega a operar en otra. El intento queda en el log como `MaquinaNoAutorizada` |
| R-22 | **Punto único de falla**: la única máquina se descompone, se formatea o se reemplaza | M | M | El `.exe`, el `config.json` y las reglas se respaldan en SharePoint; usuarios y log ya viven allí. El admin autoriza la máquina nueva [D-33] |
| R-23 | El **archivo de log único crece** y OneDrive tarda en sincronizarlo | B | B | Cada proceso agrega solo unos cientos de bytes (sin contenido de celdas). La depuración de 6 meses mantiene el tamaño acotado |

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
| 2026-11-22 | D-32 | El ejecutable opera en una sola máquina autorizada |
