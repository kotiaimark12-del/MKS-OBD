[Setup]
AppId={{6E2B7C1A-9D34-4F0B-8C55-3A1F2D9E7B40}
AppName=MKS OBD
AppVersion=1.0.0
AppPublisher=MKS OBD
AppComments=Car diagnostics for Windows
DefaultDirName={autopf}\MKS OBD
DefaultGroupName=MKS OBD
DisableWelcomePage=no
WizardStyle=modern
SetupIconFile=..\assets\mks.ico
WizardImageFile=..\assets\wizard.bmp
WizardSmallImageFile=..\assets\wizard-small.bmp
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
OutputDir=output
OutputBaseFilename=MKS-OBD-Setup
UninstallDisplayIcon={app}\ObdScanner.exe

[Messages]
WelcomeLabel2=MKS OBD reads fault codes, live data and battery information from your car.%n%nClose MKS OBD before you continue.

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"

[Files]
Source: "..\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs

[Icons]
Name: "{group}\MKS OBD"; Filename: "{app}\ObdScanner.exe"
Name: "{autodesktop}\MKS OBD"; Filename: "{app}\ObdScanner.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\ObdScanner.exe"; Description: "Launch MKS OBD"; Flags: nowait postinstall skipifsilent
