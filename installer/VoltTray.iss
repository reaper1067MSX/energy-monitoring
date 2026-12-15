#ifndef MyAppVersion
  #define MyAppVersion "1.0.0"
#endif

#ifndef PublishDir
  #define PublishDir "..\artifacts\release\publish-win-x64"
#endif

#ifndef OutputDir
  #define OutputDir "..\artifacts\release"
#endif

#define MyAppName "VoltTray"
#define MyAppExeName "VoltTray.exe"
#define MyAppPublisher "VoltTray"
#define MyAppAumid "VoltTray.Desktop.Monitor"
#define TrayHostWindowClass "VoltTray_TrayHostWindow"

[Setup]
AppId={{9F6B4E2D-3C1A-4D88-9E12-7A4D5B8F6C10}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={localappdata}\Programs\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir={#OutputDir}
OutputBaseFilename=VoltTray-Setup-{#MyAppVersion}-win-x64
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no
SetupIconFile=..\Assets\icons\volttray.ico
UninstallDisplayIcon={app}\{#MyAppExeName}

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked
Name: "autostart"; Description: "Start VoltTray automatically with Windows"; GroupDescription: "Startup:"; Flags: unchecked
Name: "iconmode_large"; Description: "Taskbar pill next to Windows clock (Recommended)"; GroupDescription: "Default tray icon mode:"; Flags: exclusive
Name: "iconmode_short"; Description: "Classic system tray battery icon only"; GroupDescription: "Default tray icon mode:"; Flags: exclusive unchecked

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs; Excludes: "*.pdb"

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; AppUserModelID: "{#MyAppAumid}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; AppUserModelID: "{#MyAppAumid}"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "{#MyAppName}"; ValueData: """{app}\{#MyAppExeName}"""; Flags: uninsdeletevalue; Tasks: autostart

[Run]
Filename: "{app}\{#MyAppExeName}"; Parameters: "--icon-mode large"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent; Tasks: iconmode_large
Filename: "{app}\{#MyAppExeName}"; Parameters: "--icon-mode short"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent; Tasks: iconmode_short

[Code]
const
  WM_CLOSE = $0010;
  GracefulCloseTimeoutMs = 5000;
  GracefulClosePollMs = 100;

function RequestGracefulShutdown(): Boolean;
var
  HostHwnd: HWND;
  ElapsedMs: Integer;
begin
  HostHwnd := FindWindowByClassName('{#TrayHostWindowClass}');
  if HostHwnd <> 0 then
  begin
    PostMessage(HostHwnd, WM_CLOSE, 0, 0);
    ElapsedMs := 0;
    while (FindWindowByClassName('{#TrayHostWindowClass}') <> 0) and (ElapsedMs < GracefulCloseTimeoutMs) do
    begin
      Sleep(GracefulClosePollMs);
      ElapsedMs := ElapsedMs + GracefulClosePollMs;
    end;
    Result := FindWindowByClassName('{#TrayHostWindowClass}') = 0;
    Exit;
  end;
  Result := True;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  if not RequestGracefulShutdown() then
  begin
    Result := 'VoltTray is still running and could not be closed automatically. Please close VoltTray from the system tray and try again.';
    Exit;
  end;
  Result := '';
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then
  begin
    RequestGracefulShutdown();
  end;
end;
