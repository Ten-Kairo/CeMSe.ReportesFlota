# Proceso: Salud de equipo

> Estado: **v1.0** (2026-11-29). **Integrado a la aplicación** (menú "Salud de equipo"). Reglas definidas con el solicitante; la prueba de aceptación con los reportes del 26/11/2026 (`Ejemplos/Salud de equipo/Origenes`) da los mismos conteos que el prototipo revisado (§6).

## 1. Objetivo

Unir el último reporte de los **GPS** y de las **cámaras** instalados en cada unidad, para ver cuándo reportó cada equipo por última vez, cuánto tiempo lleva sin reportar y si la unidad necesita revisión.

## 2. Entradas

| Archivo | Cómo se reconoce | Hoja | Columnas que se usan |
|---|---|---|---|
| GPS | Nombre que empieza con "Nacional … Ultima Posicion" | `Últimos datos de la unidad` (la hoja `Content` es la portada) | `Agrupación` (unidad, por ejemplo `4130 MEX CDC`), `Último mensaje` (`dd/mm/aaaa hh:mm:ss`, o `-----` si nunca reportó) |
| Utilización de flotilla (bodega) | Nombre "… Bodegas_MByL_Utilizacion_de_flotilla_…" | `Unidades sin movimiento` | `Numero vehiculo`, `Fecha de entrada a bodega` (`aaaa-mm-dd hh:mm:ss`). La hoja "Unidades fuera de base" no se lee |
| Cámaras | Nombre "La última información en línea…" | `La última información en línea` | `matrícula del vehículo` (por ejemplo `ICONN-4146`), `El último tiempo en línea` (`dd/mm/aaaa hh:mm:ss`), `Flota` (sucursal) |

Del GPS también se lee `Ubicación`, **solo para clasificar** dónde está la unidad (§6b); las direcciones y geocercas de clientes no se copian a la salida. **No se leen**: las coordenadas del GPS, la velocidad, el número de dispositivo de las cámaras y la duración sin conexión que trae el reporte (se recalcula contra la hora del proceso).

## 3. Unión

- **Llave: el número de unidad.** En el GPS es el número al inicio de `Agrupación`; en las cámaras, el número dentro de la matrícula, escrita de muchas formas (`ICONN-4146`, `ICONN 4249`, `ICONN - 4337`, `iconn_4681`, `ICON-…`). Se toma un número de 3 a 5 cifras que no sea parte de otro más largo.
- Una unidad que solo está en un archivo **se conserva**: le falta el otro equipo.
- Un renglón sin número de unidad (por ejemplo, un GPS nombrado con su IMEI, `860369055162505(404150)`) queda en su propio renglón, sin cruzar, y se lista aparte en el resumen para que se corrija en el origen (S-D04). Es un error de captura: en operación las unidades vienen con su nombre convencional.
- Muestra del 26/11/2026: 323 GPS y 302 cámaras → 338 renglones: 287 unidades en ambos, 35 solo GPS, 15 solo cámara y 1 GPS sin número de unidad.

## 4. Reglas

| ID | Regla |
|---|---|
| S-01 | **Tiempo sin reportar** = hora del proceso − último reporte, en formato `n días, n horas, n minutos` (sin segundos). Si el reporte es posterior a la hora del proceso, cuenta 0 |
| S-02 | **Estado de GPS** y **Estado de cámara**: hasta 3 días exactos → `Funcionando`; más de 3 y menos de 5 días → `Revisar equipo`; 5 días o más → `Sin funcionar`; sin datos (no aparece en el archivo, o `-----`) → `No instalado` |
| S-03 | **Estado general**: `Óptimo` solo si **los dos** equipos reportaron hace menos de 5 días (`Funcionando` o `Revisar equipo`). En cualquier otro caso, `Sujeto a revisión`, **incluso si a la unidad le falta uno de los equipos y el otro funciona bien** (confirmado el 2026-11-29) |
| S-04 | La hora del proceso es la hora en que se ejecuta, a minutos |

## 5. Salida

Archivo `Salud de equipo <yyyy-MM-dd HHmm de la hora del proceso>.xlsx`. Hoja **Salud de equipo** (tabla `tblSaludEquipo`), un renglón por unidad, ordenado por número de unidad; al final, los equipos sin número de unidad:

