; Gimbo Wall – Setup (Inno Setup 6)
; Firewall je Programm auf Basis der Windows Filtering Platform und der Windows-Firewall.
; Gimbo Wall ist ein Fork von CyberWall (CyberGems, GPL-3.0), weiterentwickelt von Hiarni.
; Bau: ISCC /DAppVersion=1.0.0 GimboWall.iss  (erwartet die veröffentlichten Dateien in publish-win64\)

#define AppName "Gimbo Wall"
#define AppPublisher "Hiarni"
#define AppURL "https://github.com/Hiarni/Gimbo-Wall"
#define AppDescription "Firewall je Programm: entscheiden, welche Programme ins Internet dürfen."
#define AppExeName "GimboWall.exe"

[Setup]
; Eigene AppId (nicht die von CyberWall), damit sich beide Installationen nicht in die Quere kommen
AppId={{5044DAB7-1127-4A6D-8FF9-42E1027A7276}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppPublisher}
AppPublisherURL={#AppURL}
AppSupportURL={#AppURL}/issues
AppUpdatesURL={#AppURL}/releases
AppComments={#AppDescription}
AppCopyright=© 2026 Hiarni · CyberWall © CyberGems · GPL-3.0
VersionInfoVersion={#AppVersion}
DefaultDirName={autopf}\{#AppName}
DisableProgramGroupPage=yes
OutputDir=.
OutputBaseFilename=Gimbo-Wall-Setup-v{#AppVersion}
SetupIconFile=.\src\GimboWall.UI\Assets\GimboWall.ico
; Without this, Inno leaves DisplayIcon empty and Windows shows a generic icon in Apps.
UninstallDisplayIcon={app}\GimboWall.exe,0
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
german.ServiceStatusUnknownBeforeUninstall=Das Deinstallationsprogramm konnte nicht prüfen, ob der Dienst „Gimbo Wall Firewall“ beendet ist. Den Status in der Windows-App „Dienste“ prüfen und dann „Wiederholen“ klicken.

english.CreateShortcutGroup=Create shortcuts:
english.GimboWallShortcut=Gimbo Wall on the desktop
english.OptionsGroup=Options:
english.RunAtStartup=Run Gimbo Wall when Windows starts
english.CloseBeforeUninstall=Gimbo Wall is still running. Choose Exit from the Gimbo Wall icon menu in the notification area, then click Retry.
english.StopServiceBeforeUninstall=The Gimbo Wall Firewall service is still running. Stop it in the Windows Services app, then click Retry.
english.ServiceStatusUnknownBeforeUninstall=The uninstaller could not verify that the Gimbo Wall Firewall service has stopped. Check its status in the Windows Services app, then click Retry.

[Tasks]
Name: "desktopicon"; Description: "{cm:GimboWallShortcut}"; GroupDescription: "{cm:CreateShortcutGroup}"
Name: "startup"; Description: "{cm:RunAtStartup}"; GroupDescription: "{cm:OptionsGroup}"

[Files]
Source: ".\publish-win64\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExeName}"; IconFilename: "{app}\Assets\GimboWall.ico"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExeName}"; Tasks: desktopicon; IconFilename: "{app}\Assets\GimboWall.ico"
; Startup uses a Task Scheduler entry so the app can start elevated without a UAC prompt

[Registry]
; Clean up any legacy AppCompatFlags from older installers that forced HIGHDPIAWARE (locks app to System 96 DPI)
Root: HKLM; Subkey: "Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers"; ValueType: none; ValueName: "{app}\{#AppExeName}"; Flags: deletevalue uninsdeletevalue
Root: HKCU; Subkey: "Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers"; ValueType: none; ValueName: "{app}\{#AppExeName}"; Flags: deletevalue uninsdeletevalue

[Run]
; The startup task and the self-allow firewall rules are created by the application:
; spawning schtasks.exe or netsh.exe from the installer is what makes heuristic
; engines read the setup as a dropper.
Filename: "{app}\{#AppExeName}"; Parameters: "--register-startup"; Tasks: startup; Flags: runhidden
Filename: "{app}\{#AppExeName}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall shellexec runascurrentuser

[UninstallRun]
; The optional service (installer\install.ps1) would otherwise keep running from a deleted folder.
Filename: "{sys}\sc.exe"; Parameters: "stop GimboWall"; Flags: runhidden; RunOnceId: "StopService"
Filename: "{sys}\sc.exe"; Parameters: "delete GimboWall"; Flags: runhidden; RunOnceId: "DeleteService"
; Restore the firewall policy first: the app may have left the machine in default-deny.
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall set allprofiles firewallpolicy blockinbound,allowoutbound"; Flags: runhidden; RunOnceId: "RestoreFirewallPolicy"
Filename: "{sys}\schtasks.exe"; Parameters: "delete /tn ""GimboWall"" /f"; Flags: runhidden; RunOnceId: "RemoveStartupTask"
Filename: "{sys}\schtasks.exe"; Parameters: "delete /tn ""GimboWall Recovery"" /f"; Flags: runhidden; RunOnceId: "RemoveRecoveryTask"
Filename: "{sys}\WindowsPowerShell\v1.0\powershell.exe"; Parameters: "-NoProfile -NonInteractive -WindowStyle Hidden -Command ""Get-NetFirewallRule -DisplayName 'GimboWall-*' -ErrorAction SilentlyContinue | Remove-NetFirewallRule -ErrorAction SilentlyContinue"""; Flags: runhidden; RunOnceId: "RemoveFirewallRules"

[Code]
const
  SC_MANAGER_CONNECT = 1;
  SERVICE_QUERY_STATUS = 4;
  SERVICE_STOPPED = 1;
  ERROR_SERVICE_DOES_NOT_EXIST = 1060;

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

function OpenSCManager(MachineName, DatabaseName: LongWord; DesiredAccess: Cardinal): THandle;
  external 'OpenSCManagerW@advapi32.dll stdcall uninstallonly';
function OpenService(Manager: THandle; ServiceName: String; DesiredAccess: Cardinal): THandle;
  external 'OpenServiceW@advapi32.dll stdcall uninstallonly';
function QueryServiceStatus(Service: THandle; var Status: TServiceStatus): Integer;
  external 'QueryServiceStatus@advapi32.dll stdcall uninstallonly';
function CloseServiceHandle(Handle: THandle): Integer;
  external 'CloseServiceHandle@advapi32.dll stdcall uninstallonly';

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

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  BlockMessage: String;
  ServiceState: Cardinal;
begin
  if CurUninstallStep <> usUninstall then
    Exit;

  { Wait for the desktop app and the optional service before running firewall cleanup. }
  while True do
  begin
    if CheckForMutexes('Global\GimboWall_SingleInstance_Mutex') then
      BlockMessage := CustomMessage('CloseBeforeUninstall')
    else
    begin
      ServiceState := GimboWallServiceState;
      if ServiceState = SERVICE_STOPPED then
        Exit;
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
end;
