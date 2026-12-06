# Proceso "Viajes": análisis de entrada y salida

> Estado: **v0.4** (2026-11-22). Procesamiento por turno separado (§8); encabezados de salida con los nombres originales (V-07). Análisis de los archivos en `Ejemplos/Viajes/`:
> - Entrada: `Nacional_Viajes _Grupo__2026-10-14_07-05.xlsx`
> - Salida esperada: `Salida Viajes.xlsx`
>
> El cruce fue fila por fila: **las 1,641 filas de la salida coinciden con las 1,641 filas de detalle de la entrada** al aplicar las reglas de la §3. No sobra ni falta ninguna.

---

## 1. Archivo de entrada

Es un reporte exportado de un sistema de rastreo. Tiene 3 hojas:

| Hoja | Contenido | ¿Se usa? |
|---|---|---|
| `Content` | Portada (título del informe) | No |
| `Estadísticas` | Metadatos: Informe = `Viajes (Grupo)`, Grupo = `Nacional`, Comienzo del intervalo = `13/10/2026 23:00:00`, Fin = `14/10/2026 06:59:59` | Solo para validar y para la trazabilidad |
| `Viajes` | Datos (A1:H1805) | **Sí** |

### Hoja `Viajes`

| Col | Encabezado | Tipo real en la celda | Ejemplo |
|---|---|---|---|
| A | `№` | **Texto** | `2` (fila resumen), `2.1`, `2.2` (filas de detalle) |
| B | `Agrupación` | Texto | `3179 MEX`, `3563 MEX NP300 CONAGRA LG10587` |
| C | `Inicio movimiento` | **Texto** con formato de fecha | `13/10/2026 23:00:56` |
| D | `Ubicación inicial` | Texto | `1030 LECHERIA 1` |
| E | `Fin movimiento` | **Texto** con formato de fecha | `13/10/2026 23:41:10` |
| F | `Ubicación final` | Texto | `7 ELEVEN BOSQUE DE MINAS` |
| G | `Duración` | **Texto** | `0:40:14` |
| H | `Kilometraje` | Número (formato `0.00" km"`) | `26.91607` |

Estructura de filas:
- **Fila resumen por unidad** (`№` entero: `1`, `2`, …): 161 filas. Totalizan los viajes de la unidad. **No van a la salida.**
- **Filas de detalle** (`№` con punto: `1.1`, `2.1`, `2.2`, …): 1,641 filas. Un viaje cada una. **Son las que van a la salida.**
- **Fila `Total`** al final (`-----`, `Total`, …, `353:22:06`, `11916.94`): **no va a la salida.**

---

## 2. Archivo de salida esperado

Hoja única `Hoja1` con 7 columnas:

| Col | Encabezado en el ejemplo | **Encabezado que usará la app** | Tipo | Formato |
|---|---|---|---|---|
| A | `Unidad` | **`Agrupación`** | Número entero | General |
| B | `Fecha Hora inicio` | **`Inicio movimiento`** | Fecha/hora de Excel | `m/d/yyyy h:mm` (id 22) |
| C | `Ubicación Inicio` | **`Ubicación inicial`** | Texto | General |
| D | `Fecha Hora final` | **`Fin movimiento`** | Fecha/hora de Excel | `m/d/yyyy h:mm` (id 22) |
| E | `Ubicación final` | **`Ubicación final`** | Texto | General |
| F | `Duración viaje` | **`Duración`** | Tiempo de Excel (fracción de día) | `h:mm:ss` (id 21) |
| G | `Distancia recorrida (km)` | **`Kilometraje`** | Número con 2 decimales | General |

Los encabezados del ejemplo de salida eran solo ilustrativos. **La salida conserva los nombres originales de la entrada**, con el formato y los tipos de la salida.

---

## 3. Reglas deducidas (entrada → salida)

