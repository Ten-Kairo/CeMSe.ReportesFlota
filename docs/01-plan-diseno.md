# Plan de diseño — CeMSe.ReportesFlota

> Estado: **v0.3** (2026-11-22). Incorpora las respuestas a D-01…D-11, D-19, D-23, D-24, D-27, D-29 y D-32 (una sola máquina).
> Las reglas de validación se definirán cuando lleguen los Excel de ejemplo.
> Las decisiones abiertas están en [02-dudas-y-riesgos.md](02-dudas-y-riesgos.md). Si un punto aparece como **[D-xx]**, hay una duda pendiente.

---

## 1. Objetivo

Aplicación de escritorio **portable** para Windows 11 que opera en **una sola máquina autorizada** (D-32) y que:

1. Carga **varios archivos Excel** (`.xlsx`, y `.csv` en casos específicos) con estructura parecida, cada uno con incidentes de tráfico distintos. Los toma de carpetas de SharePoint sincronizadas con OneDrive.
2. **Normaliza columnas** según reglas configurables:
   - convierte a tipo numérico los números guardados como texto;
   - en columnas mixtas (número + texto), deja **solo el valor numérico** según la regla de la columna.
3. **Concatena** todo en **un Excel final**, guardado en la carpeta que elija el usuario. El proceso **Viajes** es la excepción: cada turno (07:00–14:59:59, 15:00–22:59:59, 23:00–06:59:59) se procesa por separado durante el turno siguiente y genera su propio archivo sanitizado. Los **archivos unificados** que alimentan Power BI corresponden a otros procesos, como infracciones o incidencias durante el viaje (ver [03-proceso-viajes.md §8](03-proceso-viajes.md)).
4. Exige **login propio** con usuarios, contraseñas y niveles creados por el administrador. Todos los usuarios comparten la misma cuenta de Windows.
5. **Audita** cada proceso: quién (usuario de la app), en qué máquina, cuándo y qué trabajo hizo. Los logs van **cifrados** y **solo el administrador puede leerlos**.

### Restricciones
- **No se puede instalar nada** ni se tienen permisos de administrador. Es un `.exe` autocontenido que corre desde cualquier carpeta.
- Sin base de datos SQL.
- Sin conexión directa a SharePoint: solo los diálogos de Windows para abrir archivos y elegir carpeta.
- El usuario **no puede editar** valores durante la revisión.
- **Una sola máquina** ejecuta la app. En cualquier otra PC la app se niega a operar (§6.4), aunque alguien copie el `.exe`.
- **Una sola instancia**: si la app ya está abierta, un segundo intento de abrirla trae al frente la ventana existente. Así no hay dos escrituras simultáneas al log.

---

## 2. Decisiones técnicas

| Tema | Decisión | Motivo |
|---|---|---|
| Runtime | **.NET 10 (LTS)**, publicado como `win-x64`, **autocontenido y de un solo archivo** | No requiere instalar .NET ni nada más (D-01, D-06) |
| UI | **WPF** con patrón **MVVM** (§3) | D-02; MVVM es el patrón natural de WPF |
| Excel | **ClosedXML** (licencia MIT) | No requiere Office instalado |
| CSV | **CsvHelper** | Delimitador y codificación configurables [D-31] |
| Infraestructura MVVM | **CommunityToolkit.Mvvm** (`ObservableObject`, `[ObservableProperty]`, `[RelayCommand]`, mensajería) | Evita código repetitivo de `INotifyPropertyChanged` e `ICommand`; librería de Microsoft (MIT) |
| Inyección de dependencias | `Microsoft.Extensions.DependencyInjection` | Facilita las pruebas |
| Reglas | Archivos JSON versionados y **firmados** | Editables sin recompilar; no se pueden alterar sin que se detecte |
| Contraseñas | **PBKDF2-SHA256** (incluido en .NET), ≥600 mil iteraciones, sal por usuario | No requiere librerías externas; estándar recomendado por OWASP |
| Cifrado | AES-256-GCM + RSA-OAEP (logs), RSA-PSS (firmas), todo con `System.Security.Cryptography` | Sin dependencias externas |
| Log técnico | Serilog a un archivo local, **separado** de la auditoría | Diagnóstico de errores |
| Pruebas | xUnit + FluentAssertions | — |

