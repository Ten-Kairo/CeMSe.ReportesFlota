# Proceso "Incidencias de conducción": análisis

> Estado: **v0.4** (2026-11-22). Prueba de aceptación por turnos (§6.1); I-D12 resuelta: redondeo limitado al fin de turno (I-03). Confirmadas I-D01, I-D02, I-D03 y I-D05, el redondeo al minuto (I-03) y el manejo de datos sensibles. Análisis de los archivos en `Ejemplos/Incidencias/`:
> - Origen 1: `Lertek Octubre - Conducción_Eficiente_(Grupo)_01-11-2026_16-35-19.xlsx`
> - Origen 2: `Gorila Octubre Lista de alarmas_01_11_2026 16_38_43.xlsx`
> - Proceso actual: `Proceso SQL Incidencias de conducción.sql`
> - Salida esperada: `Salida incidencias.xlsx`
>
> Simulé el script SQL paso a paso sobre los dos orígenes. **Las 115,354 filas de la salida coinciden exactamente** (unidad, incidencia y fecha/hora) con las reglas de la §3. No sobra ni falta ninguna.

---

## 1. Proceso actual

```
 Lertek (.xlsx) ──► importar a tblIncidenciasLertek ─┐
                                                      ├─► script SQL ──► exportar ──► Salida (.xlsx)
 Gorila (.xlsx) ──► importar a tblIncidenciasGorila ─┘
```

El script trabaja con 4 campos de cada tabla: `idUnidad`, `stInfraccion`, `dtHoraAlerta` y `stEtiqueta`.

**La app reemplaza la importación, el script y la exportación**, sin base de datos SQL (requisito del plan).

---

## 2. Archivos de origen

### 2.1 Lertek: "Conducción Eficiente (Grupo)"

Mismo tipo de reporte que Viajes: hojas `Content`, `Estadísticas`, **`Eventos de conduccion`** y `Vel Max`.

- Intervalo: `01/10/2026 00:00:00` a `31/10/2026 23:59:59`, es decir, **un mes completo**. Grupo `Nacional`.
- Estructura jerárquica igual a Viajes: 296 filas resumen por unidad (`№` = `1`), **100,190 filas de detalle** (`1.1`, `1.2`…) y una fila `Total`.

| Col | Encabezado | Uso en el proceso |
|---|---|---|
| A | `№` | Filtro de filas de detalle |
| B | `Agrupación` | → **Unidad** (número inicial, por ejemplo `3120 MVA` → `3120`) |
| C | `Infracción` | → **Incidencia** |
| D | `Inicio` | → **Fecha y hora** (texto `dd/MM/yyyy HH:mm:ss`) |
| E–H | `Ubicación inicial`, `Duración`, `Valor`, `Cantidad` | No se usan |

Lertek no tiene columna de etiqueta; en SQL queda vacía.

### 2.2 Gorila: "Lista de alarmas"

Una sola hoja, `Lista de alarmas`, plana: 36,725 filas y 24 columnas, sin filas resumen.

| Col | Encabezado | Uso en el proceso |
|---|---|---|
| A | *"De forma predeterminada, incluye a los conductores…"* (el sistema pone ese texto como encabezado) | → **Incidencia** (tipo de alarma) |
| B | `matrícula del vehículo` | → **Unidad** (número dentro del texto) |
| N | `Tiempo de alarma` | → **Fecha y hora** (texto `dd/MM/yyyy HH:mm:ss`) |
| U | `Etiqueta` | Filtro de falsas alarmas |
| Resto | Conductor, ID, flota, velocidad, coordenadas, enlaces de evidencia, operador… | No se usan |

La matrícula viene escrita de **10 formas distintas**: `ICONN-4326`, `ICONN - 4132`, `ICONN 4477`, `Iconn-…`, `ICON …`, `ICONN_…`, `ICONN- …`, `iconn-…` e incluso `ICONN-4238 stock`. Siempre contiene un solo número, que es la unidad.

> ⚠ **Datos sensibles en Gorila**: nombres e IDs de conductores, coordenadas GPS y **enlaces de evidencia que incluyen claves de acceso** (`shareKey`). La app **no debe copiarlos** a la salida, al archivo de control ni a la auditoría. Solo lee las 4 columnas necesarias. **Confirmado** (2026-11-22); se mantiene así salvo que se pida un cambio más adelante.

---

## 3. Reglas deducidas del script SQL

El orden importa, porque cambia el resultado (ver I-07 e I-D02).

