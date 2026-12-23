<#
.SYNOPSIS
    Ejecuta comprobar.ps1 en el CI separado del agente, con un tiempo límite y diagnóstico.
.DESCRIPTION
    La salida va a un archivo y no a la consola del agente: así un bloqueo no se lleva por delante el registro.
    Si se agota el tiempo, deja en diagnostico\ los procesos abiertos y una captura de la pantalla.
#>
param(
    [Parameter(Mandatory)][string]$Arquitectura,
    [int]$Segundos = 150
)

$ErrorActionPreference = 'Stop'
$folder = Join-Path (Split-Path $PSScriptRoot) 'diagnostico'
New-Item -ItemType Directory -Force $folder | Out-Null
$log = Join-Path $folder 'salida.txt'
$script = Join-Path $PSScriptRoot 'comprobar.ps1'

# Sin redirección en Start-Process: con ella, el proceso heredaría las tuberías del agente.
$command = "powershell -NoProfile -ExecutionPolicy Bypass -File `"$script`" -Carpeta paquetes -Arquitectura $Arquitectura -SetupAnterior anterior\anterior-$Arquitectura.exe -Ajustes"
$run = Start-Process cmd -ArgumentList "/c $command > `"$log`" 2>&1" -WindowStyle Hidden -PassThru
$null = $run.Handle
$finished = $run.WaitForExit($Segundos * 1000)
Get-Content $log

if (-not $finished) {
    Write-Host "== Sin terminar tras $Segundos s"
    $since = (Get-Date).AddSeconds(-$Segundos - 30)
    Get-CimInstance Win32_Process | Where-Object { $_.CreationDate -gt $since } | ForEach-Object {
        $process = Get-Process -Id $_.ProcessId -ErrorAction SilentlyContinue
        '{0:HH:mm:ss} pid={1} padre={2} ventana="{3}" {4}' -f $_.CreationDate, $_.ProcessId, $_.ParentProcessId, $process.MainWindowTitle, $_.CommandLine
    } | Tee-Object (Join-Path $folder 'procesos.txt')

    try {
        Add-Type -AssemblyName System.Windows.Forms, System.Drawing
        $area = [Windows.Forms.SystemInformation]::VirtualScreen
        $bitmap = New-Object Drawing.Bitmap $area.Width, $area.Height
        [Drawing.Graphics]::FromImage($bitmap).CopyFromScreen($area.Location, [Drawing.Point]::Empty, $area.Size)
        $bitmap.Save((Join-Path $folder 'pantalla.png'))
    }
    catch { Write-Host "Sin captura: $_" }

    & taskkill.exe /T /F /PID $run.Id | Out-Null
    exit 1
}

exit $run.ExitCode
