#define MyAppName "ghost.ggCHECKER"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "ghost.gg"

[Setup]
AppId={{2F4C7A19-6D3E-4B85-9A0C-5E1D8B3F6A27}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
OutputDir=..\outputs
OutputBaseFilename=ghost.ggCHECKER-{#MyAppVersion}-setup
SetupIconFile=..\src\app.ico
UninstallDisplayIcon={app}\ghost.ggCHECKER.exe
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin

[Languages]
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"

[Tasks]
Name: "desktopicon"; Description: "Создать ярлык на рабочем столе"; Flags: unchecked

[Files]
Source: "..\outputs\ghost.ggCHECKER-1.0.0-win-x64-selfcontained\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\ghost.ggCHECKER.exe"; WorkingDir: "{app}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\ghost.ggCHECKER.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\ghost.ggCHECKER.exe"; Description: "Запустить {#MyAppName}"; Flags: nowait postinstall skipifsilent shellexec
