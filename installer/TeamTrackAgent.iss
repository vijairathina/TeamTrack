; TeamTrack Employee Monitoring Agent - Inno Setup Installer Script
#define MyAppName "TeamTrack Monitoring Agent"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "TeamTrack Enterprise"
#define MyAppExeName "TeamTrack.exe"

[Setup]
AppId={{8F3B9A12-5D4C-4E7A-9B21-6C8D1A0E4F33}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\TeamTrack
DefaultGroupName=TeamTrack
OutputDir=..\Installer
OutputBaseFilename=TeamTrackSetup-{#MyAppVersion}
Compression=lzma2
SolidCompression=yes
PrivilegesRequired=admin
WizardStyle=modern

[Files]
Source: "..\Installer\TeamTrack\TeamTrack.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\TeamTrack Monitoring Agent"; Filename: "{app}\{#MyAppExeName}"

[Registry]
; Automatic startup for all users when Windows starts
Root: HKLM; Subkey: "SOFTWARE\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "TeamTrackAgent"; ValueData: """{app}\{#MyAppExeName}"""; Flags: uninsdeletevalue

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Launch TeamTrack Monitoring Agent"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{app}\{#MyAppExeName}"; Parameters: "--notify-uninstall"; Flags: runhidden waituntilterminated