`Fecha del proceso` · `Fecha y hora del proceso` (fecha, hora y minutos) · `Unidad` · `Unidad en GPS` · `Unidad en cámara` · `Flotilla` · `Dirección` · `Región` · `Plaza` · `Último reporte GPS` · `Tiempo sin reportar GPS` · `Estado de GPS` · `Último reporte cámara` · `Tiempo sin reportar cámara` · `Estado de cámara` · `Estado general` · `Ubicación de la unidad` · `Bodega, taller o corralón` · `Entrada a bodega` · `Dias dentro de base`

Las dos primeras columnas repiten el mismo dato en todos los renglones, a propósito. Los estados llevan color (verde, amarillo, rojo, gris). Hoja **Resumen**: hora del proceso, unidades, cruce (ambos, solo GPS, solo cámara), conteos por estado y la lista de equipos sin número de unidad (S-D04).

Si ya existe una salida del mismo minuto, se pide marcar "Reemplazar". Cada ejecución queda en la auditoría como `SaludEquipoProcesado` (archivos de entrada, salida, unidades, óptimas y sujetas a revisión).

## 6. Prueba con distintas horas de proceso (muestra del 26/11/2026)

| Hora del proceso | GPS: Func. / Revisar / Sin func. / No inst. | Cámara: Func. / Revisar / Sin func. / No inst. | Óptimo / Sujeto |
|---|---|---|---|
| 26/11 16:49 (al generarse) | 292 / 0 / 30 / 16 | 234 / 5 / 63 / 36 | 232 / 106 |
| 30/11 04:44 (+3 días 12 h) | 0 / 292 / 30 / 16 | 0 / 231 / 71 / 36 | 224 / 114 |
| 01/12 22:44 (+5 días 6 h) | 0 / 0 / 322 / 16 | 0 / 0 / 302 / 36 | 0 / 338 |

## 6b. Unidades sin movimiento (integrado el 2026-11-29, salvo "Estado de vehículo")

Tercer reporte del mismo proceso: "Utilizacion de flotilla" de 8 semanas (`… Bodegas_MByL_Utilizacion_de_flotilla_….xlsx`), hoja **Unidades sin movimiento** (`Numero vehiculo`, `Fecha de entrada a bodega`, `Dias dentro de base`). Va en el mismo Excel de Salud de equipo. La pantalla de Salud de equipo pide los **tres** reportes (GPS, cámaras y utilización de flotilla). Con la muestra del 26/11: 219 unidades en bodega, 130 de ellas sin entrada en el reporte de bodega (más el GPS sin número de unidad).