| # | Regla | Lertek | Gorila |
|---|---|---|---|
| I-01 | **Filas válidas** | Solo filas de detalle (`№` = `n.m`) | Todas las filas de datos |
| I-02 | **Unidad**: número extraído, como entero | Número inicial de `Agrupación` | Número dentro de `matrícula del vehículo` |
| I-03 | **Fecha y hora**: texto → fecha de Excel **redondeada al minuto más cercano** (≥ 30 s redondea hacia arriba). **Excepción de fin de turno (I-D12)**: si el redondeo cae en el turno siguiente, se queda en el **último minuto del turno**. Por ejemplo, `14:59:40` → `14:59` (no `15:00`), y lo mismo a las `22:59:xx` y `06:59:xx` | `Inicio` | `Tiempo de alarma` |
| I-04 | **Normalizar el tipo** de incidencia (por prefijo) | `Giro:…` → Giro brusco · `Exceso de velocidad:…` → Exceso de velocidad · `Aceleración…` → Aceleración · `Frenado:…` → Frenado brusco | `Aceleración…` → Aceleración · `Desaceleración…` → Frenado brusco · `Giro brusco a…` → Giro brusco · `Cinturón de seguridad…` → No usar cinturón · `Uso de celular` y `Exceso de velocidad` sin cambio |
| I-05 | **Descartar tipos no válidos** | Lo que no sea Giro brusco, Exceso de velocidad, Aceleración o Frenado brusco (en el ejemplo: 5 de "Conducción brusca") | Lo que no sea esos 4, No usar cinturón o Uso de celular (en el ejemplo: Bostezo, Fatiga, Distracción, Cámara tapada, Fumando = 13,299 filas) |
| I-06 | **Duplicados entre sistemas**: se elimina **de Lertek** todo registro con la misma unidad y la misma fecha/hora (al minuto) que un registro de Gorila de tipo Giro, Exceso, Aceleración o Frenado. **No se compara el tipo de incidencia** | 7,860 eliminados | — |
| I-07 | **Falsas alarmas**: se eliminan de Gorila las filas con `Etiqueta` **exactamente** igual a `Falsa alarma`. Se hace **después** de I-06 | — | 397 eliminadas |
| I-08 | **Unión**: Lertek restante + Gorila restante | 92,325 | 23,029 |
| I-09 | **Salida**: 3 columnas, con los encabezados del ejemplo de salida (I-D04, confirmado): `Unidad` (entero), `Incidencia` (texto), `Fecha y hora evento` (fecha/hora, formato `m/d/yyyy h:mm`) | | |

Cuadre del ejemplo: 92,325 + 23,029 = **115,354** filas, igual que la salida.

Observaciones:
- **I-03 está confirmado** y se mantiene. **No está escrito en el script**: lo produce la columna `dtHoraAlerta` de SQL, que es de tipo `smalldatetime` y redondea al minuto. Es la condición que hace funcionar la eliminación de duplicados (I-06): comparando al segundo, solo coincidirían 239 en lugar de 7,860. Probé los tres criterios (sin redondeo, truncar y redondear al minuto); solo el redondeo al minuto más cercano da exactamente la salida.
- Las 53 celdas de la salida con formato de solo fecha (`m/d/yyyy`) son eventos a las 00:00. Es un efecto de la exportación, no una regla. La app usará el mismo formato en todas las filas.
- **El orden de la salida no sigue ningún criterio** (22,015 bloques para 307 unidades): es el orden interno de la tabla SQL. La app ordenará por Unidad y luego por fecha/hora.

---

## 4. Dudas sobre las reglas

Estas reglas salen del script tal como está. Algunas pueden ser intencionales y otras efectos no buscados. Conviene confirmarlas antes de replicarlas.

