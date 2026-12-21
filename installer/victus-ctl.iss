; victus-ctl setup. Build: installer\build.ps1 (publishes the single-file exe, then compiles this script).
#define AppName "victus-ctl"
#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif

[Setup]
AppId={{8C3F2A61-5B7E-4D2C-9A41-6E0B7D93F2C5}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=victus-ctl
AppPublisherURL=https://github.com/ahmetdanis99/victus-ctl
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
; BIOS access needs admin, and the app runs elevated anyway.
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
OutputDir=Output
OutputBaseFilename=victus-ctl-setup-{#AppVersion}
SetupIconFile=..\src\VictusCtl\Assets\app.ico
UninstallDisplayIcon={app}\victus-ctl.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
; We close the running app ourselves with --exit (fans released safely); never let Setup kill it.
CloseApplications=no

[Languages]
Name: "turkish"; MessagesFile: "compiler:Languages\Turkish.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "..\publish\victus-ctl.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\README.md"; DestDir: "{app}"; Flags: ignoreversion isreadme

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\victus-ctl.exe"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\victus-ctl.exe"; Tasks: desktopicon

[Run]
; shellexec: the exe asks for admin (manifest), a plain CreateProcess from the non-elevated wizard would fail.
Filename: "{app}\victus-ctl.exe"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent shellexec

[UninstallRun]
Filename: "{app}\victus-ctl.exe"; Parameters: "--exit"; Flags: runhidden waituntilterminated; RunOnceId: "ExitApp"
Filename: "{sys}\schtasks.exe"; Parameters: "/delete /tn victus-ctl /f"; Flags: runhidden waituntilterminated; RunOnceId: "DelTask"

[UninstallDelete]
; per-logo shortcut icons written by the app (ShortcutIcons)
Type: filesandordirs; Name: "{commonappdata}\victus-ctl"

[Code]
// Upgrade: ask the running copy to quit the normal way before files are replaced.
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Code: Integer;
  Exe: String;
begin
  Result := '';
  Exe := ExpandConstant('{app}\victus-ctl.exe');
  if FileExists(Exe) then
    Exec(Exe, '--exit', '', SW_HIDE, ewWaitUntilTerminated, Code);
end;