| Tema | Estado |
|---|---|
| Qué es cada renglón | Una **estancia** (entrada + duración), no "la última entrada sin salir". Una unidad que entró y salió varias veces aparece varias veces (248 renglones, 136 unidades en la muestra) |
| Unidad dentro de base | ✔ (2026-11-29) La decide la **última posición del GPS**: columna `Ubicación` de "Últimos datos de la unidad" que empieza con **"MByL"**. En la muestra: 219 unidades |
| Ubicación de la unidad | ✔ (2026-11-29) Columna nueva a partir de `Ubicación` del GPS: geocerca que empieza con "MByL" → **En bodega**; ubicación que empieza con la palabra **"TALLER" en mayúsculas** (por ejemplo `TALLER LOS CABOS`, unidad 3382 CAB) → **En taller**; ubicación que empieza con **"Corralon"** (con o sin acento, en mayúsculas o minúsculas) → **En corralón**; cualquier otra (dirección, ruta o geocerca de cliente) → **En ruta** (2026-11-29); `-----` o vacía → **Sin ubicación**; unidad sin GPS → **Sin GPS**. Se mira solo el **inicio** del texto: la 3508 OBR está en una calle llamada "Talleres" y queda **En ruta**. Otra columna muestra el nombre de la geocerca solo si es bodega, taller o corralón. Las direcciones y las geocercas de clientes (que traen nombres de personas) **no** se copian a la salida |
| Días dentro de base | ✔ (2026-11-29) Solo para unidades **En bodega**: hora del proceso − **entrada a bodega más reciente** del reporte "Unidades sin movimiento" (aunque esa estancia ya se haya cerrado), formato `n d, n h, n m`, columna "Dias dentro de base". Si la unidad no tiene ninguna entrada en el reporte de bodega: "Sin entrada en el reporte de bodega" (130 de 219 en la muestra) |
| Unidades sin GPS ni cámara | Se desprecian |
| Hoja "Unidades fuera de base" | ✔ (2026-11-29) Se usa para saber **cuánto tiempo lleva fuera de base** una unidad (viaje largo, o detenida en un taller por falla mecánica o en un corralón por un siniestro). Columnas `Numero vehiculo`, `Salida de base`. Para toda unidad con GPS que **no** esté En bodega: hora del proceso − **salida de base más reciente**, columna "Días fuera de base". Si no tiene salida en el reporte (que cubre 8 semanas): **"Más de 8 semanas fuera de base"** |
| "Revisar equipo GPS" | ✔ Depende **solo del GPS**: el reporte de bodega sale de los datos del GPS y las cámaras suelen apagarse con el motor |
| Procesamiento | ✔ Los tres reportes se descargan y procesan **juntos, siempre**; la hora del proceso debe ser cercana a la del reporte de bodega |
| Columna y reglas de "Estado de vehículo" | ✔ (2026-11-29) Ver §6c |
| Bajas de unidades | **Fuera de alcance**: no hay lista de unidades en baja y los reportes no lo indican. Ver idea I-05 en §6d |
| Flotillas | ✔ Ver §8 (2026-11-29) |
| Última posición en geocerca "MByL …" como confirmación | ✔ Resuelta (2026-11-29): es la regla de "Unidad dentro de base" de esta misma tabla. La columna "Ubicación" del GPS solo se usa para clasificar; las direcciones y geocercas de clientes nunca se copian a la salida |

## 6c. Estado de vehículo (2026-11-29)

Una columna que resume la ubicación, el tiempo dentro o fuera de base y el GPS. Se evalúa en este orden:

| Estado de vehículo | Cuándo |
|---|---|
| Detenida en taller | Ubicación **En taller**; la columna "Bodega, taller o corralón" señala el taller de su última ubicación |
| Detenida en corralón | Ubicación **En corralón**; la misma columna señala el corralón |
| Revisar equipo GPS | El GPS está **Sin funcionar** o **No instalado** (regla de §6b, depende solo del GPS) |
| En bodega, ociosa | En bodega **más de 3 días** |
| En bodega | En bodega 3 días o menos, o sin entrada en el reporte de bodega |
| En viaje largo | En ruta y fuera de base **más de 2 días y hasta 5 días** |
| Más de 5 días fuera de base | En ruta y fuera de base **más de 5 días**, incluidas las que no tienen salida en el reporte ("Más de 8 semanas fuera de base") (2026-11-29) |
| En ruta | En ruta 2 días o menos |
| Sin ubicación | El GPS reporta sin ubicación |
| Sin GPS | La unidad solo tiene cámara |

"Posible baja" **no** se considera (ver §6b).

## 6d. Ideas para reportes futuros (2026-11-29, sin implementar)

Los resúmenes por flotilla y región se harán en **Power BI** a partir del archivo de salida; la integración con Power BI está fuera de alcance por ahora. Ideas que el archivo de salida ya permite o que se podrían agregar:

| ID | Idea |
|---|---|
| I-01 | Por flotilla, dirección, región y plaza: cuántas unidades hay en bodega, en ruta, en taller y en corralón, y cuántas en cada estado de vehículo |
| I-02 | Promedio y máximo de días fuera de base y dentro de base por flotilla; las 10 unidades que más tiempo llevan detenidas (taller, corralón, ociosas) |
| I-03 | **Contradicciones entre reportes**, como columna "Revisar" sin cambiar los estados: GPS "En bodega" con una salida de base más reciente que su última entrada; cámara que reporta y GPS que no (falla del GPS, no de la unidad) |
| I-04 | Mismo formato para todos los tiempos (`n días, n horas, n minutos`) y una columna con los **días como número** para filtrar y ordenar en Excel y Power BI |
| I-05 | **Inventario de unidades** mantenido en la aplicación igual que el catálogo de flotillas (pantalla, reemplazo desde Excel, auditoría), donde se indique qué unidades están en baja o en proceso de baja; con él se podrían excluir o marcar en el reporte |
| I-06 | Histórico: guardar cada salida con su hora para ver en Power BI la evolución de unidades ociosas, detenidas y equipos sin funcionar |

