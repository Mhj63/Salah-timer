; Salah timer installer. Build: ISCC.exe installer\SalahTimer.iss  (build the app in Release first)
#define AppName "Salah timer"
#define AppVersion "0.1.11"
#define AppExe "SalahTimer.exe"

[Setup]
AppId={{6F3C2B7A-5D1E-4C8B-9A27-3E4B1D0F8A55}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=Mhj63
AppPublisherURL=https://github.com/Mhj63/Salah-timer
AppSupportURL=https://mhj63.github.io/Salah-timer/
AppUpdatesURL=https://github.com/Mhj63/Salah-timer/releases
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
PrivilegesRequired=admin
PrivilegesRequiredOverridesAllowed=commandline
LicenseFile=..\LICENSE
SetupIconFile=..\src\SalahTimer\Assets\app.ico
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName}
OutputDir=..\dist\release
OutputBaseFilename=SalahTimer-Setup-{#AppVersion}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible

[Files]
Source: "..\src\SalahTimer\bin\Release\net48\{#AppExe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\NOTICE"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\THIRD-PARTY-NOTICES.md"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"

[Registry]
; Remembers where the setup file was run from, so a full wipe can delete it too.
Root: HKA; Subkey: "Software\Salah timer"; ValueType: string; ValueName: "SetupFile"; ValueData: "{srcexe}"; Flags: uninsdeletekey

[Run]
Filename: "{app}\{#AppExe}"; Description: "Open {#AppName} now"; Flags: nowait postinstall skipifsilent runasoriginaluser
; After an automatic update (setup run with /RELAUNCH), reopen the app.
Filename: "{app}\{#AppExe}"; Parameters: "--updated"; Flags: nowait runasoriginaluser; Check: RelaunchRequested

[Code]
var
  FullWipe: Boolean;
  SetupFile: String;

function CmdLineParamExists(const Name: String): Boolean;
var
  I: Integer;
begin
  Result := False;
  for I := 1 to ParamCount do
    if CompareText(ParamStr(I), Name) = 0 then Result := True;
end;

procedure CloseApp;
var
  Code: Integer;
begin
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM {#AppExe}', '', SW_HIDE, ewWaitUntilTerminated, Code);
end;

function RelaunchRequested(): Boolean;
begin
  Result := CmdLineParamExists('/RELAUNCH');
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  CloseApp;
  Result := '';
end;

function InitializeUninstall(): Boolean;
var
  Choice: Integer;
begin
  Result := True;
  if UninstallSilent then
  begin
    FullWipe := CmdLineParamExists('/WIPE');
    Exit;
  end;
  // The button list is built on one line: Inno treats any line that starts with "[" as a section tag.
  Choice := TaskDialogMsgBox('How should {#AppName} be removed?', 'Choose what to delete. A full wipe cannot be undone.', mbConfirmation, MB_YESNOCANCEL, ['Full wipe' + #13#10 + 'Remove the app and everything it created: settings, logs, the Start with Windows entry and the downloaded setup file.', 'Normal uninstall' + #13#10 + 'Remove the app only. Your settings are kept in case you install it again.'], 0);
  case Choice of
    IDYES: FullWipe := True;
    IDNO: FullWipe := False;
  else
    Result := False;
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then
  begin
    // Read now: the registry entry is removed as part of this step.
    if not RegQueryStringValue(HKA, 'Software\Salah timer', 'SetupFile', SetupFile) then SetupFile := '';
    CloseApp;
    // The app would try to start from a folder that no longer exists, so always remove its startup entry.
    RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', '{#AppName}');
  end;

  if (CurUninstallStep = usPostUninstall) and FullWipe then
  begin
    DelTree(ExpandConstant('{userappdata}\{#AppName}'), True, True, True);
    if SetupFile <> '' then
      if FileExists(SetupFile) and (Pos('salahtimer-setup', Lowercase(ExtractFileName(SetupFile))) = 1) then
        DeleteFile(SetupFile);
  end;
end;
