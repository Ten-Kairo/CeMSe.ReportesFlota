<#
.SYNOPSIS
    Publica una versión nueva de CeMSe Reportes de Flota.

.DESCRIPTION
    En orden, y se detiene en el primer error:
      1. Verifica que no haya cambios sin commit y que las pruebas pasen.
      2. Sube la versión en Directory.Build.props según -Incremento (versionado semántico, ver docs/05 §7).
      3. Agrega la versión con sus notas a CHANGELOG.md y una línea al historial de docs/05.
      4. Publica el exe (Release, win-x64, un solo archivo); el target CopiarAEjecutable lo deja en Ejecutable\.
      5. Hace el commit "Versión X.Y.Z" y la etiqueta vX.Y.Z, y los sube (salvo -SinSubir).
      6. Crea el release vX.Y.Z en GitHub con el exe descargable (publicar-release.ps1), salvo -SinSubir.

    Qué número subir:
      Mayor  - obliga a actualizar todas las máquinas a la vez o cambia el formato de archivos compartidos.
      Menor  - proceso, pantalla, columna o regla nueva compatible con la versión anterior.
      Parche - corrección sin cambio de reglas.

.EXAMPLE
    .\publicar.ps1 -Incremento Menor -Notas "Salud de equipo: días fuera de base", "Calendario por turno"

.EXAMPLE
    .\publicar.ps1 -Version 2.0.0 -Notas "Nombre nuevo: CeMSe Reportes de Flota" -SinSubir
#>
[CmdletBinding(DefaultParameterSetName = 'Incremento')]
param(
    [Parameter(Mandatory, ParameterSetName = 'Incremento')]
    [ValidateSet('Mayor', 'Menor', 'Parche')]
    [string] $Incremento,

    # Versión exacta (por ejemplo, para la primera publicación con este script).
    [Parameter(Mandatory, ParameterSetName = 'Exacta')]
    [ValidatePattern('^\d+\.\d+\.\d+$')]
    [string] $Version,

    # Un elemento por cambio, en palabras del solicitante. Van a CHANGELOG.md.
    [Parameter(Mandatory)]
    [string[]] $Notas,

    # Deja el commit y la etiqueta solo en esta copia, sin subirlos a GitHub.
    [switch] $SinSubir,

    # Omite las pruebas (no recomendado; solo si ya se corrieron).
    [switch] $SinPruebas
)

$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot

$git = (Get-Command git -ErrorAction SilentlyContinue)?.Source ?? 'C:\Program Files\Git\cmd\git.exe'
function Invocar-Git { & $git @args; if ($LASTEXITCODE -ne 0) { throw "git $($args -join ' ') falló" } }
function Paso([string] $texto) { Write-Host "==> $texto" -ForegroundColor Cyan }

# 1. Árbol limpio y pruebas
Paso 'Verificando que no haya cambios sin commit'
$pendientes = & $git status --porcelain
if ($pendientes) { throw "Hay cambios sin commit. Haz commit o descártalos antes de publicar:`n$($pendientes -join "`n")" }

if (-not $SinPruebas) {
    Paso 'Ejecutando las pruebas'
    dotnet test --nologo
    if ($LASTEXITCODE -ne 0) { throw 'Las pruebas fallaron: no se publica.' }
}

# 2. Número de versión
$props = Join-Path $PSScriptRoot 'Directory.Build.props'
$contenido = Get-Content -LiteralPath $props -Raw
if ($contenido -notmatch '<Version>(\d+)\.(\d+)\.(\d+)</Version>') { throw 'No se encontró <Version>X.Y.Z</Version> en Directory.Build.props' }
$anterior = "$($Matches[1]).$($Matches[2]).$($Matches[3])"
if ($PSCmdlet.ParameterSetName -eq 'Incremento') {
    $ma, $me, $pa = [int]$Matches[1], [int]$Matches[2], [int]$Matches[3]
    switch ($Incremento) {
        'Mayor' { $ma++; $me = 0; $pa = 0 }
        'Menor' { $me++; $pa = 0 }
        'Parche' { $pa++ }
    }
    $Version = "$ma.$me.$pa"
}
if ([version]$Version -le [version]$anterior) { throw "La versión nueva ($Version) debe ser mayor que la actual ($anterior)." }
if (& $git tag --list "v$Version") { throw "Ya existe la etiqueta v$Version." }
Paso "Versión $anterior -> $Version"
Set-Content -LiteralPath $props -Value ($contenido -replace '<Version>\d+\.\d+\.\d+</Version>', "<Version>$Version</Version>") -NoNewline

# 3. CHANGELOG y documentación técnica
$hoy = Get-Date -Format 'yyyy-MM-dd'
$changelog = Join-Path $PSScriptRoot 'CHANGELOG.md'
$entrada = "## [$Version] - $hoy`n`n" + (($Notas | ForEach-Object { "- $_" }) -join "`n") + "`n`n"
$texto = Get-Content -LiteralPath $changelog -Raw
$marca = '<!-- versiones -->'
if (-not $texto.Contains($marca)) { throw "CHANGELOG.md no tiene la marca $marca" }
$texto = [regex]::Replace($texto, [regex]::Escape($marca) + '\r?\n\r?\n', { param($m) $m.Value + $entrada }, 'None', [TimeSpan]::FromSeconds(1))
Set-Content -LiteralPath $changelog -Value $texto -NoNewline
Add-Content -LiteralPath (Join-Path $PSScriptRoot 'docs\05-documentacion-tecnica.md') -Value "| $hoy | Versión **$Version** publicada con ``publicar.ps1`` (cambios en CHANGELOG.md) |"

# 4. Exe
Paso 'Publicando el exe'
dotnet publish src/CeMSe.ReportesFlota.UI -c Release -o dist/CeMSe.ReportesFlota --nologo
if ($LASTEXITCODE -ne 0) { throw 'La publicación falló.' }
$exe = Join-Path $PSScriptRoot 'Ejecutable\CeMSe.ReportesFlota.exe'
$versionExe = (Get-Item -LiteralPath $exe).VersionInfo.ProductVersion
if (-not $versionExe.StartsWith($Version)) { throw "El exe dice $versionExe, se esperaba $Version." }

# 5. Commit, etiqueta y subida
Paso "Commit y etiqueta v$Version"
Invocar-Git add Directory.Build.props CHANGELOG.md docs/05-documentacion-tecnica.md
Invocar-Git commit -q -m "Versión $Version"
Invocar-Git tag -a "v$Version" -m "Versión $Version"
if (-not $SinSubir) {
    Paso 'Subiendo a GitHub'
    Invocar-Git push origin HEAD
    Invocar-Git push origin "v$Version"
    Paso "Release v$Version en GitHub con el exe"
    & (Join-Path $PSScriptRoot 'publicar-release.ps1') -Version $Version
}

Write-Host "Listo: versión $Version en $exe" -ForegroundColor Green