### Publicación portable

```
dotnet publish src/CeMSe.ReportesFlota.UI -c Release -r win-x64 --self-contained true ^
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

Contenido de la distribución:

```
CeMSe.ReportesFlota\
  CeMSe.ReportesFlota.exe        ← único ejecutable
  config.json                  ← rutas: archivo de usuarios, carpeta de logs, reglas
  reglas\*.json                ← perfiles de reglas firmados
```

La app no escribe en el registro, en `%ProgramData%` ni en `Program Files`. Lo que necesite localmente va a `%LOCALAPPDATA%\CeMSe.ReportesFlota\`, que se puede escribir sin permisos de administrador.

> Se asume que un `.exe` sin firmar se puede ejecutar en la máquina (D-29). Se valida antes de la entrega (riesgo R-14).
>
> Respaldo: se guarda una copia de `CeMSe.ReportesFlota.exe`, `config.json` y `reglas\` en SharePoint, para restaurar rápido si la máquina falla (R-22).

---

## 3. Arquitectura

### Capas

```
┌───────────────────────────────────────────────────────────────┐
│  Presentación (WPF)                                           │
│   Vistas (XAML) ◄─binding─ VistaModelos ──► casos de uso      │
└───────────────────────────────┬───────────────────────────────┘
┌───────────────────────────────▼───────────────────────────────┐
│  Aplicación (casos de uso + interfaces)                       │
│   IniciarSesion · ProcesarArchivos · ConsultarAuditoria ·     │
│   AdministrarUsuarios                                         │
└───────────────────────────────┬───────────────────────────────┘
┌───────────────────────────────▼───────────────────────────────┐
│  Dominio (C# puro, sin dependencias)                          │
│   Usuario, NivelAcceso, ReglaColumna, ResultadoConversion,    │
│   EventoAuditoria, Motor de reglas                            │
└───────────────────────────────────────────────────────────────┘
                                ▲
┌───────────────────────────────┴───────────────────────────────┐
│  Infraestructura                                              │
│   LectorXlsx · LectorCsv · EscritorXlsx · RepositorioUsuarios │
│   (archivo cifrado) · AlmacenAuditoria (logs cifrados) ·      │
│   ServicioCriptografia · ProveedorMaquina · Configuracion     │
└───────────────────────────────────────────────────────────────┘
```

### MVVM en WPF

| Rol | En WPF | Responsabilidad |
|---|---|---|
| **Modelo** | Dominio + Aplicación | Reglas de negocio, datos, seguridad y auditoría. No sabe que existe una UI |
| **Vista** | `Window` / `UserControl` en XAML | Solo presentación. Se enlaza (*binding*) a propiedades y comandos del VistaModelo. El *code-behind* queda vacío, salvo lo estrictamente visual (foco, animaciones) |
| **VistaModelo** | Clase `*VistaModelo` (hereda de `ObservableObject`), asignada como `DataContext` de la vista | Expone el estado de la pantalla como propiedades observables y las acciones como comandos (`IRelayCommand` / `IAsyncRelayCommand`). Invoca los casos de uso y registra la auditoría |

Reglas del patrón:
- **La Vista no conoce servicios, y el VistaModelo no conoce controles de WPF**: no hay referencias a `Window`, `MessageBox` ni `DataGrid` en los VistaModelos. Así se prueban con pruebas unitarias, sin abrir ventanas.
- **Diálogos por interfaz**: abrir archivos, elegir carpeta y los mensajes de confirmación pasan por `IServicioDialogos`. Su implementación WPF está en la UI, y en las pruebas se sustituye por un simulado.
- **Navegación**: un `ShellVistaModelo` expone `VistaModeloActual`. Cada módulo (Proceso, Auditoría, Usuarios) es un VistaModelo, y la vista correspondiente se resuelve con un `DataTemplate` por tipo. El menú muestra solo los módulos permitidos por el nivel del usuario.
- **Comunicación entre VistaModelos** con la mensajería de CommunityToolkit (`WeakReferenceMessenger`), por ejemplo "sesión cerrada" o "sesión expirada", sin referencias directas entre ellos.
- **Validación de formularios** (login, alta de usuarios) con `ObservableValidator` + `INotifyDataErrorInfo`, para que los errores se muestren junto al campo.
- **Asincronía**: las operaciones largas usan `IAsyncRelayCommand` con `CancellationToken`. El progreso se expone como propiedad enlazada y la UI nunca se bloquea.
- **Datos de las cuadrículas**: los VistaModelos exponen colecciones de **modelos de presentación** (`FilaVistaPrevia`, `EventoAuditoriaVista`), nunca entidades del dominio directamente.

### Estructura de la solución

```
CeMSe.ReportesFlota.sln
src/
  CeMSe.ReportesFlota.Dominio/
  CeMSe.ReportesFlota.Aplicacion/
  CeMSe.ReportesFlota.Infraestructura/
  CeMSe.ReportesFlota.Presentacion/        # VistaModelos y modelos de presentación (sin referencia a WPF)
    VistaModelos/  Modelos/  Servicios/  # Servicios = interfaces como IServicioDialogos
  CeMSe.ReportesFlota.UI/                  # WPF: proyecto ejecutable
    Vistas/  Servicios/  Recursos/  Convertidores/
tests/
  CeMSe.ReportesFlota.Dominio.Pruebas/
  CeMSe.ReportesFlota.Aplicacion.Pruebas/
  CeMSe.ReportesFlota.Infraestructura.Pruebas/
  CeMSe.ReportesFlota.Presentacion.Pruebas/
config/
  reglas/
docs/
```

Un solo ejecutable contiene los módulos de **Proceso**, **Auditoría** y **Administración**. Cada módulo se muestra según el nivel del usuario.

Los VistaModelos viven en un proyecto aparte (`Presentacion`) que **no referencia WPF**. Así el compilador garantiza la separación del patrón: si un VistaModelo intenta usar un control, no compila.

### Lineamientos de Clean Code
- Nombres en español, descriptivos y sin abreviaturas (D-04). Se siguen las convenciones .NET (PascalCase para tipos y miembros públicos).
- Funciones cortas con una sola responsabilidad. Sin parámetros booleanos "bandera".
- SOLID: cada estrategia de conversión implementa `IEstrategiaConversion`, de modo que agregar reglas no modifica el motor.
- Ninguna lógica en las vistas. La infraestructura solo se usa a través de interfaces.
- Ninguna excepción silenciada.
- Pruebas unitarias obligatorias para reglas, criptografía, permisos y formato de auditoría.
- `.editorconfig`, `Nullable enable` y `TreatWarningsAsErrors` en Dominio y Aplicación.

---

## 4. Flujo de procesamiento

```
[0] Login (usuario de la app + contraseña)
     ▼
[1] Selección de archivos  (diálogo de Windows → carpeta SharePoint/OneDrive)
     │  valida extensión, bloqueo, archivo "solo en línea" de OneDrive, hash SHA-256
     ▼
[2] Detección de estructura y mapeo de columnas (por nombre/alias)
     ▼
[3] Validación y normalización (motor de reglas)
     │  cada celda → SinCambio | Convertido | NoConvertible
     ▼
[4] Revisión (SOLO LECTURA, D-10): cambios y errores resaltados
     ▼
[5] Consolidación: concatena filas + ArchivoOrigen, HojaOrigen, FilaOrigen
     ▼
[6] Exportación (diálogo "elegir carpeta" → SharePoint/OneDrive)
        Hojas: Datos · Cambios · Errores · Resumen
     ▼
[7] Evento de auditoría "ProcesoEjecutado"
```

Validaciones según el proceso:
- **Viajes**: un reporte por turno. Se valida que el intervalo sea un turno exacto, que el turno ya haya terminado y que no se haya procesado antes. La salida es por turno; no hay consolidación ([03-proceso-viajes.md §8](03-proceso-viajes.md)).
- **Procesos unificados** (infracciones, incidencias): además se valida el juego de turnos, y la exportación sigue los requisitos de Power BI. Se diseñan cuando lleguen sus ejemplos.

### Convención de salida (todos los procesos, incluidos los que aún no se definen)

| Aspecto | Regla |
|---|---|
| Formato | **`.xlsx`** |
| Nombre del archivo | **`<Proceso> T<turno> <fecha y hora>.xlsx`**, donde la fecha y hora son las del **inicio del turno**: `yyyy-MM-dd HHmm`, sin `:` porque Windows no lo permite en nombres de archivo |
| Ejemplos | `Viajes T1 2026-10-13 0700.xlsx` · `Viajes T2 2026-10-13 1500.xlsx` · `Incidencias T3 2026-10-13 2300.xlsx` (turno de noche del 13/10) |
| Archivo de control | Mismo nombre con el sufijo ` control`: `Viajes T3 2026-10-13 2300 control.xlsx` |
| Carpeta de salida | **Cualquier carpeta**: local, de red (`\\servidor\carpeta`) o de SharePoint **sincronizada por OneDrive**. Antes de procesar se comprueba que exista y que se pueda escribir. Una dirección web (`https://…sharepoint.com/…`) se rechaza y se explica cómo sincronizarla, porque la app no se conecta a SharePoint directamente (D-05) |
| Encabezados | **Los mismos nombres que en el archivo original.** Si no es posible (por ejemplo, un proceso que une orígenes con nombres distintos), el nombre se define con el usuario en el momento en que surge la duda y se fija en el perfil de reglas |

Los archivos originales **nunca se modifican**. La salida se escribe primero a un temporal y luego se renombra, para no dejar archivos a medias en SharePoint.

### Motor de reglas (preliminar)

```json
{
  "versionReglas": "0.1.0",
  "perfil": "CeMSe.ReportesFlota-General",
  "columnas": [
    {
      "nombre": "Kilometro",
      "alias": ["KM", "Km.", "Kilómetro"],
      "obligatoria": true,
      "tipoDestino": "Decimal",
      "estrategia": "ExtraerPrimerNumero",
      "siNoConvertible": "MarcarError"
    }
  ]
}
```

| Estrategia | Entrada | Salida |
|---|---|---|
| `TextoANumero` | `"125"` | `125` |
| `ExtraerPrimerNumero` | `"km 45.5 aprox"` | `45.5` |
| `QuitarCaracteres` | `"$1,250.00"` | `1250.00` |
| `MapeoTexto` | `"N/A"`, `"-"` | vacío / 0 |
| `RegexPersonalizada` | según patrón | grupo capturado |

---

## 5. Interfaz de usuario (WPF)

### 5.1 Login

```
┌─ CeMSe.ReportesFlota ─────────────────────┐
│                                         │
│   Usuario     [________________]        │
│   Contraseña  [________________]        │
│                                         │
│                     [ Iniciar sesión ]  │
│                                         │
│   🖥 Máquina: PC-OPER-03   v1.0.0        │
└─────────────────────────────────────────┘
```

- **No hay bloqueo por intentos fallidos** (D-26). Al quinto fallo seguido con el mismo nombre de usuario, se registra en la auditoría que alguien intentó entrar y con qué usuario lo intentó; después el conteo vuelve a empezar.
- Si no existe archivo de usuarios, se abre el **asistente de configuración inicial** [D-28].
- Si la máquina **no es la autorizada**, solo un admin puede iniciar sesión, y únicamente para autorizar esta máquina (§6.4). El intento queda auditado.

### 5.2 Ventana principal (menú según nivel)

```
┌─ CeMSe.ReportesFlota v1.0 ─────────────────────────────────────────────────┐
│ ▸ Procesar archivos │                                                    │
│ ▸ Auditoría    (A)  │       (contenido del módulo seleccionado)          │
│ ▸ Usuarios     (A)  │                                                    │
│ ▸ Mi contraseña     │                                                    │
│ ▸ Cerrar sesión     │                                                    │
├──────────────────────────────────────────────────────────────────────────┤
│ 👤 jperez (Operador)   🖥 PC-OPER-03   🕒 22/11/2026 10:42                 │
└──────────────────────────────────────────────────────────────────────────┘
(A) = visible para el Administrador y el Auditor. En Usuarios, el Auditor solo ve la lista (§6.1)
```

- La sesión se cierra sola tras un tiempo de inactividad (propuesta: 15 min), porque la cuenta de Windows es compartida.

### 5.3 Procesar archivos (asistente de 4 pasos)

```
 ① Archivos  ›  ② Columnas  ›  ③ Validación  ›  ④ Resultado

 Perfil de reglas: [ CeMSe.ReportesFlota-General v0.1.0 ▼ ]
 [ Agregar archivos… ]   (o arrastrar aquí)

 Archivo                    Hojas  Filas   Estado
 incidentes_norte.xlsx        1    1,240   ✔ Listo
 incidentes_sur.xlsx          2      980   ⚠ Elegir hoja
 incidentes_centro.xlsx       —        —   ✖ No descargado de OneDrive
                                         [ Quitar ]  [ Siguiente › ]
```

- **② Columnas**: tabla con cada columna esperada, la columna equivalente en cada archivo y su estado.
- **③ Validación**: cuadrícula de **solo lectura** con 🟡 convertido y 🔴 no convertible, filtros "Solo cambios" y "Solo errores", y un panel con el valor original, el nuevo y la regla aplicada. La cuadrícula usa virtualización para archivos grandes.
- **④ Resultado**: resumen y el botón `[Guardar resultado…]`, que abre el diálogo para elegir carpeta. El nombre sigue la convención de salida (§4), por ejemplo `Viajes T3 2026-10-13 2300.xlsx`.
- Los procesos largos muestran progreso y se pueden **cancelar**.

### 5.4 Auditoría (Administrador y Auditor)

```
 Log: C:\Users\…\SharePoint\…\CeMSe.ReportesFlota\auditoria.alog
 Desde [01/11/2026]  Hasta [22/11/2026]  Usuario [Todos ▼]  Acción [Todas ▼]

 Fecha/hora         Usuario   Máquina      Acción              Detalle
 22/11 10:42:13     jperez    PC-OPER-03   ProcesoEjecutado    Viajes T3 2026-10-13 2300.xlsx
 22/11 10:40:02     jperez    PC-OPER-03   InicioSesion
 22/11 09:15:47     —         PC-OTRA-07   MaquinaNoAutorizada usuario "jperez"

 Integridad: ✔ cadena completa (eventos 1–842)      ⚠ si falta o cambia un evento, se indica cuál
                                                    [ Exportar a Excel ]
```

### 5.5 Usuarios (Administrador y Auditor)

Vista del **Administrador**:

```
 Usuario    Nombre completo     Nivel           Estado     Creado por   Creado
 admin      Administrador       Administrador   Activo     (inicial)    22/11/2026
 jperez     Juan Pérez          Operador        Activo     admin        22/11/2026
 mlopez     María López         Operador        Inactivo   aramos       02/10/2026

 [ Nuevo usuario ]  [ Cambiar nivel ]  [ Restablecer contraseña ]  [ Desactivar ]
```

Vista del **Auditor**: la misma lista, **de solo lectura y sin ningún botón**. No puede crear usuarios ni ver o cambiar contraseñas.

- **Ninguna vista muestra contraseñas**, ni siquiera la del Administrador: el archivo solo guarda su hash, que no se puede revertir. El Administrador solo puede *restablecerlas*.
- Todo usuario nuevo queda con **"Creado por"** y genera el evento `UsuarioCreado` en la auditoría, con quién lo creó y con qué nivel.
- Consultar la lista también queda auditado (`UsuariosConsultados`).
- Los usuarios **no se borran**, solo se desactivan, para que los logs antiguos sigan siendo legibles [D-30].
- Al restablecer una contraseña, el usuario debe cambiarla en su siguiente inicio de sesión.

---

## 6. Seguridad: usuarios, niveles y claves

### 6.1 Niveles de acceso [D-25]

| Permiso | Operador | Auditor | Administrador |
|---|:-:|:-:|:-:|
| Procesar y exportar archivos | ✔ | ✔ | ✔ |
| Cambiar su propia contraseña | ✔ | ✔ | ✔ |
| Leer logs de auditoría | | ✔ | ✔ |
| **Ver la lista de usuarios** (sin contraseñas) | | ✔ | ✔ |
| Crear usuarios, cambiar niveles, restablecer contraseñas, desactivar usuarios | | | ✔ |
| Reautorizar la máquina | | | ✔ |
| Depurar logs con más de 6 meses | | | ✔ |

El nivel **Auditor** queda confirmado (D-25). Puede **ver la lista de usuarios, pero no crear ni modificar usuarios**, y no ve ni cambia contraseñas (2026-11-22). Toda la administración de usuarios es exclusiva del Administrador.

### 6.2 Archivo de usuarios (`usuarios.sec`)

Ubicación: **archivo central** en una carpeta de SharePoint (D-23), con la ruta configurada en `config.json`.

Contenido lógico:

```
Encabezado: formato, versión, fecha de modificación, modificado por
MaquinaAutorizada: nombre de la única máquina que puede operar (D-32)
Usuarios[]:
  Id, NombreUsuario, NombreCompleto, Nivel, Activo,
  Sal, HashContraseña (PBKDF2-SHA256), Iteraciones,
  DebeCambiarContraseña, FechaCreacion, CreadoPor
Claves:
  ClavePublicaAuditoria                    (RSA, para cifrar logs)
  ClavePrivadaAuditoria envuelta por cada admin/auditor
  ClavePrivadaAuditoria envuelta por la clave de recuperación   [D-27]
  ClavePrivadaFirma envuelta por cada admin
Firma: RSA-PSS sobre todo lo anterior
```

El Auditor **no recibe la clave de firma**. Como no puede modificar el archivo de usuarios, tampoco puede firmarlo, y la restricción la garantiza la criptografía, no solo la app.

Cómo cumple lo pedido en D-09:
- **Las contraseñas nunca se guardan en claro, ni se cifran de forma reversible**: se guarda solo su hash con sal. Al iniciar sesión se recalcula el hash y se compara. Es más seguro que cifrarlas.
- La **clave que abre los logs** se guarda dentro del mismo archivo, *envuelta* (cifrada) con una clave derivada de la contraseña de cada admin. Solo al iniciar sesión como admin se puede desenvolver y leer los logs.
- **Integridad**: el archivo va firmado. Para firmarlo hace falta la clave de firma, que solo un Administrador con sesión iniciada puede desenvolver. Si alguien edita el archivo a mano, por ejemplo para agregarse como admin, la firma deja de ser válida y la app lo rechaza.
- La clave pública de firma se **ancla** en el primer uso: el asistente inicial genera las claves, y la máquina guarda la huella de la clave de firma en `%LOCALAPPDATA%`. Así no se puede sustituir el archivo completo por otro firmado con otra clave sin que salga una alerta.

### 6.3 Flujo de primer uso [D-28]

1. La app no encuentra `usuarios.sec` y abre el asistente de configuración inicial.
2. Se crea el primer administrador con su contraseña.
3. Se generan las claves de auditoría y de firma.
4. Se muestra una **clave de recuperación** para imprimir y guardar en un lugar seguro (D-27). Es la única forma de recuperar los logs si se olvidan todas las contraseñas de admin. El asistente no avanza hasta que se confirma que se guardó, y se recomienda crear un segundo admin.
5. La máquina actual queda registrada como **máquina autorizada**.
6. Se crea y firma `usuarios.sec`.

### 6.4 Máquina autorizada (D-32)

- Al arrancar, la app compara `Environment.MachineName` con `MaquinaAutorizada` del archivo de usuarios firmado.
- **Si coincide**, opera con normalidad.
- **Si no coincide**:
  - no permite procesar archivos ni consultar logs;
  - registra el evento `MaquinaNoAutorizada` en el log (la clave pública permite escribir sin poder leer);
  - solo un **admin** puede iniciar sesión, y únicamente para **reautorizar** la máquina cuando se reemplazó o renombró la anterior [D-33]. El cambio queda auditado con la máquina anterior y la nueva.
- Como el archivo va firmado, nadie puede cambiar la máquina autorizada editándolo a mano.

> El nombre de la máquina no es un dato imposible de falsificar: alguien con conocimientos podría renombrar otra PC. El control evita la **diseminación accidental o casual** del ejecutable, y cualquier cambio de máquina queda registrado en el log.

---

## 7. Auditoría

### 7.1 Qué se registra (D-08: solo el trabajo realizado)

| Campo | Fuente |
|---|---|
| `Secuencia` (consecutivo del log) + `IdEvento` | App |
| `FechaHoraUtc`, `FechaHoraLocal`, `ZonaHoraria` | Reloj del sistema |
| `Usuario` (usuario de la app) y `Nivel` | Sesión |
| `Maquina` | `Environment.MachineName` |
| `CuentaWindows` | Dato extra; es compartida y no identifica a la persona |
| `VersionApp`, `PerfilReglas`, `VersionReglas` | App |
| `Accion` y `Detalle` | Ver catálogo |
| `HashAnterior` | Encadenamiento |

| Acción | Detalle registrado |
|---|---|
| `InicioSesion` / `CierreSesion` / `SesionExpirada` | — |
| `IntentosFallidosRepetidos` | Cada 5 fallos seguidos: usuario tal como se escribió (sin la contraseña) y número de intentos |
| `MaquinaNoAutorizada` / `MaquinaReautorizada` | Máquina detectada; máquina anterior y nueva |
| `ProcesoEjecutado` | Archivos de entrada (nombre + SHA-256), archivo de salida (nombre + SHA-256), número de filas, de conversiones y de errores, duración |
| `ProcesoCancelado` / `ProcesoFallido` | Etapa y motivo |
| `UsuarioCreado` / `NivelCambiado` / `ContrasenaRestablecida` / `UsuarioDesactivado` | Usuario afectado |
| `ContrasenaCambiada` | — |
| `AuditoriaConsultada` / `AuditoriaExportada` / `LogsDepurados` | Rango de fechas |
| `UsuariosConsultados` | — |

No se registra el contenido de las celdas. El detalle celda por celda queda en la hoja "Cambios" del Excel exportado.

### 7.2 Almacenamiento y cifrado
- **Un solo archivo de log** en SharePoint (D-24): `auditoria.alog`, con la ruta en `config.json`. Cada evento se **agrega al final**; nunca se reescribe lo anterior.
- Si la carpeta de SharePoint no está disponible (OneDrive detenido o sin conexión), el evento se guarda en una cola local en `%LOCALAPPDATA%` y se agrega al log en cuanto vuelve el acceso, sin perder el orden de la secuencia.
- Cada evento se cifra con **AES-256-GCM**, usando una clave de sesión que a su vez va cifrada con la **clave pública de auditoría**. La app puede *escribir* logs sin saber leerlos; solo un admin con sesión iniciada puede descifrarlos.
- **Cadena de hashes + secuencia**: un evento borrado o alterado se detecta y se marca en la pantalla de Auditoría.
- **Retención (D-11)**: la pantalla marca los eventos con más de 6 meses. Solo el admin puede depurarlos. La depuración reescribe el archivo sin esos eventos y deja como primer registro un evento `LogsDepurados`, firmado con la clave del admin, que indica el rango eliminado y el hash del último evento borrado. Así la cadena sigue siendo verificable después de depurar.

> ⚠ Con una cuenta de Windows compartida y sin instalación, nada impide físicamente borrar un archivo. El diseño garantiza que **se detecte**. El historial de versiones y la papelera de SharePoint permiten recuperarlo.

---

## 8. Fases de desarrollo

| Fase | Entregable | Depende de |
|---|---|---|
| **0. Base** | Solución, proyectos, DI, `.editorconfig`, pruebas, publicación portable, instancia única | — |
| **1. Seguridad** | Archivo de usuarios, login, niveles, asistente inicial, módulo de Usuarios, máquina autorizada | D-25, D-26, D-28, D-30, D-33 (tienen propuesta por defecto) |
| **2. Auditoría** | Log único cifrado, cadena de hashes, cola local, pantalla de Auditoría, depuración | — |
| **3. Lectura** | Carga de `.xlsx`/`.csv`, detección de hojas y encabezados, mapeo | **Excel de ejemplo** |
| **4. Motor de reglas** | Estrategias de conversión + JSON firmado + pruebas | **Reglas y resultado esperado** |
| **5. UI de proceso** | Asistente de 4 pasos, revisión de solo lectura, progreso y cancelación | 3, 4 |
| **6. Consolidación y exportación** | Excel final con sus 4 hojas | 4 |
| **7. Endurecimiento** | Archivos grandes, mensajes de error, pruebas con usuarios | — |

Las fases 1 y 2 no dependen de los Excel, así que pueden avanzar mientras llegan los ejemplos.

**Avance (2026-11-22).** Se adelantó el motor de reglas, porque con los ejemplos ya se puede verificar al 100%:
- ✔ **Fase 0**: solución, proyectos, configuración común, instancia única y publicación portable (un `.exe` de unos 65 MB).
- ✔ **Motor de Viajes e Incidencias** (fases 3, 4 y 6 sin pantallas): lectura de los reportes, reglas, validaciones por turno, salida `.xlsx` con Tabla de Excel y archivo de control. Las pruebas de aceptación reproducen las 1,641 filas de Viajes y las 115,354 de Incidencias.
- Las reglas de Viajes e Incidencias están **en código** (proyecto Dominio), con una clase por regla y pruebas. El perfil en JSON firmado (§4) se deja para cuando aparezca un tercer proceso, si sigue haciendo falta editar reglas sin recompilar.
- Siguen pendientes: auditoría (fase 2), índice de turnos procesados y las pantallas de proceso (fase 5).

**Avance (2026-11-22, fase 1).** ✔ Seguridad: archivo central `usuarios.sec` firmado, inicio de sesión (sin bloqueo; registra cada 5 intentos fallidos), tres niveles, máquina autorizada y reautorización, asistente inicial con clave de recuperación, recuperación de acceso, módulo de Usuarios y cambio de contraseña. Diferencias con este plan:
- **Cada usuario tiene sus propias claves** (RSA y ECDSA), además de las de firma y auditoría. Así puede cambiar su contraseña sin el Administrador, y el Administrador puede cambiarle el nivel sin conocer su contraseña.
- Los **intentos fallidos** se guardan en la máquina (`%LOCALAPPDATA%`), no en el archivo central.
- La columna **"Último acceso"** sale del log de auditoría (fase 2), no del archivo de usuarios.
- Quedan para la fase 2 los **eventos de auditoría** de seguridad; queda pendiente el cierre por inactividad.
- El detalle técnico está en [05-documentacion-tecnica.md](05-documentacion-tecnica.md) §2.6, §3.3, §4.4 y §9.

---

## 9. Lo que necesito para avanzar

1. **Excel de ejemplo** (2–3 archivos) y **el resultado esperado**.
2. Por cada columna a normalizar: casos de entrada → salida, con la plantilla de [02-dudas-y-riesgos.md](02-dudas-y-riesgos.md).
3. Opcional: confirmar las propuestas por defecto de D-25, D-26, D-28, D-30, D-31 y D-33. Si no hay respuesta, se avanza con ellas.
