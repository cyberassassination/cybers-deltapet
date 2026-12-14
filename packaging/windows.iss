[Setup]
AppId=io.github.rlaope.DesktopParty
AppName=Desktop Party
AppVersion=1.2.0
AppPublisher=rlaope
DefaultDirName={localappdata}\Programs\Desktop Party
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
DisableProgramGroupPage=yes
DisableDirPage=yes
SetupIconFile=..\Windows\Party.ico
UninstallDisplayIcon={app}\DesktopParty.exe
WizardStyle=modern
Compression=lzma2
SolidCompression=yes
OutputDir=..\build
OutputBaseFilename=Desktop-Party-Windows

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "korean"; MessagesFile: "compiler:Languages\Korean.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "..\build\win\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs; Excludes: "*.pdb"

[Icons]
Name: "{autoprograms}\Desktop Party"; Filename: "{app}\DesktopParty.exe"
Name: "{autodesktop}\Desktop Party"; Filename: "{app}\DesktopParty.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\DesktopParty.exe"; Description: "{cm:LaunchProgram,Desktop Party}"; Flags: nowait postinstall skipifsilent