| ID | Duda | Propuesta por defecto | Respuesta |
|---|---|---|---|
| I-D01 | **I-06 no compara el tipo**: si Lertek registra un *Exceso de velocidad* y Gorila un *Giro brusco* en la misma unidad y el mismo minuto, se borra el de Lertek aunque sean incidencias distintas. ¿Es intencional? | — | ✔ **Correcto, se confirma** |
| I-D02 | **Orden I-06 → I-07**: los duplicados se buscan **antes** de quitar las falsas alarmas. Si Gorila tiene una falsa alarma que coincide con un registro de Lertek, se borran ambos. ¿Es intencional? | — | ✔ **Correcto, se confirma** |
| I-D03 | **Etiqueta exacta**: `Falsa alarma,Alarma atendida` (1 caso) **no** se elimina, y `Alarma invalida` (2 casos) tampoco. ¿Deberían eliminarse? | — | ✔ **Correcto, se confirma**: solo `Falsa alarma` exacta |
| I-D04 | **Encabezados de salida**: la regla general es usar los originales, pero aquí **no es posible**, porque cada columna viene de dos orígenes con nombres distintos (Lertek: `Agrupación`, `Infracción`, `Inicio`; Gorila: `matrícula del vehículo`, columna A, `Tiempo de alarma`). ¿Qué nombres se usan? | — | ✔ **Igual que el ejemplo de salida**: `Unidad`, `Incidencia`, `Fecha y hora evento` (2026-11-22) |
| I-D05 | **Frecuencia**: los ejemplos son **mensuales** (octubre completo). ¿El proceso es mensual, o por turno o por día? | — | ✔ **Por turno**, igual que Viajes. Los ejemplos mensuales solo ilustran las reglas. Ver §7 |
| I-D06 | ¿Se validará que Lertek y Gorila cubran **el mismo turno**? Lertek trae el intervalo en `Estadísticas`; Gorila no trae metadatos, así que su periodo se deduce de las fechas | Validar como en §7.2 | |
| I-D07 | Gorila **no tiene filas de totales** ni hoja de metadatos. ¿Cómo se valida que el archivo está completo? | Validar estructura (24 columnas) y rango de fechas | |
| I-D08 | El encabezado de la columna A de Gorila es un texto largo del sistema. Si cambia, ¿se busca la columna por posición? | Buscar por posición (A) y validar que los valores sean tipos de alarma conocidos | |
| I-D09 | Si aparece un **tipo de alarma nuevo** que no está en la lista (por ejemplo, un tipo nuevo de Gorila), ¿se descarta en silencio? | Se descarta, pero se lista en el archivo de control para revisarlo | |
| I-D10 | ¿La salida alimenta Power BI? Si es así, aplican los requisitos de esquema fijo (encabezados, Tabla de Excel, sin filas vacías) | Sí | |
| I-D11 | ¿Más adelante las incidencias se **cruzan con Viajes** (por unidad y horario) para saber en qué viaje ocurrieron? | Fuera del alcance por ahora | |

---

## 5. Perfil de reglas propuesto (borrador)

```json
{
  "perfil": "IncidenciasConduccion",
  "versionReglas": "0.1.0",
  "origenes": [
    {
      "nombre": "Lertek",
      "hoja": "Eventos de conduccion",
      "filtroFilas": { "columna": "№", "patron": "^\\d+\\.\\d+$" },
      "campos": {
        "Unidad":     { "columna": "Agrupación", "estrategia": "ExtraerNumeroInicial" },
        "Incidencia": { "columna": "Infracción", "estrategia": "MapeoPorPrefijo",
                        "mapeo": { "Giro:": "Giro brusco", "Exceso de velocidad:": "Exceso de velocidad",
                                   "Aceleración": "Aceleración", "Frenado:": "Frenado brusco" },
                        "siNoCoincide": "Descartar" },
        "FechaHora":  { "columna": "Inicio", "estrategia": "TextoAFechaHora",
                        "formatoEntrada": "dd/MM/yyyy HH:mm:ss", "redondeo": "MinutoMasCercanoDentroDelTurno" }
      }
    },
    {
      "nombre": "Gorila",
      "hoja": "Lista de alarmas",
      "campos": {
        "Unidad":     { "columna": "matrícula del vehículo", "estrategia": "ExtraerNumero" },
        "Incidencia": { "columnaPosicion": "A", "estrategia": "MapeoPorPrefijo",
                        "mapeo": { "Aceleración": "Aceleración", "Desaceleración": "Frenado brusco",
                                   "Giro brusco a": "Giro brusco", "Cinturón de seguridad": "No usar cinturón",
                                   "Uso de celular": "Uso de celular", "Exceso de velocidad": "Exceso de velocidad" },
                        "siNoCoincide": "Descartar" },
        "FechaHora":  { "columna": "Tiempo de alarma", "estrategia": "TextoAFechaHora",
                        "formatoEntrada": "dd/MM/yyyy HH:mm:ss", "redondeo": "MinutoMasCercanoDentroDelTurno" },
        "Etiqueta":   { "columna": "Etiqueta" }
      }
    }
  ],
  "pasos": [
    { "tipo": "EliminarCoincidencias", "de": "Lertek", "contra": "Gorila",
      "llave": ["Unidad", "FechaHora"],
      "condicionContra": { "Incidencia": { "noEn": ["No usar cinturón", "Uso de celular"] } } },
    { "tipo": "EliminarSi", "en": "Gorila", "condicion": { "Etiqueta": { "igualA": "Falsa alarma" } } },
    { "tipo": "Unir", "origenes": ["Lertek", "Gorila"] }
  ],
  "salida": {
    "columnas": [
      { "campo": "Unidad",     "encabezado": "Unidad",              "tipo": "Entero" },
      { "campo": "Incidencia", "encabezado": "Incidencia",          "tipo": "Texto" },
      { "campo": "FechaHora",  "encabezado": "Fecha y hora evento", "tipo": "FechaHora", "formato": "dd/mm/yyyy hh:mm" }
    ],
    "orden": ["Unidad", "FechaHora"]
  }
}
```

