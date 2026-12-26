#define AppVersion "0.2.0-alpha"

[Setup]
AppId=SpeedAZ
SetupIconFile=..\assets\branding\speedaz.ico
AppMutex=SpeedAZ.Desktop.Singleton
AppName=SpeedAZ
AppPublisher=SpeedAZ
AppVersion={#AppVersion}
AppPublisherURL=https://github.com/Ayazur-Rehman007/SpeedAZ
VersionInfoVersion=0.2.0.0
VersionInfoProductVersion=0.2.0.0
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
OutputBaseFilename=SpeedAZ-Setup-{#AppVersion}-win-x64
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
Filename: "{app}\SpeedAZ.exe"; Description: "{cm:LaunchProgram,SpeedAZ}"; Flags: nowait postinstall skipifsilent

[Code]
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Value: String;
begin
  if CurUninstallStep = usUninstall then
    if RegQueryStringValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'SpeedAZ', Value) then
      if CompareText(Value, ExpandConstant('"{app}\SpeedAZ.exe" --background')) = 0 then
        RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'SpeedAZ');
end;
