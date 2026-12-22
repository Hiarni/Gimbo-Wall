; Gimbo Wall – Setup (Inno Setup 6). Bau: ISCC /DAppVersion=<Version> GimboWall.iss, erwartet publish-win64\

#define AppName "Gimbo Wall"
#define AppPublisher "Hiarni"
#define AppURL "https://github.com/Hiarni/Gimbo-Wall"
#define AppExeName "GimboWall.exe"

[Setup]
; Eigene AppId, damit sich Gimbo Wall und CyberWall nicht in die Quere kommen
AppId={{5044DAB7-1127-4A6D-8FF9-42E1027A7276}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppPublisher}
AppPublisherURL={#AppURL}
AppSupportURL={#AppURL}/issues
AppUpdatesURL={#AppURL}/releases
AppCopyright=© 2026 Hiarni · CyberWall © CyberGems · GPL-3.0
VersionInfoVersion={#AppVersion}
DefaultDirName={autopf}\{#AppName}
; Always Program Files: the elevated app refuses to start from a folder that normal users can write to.
DisableDirPage=yes
UsePreviousAppDir=no
DisableProgramGroupPage=yes
OutputDir=.
OutputBaseFilename=Gimbo-Wall-Setup-v{#AppVersion}
SetupIconFile=.\src\GimboWall.UI\Assets\GimboWall.ico
; Without this, Inno leaves DisplayIcon empty and Windows shows a generic icon in Apps.
UninstallDisplayIcon={app}\GimboWall.exe,0
; Name without version in Apps; the version shows in the details.
UninstallDisplayName={#AppName}
WizardSmallImageFile=.\installer\installerWizardSmall.bmp
WizardImageFile=.\installer\installerWizard.bmp
LicenseFile=.\LICENSE
Compression=lzma
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
CloseApplications=yes
RestartApplications=no
; A cancel mid-copy leaves old and new files mixed (Inno does not restore replaced files) and nothing starts.
AllowCancelDuringInstall=no

[Languages]
Name: "german"; MessagesFile: "compiler:Languages\German.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
german.CreateShortcutGroup=Verknüpfungen anlegen:
german.GimboWallShortcut=Gimbo Wall auf dem Desktop
german.OptionsGroup=Optionen:
german.RunAtStartup=Gimbo Wall mit Windows starten
german.CloseBeforeUninstall=Gimbo Wall läuft noch. Im Infobereich über das Symbol von Gimbo Wall „Beenden“ wählen und dann „Wiederholen“ klicken.
german.StopServiceBeforeUninstall=Der Dienst „Gimbo Wall Firewall“ läuft noch. Ihn in der Windows-App „Dienste“ beenden und dann „Wiederholen“ klicken.
german.ServiceDidNotStop=Der Dienst „Gimbo Wall Firewall“ hat nicht angehalten, daher wurde nichts geändert. Ihn in der Windows-App „Dienste“ beenden oder ein paar Minuten warten und das Setup erneut starten. Hilft das nicht, Windows neu starten.
german.ServiceStatusUnknownBeforeUninstall=Das Deinstallationsprogramm konnte nicht prüfen, ob der Dienst „Gimbo Wall Firewall“ beendet ist. Den Status in der Windows-App „Dienste“ prüfen und dann „Wiederholen“ klicken.

english.CreateShortcutGroup=Create shortcuts:
english.GimboWallShortcut=Gimbo Wall on the desktop
english.OptionsGroup=Options:
english.RunAtStartup=Run Gimbo Wall when Windows starts
english.CloseBeforeUninstall=Gimbo Wall is still running. Choose Exit from the Gimbo Wall icon menu in the notification area, then click Retry.
english.StopServiceBeforeUninstall=The Gimbo Wall Firewall service is still running. Stop it in the Windows Services app, then click Retry.
english.ServiceDidNotStop=The Gimbo Wall Firewall service did not stop, so nothing was changed. Stop it in the Windows Services app, or wait a few minutes, and run the setup again. If that does not help, restart Windows.
english.ServiceStatusUnknownBeforeUninstall=The uninstaller could not verify that the Gimbo Wall Firewall service has stopped. Check its status in the Windows Services app, then click Retry.

[Tasks]
; Only offered on a fresh install: an update keeps what the user changed since (deleted icon, autostart turned off).
Name: "desktopicon"; Description: "{cm:GimboWallShortcut}"; GroupDescription: "{cm:CreateShortcutGroup}"; Check: not WasInstalled
Name: "startup"; Description: "{cm:RunAtStartup}"; GroupDescription: "{cm:OptionsGroup}"; Check: not WasInstalled

[Files]
Source: ".\publish-win64\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs uninsrestartdelete

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExeName}"; IconFilename: "{app}\Assets\GimboWall.ico"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExeName}"; Tasks: desktopicon; IconFilename: "{app}\Assets\GimboWall.ico"
; Startup uses a Task Scheduler entry so the app can start elevated without a UAC prompt

[Registry]
; Clean up any legacy AppCompatFlags from older installers that forced HIGHDPIAWARE (locks app to System 96 DPI)
Root: HKLM; Subkey: "Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers"; ValueType: none; ValueName: "{app}\{#AppExeName}"; Flags: deletevalue uninsdeletevalue
Root: HKCU; Subkey: "Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers"; ValueType: none; ValueName: "{app}\{#AppExeName}"; Flags: deletevalue uninsdeletevalue

[Run]
; The app creates its startup task and rules itself: schtasks.exe or netsh.exe from a setup looks like a dropper to scanners.
Filename: "{app}\{#AppExeName}"; Parameters: "--register-startup"; Tasks: startup; Flags: runhidden; Check: not WasInstalled
; The optional service must run the new files (older custom folder) and depend on the Windows Firewall service.
Filename: "{sys}\sc.exe"; Parameters: "config GimboWall binPath= ""\""{app}\GimboWall.Service.exe\"""" depend= MpsSvc"; Flags: runhidden; Check: GimboWallServiceExists
; Restarted after a crash (the last restart repeats every minute): the recovery task only opens the network again, the PC would stay unprotected until the next boot.
Filename: "{sys}\sc.exe"; Parameters: "failure GimboWall reset= 86400 actions= restart/10000/restart/60000"; Flags: runhidden; Check: GimboWallServiceExists
; The optional service was stopped for the update (PrepareToInstall); bring it back.
Filename: "{sys}\sc.exe"; Parameters: "start GimboWall"; Flags: runhidden; Check: ServiceWasRunning
Filename: "{app}\{#AppExeName}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall runascurrentuser

[UninstallRun]
; The optional service (installer\install.ps1) would otherwise keep running from a deleted folder.
Filename: "{sys}\sc.exe"; Parameters: "stop GimboWall"; Flags: runhidden; RunOnceId: "StopService"
Filename: "{sys}\sc.exe"; Parameters: "delete GimboWall"; Flags: runhidden; RunOnceId: "DeleteService"
; Restore the firewall policy first: the app may have left the machine in default-deny. Outbound only: netsh's
; firewallpolicy would also set every profile to block inbound, over the user's own setting.
Filename: "{sys}\WindowsPowerShell\v1.0\powershell.exe"; Parameters: "-NoProfile -NonInteractive -WindowStyle Hidden -Command ""$env:PSModulePath=$env:SystemRoot+'\System32\WindowsPowerShell\v1.0\Modules'; Set-NetFirewallProfile -All -DefaultOutboundAction Allow"""; Flags: runhidden; RunOnceId: "RestoreFirewallPolicy"
Filename: "{sys}\schtasks.exe"; Parameters: "delete /tn ""GimboWall"" /f"; Flags: runhidden; RunOnceId: "RemoveStartupTask"
Filename: "{sys}\schtasks.exe"; Parameters: "delete /tn ""GimboWall Recovery"" /f"; Flags: runhidden; RunOnceId: "RemoveRecoveryTask"
Filename: "{sys}\WindowsPowerShell\v1.0\powershell.exe"; Parameters: "-NoProfile -NonInteractive -WindowStyle Hidden -Command ""$env:PSModulePath=$env:SystemRoot+'\System32\WindowsPowerShell\v1.0\Modules'; Get-NetFirewallRule -DisplayName 'GimboWall-*' -ErrorAction SilentlyContinue | Remove-NetFirewallRule -ErrorAction SilentlyContinue"""; Flags: runhidden; RunOnceId: "RemoveFirewallRules"

[UninstallDelete]
; Copies for the editor or Explorer (log, update package) are readable by all users; the data folder itself stays.
Type: filesandordirs; Name: "{commonappdata}\GimboWall-Copies"

[Code]
const
  SC_MANAGER_CONNECT = 1;
  SERVICE_QUERY_STATUS = 4;
  SERVICE_STOPPED = 1;
  SERVICE_STOP_PENDING = 3;
  ERROR_SERVICE_DOES_NOT_EXIST = 1060;
  UninstallKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{5044DAB7-1127-4A6D-8FF9-42E1027A7276}_is1';

type
  TServiceStatus = record
    ServiceType: Cardinal;
    CurrentState: Cardinal;
    ControlsAccepted: Cardinal;
    Win32ExitCode: Cardinal;
    ServiceSpecificExitCode: Cardinal;
    CheckPoint: Cardinal;
    WaitHint: Cardinal;
  end;

var
  PreviousInstall: Boolean;
  ServiceStoppedForUpdate: Boolean;
  InstallSucceeded: Boolean;
  AppWasRunning: Boolean;

function OpenSCManager(MachineName, DatabaseName: LongWord; DesiredAccess: Cardinal): THandle;
  external 'OpenSCManagerW@advapi32.dll stdcall';
function OpenService(Manager: THandle; ServiceName: String; DesiredAccess: Cardinal): THandle;
  external 'OpenServiceW@advapi32.dll stdcall';
function QueryServiceStatus(Service: THandle; var Status: TServiceStatus): Integer;
  external 'QueryServiceStatus@advapi32.dll stdcall';
function CloseServiceHandle(Handle: THandle): Integer;
  external 'CloseServiceHandle@advapi32.dll stdcall';

function GimboWallServiceState: Cardinal;
var
  Manager, Service: THandle;
  Status: TServiceStatus;
  ErrorCode: Integer;
begin
  { Zero means the status could not be verified. }
  Result := 0;
  Manager := OpenSCManager(0, 0, SC_MANAGER_CONNECT);
  if Manager = 0 then
  begin
    Log('Could not open the Service Control Manager. Error ' + IntToStr(DLLGetLastError));
    Exit;
  end;

  try
    Service := OpenService(Manager, 'GimboWall', SERVICE_QUERY_STATUS);
    if Service = 0 then
    begin
      ErrorCode := DLLGetLastError;
      if ErrorCode = ERROR_SERVICE_DOES_NOT_EXIST then
        Result := SERVICE_STOPPED
      else
        Log('Could not open the GimboWall service. Error ' + IntToStr(ErrorCode));
      Exit;
    end;

    try
      if QueryServiceStatus(Service, Status) <> 0 then
        Result := Status.CurrentState
      else
        Log('Could not query the GimboWall service. Error ' + IntToStr(DLLGetLastError));
    finally
      CloseServiceHandle(Service);
    end;
  finally
    CloseServiceHandle(Manager);
  end;
end;

{ Asks the optional service to stop and waits up to 15 seconds. A service still stopping is waited for up to 3.5 minutes
  more: with hundreds of rules its cleanup takes longer, and an update given up then left it stopped until the next boot.
  Returns the last known state. }
function StopGimboWallService: Cardinal;
var
  ResultCode, I: Integer;
begin
  Exec(ExpandConstant('{sys}\sc.exe'), 'stop GimboWall', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Result := GimboWallServiceState;
  I := 0;
  while (Result <> SERVICE_STOPPED) and (I < 30) do
  begin
    Sleep(500);
    Result := GimboWallServiceState;
    I := I + 1;
  end;
  // Waited in PowerShell, not with Sleep: Exec keeps the setup window responsive. Also until the process is gone: past its
  // own limit the host reports "stopped" while the cleanup still runs and its files are in use.
  if Result = SERVICE_STOP_PENDING then
  begin
    // The process the service manager started, by its id while the service is still stopping: any user can start a program of
    // that name, and a service registered from an older folder runs from another path. The id from sc.exe, which needs no WMI;
    // checked by name at the end, so an id Windows gave to another program meanwhile does not abort the setup.
    Exec(ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe'),
      '-NoProfile -NonInteractive -WindowStyle Hidden -Command "$env:PSModulePath=$env:SystemRoot+''\System32\WindowsPowerShell\v1.0\Modules''; ' +
      '$m = [regex]::Match(((sc.exe queryex GimboWall) -join '' ''), ''PID\s*:\s*(\d+)''); $id = 0; if ($m.Success) { $id = [int]$m.Groups[1].Value }; ' +
      'try { (Get-Service -Name ''GimboWall'' -ErrorAction Stop).WaitForStatus(''Stopped'', ''00:03:30'') } catch { }; ' +
      'if ($id) { Wait-Process -Id $id -Timeout 60 -ErrorAction SilentlyContinue; ' +
      'if (Get-Process -Id $id -ErrorAction SilentlyContinue | Where-Object ProcessName -eq ''GimboWall.Service'') { exit 1 } }; exit 0"',
      '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    // A process still running counts as not stopped, even when the service manager already says so: its files are in use.
    if ResultCode <> 0 then
      Result := SERVICE_STOP_PENDING
    else
      Result := GimboWallServiceState;
  end;
end;

function WasInstalled: Boolean;
begin
  Result := PreviousInstall;
end;

function ServiceWasRunning: Boolean;
begin
  Result := ServiceStoppedForUpdate;
end;

{ False only when the optional service is surely not installed; a fresh install spawns no sc.exe. }
function GimboWallServiceExists: Boolean;
var
  Manager, Service: THandle;
begin
  Result := True;
  Manager := OpenSCManager(0, 0, SC_MANAGER_CONNECT);
  if Manager = 0 then
    Exit;
  try
    Service := OpenService(Manager, 'GimboWall', SERVICE_QUERY_STATUS);
    if Service <> 0 then
      CloseServiceHandle(Service)
    else
      Result := DLLGetLastError <> ERROR_SERVICE_DOES_NOT_EXIST;
  finally
    CloseServiceHandle(Manager);
  end;
end;

function InitializeSetup: Boolean;
begin
  { 64-bit install mode writes the uninstall key to the 64-bit view; also look at the 32-bit one. }
  PreviousInstall := RegKeyExists(HKLM64, UninstallKey) or RegKeyExists(HKLM32, UninstallKey);
  Result := True;
end;

{ Any program can create the app's mutex; only a real GimboWall.exe from the install folder counts. }
function GimboWallAppRunning: Boolean;
var
  Locator, Wmi, Procs: Variant;
  ExePath: String;
begin
  try
    Locator := CreateOleObject('WbemScripting.SWbemLocator');
    Wmi := Locator.ConnectServer('.', 'root\CIMV2');
    ExePath := ExpandConstant('{app}\{#AppExeName}');
    StringChangeEx(ExePath, '\', '\\', True);
    Procs := Wmi.ExecQuery('SELECT ProcessId FROM Win32_Process WHERE ExecutablePath = ''' + ExePath + '''');
    Result := Procs.Count > 0;
  except
    Result := CheckForMutexes('Global\GimboWall_SingleInstance_Mutex');
  end;
end;

{ The app that started this update ends on its own, but removes its rules first: with hundreds of them that takes longer than
  the Restart Manager waits, which then cancels the update without a word. }
procedure WaitForUpdatedApp(ExePath: String);
var
  ResultCode: Integer;
begin
  if ExpandConstant('{param:GWUPDATE|0}') <> '1' then
    Exit;
  StringChangeEx(ExePath, '''', '''''', True);
  // In PowerShell, not with Sleep: Exec keeps the setup window responsive.
  Exec(ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe'),
    '-NoProfile -NonInteractive -WindowStyle Hidden -Command "$env:PSModulePath=$env:SystemRoot+''\System32\WindowsPowerShell\v1.0\Modules''; ' +
    'Get-Process -Name ''GimboWall'' -ErrorAction SilentlyContinue | Where-Object Path -eq ''' + ExePath + ''' | ' +
    'Wait-Process -Timeout 210 -ErrorAction SilentlyContinue"',
    '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  ServiceState: Cardinal;
begin
  Result := '';
  { The running service keeps its files locked; stop it and start it again after the update. }
  ServiceState := GimboWallServiceState;
  if (ServiceState <> SERVICE_STOPPED) and (ServiceState <> 0) then
  begin
    ServiceStoppedForUpdate := True;
    // Its locked files would be skipped and roll back into a mix of versions: stop before anything is replaced.
    if StopGimboWallService <> SERVICE_STOPPED then
    begin
      Log('The GimboWall service did not stop in time.');
      Result := CustomMessage('ServiceDidNotStop');
      Exit;
    end;
  end;
  // Before the Restart Manager closes it: an aborted setup brings back an app that was protecting the PC.
  AppWasRunning := GimboWallAppRunning;
  WaitForUpdatedApp(ExpandConstant('{app}\{#AppExeName}'));
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  BlockMessage, AuditMarker, RecoveryScript: String;
  ServiceState: Cardinal;
  ResultCode: Integer;
begin
  if CurUninstallStep <> usUninstall then
    Exit;

  { Wait for the desktop app and the optional service before running firewall cleanup. }
  while True do
  begin
    if GimboWallAppRunning then
      BlockMessage := CustomMessage('CloseBeforeUninstall')
    else
    begin
      ServiceState := GimboWallServiceState;
      if ServiceState <> SERVICE_STOPPED then
        ServiceState := StopGimboWallService;
      // Stopped for the service manager is enough here: files its process still holds are removed at the next restart, and
      // asking the user to stop a service the Services app already shows as stopped would lead nowhere.
      if (ServiceState = SERVICE_STOPPED) or (GimboWallServiceState = SERVICE_STOPPED) then
        Break;
      if ServiceState = 0 then
        BlockMessage := CustomMessage('ServiceStatusUnknownBeforeUninstall')
      else
        BlockMessage := CustomMessage('StopServiceBeforeUninstall');
    end;

    Log(BlockMessage);
    if UninstallSilent then
      Abort;
    if MsgBox(BlockMessage, mbInformation, MB_RETRYCANCEL) <> IDRETRY then
      Abort;
  end;

  { After a crash the recovery task may not have run yet, and [UninstallRun] removes it: run it now, at most a minute.
    The task, not the script: before the app hardened the folder any user could have put a script there. }
  RecoveryScript := ExpandConstant('{commonappdata}\GimboWall\recovery.ps1');
  if FileExists(RecoveryScript) then
  begin
    DeleteFile(ExpandConstant('{commonappdata}\GimboWall\engine-heartbeat.txt'));
    if not Exec(ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe'),
       '-NoProfile -NonInteractive -WindowStyle Hidden -Command "$env:PSModulePath=$env:SystemRoot+''\System32\WindowsPowerShell\v1.0\Modules''; ' +
       '$t = Get-ScheduledTask -TaskPath ''\'' -TaskName ''GimboWall Recovery'' -ErrorAction Stop; Start-ScheduledTask -InputObject $t; ' +
       '$start = Get-Date; do { Start-Sleep -Milliseconds 250 } ' +
       'while (((Get-ScheduledTask -TaskPath ''\'' -TaskName ''GimboWall Recovery'').State -eq ''Running'' -or (Get-Date) -lt $start.AddSeconds(2)) ' +
       '-and (Get-Date) -lt $start.AddSeconds(60))"',
       '', SW_HIDE, ewWaitUntilTerminated, ResultCode) or (ResultCode <> 0) then
      Log('Could not run the recovery task. Result ' + IntToStr(ResultCode));
  end;

  { After a crash the audit setting for dropped packets stays on; only the recovery task, removed below, would undo it. }
  AuditMarker := ExpandConstant('{commonappdata}\GimboWall\restore-audit.txt');
  if FileExists(AuditMarker) then
    if Exec(ExpandConstant('{sys}\auditpol.exe'), '/set /subcategory:"{0CCE9226-69AE-11D9-BED3-505054503030}" /failure:disable',
       '', SW_HIDE, ewWaitUntilTerminated, ResultCode) and (ResultCode = 0) then
      DeleteFile(AuditMarker)
    else
      Log('Could not restore the audit policy. Result ' + IntToStr(ResultCode));
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then
    InstallSucceeded := True;
end;

{ An update the app started (/GWUPDATE=1) closed it: if the update fails, start the old version, or the PC stays unprotected. }
procedure DeinitializeSetup;
var
  Location: String;
  ResultCode: Integer;
begin
  // A cancelled or rolled-back setup skips the [Run] restart: bring the stopped service back, or the PC stays unprotected.
  if ServiceStoppedForUpdate and not InstallSucceeded then
    Exec(ExpandConstant('{sys}\sc.exe'), 'start GimboWall', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  if InstallSucceeded or not PreviousInstall or not (AppWasRunning or (ExpandConstant('{param:GWUPDATE|0}') = '1')) then
    Exit;
  if not (RegQueryStringValue(HKLM64, UninstallKey, 'InstallLocation', Location) or
          RegQueryStringValue(HKLM32, UninstallKey, 'InstallLocation', Location)) then
    Exit;
  Location := AddBackslash(Location) + '{#AppExeName}';
  // A second start only brings a running instance to the front (single instance); the app folder constant may be unset here.
  // One still ending would make it quit at once.
  WaitForUpdatedApp(Location);
  if FileExists(Location) then
    Exec(Location, '--minimized', '', SW_SHOWNORMAL, ewNoWait, ResultCode);
end;
