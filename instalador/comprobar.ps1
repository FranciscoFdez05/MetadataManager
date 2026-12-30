<#
.SYNOPSIS
    Comprueba los paquetes de una arquitectura: hashes, metadatos, icono, arranque, instalación, actualización y desinstalación.
.DESCRIPTION
    Instala en una carpeta temporal y no toca los ajustes del usuario. Con -Ajustes, pensado solo para equipos
    desechables como los del CI, comprueba además que las preferencias y el menú del Explorador se comportan bien.
.PARAMETER Setup
    Instalador que se prueba; por defecto, el de la release. En un equipo con el programa instalado, usa uno
    compilado con otro AppGuid y AppName, e indica ese nombre en -Nombre.
#>
param(
    [Parameter(Mandatory)][string]$Carpeta,
    [Parameter(Mandatory)][ValidateSet('x64', 'x86', 'arm64')][string]$Arquitectura,
    [string]$SetupAnterior,
    [string]$Setup,
    [string]$Nombre = 'MetadataManager',
    [switch]$Ajustes
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$version = ([xml](Get-Content (Join-Path $root 'Directory.Build.props') -Raw -Encoding UTF8)).SelectSingleNode('//Version').InnerText
$portable = Join-Path $Carpeta "MetadataManager-$version-win-$Arquitectura-portable.exe"
$release = Join-Path $Carpeta "MetadataManager-$version-win-$Arquitectura-setup.exe"
$cli = Join-Path $Carpeta "metadatamanager-cli-$version-win-$Arquitectura.exe"
if (-not $Setup) { $Setup = $release }
$settings = Join-Path $env:APPDATA 'MetadataManager\settings.ini'
$explorerKey = 'Software\Classes\*\shell\MetadataManager.Limpiar'
$work = Join-Path ([IO.Path]::GetTempPath()) "mdm-paquetes-$([guid]::NewGuid().ToString('N'))"
$app = Join-Path $work 'instalado'
New-Item -ItemType Directory -Force $work | Out-Null

function Assert([bool]$Condition, [string]$Message) {
    if (-not $Condition) { throw "FALLO: $Message" }
    Write-Host "  ok  $(Get-Date -Format HH:mm:ss)  $Message"
}

# Busca dentro del ejecutable los bytes exactos de cada tamaño del icono.
function Test-Icon([string]$Path) {
    $latin = [Text.Encoding]::GetEncoding(28591)
    $content = $latin.GetString([IO.File]::ReadAllBytes($Path))
    $icon = [IO.File]::ReadAllBytes((Join-Path $root 'src\MetadataManager\Assets\app.ico'))
    foreach ($index in 0..([BitConverter]::ToUInt16($icon, 4) - 1)) {
        $entry = 6 + 16 * $index
        $image = $latin.GetString($icon, [BitConverter]::ToInt32($icon, $entry + 12), [BitConverter]::ToInt32($icon, $entry + 8))
        if ($content.IndexOf($image, [StringComparison]::Ordinal) -lt 0) { return $false }
    }
    return $true
}

function Test-Metadata([string]$Path) {
    $name = Split-Path $Path -Leaf
    $info = [Diagnostics.FileVersionInfo]::GetVersionInfo($Path)
    Assert ($info.ProductName.Trim() -eq 'MetadataManager') "$name, producto: $($info.ProductName)"
    Assert ($info.FileDescription.Trim().Length -gt 0) "$name, descripción: $($info.FileDescription)"
    Assert ($info.CompanyName.Trim() -eq 'FranciscoFdez05') "$name, editor: $($info.CompanyName)"
    Assert ($info.LegalCopyright.Trim() -match ('^' + [char]0xA9 + ' \d{4} FranciscoFdez05$')) "$name, copyright: $($info.LegalCopyright)"
    Assert ($info.ProductVersion.Trim() -eq $version) "$name, versión: $($info.ProductVersion)"
    Assert ($info.FileVersion.Trim() -match "^$([regex]::Escape($version))(\.0)?$") "$name, versión de archivo: $($info.FileVersion)"
    Assert (Test-Icon $Path) "$name, icono del proyecto"
}

# Abre el programa con un archivo y espera a su ventana. Sin -Cerrar se termina el proceso, que así no guarda ajustes.
function Test-Launch([string]$Path, [string]$Title, [switch]$Cerrar) {
    $sample = Join-Path $work 'nota.txt'
    [IO.File]::WriteAllText($sample, 'prueba')
    $process = Start-Process $Path -ArgumentList "`"$sample`"" -PassThru
    try {
        $limit = (Get-Date).AddSeconds(60)
        do { Start-Sleep -Milliseconds 250; $process.Refresh() }
        while (-not $process.HasExited -and -not $process.MainWindowTitle -and (Get-Date) -lt $limit)

        Assert (-not $process.HasExited) "$(Split-Path $Path -Leaf) sigue abierto"
        Assert ($process.MainWindowTitle -eq $Title) "título de la ventana: $($process.MainWindowTitle)"
        if ($Cerrar) {
            $null = $process.CloseMainWindow()
            Assert ($process.WaitForExit(20000)) 'se cierra con normalidad'
        }
    }
    finally {
        if (-not $process.HasExited) { $process.Kill(); $null = $process.WaitForExit(20000) }
    }
}

function Invoke-Setup([string]$Path, [string[]]$Options) {
    # Sin /NOCLOSEAPPLICATIONS, el instalador cierra a quien tenga abierto el programa. En las máquinas de GitHub
    # puede ser provjobd.exe, el proceso que controla el trabajo, y este se queda bloqueado y sin registro.
    $run = Start-Process $Path -ArgumentList (@('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/NOCLOSEAPPLICATIONS') + $Options) -PassThru
    if (-not $run.WaitForExit(120000)) { $run.Kill(); throw "FALLO: $(Split-Path $Path -Leaf) no termina" }
    Assert ($run.ExitCode -eq 0) "$(Split-Path $Path -Leaf) termina sin errores"
}

function Get-Installed {
    @(Get-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\*' -ErrorAction SilentlyContinue |
        Where-Object { $_.PSObject.Properties['DisplayName'] -and $_.DisplayName -eq $Nombre })
}

function Get-SettingsHash { if (Test-Path $settings) { (Get-FileHash $settings).Hash } else { 'no existe' } }

try {
    Write-Host '== Archivos'
    $sums = Get-Content (Join-Path $Carpeta 'SHA256SUMS')
    foreach ($file in $portable, $release, $cli) {
        $hash = (Get-FileHash $file -Algorithm SHA256).Hash.ToLowerInvariant()
        Assert ($sums -contains "$hash  $(Split-Path $file -Leaf)") "hash de $(Split-Path $file -Leaf)"
        Test-Metadata $file
    }

    foreach ($file in $portable, $cli) {
        $bytes = New-Object byte[] 1024
        $stream = [IO.File]::OpenRead($file)
        try { $null = $stream.Read($bytes, 0, 1024) } finally { $stream.Dispose() }
        $machine = [BitConverter]::ToUInt16($bytes, [BitConverter]::ToInt32($bytes, 0x3C) + 4)
        Assert ($machine -eq @{ x64 = 0x8664; x86 = 0x14C; arm64 = 0xAA64 }[$Arquitectura]) "$(Split-Path $file -Leaf) compilado para $Arquitectura"
    }

    Write-Host '== Línea de comandos'
    Assert ((& $cli --version) -eq $version) "versión $version"
    $photo = Join-Path $work 'foto.png'
    Add-Type -AssemblyName System.Drawing
    $bitmap = New-Object Drawing.Bitmap 8, 8
    $bitmap.Save($photo, [Drawing.Imaging.ImageFormat]::Png)
    $bitmap.Dispose()
    $result = (& $cli limpiar $photo --sin-exiftool --json) -join "`n" | ConvertFrom-Json
    Assert ($LASTEXITCODE -eq 0 -and @($result)[0].estado -eq 'completo') 'limpia una imagen'
    Assert ((Test-Path $photo) -and (Test-Path @($result)[0].resultado)) 'crea la copia limpia y conserva el original'

    Write-Host '== Portable'
    $before = Get-SettingsHash
    Test-Launch $portable "MetadataManager $version"

    Write-Host '== Instalación'
    Assert (@(Get-Installed).Count -eq 0) "no hay otra instalación de $Nombre"
    $first = if ($SetupAnterior) { $SetupAnterior } else { $Setup }
    Invoke-Setup $first "/DIR=`"$app`""
    $installed = @(Get-Installed)
    Assert ($installed.Count -eq 1) "aparece en Aplicaciones instaladas: $($installed.DisplayVersion)"
    $shortcut = Join-Path ([Environment]::GetFolderPath('Programs')) "$Nombre.lnk"
    Assert (Test-Path $shortcut) 'acceso directo en el menú Inicio'
    $exe = Join-Path $app 'MetadataManager.exe'

    if ($Ajustes) {
        # La versión anterior guarda sus preferencias al cerrarse; se cambia una para comprobar que sobrevive.
        $title = [Diagnostics.FileVersionInfo]::GetVersionInfo($exe).ProductVersion.Split('+')[0]
        $old = Start-Process $exe -PassThru
        $limit = (Get-Date).AddSeconds(60)
        do { Start-Sleep -Milliseconds 250; $old.Refresh() } while (-not $old.MainWindowTitle -and (Get-Date) -lt $limit)
        Assert ($old.MainWindowTitle -like "MetadataManager*$title") "se abre la versión anterior: $($old.MainWindowTitle)"
        $null = $old.CloseMainWindow()
        if (-not $old.WaitForExit(20000)) { $old.Kill(); throw 'FALLO: la versión anterior no se cierra' }
        Assert (Test-Path $settings) 'la versión anterior guarda sus preferencias'
        $text = (Get-Content $settings -Raw) -replace 'RenamePattern=[^\r\n]*', 'RenamePattern=prueba-{n}' -replace 'OutputMode=\w+', 'OutputMode=Copy'
        [IO.File]::WriteAllText($settings, $text)
        $before = Get-SettingsHash

        $command = [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey("$explorerKey\command")
        $command.SetValue($null, "`"$exe`" --limpiar `"%1`"")
        $command.Dispose()
        [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey("$explorerKey.Perfiles\shell\000\command").Dispose()
    }

    Write-Host '== Actualización'
    Invoke-Setup $Setup @()   # sin /DIR: debe encontrar sola la carpeta anterior
    $installed = @(Get-Installed)
    Assert ($installed.Count -eq 1) 'sigue habiendo una sola instalación'
    Assert ($installed.DisplayVersion -eq $version) "versión instalada: $($installed.DisplayVersion)"
    Assert ($installed.InstallLocation.TrimEnd('\') -eq $app) 'misma carpeta'
    Assert ($installed.URLInfoAbout -eq 'https://github.com/FranciscoFdez05') 'web del editor'
    Assert ($installed.HelpLink -eq 'https://github.com/FranciscoFdez05/MetadataManager/issues') 'web de soporte'
    Assert ((Get-FileHash $exe).Hash -eq (Get-FileHash $portable).Hash) 'el programa instalado es el nuevo'
    Assert ((Test-Path "$app\LICENSE.txt") -and (Test-Path "$app\THIRD-PARTY-NOTICES.txt")) 'licencias junto al programa'
    Assert ((Get-SettingsHash) -eq $before) 'el instalador no toca las preferencias'
    Test-Launch $exe "MetadataManager $version" -Cerrar:$Ajustes

    if ($Ajustes) {
        $text = Get-Content $settings -Raw
        Assert (($text -match 'RenamePattern=prueba-\{n\}') -and ($text -match 'OutputMode=Copy')) 'la versión nueva conserva las preferencias'
    }

    Write-Host '== Desinstalación'
    $before = Get-SettingsHash
    Invoke-Setup (Join-Path $app 'unins000.exe') @()
    # El desinstalador termina desde una copia temporal: puede tardar un momento en borrar la carpeta.
    $limit = (Get-Date).AddSeconds(20)
    while ((Test-Path $app) -and (Get-Date) -lt $limit) { Start-Sleep -Milliseconds 250 }
    Assert (-not (Test-Path $app)) 'no queda la carpeta'
    Assert (@(Get-Installed).Count -eq 0) 'no queda en Aplicaciones instaladas'
    Assert (-not (Test-Path $shortcut)) 'no queda el acceso directo'
    Assert ((Get-SettingsHash) -eq $before) 'las preferencias se conservan'
    if ($Ajustes) {
        foreach ($name in $explorerKey, "$explorerKey.Perfiles") {
            $key = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey($name)
            Assert ($null -eq $key) "se retira del menú del Explorador: $(Split-Path $name -Leaf)"
        }
    }

    Write-Host "Todo correcto: $Arquitectura" -ForegroundColor Green
}
finally {
    # Si algo falló a mitad, no se deja la instalación de prueba.
    $uninstaller = Join-Path $app 'unins000.exe'
    if (Test-Path $uninstaller) {
        $run = Start-Process $uninstaller -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART' -PassThru
        $null = $run.WaitForExit(60000)
    }
    Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue
}
