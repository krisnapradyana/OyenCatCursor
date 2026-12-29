; Installs Oyen for the current user only. No administrator rights needed.
#ifdef Trial
  #define Title "OyenTrial"
  #define Guid "11111111-5C0B-4E0B-9B2E-0F5A6D3C9E41"
  #define Pack "lzma2/fast"
#else
  #define Title "Oyen"
  #define Guid "7B0B6C1E-5C0B-4E0B-9B2E-0F5A6D3C9E41"
  #define Pack "lzma2/max"
#endif

[Setup]
AppId={{{#Guid}}
AppName={#Title}
AppVersion=2.1.0
AppPublisher=Oyen
DefaultDirName={localappdata}\Programs\{#Title}
DisableProgramGroupPage=yes
DisableDirPage=auto
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputDir={#Work}
OutputBaseFilename={#Title}Setup
SetupIconFile={#Work}\oyen.ico
UninstallDisplayIcon={app}\Oyen.exe
UninstallDisplayName={#Title}
WizardStyle=modern
Compression={#Pack}
SolidCompression=yes
CloseApplications=no

[Tasks]
Name: autostart; Description: "Start Oyen with Windows"; Flags: unchecked
Name: desktopicon; Description: "Put an icon on the desktop"; Flags: unchecked

[Files]
Source: "{#Work}\app\*"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#Title}"; Filename: "{app}\Oyen.exe"
Name: "{autodesktop}\{#Title}"; Filename: "{app}\Oyen.exe"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "{#Title}"; ValueData: """{app}\Oyen.exe"""; Tasks: autostart

[Run]
Filename: "{app}\Oyen.exe"; Description: "Start Oyen now"; Flags: nowait postinstall; Check: MayStart

[UninstallDelete]
Type: files; Name: "{app}\oyen-settings.json"
Type: files; Name: "{app}\oyen-error.log"

[Code]
const
  RunKey = 'Software\Microsoft\Windows\CurrentVersion\Run';

function OpenEvent(Access: Cardinal; Inherit: Boolean; Name: String): THandle; external 'OpenEventW@kernel32.dll stdcall';
function SetEvent(Event: THandle): Boolean; external 'SetEvent@kernel32.dll stdcall';
function CloseHandle(Handle: THandle): Boolean; external 'CloseHandle@kernel32.dll stdcall';

{ A silent installation starts the cat only when asked to with /start=1. }
function MayStart: Boolean;
begin
  Result := not WizardSilent or (ExpandConstant('{param:start|0}') = '1');
end;

{ Asks a running cat to quit, which also brings the normal arrow back. }
function QuitCat: Boolean;
var
  Event: THandle;
  I: Integer;
begin
  if CheckForMutexes('Local\OyenCat') then
  begin
    Event := OpenEvent(2, False, 'Local\OyenCatQuit');
    if Event <> 0 then
    begin
      SetEvent(Event);
      CloseHandle(Event);
    end;
    for I := 1 to 50 do
      if CheckForMutexes('Local\OyenCat') then Sleep(100);
    Sleep(1000);
  end;
  Result := not CheckForMutexes('Local\OyenCat');
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  if QuitCat then Result := '' else Result := 'Oyen is still running. Please quit it from the tray icon and try again.';
end;

function InitializeUninstall: Boolean;
begin
  Result := QuitCat;
  if not Result then SuppressibleMsgBox('Oyen is still running. Please quit it from the tray icon and try again.', mbError, MB_OK, IDOK);
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Command: String;
begin
  { The startup entry may have been added from the tray menu. Leave it if it belongs to another copy. }
  if CurUninstallStep = usUninstall then
    if RegQueryStringValue(HKCU, RunKey, '{#Title}', Command) and (CompareText(Command, '"' + ExpandConstant('{app}\Oyen.exe') + '"') = 0) then
      RegDeleteValue(HKCU, RunKey, '{#Title}');
end;
