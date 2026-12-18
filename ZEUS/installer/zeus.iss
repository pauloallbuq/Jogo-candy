; ZEUS installer (Inno Setup 6). Build with installer\build.ps1, which publishes the app first.
#ifndef AppVersion
  #define AppVersion "0.9.1"
#endif
#ifndef PublishDir
  #define PublishDir "..\artifacts\publish"
#endif

[Setup]
AppId={{6B1E7C5A-2F3D-4E8B-9A41-5D7C0E2B9F13}
AppName=ZEUS
AppVersion={#AppVersion}
AppPublisher=ZEUS
DefaultDirName={autopf}\ZEUS
DefaultGroupName=ZEUS
DisableProgramGroupPage=yes
OutputDir=..\artifacts
OutputBaseFilename=ZEUS-Setup-{#AppVersion}-x64
Compression=lzma2/max
SolidCompression=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
PrivilegesRequired=admin
WizardStyle=modern
UninstallDisplayIcon={app}\ZEUS.exe
CloseApplications=yes

[Languages]
Name: "pt"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs; Excludes: "*.pdb"

[Icons]
Name: "{group}\ZEUS"; Filename: "{app}\ZEUS.exe"
Name: "{group}\{cm:UninstallProgram,ZEUS}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\ZEUS"; Filename: "{app}\ZEUS.exe"; Tasks: desktopicon

[Registry]
; "Iniciar com o Windows" is written by the app itself; remove it on uninstall.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "ZEUS"; Flags: uninsdeletevalue dontcreatekey

[Run]
Filename: "{app}\ZEUS.exe"; Description: "{cm:LaunchProgram,ZEUS}"; Flags: nowait postinstall skipifsilent
Filename: "https://github.com/nefarius/ViGEmBus/releases"; Description: "Abrir download do ViGEmBus (opcional, só para o Controle Virtual)"; Flags: shellexec postinstall skipifsilent unchecked

[UninstallRun]
Filename: "{cmd}"; Parameters: "/C taskkill /IM ZEUS.exe /F"; Flags: runhidden; RunOnceId: "KillZeus"

[Code]
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if (CurUninstallStep = usPostUninstall) and DirExists(ExpandConstant('{userappdata}\ZEUS')) then
    if MsgBox('Apagar também perfis, configurações e logs do ZEUS (%APPDATA%\ZEUS)?', mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
      DelTree(ExpandConstant('{userappdata}\ZEUS'), True, True, True);
end;
