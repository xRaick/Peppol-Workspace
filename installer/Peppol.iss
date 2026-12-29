#ifndef PublishDir
  #error Supply /DPublishDir=the-published-desktop-directory
#endif
#ifndef OutputDir
  #define OutputDir "..\outputs"
#endif
#ifndef ReleaseVersion
  #error Supply /DReleaseVersion=the-release-version
#endif
[Setup]
AppId={{8661FFBE-0F60-4474-9D70-1C4D0B493594}
AppName=Peppol Workspace
AppVersion={#ReleaseVersion}
AppPublisher=Peppol Workspace
DefaultDirName={localappdata}\Programs\PeppolWorkspace
DefaultGroupName=Peppol Workspace
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
WizardStyle=modern
SetupIconFile=..\src\Peppol.Desktop\Assets\Peppol.ico
Compression=lzma2
SolidCompression=yes
OutputDir={#OutputDir}
OutputBaseFilename=Peppol-Workspace-Setup-{#ReleaseVersion}-win-x64
UninstallDisplayIcon={app}\Peppol.Desktop.exe
CloseApplications=yes
RestartApplications=no
DisableProgramGroupPage=yes
[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "french"; MessagesFile: "compiler:Languages\French.isl"
Name: "german"; MessagesFile: "compiler:Languages\German.isl"
[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked
[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
[Icons]
Name: "{autoprograms}\Peppol Workspace"; Filename: "{app}\Peppol.Desktop.exe"
Name: "{autodesktop}\Peppol Workspace"; Filename: "{app}\Peppol.Desktop.exe"; Tasks: desktopicon
[Run]
Filename: "{app}\Peppol.Desktop.exe"; Description: "{cm:LaunchProgram,Peppol Workspace}"; Flags: nowait postinstall skipifsilent
