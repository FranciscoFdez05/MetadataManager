<#
.SYNOPSIS
    Compila MetadataManager, pasa las pruebas y genera el ejecutable único en publish\.
.EXAMPLE
    .\compilar.ps1                Compila, prueba y publica.
.EXAMPLE
    .\compilar.ps1 -SinPublicar   Solo compila y prueba.
#>
param([switch]$SinPublicar)

$ErrorActionPreference = 'Stop'
$solution = Join-Path $PSScriptRoot 'MetadataManager.sln'
$project = Join-Path $PSScriptRoot 'src\MetadataManager\MetadataManager.csproj'
$output = Join-Path $PSScriptRoot 'publish'

function Invoke-DotNet {
    & dotnet @args
    if ($LASTEXITCODE -ne 0) { throw "Falló: dotnet $($args -join ' ')" }
}

$sdk = $null
if (Get-Command dotnet -ErrorAction SilentlyContinue) {
    $sdk = & dotnet --list-sdks | Where-Object { [int]($_ -split '\.')[0] -ge 10 } | Select-Object -Last 1
}
if (-not $sdk) { throw 'Hace falta el SDK de .NET 10 o posterior: https://dotnet.microsoft.com/download' }

# global.json se busca desde la carpeta actual.
Push-Location $PSScriptRoot
try {
    Write-Host "== Compilar (SDK $sdk)" -ForegroundColor Cyan
    Invoke-DotNet build $solution -c Release -warnaserror --nologo

    Write-Host '== Probar' -ForegroundColor Cyan
    Invoke-DotNet test $solution -c Release --no-build --nologo

    if (-not $SinPublicar) {
        Write-Host '== Publicar' -ForegroundColor Cyan
        Invoke-DotNet publish $project -c Release -r win-x64 -p:PublishSingleFile=true -o $output --nologo
        Write-Host "Listo: $(Join-Path $output 'MetadataManager.exe')" -ForegroundColor Green
    }
}
finally {
    Pop-Location
}