| # | Regla | Ejemplo | Verificación |
|---|---|---|---|
| V-01 | **Solo filas de detalle**: se conservan las filas cuyo `№` tiene forma `n.m`. Se descartan las filas resumen (`n`) y la fila `Total` | `2` ✖ · `2.1` ✔ · `-----` ✖ | 1,641 de 1,641 |
| V-02 | `Agrupación` = su número inicial (la unidad), como **entero**. El resto del texto se descarta | `3563 MEX NP300 CONAGRA LG10587` → `3563` | 1,641 de 1,641 |
| V-03 | **Fechas**: texto `dd/MM/yyyy HH:mm:ss` → fecha/hora de Excel, **redondeada al minuto más cercano** (los 30 s redondean hacia arriba) | `13/10/2026 23:00:56` → `13/10/2026 23:01`; `23:00:30` → `23:01` | 1,641 de 1,641 (incluye 45 casos con :30) |
| V-04 | **Duración**: texto `H:mm:ss` → tiempo de Excel **exacto al segundo**. Se toma del reporte, **no** se recalcula como fin − inicio | `0:40:14` → `0:40:14` | 1,641 de 1,641 |
| V-05 | **Kilometraje**: se **redondea el valor** (no solo el formato) a 2 decimales | `26.91607` → `26.92` | 1,641 de 1,641 |
| V-06 | **Ubicaciones**: se copian sin cambios, salvo el carácter de reemplazo `�` (U+FFFD), que pasa a `?` | `739 RUBEN DAR�O` → `739 RUBEN DAR?O` | 1,641 de 1,641 (132 caracteres) |
| V-07 | **Encabezados**: se conservan los **nombres originales** de la entrada, en el mismo orden (sin `№`). La columna `Agrupación` lleva ahora solo el número de unidad | `Agrupación`, `Inicio movimiento`, …, `Kilometraje` | Definido por el usuario |
| V-08 | Las hojas `Content` y `Estadísticas` y la columna `№` no pasan a la salida | — | — |

Observaciones técnicas:
- V-03 y V-04 son el caso típico del requisito original: **datos que parecen números o fechas pero vienen como texto** y deben quedar con su tipo real.
- El `�` de V-06 **ya viene así desde el sistema de origen**: la letra original (`Í`, `Ñ`, etc.) se perdió antes de llegar al Excel. Ni la salida esperada ni la app pueden recuperarla con certeza.
- V-05 en C#: `Math.Round(valor, 2, MidpointRounding.AwayFromZero)`, igual que `REDONDEAR` de Excel.
- V-03 **no** lleva el ajuste de fin de turno de Incidencias (decisión del 2026-11-22). Un viaje que termina entre las 06:59:30 y las 06:59:59 se redondea a las 07:00, como hoy.

---

## 4. Diferencias que parecen del proceso manual

Estas diferencias no parecen reglas. Propongo **no replicarlas**, salvo que indiques lo contrario:

| # | Observación | Propuesta |
|---|---|---|
| O-01 | **El orden de las filas está revuelto por bloques.** La salida empieza en el viaje `7.3`, recorre hasta `161.4`, luego vuelve a `1.1`…`7.2`, después `25.6`…, y así sucesivamente. Hay 175 bloques para 161 unidades, y algunas unidades quedan partidas (por ejemplo, la 3465 aparece en dos lugares). Parece resultado de copiar y pegar por partes | Mantener el **orden de la entrada**: por unidad y, dentro de cada una, en orden cronológico |
| O-02 | La hoja de salida tiene **223,625 filas vacías con formato** después de los datos (rango usado A1:G225267). Por eso pesa 2.6 MB contra 170 KB de la entrada | Escribir solo las filas con datos |

---

## 5. Dudas del proceso Viajes

| ID | Duda | Propuesta por defecto | Respuesta |
|---|---|---|---|
| V-D01 | ¿Confirmas el orden propuesto en O-01 (unidad y luego cronológico)? ¿O prefieres ordenar por número de unidad, o por fecha de inicio global? | Orden de la entrada | |
| V-D02 | `�` → `?` (V-06): ¿se mantiene así, o prefieres conservar `�`, o intentar corregir con un diccionario de nombres conocidos (por ejemplo `DAR?O` → `DARÍO`)? | Replicar `?` | |
| V-D03 | ~~¿Los intervalos pueden traslaparse?~~ **Respondida**: son 3 turnos de 8 horas que se procesan **por separado**, cada uno durante el turno siguiente. Ver §8 | — | ✔ |
| V-D04 | ~~¿Los viajes partidos en el cambio de turno se unen?~~ **Respondida**: los turnos se mantienen separados, así que los viajes se dejan partidos tal como vienen. Ver §8.4 | — | ✔ |
| V-D05 | ¿Se agregan **columnas de trazabilidad** a la salida (archivo de origen, grupo, intervalo)? El plan las proponía, pero la salida esperada no las trae | Agregar `ArchivoOrigen` al final, y las hojas Cambios/Errores/Resumen aparte | |
| V-D06 | ¿Hay otros **grupos** además de `Nacional`, con la misma estructura? | Misma estructura; el grupo se lee de la hoja `Estadísticas` | |
| V-D07 | Si una `Agrupación` **no empieza con número**, o una fecha o duración no se puede interpretar, ¿qué se hace? En este ejemplo no ocurre | Excluir la fila y registrarla en la hoja "Errores" | |
| V-D08 | Formato de fecha en la salida: `m/d/yyyy h:mm` se muestra según la configuración regional de Windows. ¿Lo quieres fijo como `dd/mm/yyyy hh:mm`? | Fijo `dd/mm/yyyy hh:mm` | |
| V-D09 | Formato de duración `h:mm:ss`: si un viaje dura **24 h o más**, Excel lo muestra mal (vuelve a 0). En el ejemplo el máximo es 2:56:58 | Usar `[h]:mm:ss`, que se ve igual y soporta más de 24 h | |
| V-D10 | ¿El nombre de la hoja (`Hoja1`) y el nombre del archivo de salida son obligatorios? | Hoja `Viajes` | ✔ Archivo **`.xlsx`** con nombre `Viajes T<turno> <fecha y hora>`, por ejemplo `Viajes T3 2026-10-13 2300.xlsx` (§8.5). El nombre de la hoja sigue con la propuesta por defecto |
| V-D11 | ¿El **nombre del archivo** de entrada (`Nacional_Viajes _Grupo__2026-10-14_07-05`) sigue siempre ese patrón? Serviría para validar que es un reporte de Viajes | Validar por estructura (hojas + encabezados), no por nombre | |

