<#
.SYNOPSIS
    Genera los archivos de una release en publish\vX.Y.Z\: portables e instaladores para x64, x86 y ARM64, y SHA256SUMS.
.DESCRIPTION
    La versión sale de Directory.Build.props. Si no se indica -Iscc, descarga Inno Setup en publish\herramientas
    (sin instalarlo) y comprueba su hash.
.EXAMPLE
    .\empaquetar.ps1
.EXAMPLE
    .\empaquetar.ps1 -Arquitecturas x64
#>
param(
    [ValidateSet('x64', 'x86', 'arm64')][string[]]$Arquitecturas = @('x64', 'x86', 'arm64'),
    [string]$Iscc
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$publish = Join-Path $PSScriptRoot 'publish'
$project = Join-Path $PSScriptRoot 'src\MetadataManager\MetadataManager.csproj'
$script = Join-Path $PSScriptRoot 'instalador\MetadataManager.iss'

$props = [xml](Get-Content (Join-Path $PSScriptRoot 'Directory.Build.props') -Raw -Encoding UTF8)
$version = $props.SelectSingleNode('//Version').InnerText
$output = Join-Path $publish "v$version"

function Get-InnoSetup {
    $folder = Join-Path $publish 'herramientas\innosetup-7.1.1'
    $compiler = Join-Path $folder 'ISCC.exe'
    if (Test-Path $compiler) { return $compiler }

    New-Item -ItemType Directory -Force $folder | Out-Null
    $setup = Join-Path $publish 'herramientas\innosetup-7.1.1-x64.exe'
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    Invoke-WebRequest 'https://github.com/jrsoftware/issrc/releases/download/is-7_1_1/innosetup-7.1.1-x64.exe' -OutFile $setup -UseBasicParsing
    if ((Get-FileHash $setup -Algorithm SHA256).Hash -ne '8a5a6711c3766a6e5fb74f280ba0e3551e719ce94538d901fdbd1f8f9920b3f0') {
        throw 'El hash de Inno Setup no coincide.'
    }

    $run = Start-Process $setup -ArgumentList '/PORTABLE=1', '/CURRENTUSER', '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', "/DIR=`"$folder`"" -Wait -PassThru
    if ($run.ExitCode -ne 0) { throw "No se pudo extraer Inno Setup ($($run.ExitCode))." }
    return $compiler
}

# Ejecuta varias órdenes a la vez y falla si falla alguna.
function Invoke-Parallel([object[]]$Commands) {
    $running = foreach ($command in $Commands) {
        $log = Join-Path $work "$($command.Name).log"
        $process = Start-Process $command.File -ArgumentList $command.Arguments -PassThru -WindowStyle Hidden `
            -WorkingDirectory $PSScriptRoot -RedirectStandardOutput $log -RedirectStandardError "$log.err"
        $null = $process.Handle   # sin esto, ExitCode queda vacío
        [pscustomobject]@{ Name = $command.Name; Process = $process; Log = $log }
    }

    foreach ($item in $running) {
        $item.Process.WaitForExit()
        if ($item.Process.ExitCode -ne 0) {
            Get-Content $item.Log, "$($item.Log).err" | Write-Host
            throw "Falló: $($item.Name)"
        }
    }
}

if (-not $Iscc) { $Iscc = Get-InnoSetup }

# Cada arquitectura compila en su propia carpeta para poder hacerlo a la vez.
$work = Join-Path ([IO.Path]::GetTempPath()) "MetadataManager-$([guid]::NewGuid().ToString('N'))"
New-Item -ItemType Directory -Force $work | Out-Null
if (Test-Path $output) { Remove-Item "$output\MetadataManager-v*.exe", "$output\SHA256SUMS" -ErrorAction SilentlyContinue }
New-Item -ItemType Directory -Force $output | Out-Null

try {
    Write-Host "== Portables v$version" -ForegroundColor Cyan
    Invoke-Parallel ($Arquitecturas | ForEach-Object {
        @{
            Name = "publicar-$_"; File = 'dotnet'
            Arguments = "publish `"$project`" -c Release -r win-$_ -p:PublishSingleFile=true --artifacts-path `"$work\$_`" -o `"$work\$_\salida`" --nologo -nodeReuse:false"
        }
    })

    foreach ($arch in $Arquitecturas) {
        Copy-Item "$work\$arch\salida\MetadataManager.exe" (Join-Path $output "MetadataManager-v$version-win-$arch-portable.exe")
    }

    Write-Host '== Instaladores' -ForegroundColor Cyan
    Invoke-Parallel ($Arquitecturas | ForEach-Object {
        $portable = Join-Path $output "MetadataManager-v$version-win-$_-portable.exe"
        @{
            Name = "instalador-$_"; File = $Iscc
            Arguments = "/Q /DAppVersion=$version /DArch=$_ `"/DSourceExe=$portable`" `"/O$output`" `"$script`""
        }
    })

    $lines = Get-ChildItem $output -Filter 'MetadataManager-v*.exe' | Sort-Object Name | ForEach-Object {
        "$((Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant())  $($_.Name)"
    }
    [IO.File]::WriteAllText((Join-Path $output 'SHA256SUMS'), ($lines -join "`n") + "`n")

    Get-ChildItem $output | Select-Object Name, @{ n = 'MB'; e = { [math]::Round($_.Length / 1MB, 1) } } | Format-Table | Out-Host
}
finally {
    Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue
}
