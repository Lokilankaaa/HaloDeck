; HaloDeck Windows Installer (Inno Setup 6)
; Non-admin per-user install under %LOCALAPPDATA%\Programs\HaloDeck so in-app
; resumable self-updates always retain write permissions without UAC prompts.

#ifndef MyAppVersion
  #define MyAppVersion "0.7.0-rc.2"
#endif

#ifndef MyAppVersionNumeric
  #define MyAppVersionNumeric "0.7.0.0"
#endif

#ifndef SourceDir
  #define SourceDir "..\publish\HaloDeck-win-x64"
#endif

#ifndef OutputDir
  #define OutputDir "..\artifacts"
#endif

#define MyAppName "HaloDeck"
#define MyAppPublisher "HaloDeck Contributors"
#define MyAppURL "https://github.com/Lokilankaaa/HaloDeck"
#define MyAppExeName "HaloDeck.exe"
#define HasZhCn FileExists(AddBackslash(CompilerPath) + "Languages\ChineseSimplified.isl")

[Setup]
AppId={{8B6E4A2D-5F14-4C93-9E71-2D6B8A9C4E10}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}/issues
AppUpdatesURL={#MyAppURL}/releases
VersionInfoVersion={#MyAppVersionNumeric}
VersionInfoProductName={#MyAppName}
VersionInfoProductVersion={#MyAppVersionNumeric}
VersionInfoProductTextVersion={#MyAppVersion}
DefaultDirName={localappdata}\Programs\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
LicenseFile=..\LICENSE
SetupIconFile=..\src\HaloDeck.App\Assets\app.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
UninstallDisplayName={#MyAppName}
OutputDir={#OutputDir}
OutputBaseFilename=HaloDeck-Setup-win-x64
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ShowLanguageDialog=auto
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
CloseApplications=force
CloseApplicationsFilter={#MyAppExeName}
RestartApplications=no

[Languages]
#if HasZhCn
Name: "chinesesimplified"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"
#endif
Name: "english"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
english.TaskDesktopIcon=Create a desktop shortcut
english.TaskAutoStart=Start HaloDeck minimized when Windows starts
english.GroupTasks=Additional options:
english.LaunchHaloDeck=Launch HaloDeck now
#if HasZhCn
chinesesimplified.TaskDesktopIcon=创建桌面快捷方式
chinesesimplified.TaskAutoStart=开机自动启动 HaloDeck（静默最小化到托盘）
chinesesimplified.GroupTasks=附加选项：
chinesesimplified.LaunchHaloDeck=立即启动 HaloDeck
#endif

[Tasks]
Name: "desktopicon"; Description: "{cm:TaskDesktopIcon}"; GroupDescription: "{cm:GroupTasks}"
Name: "autostart"; Description: "{cm:TaskAutoStart}"; GroupDescription: "{cm:GroupTasks}"; Flags: unchecked

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "HaloDeck"; ValueData: """{app}\{#MyAppExeName}"" --minimized"; Flags: uninsdeletevalue; Tasks: autostart

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchHaloDeck}"; Flags: nowait postinstall skipifsilent

[Code]
procedure StopUserSessionHaloDeck();
var
  ResultCode: Integer;
begin
  // Stop user-session HaloDeck UI processes without touching Session 0 HaloDeckHardwareSvc
  Exec(
    'powershell.exe',
    '-NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -Command "Get-Process -Name ''HaloDeck'',''HandheldOpti'' -ErrorAction SilentlyContinue | Where-Object { $_.SessionId -ne 0 } | Stop-Process -Force -ErrorAction SilentlyContinue"',
    '',
    SW_HIDE,
    ewWaitUntilTerminated,
    ResultCode
  );
  Sleep(450);
end;

function EscapePsSingleQuote(const Value: String): String;
begin
  Result := Value;
  StringChangeEx(Result, '''', '''''', True);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  ExePath: String;
  LockDir: String;
  ParkedPath: String;
  ResultCode: Integer;
begin
  Result := '';
  StopUserSessionHaloDeck();

  // If HaloDeckHardwareSvc (Session 0 SYSTEM) still holds an image lock on HaloDeck.exe,
  // park the locked binary aside inside the same folder so Inno Setup can lay down the new binary cleanly.
  ExePath := ExpandConstant('{app}\{#MyAppExeName}');
  if FileExists(ExePath) then
  begin
    LockDir := ExpandConstant('{app}\.old_locked_setup');
    ParkedPath := LockDir + '\{#MyAppExeName}';
    Exec(
      'powershell.exe',
      '-NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -Command "' +
      '$p=''' + EscapePsSingleQuote(ExePath) + '''; ' +
      'try { $fs=[System.IO.File]::Open($p,''Open'',''ReadWrite'',''None''); $fs.Close() } ' +
      'catch { ' +
      '  $d=''' + EscapePsSingleQuote(LockDir) + '''; ' +
      '  [System.IO.Directory]::CreateDirectory($d) | Out-Null; ' +
      '  $dst=''' + EscapePsSingleQuote(ParkedPath) + '''; ' +
      '  if (Test-Path $dst) { Remove-Item $dst -Force -ErrorAction SilentlyContinue }; ' +
      '  Move-Item -Path $p -Destination $dst -Force -ErrorAction SilentlyContinue ' +
      '}"',
      '',
      SW_HIDE,
      ewWaitUntilTerminated,
      ResultCode
    );
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssInstall then
  begin
    // Remove legacy install-local.ps1 uninstall entry to avoid duplicate items in Windows Installed Apps
    RegDeleteKeyIncludingSubkeys(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Uninstall\HaloDeck');
    RegDeleteKeyIncludingSubkeys(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Uninstall\HandheldOpti');
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then
  begin
    StopUserSessionHaloDeck();
  end;
end;