---

## 6. Perfil de reglas propuesto (borrador)

```json
{
  "perfil": "Viajes",
  "versionReglas": "0.1.0",
  "entrada": {
    "hoja": "Viajes",
    "filaEncabezados": 1,
    "filtroFilas": { "columna": "№", "patron": "^\\d+\\.\\d+$" },
    "hojaMetadatos": { "nombre": "Estadísticas", "campos": ["Grupo", "Comienzo del intervalo", "Fin del intervalo"] }
  },
  "salida": { "hoja": "Viajes" },
  "columnas": [
    { "origen": "Agrupación",        "tipo": "Entero",    "estrategia": "ExtraerNumeroInicial" },
    { "origen": "Inicio movimiento", "tipo": "FechaHora", "estrategia": "TextoAFechaHora", "formatoEntrada": "dd/MM/yyyy HH:mm:ss", "redondeo": "MinutoMasCercano", "formatoSalida": "dd/mm/yyyy hh:mm" },
    { "origen": "Ubicación inicial", "tipo": "Texto",     "estrategia": "ReemplazarCaracterInvalido", "reemplazo": "?" },
    { "origen": "Fin movimiento",    "tipo": "FechaHora", "estrategia": "TextoAFechaHora", "formatoEntrada": "dd/MM/yyyy HH:mm:ss", "redondeo": "MinutoMasCercano", "formatoSalida": "dd/mm/yyyy hh:mm" },
    { "origen": "Ubicación final",   "tipo": "Texto",     "estrategia": "ReemplazarCaracterInvalido", "reemplazo": "?" },
    { "origen": "Duración",          "tipo": "Duracion",  "estrategia": "TextoADuracion", "formatoSalida": "[h]:mm:ss" },
    { "origen": "Kilometraje",       "tipo": "Decimal",   "estrategia": "Redondear", "decimales": 2 }
  ]
}
```

Con este análisis, el diseño del motor de reglas cambia en tres puntos:
1. Hace falta un **filtro de filas** por patrón, además de las reglas por columna.
2. Hacen falta tipos **FechaHora** y **Duración**, distintos del número genérico. Confirma D-16.
3. El campo `destino` es **opcional**: si no se indica, la columna conserva su nombre original, que es el caso de Viajes. Queda disponible por si otro proceso necesita renombrar.

## 7. Pruebas de aceptación

Los dos archivos de `Ejemplos/Viajes/` sirven como **prueba automática de referencia**: procesar la entrada debe dar exactamente las 1,641 filas de la salida, con los mismos valores. Las únicas diferencias admitidas son el orden (O-01), los formatos acordados en V-D08 y V-D09 y los encabezados, que serán los originales (V-07).

---

## 8. Procesamiento por turno

### 8.1 Operación

El reporte de Viajes se genera **tres veces al día**, uno por turno. **Cada turno se procesa por separado, durante el turno siguiente**, y produce **su propio archivo de salida** sanitizado, igual que el ejemplo. Los 3 turnos **no se unen**.

| Turno | Intervalo del reporte | Se procesa durante |
|---|---|---|
| 1 | 07:00:00 – 14:59:59 | Turno 2 (15:00 – 22:59) |
| 2 | 15:00:00 – 22:59:59 | Turno 3 (23:00 – 06:59) |
| 3 (noche) | 23:00:00 – 06:59:59 del día siguiente | Turno 1 del día siguiente (07:00 – 14:59) |

