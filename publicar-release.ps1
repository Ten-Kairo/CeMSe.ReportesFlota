<#
.SYNOPSIS
    Crea en GitHub el release de una versión ya publicada, con su exe descargable.

.DESCRIPTION
    Usa la etiqueta vX.Y.Z (que ya debe existir en GitHub) y adjunta Ejecutable\CeMSe.ReportesFlota.exe, después de comprobar
    que el exe es exactamente de esa versión. Las notas salen de la sección de esa versión en CHANGELOG.md. GitHub agrega
    solo el código fuente de la etiqueta (.zip y .tar.gz). publicar.ps1 lo llama al final de cada publicación.

    Requiere GitHub CLI (gh) con sesión iniciada.

.EXAMPLE
    .\publicar-release.ps1 -Version 2.1.2
#>
param(
    [Parameter(Mandatory)]
    [ValidatePattern('^\d+\.\d+\.\d+$')]
    [string] $Version
)

$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot

$gh = (Get-Command gh -ErrorAction SilentlyContinue)?.Source ?? 'C:\Program Files\GitHub CLI\gh.exe'
if (-not (Test-Path -LiteralPath $gh)) { throw 'No se encontró GitHub CLI (gh). Instálalo e inicia sesión con "gh auth login".' }
$etiqueta = "v$Version"

# El exe debe ser de esta versión: no se sube uno de otra compilación.
$exe = Join-Path $PSScriptRoot 'Ejecutable\CeMSe.ReportesFlota.exe'
if (-not (Test-Path -LiteralPath $exe)) { throw "No existe $exe. Publica primero la versión con publicar.ps1." }
$versionExe = (Get-Item -LiteralPath $exe).VersionInfo.ProductVersion
if (-not $versionExe.StartsWith("$Version+")) { throw "El exe es la versión $versionExe, no la $Version." }

# Notas: la sección "## [X.Y.Z] - fecha" del CHANGELOG, hasta la siguiente versión.
$changelog = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'CHANGELOG.md') -Raw
$m = [regex]::Match($changelog, "(?ms)^## \[$([regex]::Escape($Version))\][^\r\n]*\r?\n(.*?)(?=^## \[|\z)")
if (-not $m.Success) { throw "CHANGELOG.md no tiene la sección de la versión $Version." }
$notas = $m.Groups[1].Value.Trim() + "`n`n---`n`n" +
    "**Para instalar o actualizar:** descarga ``CeMSe.ReportesFlota.exe``, cierra la aplicación y reemplaza el exe junto a ``config.json``. " +
    "Es un solo archivo autocontenido para Windows de 64 bits: no requiere instalar nada."
$archivoNotas = New-TemporaryFile
Set-Content -LiteralPath $archivoNotas -Value $notas -Encoding utf8

try {
    & $gh release view $etiqueta *> $null
    if ($LASTEXITCODE -eq 0) {
        Write-Host "El release $etiqueta ya existe: se reemplaza su exe." -ForegroundColor Yellow
        & $gh release upload $etiqueta "$exe#CeMSe.ReportesFlota.exe (Windows x64)" --clobber
    }
    else {
        & $gh release create $etiqueta "$exe#CeMSe.ReportesFlota.exe (Windows x64)" --verify-tag --title "Versión $Version" --notes-file $archivoNotas --latest
    }

    if ($LASTEXITCODE -ne 0) { throw "gh no pudo crear o actualizar el release $etiqueta." }
}
finally {
    Remove-Item -LiteralPath $archivoNotas -ErrorAction SilentlyContinue
}

Write-Host "Release $etiqueta listo con el exe $versionExe." -ForegroundColor Green
