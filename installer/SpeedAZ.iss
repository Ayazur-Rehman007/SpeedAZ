#define AppVersion "0.3.0-alpha"
#define AppVersionNumeric "0.3.0.0"

[Setup]
AppId=SpeedAZ
SetupIconFile=..\assets\branding\speedaz.ico
AppMutex=SpeedAZ.Desktop.Singleton
AppName=SpeedAZ
AppPublisher=SpeedAZ
AppVersion={#AppVersion}
AppPublisherURL=https://github.com/Ayazur-Rehman007/SpeedAZ
VersionInfoVersion={#AppVersionNumeric}
VersionInfoProductVersion={#AppVersionNumeric}
VersionInfoTextVersion={#AppVersion}
VersionInfoCompany=SpeedAZ
DefaultDirName={localappdata}\Programs\SpeedAZ
PrivilegesRequired=lowest
ArchitecturesAllowed=x64
ArchitecturesInstallIn64BitMode=x64
MinVersion=10.0.17763
WizardStyle=modern
WizardSmallImageFile=..\assets\branding\speedaz.png
DisableProgramGroupPage=yes
UninstallDisplayIcon={app}\SpeedAZ.exe
OutputDir=..\artifacts
OutputBaseFilename=SpeedAZ-Setup-win-x64
Compression=lzma2/fast
SolidCompression=yes
CloseApplications=yes
RestartApplications=no

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "..\artifacts\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{userprograms}\SpeedAZ"; Filename: "{app}\SpeedAZ.exe"
Name: "{userdesktop}\SpeedAZ"; Filename: "{app}\SpeedAZ.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\SpeedAZ.exe"; Description: "{cm:LaunchProgram,SpeedAZ}"; Flags: nowait postinstall skipifsilent; Check: NormalLaunch

Filename: "{app}\SpeedAZ.exe"; Flags: nowait; Check: UpdateLaunch

[Code]
var
  Purge: Boolean;

function OpenEvent(Access: LongWord; Inherit: Boolean; Name: String): THandle;
  external 'OpenEventW@kernel32.dll stdcall';
function SignalEvent(Event: THandle): Boolean;
  external 'SetEvent@kernel32.dll stdcall';
function ReleaseHandle(Handle: THandle): Boolean;
  external 'CloseHandle@kernel32.dll stdcall';
function Attributes(Name: String): LongWord;
  external 'GetFileAttributesW@kernel32.dll stdcall';

function StopSpeedAZ: Boolean;
var
  Event: THandle;
  I: Integer;
begin
  Result := True;
  if not CheckForMutexes('SpeedAZ.Desktop.Singleton') then exit;
  Event := OpenEvent(2, False, 'SpeedAZ.Desktop.Exit');
  if Event <> 0 then begin
    SignalEvent(Event);
    ReleaseHandle(Event);
  end;
  for I := 1 to 150 do begin
    Sleep(100);
    if not CheckForMutexes('SpeedAZ.Desktop.Singleton') then exit;
  end;
  SuppressibleMsgBox('Use Exit in the SpeedAZ tray menu, then retry. No process was forced to close.',
    mbError, MB_OK, IDOK);
  Result := False;
end;

function UpdateLaunch: Boolean;
begin
  Result := ExpandConstant('{param:SPEEDAZUPDATE|0}') = '1';
end;

function NormalLaunch: Boolean;
begin
  Result := not UpdateLaunch;
end;

function InitializeSetup: Boolean;
var
  Existing: String;
  Previous, Incoming: Int64;
begin
  Result := False;
  if RegQueryStringValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Uninstall\SpeedAZ_is1',
      'InstallLocation', Existing) and (Existing <> '') then begin
    if GetPackedVersion(AddBackslash(Existing) + 'SpeedAZ.exe', Previous) and
      StrToVersion('{#AppVersionNumeric}', Incoming) and (ComparePackedVersion(Previous, Incoming) > 0) then begin
      SuppressibleMsgBox('A newer SpeedAZ version is installed.', mbError, MB_OK, IDOK);
      exit;
    end;
  end;
  Result := StopSpeedAZ;
end;

function InitializeUninstall: Boolean;
var
  Dialog: TSetupForm;
  Option: TNewCheckBox;
  ConfirmButton, CancelButton: TNewButton;
begin
  Result := False;
  Purge := False;
  if UninstallSilent then
    Purge := ExpandConstant('{param:PURGESPEEDAZDATA|0}') = '1'
  else begin
    Dialog := CreateCustomForm(390, 100, False, False);
    try
      Dialog.Caption := 'Uninstall SpeedAZ';
      Dialog.ClientWidth := ScaleX(390);
      Dialog.ClientHeight := ScaleY(100);
      Option := TNewCheckBox.Create(Dialog);
      Option.Parent := Dialog;
      Option.SetBounds(ScaleX(12), ScaleY(14), ScaleX(370), ScaleY(25));
      Option.Caption := 'Also delete saved settings and network usage history.';
      Option.Checked := False;
      ConfirmButton := TNewButton.Create(Dialog);
      ConfirmButton.Parent := Dialog;
      ConfirmButton.SetBounds(ScaleX(189), ScaleY(57), ScaleX(90), ScaleY(28));
      ConfirmButton.Caption := 'Continue';
      ConfirmButton.ModalResult := mrOk;
      CancelButton := TNewButton.Create(Dialog);
      CancelButton.Parent := Dialog;
      CancelButton.SetBounds(ScaleX(286), ScaleY(57), ScaleX(90), ScaleY(28));
      CancelButton.Caption := 'Cancel';
      CancelButton.ModalResult := mrCancel;
      CancelButton.Cancel := True;
      if Dialog.ShowModal <> mrOk then exit;
      Purge := Option.Checked;
    finally
      Dialog.Free;
    end;
  end;
  Result := StopSpeedAZ;
end;

procedure RemoveOwnedFile(Path: String);
begin
  if FileExists(Path) and ((Attributes(Path) and $400) = 0) then
    if not DeleteFile(Path) then Log('Could not remove ' + Path);
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Value, Data, Updates: String;
begin
  if CurUninstallStep = usUninstall then begin
    if RegQueryStringValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'SpeedAZ', Value) then
      if CompareText(Value, ExpandConstant('"{app}\SpeedAZ.exe" --background')) = 0 then
        RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'SpeedAZ');
  end;
  if CurUninstallStep <> usPostUninstall then exit;
  Data := ExpandConstant('{localappdata}\SpeedAZ');
  if not DirExists(Data) or ((Attributes(Data) and $400) <> 0) then exit;
  Updates := Data + '\Updates';
  if DirExists(Updates) and ((Attributes(Updates) and $400) = 0) then begin
    RemoveOwnedFile(Updates + '\SpeedAZ-Setup-win-x64.exe');
    RemoveOwnedFile(Updates + '\SpeedAZ-Setup-win-x64.exe.part');
    RemoveOwnedFile(Updates + '\SpeedAZ-Portable-win-x64.zip.part');
    RemoveDir(Updates);
  end;
  if Purge then begin
    RemoveOwnedFile(Data + '\settings.json');
    RemoveOwnedFile(Data + '\settings.json.tmp');
    RemoveOwnedFile(Data + '\updates.json');
    RemoveOwnedFile(Data + '\updates.json.tmp');
    RemoveOwnedFile(Data + '\usage.db');
    RemoveOwnedFile(Data + '\usage.db-journal');
    RemoveOwnedFile(Data + '\usage.db-wal');
    RemoveOwnedFile(Data + '\usage.db-shm');
    RemoveOwnedFile(Data + '\usage.db.before-v1');
    RemoveOwnedFile(Data + '\history.lock');
    RemoveDir(Data);
  end;
end;
