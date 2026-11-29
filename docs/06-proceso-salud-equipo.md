# Proceso: Salud de equipo

> Estado: **v0.1** (2026-11-29). Reglas definidas con el solicitante y verificadas con un Excel de prueba generado fuera de la aplicación (`Ejemplos/Salud de equipo/`). **Todavía no está integrado a la aplicación.**

## 1. Objetivo

Unir el último reporte de los **GPS** y de las **cámaras** instalados en cada unidad, para ver cuándo reportó cada equipo por última vez, cuánto tiempo lleva sin reportar y si la unidad necesita revisión.

## 2. Entradas

| Archivo | Cómo se reconoce | Hoja | Columnas que se usan |
|---|---|---|---|
| GPS | Nombre que empieza con "Nacional … Ultima Posicion" | `Últimos datos de la unidad` (la hoja `Content` es la portada) | `Agrupación` (unidad, por ejemplo `4130 MEX CDC`), `Último mensaje` (`dd/mm/aaaa hh:mm:ss`, o `-----` si nunca reportó) |
| Cámaras | Nombre "La última información en línea…" | `La última información en línea` | `matrícula del vehículo` (por ejemplo `ICONN-4146`), `El último tiempo en línea` (`dd/mm/aaaa hh:mm:ss`), `Flota` (sucursal) |

**No se leen**: la ubicación y las coordenadas del GPS (direcciones reales), la velocidad, el número de dispositivo de las cámaras y la duración sin conexión que trae el reporte (se recalcula contra la hora del proceso).

## 3. Unión

- **Llave: el número de unidad.** En el GPS es el número al inicio de `Agrupación`; en las cámaras, el número dentro de la matrícula, escrita de muchas formas (`ICONN-4146`, `ICONN 4249`, `ICONN - 4337`, `iconn_4681`, `ICON-…`). Se toma un número de 3 a 5 cifras que no sea parte de otro más largo.
- Una unidad que solo está en un archivo **se conserva**: le falta el otro equipo.
- Un renglón sin número de unidad (por ejemplo, un GPS nombrado con su IMEI, `860369055162505(404150)`) queda en su propio renglón, sin cruzar, y se lista aparte en el resumen para que se corrija en el origen (S-D04). Es un error de captura: en operación las unidades vienen con su nombre convencional.
- Muestra del 26/11/2026: 323 GPS y 302 cámaras → 338 unidades: 287 en ambos, 36 solo GPS, 15 solo cámara.

## 4. Reglas

| ID | Regla |
|---|---|
| S-01 | **Tiempo sin reportar** = hora del proceso − último reporte, en formato `n días, n horas, n minutos` (sin segundos). Si el reporte es posterior a la hora del proceso, cuenta 0 |
| S-02 | **Estado de GPS** y **Estado de cámara**: hasta 3 días exactos → `Funcionando`; más de 3 y menos de 5 días → `Revisar equipo`; 5 días o más → `Sin funcionar`; sin datos (no aparece en el archivo, o `-----`) → `No instalado` |
| S-03 | **Estado general**: `Óptimo` solo si **los dos** equipos reportaron hace menos de 5 días (`Funcionando` o `Revisar equipo`). En cualquier otro caso, `Sujeto a revisión`, **incluso si a la unidad le falta uno de los equipos y el otro funciona bien** (confirmado el 2026-11-29) |
| S-04 | La hora del proceso es la hora en que se ejecuta, a minutos |

## 5. Salida

Una hoja, un renglón por unidad, ordenado por número de unidad:

`Fecha del proceso` · `Fecha y hora del proceso` (fecha, hora y minutos) · `Unidad` · `Unidad en GPS` · `Unidad en cámara` · `Sucursal (cámara)` · `Último reporte GPS` · `Tiempo sin reportar GPS` · `Estado de GPS` · `Último reporte cámara` · `Tiempo sin reportar cámara` · `Estado de cámara` · `Estado general`

Las dos primeras columnas repiten el mismo dato en todos los renglones, a propósito. Los estados llevan color (verde, amarillo, rojo, gris).

## 6. Prueba con distintas horas de proceso (muestra del 26/11/2026)

| Hora del proceso | GPS: Func. / Revisar / Sin func. / No inst. | Cámara: Func. / Revisar / Sin func. / No inst. | Óptimo / Sujeto |
|---|---|---|---|
| 26/11 16:49 (al generarse) | 292 / 0 / 30 / 16 | 234 / 5 / 63 / 36 | 232 / 106 |
| 30/11 04:44 (+3 días 12 h) | 0 / 292 / 30 / 16 | 0 / 231 / 71 / 36 | 224 / 114 |
| 01/12 22:44 (+5 días 6 h) | 0 / 0 / 322 / 16 | 0 / 0 / 302 / 36 | 0 / 338 |

## 7. Por definir antes de integrarlo

| ID | Duda | Propuesta |
|---|---|---|
| S-D01 | ¿Se procesa por turno como Viajes e Incidencias, o cuando se necesite? | Cuando se necesite: es una foto del momento, no un periodo |
| S-D02 | Nombre del archivo de salida | `Salud de equipo <yyyy-MM-dd HHmm de la hora del proceso>.xlsx` |
| S-D03 | ¿Quién puede ejecutarlo? | Cualquier nivel |
| S-D04 | La unidad nombrada con el IMEI: ¿se corrige en el sistema de GPS o se mantiene una tabla de equivalencias? | ✔ **Resuelta (2026-11-29):** en operación las unidades vendrán con su nombre convencional. Si aparece un renglón sin número de unidad, se deja en su propio renglón, sin cruzar, y se lista aparte en el resumen del reporte, como en la prueba |