### Impacto en el diseño del motor

Viajes era "un archivo → reglas por columna → una salida". Incidencias exige ampliar el motor:

1. **Varios orígenes** con estructuras distintas, mapeados a un **modelo común** (`Unidad`, `Incidencia`, `FechaHora`, `Etiqueta`).
2. Estrategia **`MapeoPorPrefijo`**, que normaliza valores y descarta los no listados.
3. **Pasos entre orígenes**, ejecutados en orden: eliminar coincidencias entre tablas, filtrar por condición y unir. Es el equivalente a las sentencias del script SQL, declarado en JSON y sin base de datos.
4. **Columnas por posición**, para encabezados poco fiables como la columna A de Gorila.
5. **Control de datos sensibles**: solo se leen las columnas declaradas en el perfil.

El archivo de control mostrará el cuadre por paso, igual que los `PRINT` del script:

| Paso | Lertek | Gorila | Total |
|---|---:|---:|---:|
| Registros iniciales | 100,190 | 36,725 | 136,915 |
| Tras descartar tipos no válidos | 100,185 | 23,426 | 123,611 |
| Tras eliminar duplicados | 92,325 | 23,426 | 115,751 |
| Tras eliminar falsas alarmas | 92,325 | 23,029 | 115,354 |
| **Salida** | | | **115,354** |

---

## 6. Prueba de aceptación

Los cuatro archivos de `Ejemplos/Incidencias/` son la **prueba de referencia**: procesar los dos orígenes debe dar exactamente las 115,354 filas de la salida, comparadas como conjunto de (Unidad, Incidencia, Fecha y hora), porque el orden de la salida actual es arbitrario.

### 6.1 Prueba por turnos

La validación de turno **no se desactiva**. La prueba **divide el ejemplo mensual en turnos** y procesa cada uno por separado, igual que en operación:

1. Cada evento de Lertek y Gorila se asigna a su turno según su hora **original**, sin redondear: 07:00–14:59:59 → T1, 15:00–22:59:59 → T2, 23:00–06:59:59 → T3 del día en que empieza.
2. Por cada turno se arma un par Lertek + Gorila con el intervalo exacto del turno, y pasa por las mismas validaciones (§7.2) y reglas (§3).
3. Se unen las salidas de todos los turnos y se comparan con `Salida incidencias.xlsx`.

Resultado de la simulación con el ejemplo de octubre, aplicando la regla de fin de turno (I-03):

| Concepto | Redondeo simple (antes) | **Con ajuste de fin de turno (regla vigente)** |
|---|---:|---:|
| Turnos generados | 94 | 94 |
| Eventos ajustados al último minuto del turno | — | 141 (97 de Lertek, 44 de Gorila) |
| Duplicados eliminados (I-06) | 7,854 | **7,860**, igual que el SQL mensual |
| Filas de salida | 115,360 | **115,354**, igual que la salida esperada |
| Misma unidad y minuto en dos archivos de turno | 6 | **0** |

Turnos generados: incluye 2 parciales, el T3 del 30/09 (que cubre 01/10 00:00–06:59) y el T3 del 31/10 (que solo llega a las 23:59).

**Diferencias contra la salida mensual actual.** Son **111 filas, y todas están en el minuto del cambio de turno**. Las otras 115,243 son idénticas.
- **106** son el mismo evento con la hora **un minuto antes**: por ejemplo `14:59` en lugar de `15:00`. Es el efecto directo de la regla.
- **5** vienen de los 9 pares de eventos que quedan a ambos lados del cambio de turno (§7.3). El SQL mensual los juntaba en el mismo minuto y eliminaba uno; por turno quedan con minutos distintos y se conservan ambos. En los mismos bordes, la regla también detecta como duplicados pares que antes quedaban separados (14:59 y 15:00), y por eso el total de filas sigue siendo 115,354.

