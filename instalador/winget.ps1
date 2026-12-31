<#
.SYNOPSIS
    Genera en publish\winget\ los manifiestos de winget de una versión ya publicada en GitHub.
.DESCRIPTION
    Los hashes salen del SHA256SUMS de la release, así que hay que ejecutarlo después de publicarla. No envía nada:
    para que winget la ofrezca hay que mandar la carpeta generada a https://github.com/microsoft/winget-pkgs.
.PARAMETER Version
    Versión publicada, sin la «v». Por defecto, la de Directory.Build.props.
.PARAMETER Sumas
    Ruta de un SHA256SUMS local; por defecto se descarga el de la release.
.EXAMPLE
    .\instalador\winget.ps1 -Version 2.4.0
#>
param(
    [ValidatePattern('^\d+\.\d+\.\d+$')][string]$Version,
    [string]$Sumas
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$root = Split-Path $PSScriptRoot
if (-not $Version) {
    $Version = ([xml](Get-Content (Join-Path $root 'Directory.Build.props') -Raw -Encoding UTF8)).SelectSingleNode('//Version').InnerText
}

$id = 'FranciscoFdez05.MetadataManager'
$repository = 'https://github.com/FranciscoFdez05/MetadataManager'
$release = "$repository/releases/download/v$Version"
$schema = '1.9.0'

if ($Sumas) { $lines = Get-Content $Sumas }
else {
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    $content = (Invoke-WebRequest "$release/SHA256SUMS" -UseBasicParsing).Content
    if ($content -is [byte[]]) { $content = [Text.Encoding]::UTF8.GetString($content) }
    $lines = $content -split "`n"
}

# El identificador con el que Inno Setup registra el programa: permite a winget reconocerlo ya instalado.
$guid = [regex]::Match((Get-Content (Join-Path $PSScriptRoot 'MetadataManager.iss') -Raw), '#define AppGuid "([^"]+)"').Groups[1].Value
if (-not $guid) { throw 'No se encuentra AppGuid en MetadataManager.iss.' }

$installers = foreach ($arch in 'x64', 'x86', 'arm64') {
    $file = "MetadataManager-$Version-win-$arch-setup.exe"
    $line = $lines | Where-Object { $_ -match "^([0-9a-f]{64})  $([regex]::Escape($file))\s*$" } | Select-Object -First 1
    if (-not $line) { throw "SHA256SUMS no incluye $file." }
    "- Architecture: $arch`n  InstallerUrl: $release/$file`n  InstallerSha256: $($line.Substring(0, 64).ToUpperInvariant())"
}

$folder = Join-Path $root "publish\winget\manifests\f\FranciscoFdez05\MetadataManager\$Version"
New-Item -ItemType Directory -Force $folder | Out-Null

function Write-Manifest([string]$Name, [string]$Type, [string]$Body) {
    $text = "# yaml-language-server: `$schema=https://aka.ms/winget-manifest.$Type.$schema.schema.json`n`n" +
        "PackageIdentifier: $id`nPackageVersion: $Version`n$($Body.Trim())`nManifestType: $Type`nManifestVersion: $schema`n"
    [IO.File]::WriteAllText((Join-Path $folder $Name), ($text -replace "`r", ''), (New-Object Text.UTF8Encoding $false))
}

Write-Manifest "$id.yaml" 'version' 'DefaultLocale: es-ES'

Write-Manifest "$id.installer.yaml" 'installer' @"
InstallerType: inno
Scope: user
MinimumOSVersion: 10.0.0.0
UpgradeBehavior: install
ProductCode: '{$guid}_is1'
Installers:
$($installers -join "`n")
"@

$common = @"
Publisher: FranciscoFdez05
PublisherUrl: https://github.com/FranciscoFdez05
PublisherSupportUrl: $repository/issues
PackageName: MetadataManager
PackageUrl: $repository
License: MIT
LicenseUrl: $repository/blob/main/LICENSE
ReleaseNotesUrl: $repository/releases/tag/v$Version
"@

Write-Manifest "$id.locale.es-ES.yaml" 'defaultLocale' @"
PackageLocale: es-ES
$common
ShortDescription: Lee, edita y borra metadatos de fotos, vídeos, PDF y documentos de Office.
Moniker: metadatamanager
Tags:
- exif
- metadata
- metadatos
- privacidad
- privacy
"@

Write-Manifest "$id.locale.en-US.yaml" 'locale' @"
PackageLocale: en-US
$common
ShortDescription: Read, edit and remove metadata from photos, videos, PDF and Office documents.
"@

Write-Host "Listo: $folder" -ForegroundColor Green