## 8. Catálogo de flotillas (2026-11-29)

- Lo que antes se llamaba "sucursal" es la **Flotilla**. Sale del **nombre del equipo en el GPS**: se quita el número de unidad y lo que vaya entre paréntesis, y se busca la **clave más larga** con que empieza el resto (`4130 MEX CDC` → MEX CDC; `4149 CIO TRACTO` → CIO; `4668 GDL CDC (404154)` → GDL CDC). La salida agrega **Flotilla, Dirección, Región y Plaza**. Una unidad solo con cámara no tiene flotilla.
- El catálogo **integrado al programa** es la hoja "Flotillas" del archivo `Flotillas.xlsx` del solicitante (25 claves). Con la muestra del 26/11, 322 de 323 equipos GPS encuentran su flotilla; el único que no es el nombrado con su IMEI.
- Se guarda en `flotillas.json`, junto a `usuarios.sec`. Se crea **al terminar la configuración inicial** y, si no existe al generar Salud de equipo, se vuelve a crear con el integrado y se avisa.
- Pantalla **Flotillas** (Auditor y Administrador): muestra el catálogo en una tabla y lo **reemplaza completo** desde un Excel con la hoja "Flotillas" (columnas Clave, Flotilla, Dirección, Región, Plaza), con vista previa validada (clave y nombre obligatorios, claves sin repetir) y confirmación. Queda en la auditoría como `FlotillasReemplazadas`.
- Observaciones del archivo recibido, integradas tal cual: la clave `CDV` dice "Mayoreo Victoria" (igual que `VIC`; ¿debería ser Ciudad Valles?), `TXR` dice "Tooreón", y `ESC` venía con un espacio al inicio (se limpia).

## 7. Decisiones

| ID | Duda | Propuesta |
|---|---|---|
| S-D01 | ¿Se procesa por turno como Viajes e Incidencias, o cuando se necesite? | ✔ Aceptada (2026-11-29): cuando se necesite; es una foto del momento, no un periodo. **Cambio (2026-12-05):** se exige una vez por día y cada ejecución se anota en el índice de turnos con su día, para el Calendario de turnos (ver "Horario y calendario") |
| S-D02 | Nombre del archivo de salida | ✔ Aceptada (2026-11-29): `Salud de equipo <yyyy-MM-dd HHmm de la hora del proceso>.xlsx` |
| S-D03 | ¿Quién puede ejecutarlo? | ✔ Aceptada (2026-11-29): cualquier nivel. **Cambio (2026-12-05):** el Operador solo de 11:00 a 15:59; el Auditor y el Administrador, a cualquier hora |
| S-D04 | La unidad nombrada con el IMEI: ¿se corrige en el sistema de GPS o se mantiene una tabla de equivalencias? | ✔ **Resuelta (2026-11-29):** en operación las unidades vendrán con su nombre convencional. Si aparece un renglón sin número de unidad, se deja en su propio renglón, sin cruzar, y se lista aparte en el resumen del reporte, como en la prueba |

## Horario y calendario (2026-12-05)

- El Operador ejecuta Salud de equipo de **11:00 a 16:00** (a las 16:00 ya no). El Auditor y el Administrador lo ejecutan a cualquier hora, incluso fuera de horario, por ejemplo si urge el reporte para una junta.
- Se puede ejecutar otra vez el mismo día: así el reporte adelantado se reemplaza al final del turno por el completo. Cada ejecución deja su propio archivo (con la hora en el nombre) y el calendario muestra la última.
- En el Calendario de turnos, Salud de equipo va **por día**, con una sola sección: **gris** antes de las 10:00; **amarillo** desde las 10:00 si no se ha ejecutado; **verde** cuando se ejecuta (a cualquier hora del día); **rojo** si a las 17:00 no se ejecutó; sin color antes de la primera ejecución registrada.
