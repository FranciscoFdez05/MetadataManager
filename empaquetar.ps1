<#
.SYNOPSIS
    Genera los archivos de una release en publish\X.Y.Z\: portables, instaladores y línea de comandos para x64, x86
    y ARM64, y SHA256SUMS.
.DESCRIPTION
    La versión sale de Directory.Build.props. Si no se indica -Iscc, descarga Inno Setup en publish\herramientas
    (sin instalarlo) y comprueba su hash.
.PARAMETER Certificado
    Huella de un certificado de firma de código instalado para el usuario actual. Si se indica, se firman todos los
    ejecutables; el programa, antes de meterlo en el instalador. El desinstalador que genera Inno Setup no se firma.
.EXAMPLE
    .\empaquetar.ps1
.EXAMPLE
    .\empaquetar.ps1 -Arquitecturas x64
#>
param(
    [ValidateSet('x64', 'x86', 'arm64')][string[]]$Arquitecturas = @('x64', 'x86', 'arm64'),
    [string]$Iscc,
    [string]$Certificado,
    [string]$SelloDeTiempo = 'http://timestamp.digicert.com'
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$publish = Join-Path $PSScriptRoot 'publish'
# Tipo de archivo publicado y proyecto del que sale.
$projects = [ordered]@{ portable = 'MetadataManager'; cli = 'MetadataManager.Cli' }
$script = Join-Path $PSScriptRoot 'instalador\MetadataManager.iss'

$props = [xml](Get-Content (Join-Path $PSScriptRoot 'Directory.Build.props') -Raw -Encoding UTF8)
$version = $props.SelectSingleNode('//Version').InnerText
$output = Join-Path $publish $version

function Get-Target([string]$Kind, [string]$Arch) {
    $file = if ($Kind -eq 'cli') { "metadatamanager-cli-$version-win-$Arch.exe" } else { "MetadataManager-$version-win-$Arch-$Kind.exe" }
    return Join-Path $output $file
}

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

# Con sello de tiempo, la firma sigue valiendo cuando caduque el certificado.
function Add-Signature([string[]]$Files) {
    if (-not $certificate) { return }
    foreach ($file in $Files) {
        $signature = Set-AuthenticodeSignature $file -Certificate $certificate -HashAlgorithm SHA256 -TimestampServer $SelloDeTiempo
        if ($signature.Status -ne 'Valid') { throw "No se pudo firmar $(Split-Path $file -Leaf): $($signature.StatusMessage)" }
    }
}

$certificate = $null
if ($Certificado) {
    $certificate = Get-Item "Cert:\CurrentUser\My\$Certificado" -ErrorAction SilentlyContinue
    if (-not $certificate) { throw "No hay ningún certificado con la huella $Certificado." }
}

if (-not $Iscc) { $Iscc = Get-InnoSetup }

# Cada arquitectura compila en su propia carpeta para poder hacerlo a la vez.
$work = Join-Path ([IO.Path]::GetTempPath()) "MetadataManager-$([guid]::NewGuid().ToString('N'))"
New-Item -ItemType Directory -Force $work | Out-Null
if (Test-Path $output) { Remove-Item "$output\MetadataManager-*.exe", "$output\SHA256SUMS" -ErrorAction SilentlyContinue }
New-Item -ItemType Directory -Force $output | Out-Null

try {
    foreach ($suffix in $projects.Keys) {
        $name = $projects[$suffix]
        $project = Join-Path $PSScriptRoot "src\$name\$name.csproj"
        Write-Host "== $name $version" -ForegroundColor Cyan
        Invoke-Parallel ($Arquitecturas | ForEach-Object {
            @{
                Name = "$suffix-$_"; File = 'dotnet'
                Arguments = "publish `"$project`" -c Release -r win-$_ -p:PublishSingleFile=true --artifacts-path `"$work\$suffix-$_`" -o `"$work\$suffix-$_\salida`" --nologo -nodeReuse:false"
            }
        })

        foreach ($arch in $Arquitecturas) {
            $target = Get-Target $suffix $arch
            Copy-Item "$work\$suffix-$arch\salida\$name.exe" $target
            Add-Signature $target
        }
    }

    Write-Host '== Instaladores' -ForegroundColor Cyan
    Invoke-Parallel ($Arquitecturas | ForEach-Object {
        $portable = Get-Target 'portable' $_
        @{
            Name = "instalador-$_"; File = $Iscc
            Arguments = "/Q /DAppVersion=$version /DArch=$_ `"/DSourceExe=$portable`" `"/O$output`" `"$script`""
        }
    })

    Add-Signature ($Arquitecturas | ForEach-Object { Get-Target 'setup' $_ })

    $lines = Get-ChildItem $output -Filter 'MetadataManager-*.exe' | Sort-Object Name | ForEach-Object {
        "$((Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant())  $($_.Name)"
    }
    [IO.File]::WriteAllText((Join-Path $output 'SHA256SUMS'), ($lines -join "`n") + "`n")

    Get-ChildItem $output | Select-Object Name, @{ n = 'MB'; e = { [math]::Round($_.Length / 1MB, 1) } } | Format-Table | Out-Host
}
finally {
    Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue
}