**Fecha operativa** (D-T01): es la fecha en que **empieza** el turno. El turno de noche del 13/10 23:00 al 14/10 06:59:59 es del **13/10**.

El ejemplo de `Ejemplos/Viajes/` es un **turno 3**: va de `13/10/2026 23:00:00` a `14/10/2026 06:59:59` y se generó el `14/10/2026 07:05`.

### 8.2 Flujo de una ejecución

```
 Reporte del turno (.xlsx)
   ▼
 [1] Identificar el turno con la hoja Estadísticas
 [2] Validar el archivo
 [3] Aplicar las reglas V-01…V-08
 [4] Controles de cuadre
 [5] Guardar la salida del turno (archivo propio)
 [6] Registrar el evento ProcesoEjecutado en la auditoría (con fecha operativa y turno)
```

**[1] Identificación.** El turno se toma de *Comienzo del intervalo* y *Fin del intervalo* de la hoja `Estadísticas`, no del nombre del archivo.

**[2] Validaciones:**

| Validación | Si falla |
|---|---|
| El intervalo coincide **exactamente** con uno de los 3 turnos | Bloquea: no es un reporte de turno válido |
| El turno **ya terminó** (la hora actual es posterior al fin del intervalo) | Bloquea: el reporte estaría incompleto |
| Hojas y encabezados esperados (`Viajes`, `Estadísticas`, 8 columnas) | Bloquea |
| El turno **no se procesó antes** (§8.3) | Advierte; continuar requiere confirmación, que queda auditada |
| Viajes con inicio o fin fuera del intervalo del reporte | Advierte y registra en "Errores" |

**[4] Controles de cuadre** (se guardan en el archivo de control y en el resumen de la auditoría):
- Filas de salida = filas de detalle del reporte.
- La suma del kilometraje de los viajes coincide con la fila `Total` del reporte. En el ejemplo, los viajes suman 11,916.94 km, igual que el `Total`.
- Todas las fechas, duraciones y números quedan con su tipo real.

### 8.3 Evitar procesar dos veces el mismo turno

La app operativa **no puede leer** el log de auditoría, porque está cifrado y solo el admin lo abre. Por eso se lleva un **índice de turnos procesados** aparte, en la misma carpeta de SharePoint, que guarda solo metadatos: proceso (Viajes, Incidencias…), fecha operativa, turno, grupo, hash SHA-256 del reporte, usuario, fecha de proceso y archivo generado.

- Si el mismo turno, o un archivo con el mismo hash, ya aparece en el índice, se avisa antes de procesar.
- El índice es una ayuda operativa. **La evidencia formal sigue siendo la auditoría**: si alguien altera el índice, el log de auditoría conserva el registro real.
- **Implementado (2026-11-23):** archivo `turnos-procesados.jsonl` junto a `usuarios.sec`, común a todos los procesos. Si hay coincidencia, la app muestra quién procesó el turno, cuándo y qué archivo generó, y pide confirmar. Si se confirma, la auditoría marca el turno como `Repetido`. Si el índice no está disponible (por ejemplo, OneDrive sin conexión), el turno se procesa igual y solo se avisa que no quedó anotado. El mismo mecanismo aplica a Incidencias, con la huella de Lertek y Gorila juntos.

### 8.4 Viajes partidos en el cambio de turno (V-D04)

Un viaje que cruza el cambio de turno aparece en dos reportes. Como los turnos se mantienen separados, **se dejan partidos tal como vienen**, igual que hoy.

### 8.5 Archivo de salida

- Mismo contenido, tipos y formato que `Salida Viajes.xlsx`, con las reglas de la §3, pero con los **encabezados originales de la entrada** (V-07). Sin filas vacías (O-02).
- Las hojas de control (Cambios, Errores, Resumen y cuadre) van en un **archivo aparte**, para que la salida conserve exactamente la estructura actual.
- Nombre: `Viajes T<turno> <yyyy-MM-dd HHmm del inicio del turno>.xlsx`, por ejemplo `Viajes T3 2026-10-13 2300.xlsx` para el turno de noche del 13/10. Sigue la convención general del [plan de diseño](01-plan-diseno.md).
- El reporte del domingo completo (§8.8) genera **una sola salida**: `Viajes T3-T2 <yyyy-MM-dd> 2300.xlsx`, con la fecha del sábado; por ejemplo `Viajes T3-T2 2026-11-28 2300.xlsx`.

### 8.8 Quién procesa cada turno y el domingo completo (CA-02, 2026-11-29)