Criterio de aceptación:
1. La unión por turnos tiene **115,354 filas** y elimina **7,860 duplicados**.
2. Todas las filas fuera de los minutos de cambio de turno (06:59/07:00, 14:59/15:00, 22:59/23:00) son **idénticas** a la salida esperada.
3. Ninguna salida de turno contiene una hora que pertenezca a otro turno, y ninguna combinación de unidad y minuto aparece en dos turnos.

---

## 7. Procesamiento por turno (I-D05)

### 7.1 Operación

Igual que Viajes ([03-proceso-viajes.md §8](03-proceso-viajes.md)): tres turnos al día, cada uno procesado durante el turno siguiente.

| Turno | Intervalo | Fecha operativa |
|---|---|---|
| 1 | 07:00:00 – 14:59:59 | La del día |
| 2 | 15:00:00 – 22:59:59 | La del día |
| 3 (noche) | 23:00:00 – 06:59:59 | El día en que **empieza** |

Cada ejecución recibe **un archivo Lertek y un archivo Gorila del mismo turno** y genera **una salida por turno** en `.xlsx`, con la convención general de nombre: por ejemplo `Incidencias T3 2026-10-13 2300.xlsx` para el turno de noche del 13/10.

Se usan los mismos mecanismos que en Viajes: el turno se identifica con la hoja `Estadísticas` de Lertek, se calcula la misma fecha operativa, se comparte el **índice de turnos procesados** (con el proceso como parte de la llave: Viajes o Incidencias) y la auditoría registra fecha operativa y turno.

### 7.2 Validaciones por turno

| Validación | Si falla |
|---|---|
| El intervalo de `Estadísticas` de Lertek coincide **exactamente** con un turno | Bloquea |
| El turno ya terminó | Bloquea: el reporte estaría incompleto |
| Todas las fechas de Gorila (`Tiempo de alarma`) caen dentro del mismo turno que Lertek | Si **ninguna** cae dentro, bloquea: el archivo es de otro turno. Si **algunas** quedan fuera, advierte, las excluye y las lista en el archivo de control |
| Lertek y Gorila tienen la estructura esperada (hojas y columnas) | Bloquea |
| El turno no se procesó antes (índice de turnos procesados) | Advierte; continuar requiere confirmación, que queda auditada |
| El nivel de quien procesa permite ese turno (2026-11-29) | Bloquea. Mismas reglas que Viajes ([docs/03 §8.8](03-proceso-viajes.md)): el Operador solo el turno recién terminado; Auditor y Administrador cualquier turno ya terminado; el domingo en la noche cualquier nivel procesa el T3 del sábado, el T1 y el T2 del domingo, uno por uno o con un solo Lertek (y su Gorila) del sábado 23:00 al domingo 22:59:59, que da una sola salida `Incidencias T3-T2 <sábado> 2300.xlsx` |

El redondeo al minuto dentro del turno (I-03) se aplica igual en el reporte del domingo completo: un evento a las 06:59:40 del domingo se queda en las 06:59, aunque las 07:00 también estén en el mismo archivo. Así el resultado es el mismo que si se procesaran los tres turnos por separado.

### 7.3 Efecto del turno en las reglas

- **Redondeo en fin de turno (I-D12, resuelta)**: un evento a las 14:59:40 ya no pasa a las 15:00; se queda en las **14:59**, dentro de su turno. Así ningún archivo de turno contiene un minuto que pertenezca a otro turno, y **la misma unidad y minuto nunca aparece en dos archivos de turno**.
- La regla de **duplicados (I-06)** compara dentro del turno. Un par de eventos que queda a ambos lados del cambio de turno (por ejemplo, Lertek 14:59:35 y Gorila 15:00:21) está en archivos distintos. Con la regla anterior, el SQL mensual los juntaba en las 15:00 y borraba el de Lertek. Ahora quedan con minutos distintos (14:59 en T1 y 15:00 en T2), así que no son duplicados. En octubre hubo **9 pares** así.
- Las demás reglas (I-01 a I-05, I-07 a I-09) no cambian.

| ID | Duda | Propuesta por defecto | Respuesta |
|---|---|---|---|
| I-D12 | Eventos en el **último medio minuto del turno** (por ejemplo 14:59:30 a 14:59:59) se redondean a la hora del turno siguiente. ¿Se dejan con esa hora, o se limita el redondeo para que no salga del turno? | — | ✔ **Se limita**: en fin de turno el evento se queda en el último minuto del turno (14:59, 22:59, 06:59), para que no haya duplicados entre turnos. Ver I-03 y §6.1 |
