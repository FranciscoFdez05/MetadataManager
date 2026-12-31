; Instalador de MetadataManager (Inno Setup 7). Lo compila empaquetar.ps1, que define los valores de abajo.
; Se instala para el usuario actual, sin permisos de administrador.

#ifndef AppVersion
  #error Falta AppVersion (X.Y.Z)
#endif
#ifndef Arch
  #error Falta Arch (x64, x86 o arm64)
#endif
#ifndef SourceExe
  #error Falta SourceExe
#endif

; AppId identifica al programa: si cambia, las versiones nuevas se instalarían al lado de las anteriores.
; Solo las compilaciones de prueba usan otro identificador y otro nombre.
#ifndef AppGuid
  #define AppGuid "7C0E4B52-6A1D-4F0B-9E57-2D8B3A916F44"
#endif
#ifndef AppName
  #define AppName "MetadataManager"
#endif
#ifndef OutputName
  #define OutputName "MetadataManager-" + AppVersion + "-win-" + Arch + "-setup"
#endif

#define Publisher "FranciscoFdez05"
#define Repository "https://github.com/FranciscoFdez05/MetadataManager"
#define ExeName "MetadataManager.exe"

[Setup]
AppId={{{#AppGuid}}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#Publisher}
AppPublisherURL=https://github.com/{#Publisher}
AppSupportURL={#Repository}/issues
AppUpdatesURL={#Repository}/releases
AppCopyright=© {#GetDateTimeString('yyyy', '', '')} {#Publisher}
VersionInfoVersion={#AppVersion}
VersionInfoProductVersion={#AppVersion}
VersionInfoProductName={#AppName}
VersionInfoCompany={#Publisher}
VersionInfoDescription=Instalador de {#AppName}
PrivilegesRequired=lowest
DefaultDirName={autopf}\{#AppName}
DisableProgramGroupPage=yes
LicenseFile=..\LICENSE
SetupIconFile=..\src\MetadataManager\Assets\app.ico
UninstallDisplayIcon={app}\{#ExeName}
UninstallDisplayName={#AppName}
OutputBaseFilename={#OutputName}
WizardStyle=modern
MinVersion=10.0
#if Arch == "x64"
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
#elif Arch == "arm64"
ArchitecturesAllowed=arm64
ArchitecturesInstallIn64BitMode=arm64
#else
ArchitecturesAllowed=x86compatible
#endif
; El ejecutable ya va comprimido.
Compression=lzma2/fast

[Languages]
Name: "es"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#SourceExe}"; DestDir: "{app}"; DestName: "{#ExeName}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion
Source: "..\THIRD-PARTY-NOTICES.txt"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#ExeName}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#ExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#ExeName}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent
; Cuando el programa se actualiza solo, ejecuta el instalador con /SILENT /REABRIR=1 y espera que lo vuelva a abrir.
Filename: "{app}\{#ExeName}"; Flags: nowait; Check: ReopenRequested

[Code]
const
  ExplorerKey = 'Software\Classes\*\shell\MetadataManager.Limpiar';

function ReopenRequested: Boolean;
begin
  Result := WizardSilent and (ExpandConstant('{param:REABRIR|0}') = '1');
end;

{ La entrada del menú del Explorador la crea el programa: se quita al desinstalar, salvo que sea de otra copia. }
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Command: String;
begin
  if (CurUninstallStep = usUninstall)
    and RegQueryStringValue(HKCU, ExplorerKey + '\command', '', Command)
    and (Pos(Lowercase(ExpandConstant('{app}\{#ExeName}')), Lowercase(Command)) > 0) then
  begin
    RegDeleteKeyIncludingSubkeys(HKCU, ExplorerKey);
    RegDeleteKeyIncludingSubkeys(HKCU, ExplorerKey + '.Perfiles');
  end;
end;
