#define AppVersion "1.1.3"
[Setup]
AppId={{5BC32BC9-61C2-42B7-AE5B-3586931B153C}
AppName=Win Update Gate
AppVersion={#AppVersion}
AppPublisher=Win Update Gate
DefaultDirName={autopf}\WinUpdateGateDesktop
DisableDirPage=yes
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
OutputDir=..\artifacts\installer
OutputBaseFilename=WinUpdateGate-Setup
SetupIconFile=..\src\WinUpdateGate.App\Assets\gate.ico
UninstallDisplayIcon={app}\WinUpdateGate.exe
InfoBeforeFile=AI-NOTICE.txt
WizardStyle=modern
Compression=lzma2/fast
SolidCompression=yes
CloseApplications=yes
RestartApplications=no
RestartIfNeededByRun=no
SetupLogging=yes
UninstallLogging=yes
VersionInfoVersion={#AppVersion}.0

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; Flags: unchecked
Name: "migratelegacy"; Description: "Migrate the existing PowerShell Win Update Gate tasks (preserve original settings and task backups)"; Flags: unchecked; Check: HasLegacySnapshot

[Files]
Source: "..\artifacts\installer-payload\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs; Excludes: "*.pdb"
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\THIRD_PARTY_NOTICES.md"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\Win Update Gate"; Filename: "{app}\WinUpdateGate.exe"
Name: "{autodesktop}\Win Update Gate"; Filename: "{app}\WinUpdateGate.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\WinUpdateGate.exe"; Description: "Open Win Update Gate"; Flags: nowait postinstall skipifsilent runasoriginaluser; Check: BackgroundConfigured

[Messages]
ConfirmUninstall=Remove %1?%n%nHidden updates will remain hidden. If you want Windows to offer them again, cancel and restore them from Hidden updates in the app before uninstalling.%n%nBackground tasks will be removed and the original Windows Update settings restored. This may re-enable automatic updates. Logs and recovery snapshots will be retained.

[Code]
var
  DeploymentMutex: THandle;
  Prepared: Boolean;
  Configured: Boolean;
  TasksTouched: Boolean;
  WorkerExisted, WorkerEnabled, DailyExisted, DailyEnabled: Boolean;

function CreateMutex(Attributes: Integer; InitialOwner: Boolean; Name: String): THandle;
  external 'CreateMutexW@kernel32.dll stdcall';
function WaitForSingleObject(Handle: THandle; Milliseconds: Cardinal): Cardinal;
  external 'WaitForSingleObject@kernel32.dll stdcall';
function ReleaseMutex(Handle: THandle): Boolean;
  external 'ReleaseMutex@kernel32.dll stdcall';
function CloseHandle(Handle: THandle): Boolean;
  external 'CloseHandle@kernel32.dll stdcall';

function HasLegacySnapshot: Boolean;
begin
  Result := FileExists(ExpandConstant('{commonappdata}\WinUpdateGate\restore-point.json'));
end;

function BackgroundConfigured: Boolean;
begin
  Result := Configured;
end;

function FindTask(Folder: Variant; Name: String; var Task: Variant): Boolean;
begin
  try
    Task := Folder.GetTask(Name);
    Result := True;
  except
    Result := False;
  end;
end;

procedure ReleaseDeploymentLock;
begin
  if DeploymentMutex <> 0 then begin
    ReleaseMutex(DeploymentMutex);
    CloseHandle(DeploymentMutex);
    DeploymentMutex := 0;
  end;
end;

procedure RestorePriorTasks;
var
  Service, Folder, Task: Variant;
begin
  if not TasksTouched then Exit;
  try
    Service := CreateOleObject('Schedule.Service');
    Service.Connect;
    Folder := Service.GetFolder('\');
    if WorkerExisted and FindTask(Folder, 'WinUpdateGateDesktop-Worker', Task) then Task.Enabled := WorkerEnabled;
    if DailyExisted and FindTask(Folder, 'WinUpdateGateDesktop-DailyPrompt', Task) then Task.Enabled := DailyEnabled;
    TasksTouched := False;
  except
    Log('Could not restore prior task state: ' + GetExceptionMessage);
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Service, Folder, Task, UpdateSession, UpdateInstaller: Variant;
  HasLegacy, LegacyRunning: Boolean;
  WaitResult: Cardinal;
begin
  Result := '';
  if Prepared then Exit;
  DeploymentMutex := CreateMutex(0, False, 'Global\WinUpdateGateDesktopOperation');
  if DeploymentMutex = 0 then begin
    Result := 'Could not acquire the update-operation lock.';
    Exit;
  end;
  WaitResult := WaitForSingleObject(DeploymentMutex, 0);
  if (WaitResult <> 0) and (WaitResult <> $80) then begin
    CloseHandle(DeploymentMutex);
    DeploymentMutex := 0;
    Result := 'An update operation is active. Wait for it to finish before running Setup.';
    Exit;
  end;
  try
    Service := CreateOleObject('Schedule.Service');
    Service.Connect;
    Folder := Service.GetFolder('\');
    HasLegacy := False;
    LegacyRunning := False;
    if FindTask(Folder, 'WU-DailyPrompt', Task) then begin
      HasLegacy := HasLegacy or Task.Enabled;
      LegacyRunning := LegacyRunning or (Task.State = 4);
    end;
    if FindTask(Folder, 'WU-BootGuard', Task) then begin
      HasLegacy := HasLegacy or Task.Enabled;
      LegacyRunning := LegacyRunning or (Task.State = 4);
    end;
    if HasLegacy and not WizardIsTaskSelected('migratelegacy') then
      Result := 'The existing PowerShell tool is active. Go back and select migration, or cancel Setup. Original tasks and settings will be backed up.'
    else if HasLegacy and not HasLegacySnapshot then
      Result := 'The legacy original-settings snapshot is missing. Setup cannot safely migrate this installation.'
    else if HasLegacy and LegacyRunning then
      Result := 'Close the legacy update dialog and wait for all legacy operations to finish before migrating.';
    if Result = '' then begin
      UpdateSession := CreateOleObject('Microsoft.Update.Session');
      UpdateInstaller := UpdateSession.CreateUpdateInstaller;
      if UpdateInstaller.IsBusy then Result := 'Windows Update is installing updates. Wait for it to finish before running Setup.';
    end;
    if Result = '' then begin
      WorkerExisted := FindTask(Folder, 'WinUpdateGateDesktop-Worker', Task);
      if WorkerExisted then begin
        WorkerEnabled := Task.Enabled;
        TasksTouched := True;
        Task.Enabled := False;
        if Task.State = 4 then Task.Stop(0);
      end;
      DailyExisted := FindTask(Folder, 'WinUpdateGateDesktop-DailyPrompt', Task);
      if DailyExisted then begin
        DailyEnabled := Task.Enabled;
        TasksTouched := True;
        Task.Enabled := False;
      end;
      Prepared := True;
    end;
  except
    Result := GetExceptionMessage;
  end;
  if Result <> '' then begin
    RestorePriorTasks;
    ReleaseDeploymentLock;
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  Params: String;
  Code: Integer;
  ErrorText: AnsiString;
begin
  if CurStep = ssPostInstall then begin
    Params := '--package-configure';
    if WizardIsTaskSelected('migratelegacy') then Params := Params + ' --migrate-legacy';
    if not Exec(ExpandConstant('{app}\WinUpdateGate.exe'), Params, ExpandConstant('{app}'), SW_HIDE, ewWaitUntilTerminated, Code) then
      RaiseException('Could not start background configuration. ' + SysErrorMessage(Code));
    if Code <> 0 then begin
      if LoadStringFromFile(ExpandConstant('{commonappdata}\WinUpdateGateDesktop\setup-error.txt'), ErrorText) then
        RaiseException('Background configuration failed: ' + String(ErrorText))
      else
        RaiseException('Background configuration failed. Review the Setup log before retrying.');
    end;
    Configured := True;
    ReleaseDeploymentLock;
  end;
end;

procedure DeinitializeSetup;
begin
  if not Configured then RestorePriorTasks;
  ReleaseDeploymentLock;
end;

procedure CurUninstallStepChanged(CurStep: TUninstallStep);
var
  Code: Integer;
  ErrorText: AnsiString;
  MessageText: String;
  Succeeded: Boolean;
begin
  if CurStep <> usUninstall then Exit;
  if not FileExists(ExpandConstant('{app}\installed.json')) then Exit;
  Succeeded := Exec(ExpandConstant('{app}\WinUpdateGate.exe'), '--package-remove', ExpandConstant('{app}'), SW_HIDE, ewWaitUntilTerminated, Code);
  Succeeded := Succeeded and (Code = 0);
  if not Succeeded then begin
    MessageText := 'Background cleanup failed; uninstall has stopped without deleting the application files.';
    if LoadStringFromFile(ExpandConstant('{commonappdata}\WinUpdateGateDesktop\setup-error.txt'), ErrorText) then
      MessageText := MessageText + #13#10 + String(ErrorText);
    Log(MessageText);
    if not UninstallSilent then MsgBox(MessageText, mbError, MB_OK);
    Abort;
  end;
end;