| Nivel | Qué puede procesar |
|---|---|
| Operador | Solo el turno **recién terminado**: el inmediato anterior a la hora en que procesa. Por ejemplo, a las 15:30 solo el T1 de ese día |
| Auditor y Administrador | **Cualquier turno ya terminado**, en especial los que se quedaron sin procesar (los muestra el Calendario de turnos) |
| Cualquier nivel, **domingo en la noche** | Durante el T3 del domingo (domingo 23:00 a lunes 06:59): el T3 del sábado, el T1 y el T2 del domingo, porque esos turnos no tienen personal. Se pueden procesar **uno por uno** (tres archivos) o con **un solo reporte** del sábado 23:00:00 al domingo 22:59:59 |

- El reporte de un solo archivo del domingo da una sola salida y deja anotados los tres turnos en el índice (§8.3), así el calendario los marca como hechos. El cuadre contra la fila `Total` se hace sobre el día completo.
- El T3 del domingo termina el lunes a las 06:59:59; lo procesa normalmente el turno del lunes a las 07:00.
- Fuera de la noche del domingo, un Operador no puede procesar el reporte de un solo archivo; un Auditor o un Administrador sí, como cualquier periodo ya terminado.
- El **Calendario de turnos** (todos los niveles desde el 2026-12-02; antes, solo Auditor y Administrador), compacto como el de la barra de tareas de Windows 11, muestra cada día como un cuadro con tres secciones, una por **turno de trabajo** (T1, T2, T3). Cada turno ejecuta los datos del turno anterior: el T1 (07:00) ejecuta los de 23:00 a 06:59, el T2 los del T1 y el T3 los del T2; el domingo, el T3 ejecuta el bloque del fin de semana (sábado T3, domingo T1 y T2). Semáforo (2026-12-05): **verde**, el turno ya ejecutó sus datos; **rojo**, el turno terminó sin ejecutarlos (los procesa un Auditor o Administrador); **amarillo**, es el turno actual y todavía no ejecuta; **gris**, el turno todavía no empieza (el domingo, también el T1 y el T2, cuyos datos esperan al T3); sin color si sus datos son anteriores al primer turno procesado. Ejemplo: el 5 a las 20:00, con el T3 del 4 ya procesado, el T1 está en verde, el T2 en amarillo y el T3 en gris. A un lado lleva una leyenda que explica los colores. Al elegir un día se ve qué datos ejecuta cada turno, quién los procesó, cuándo y con qué archivo. Se arma con el índice de turnos procesados; la evidencia formal sigue siendo la auditoría.
- No hay una sesión paralela de supervisión: para revisar o procesar turnos anteriores, el Operador cierra la sesión (o el programa) y entra el Auditor o el Administrador.

### 8.6 Relación con los archivos unificados

Los **archivos unificados** pertenecen a **otros procesos**, como infracciones o incidencias durante el viaje, y no a Viajes. Se diseñarán cuando lleguen sus ejemplos.

Para esos procesos, el diseño ya prevé:
- Validar que el **juego de turnos** esté completo, sea contiguo y del mismo día operativo.
- Respetar los **requisitos de Power BI**: encabezados fijos, sin filas vacías ni totales, tipos reales, datos en una Tabla de Excel con nombre fijo y hojas de control fuera del archivo de datos.

### 8.7 Dudas del procesamiento por turno

| ID | Duda | Propuesta por defecto | Respuesta |
|---|---|---|---|
| D-T01 | **Fecha operativa** del turno 3: ¿es el día en que empieza (13/10) o en que termina (14/10)? | — | ✔ **El día en que empieza.** Es el "turno de noche": `Viajes T3 2026-10-13 2300.xlsx` |
| D-T02 | ¿Se procesa **un turno por ejecución**, o se permite cargar varios atrasados a la vez (cada uno con su propia salida)? | Se permiten varios; cada uno genera su archivo | |
| D-T03 | ¿Las salidas de Viajes alimentan Power BI **directamente**, o solo sirven de base para los procesos unificados? | Se escriben con los requisitos de Power BI (no altera el contenido) | |
| D-T04 | ¿Los procesos de infracciones e incidencias se **relacionan** con Viajes (por unidad y horario del viaje)? | — | ✔ Llegarán ejemplos con un formato similar a estos, y sus reglas se especificarán en su momento |
| D-T05 | ¿Los **turnos 1 y 2** tienen la misma estructura que el turno 3? | — | ✔ **Sí, confirmado.** Se asume la misma estructura; cuando haya archivos reales se agregan como pruebas |
