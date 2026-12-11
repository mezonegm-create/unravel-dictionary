; Inno Setup script for Unravel — Advanced English Dictionary
; Build: ISCC.exe /DAppVersion=1.0.0 /DSourceDir=<published app folder> /DOutputDir=<dist> installer\Unravel.iss

#ifndef AppVersion
  #define AppVersion "1.0.1"
#endif
#ifndef SourceDir
  #define SourceDir "..\out\Unravel"
#endif
#ifndef OutputDir
  #define OutputDir "..\dist"
#endif

[Setup]
AppId={{6B0E5C1E-3F2B-4C8F-9C61-7A0E2D9B4F11}
AppName=Unravel
AppVersion={#AppVersion}
AppVerName=Unravel {#AppVersion}
AppPublisher=Moaz Negm
AppPublisherURL=https://github.com/mezonegm-create/unravel-dictionary
AppSupportURL=https://github.com/mezonegm-create/unravel-dictionary/issues
AppUpdatesURL=https://github.com/mezonegm-create/unravel-dictionary/releases
AppCopyright=Copyright (c) 2026 Moaz Negm
AppComments=Unravel Advanced English Dictionary — Every Word Made Clear.
VersionInfoVersion={#AppVersion}
VersionInfoDescription=Unravel Advanced English Dictionary Setup
DefaultDirName={autopf}\Unravel
DefaultGroupName=Unravel
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputDir={#OutputDir}
OutputBaseFilename=Unravel-Setup-{#AppVersion}
SetupIconFile=..\src\Unravel.App\Assets\unravel.ico
UninstallDisplayIcon={app}\Unravel.exe
UninstallDisplayName=Unravel — Advanced English Dictionary
WizardStyle=modern
Compression=lzma2/max
SolidCompression=yes
LZMAUseSeparateProcess=yes
DiskSpanning=no
InfoBeforeFile=..\installer\INSTALL_INFO.txt
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Shortcuts:"
Name: "startup"; Description: "Start Unravel in the notification area when I sign in to Windows (keeps the lookup shortcut ready)"; GroupDescription: "Floating lookup:"; Flags: unchecked

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\Unravel"; Filename: "{app}\Unravel.exe"; Comment: "Unravel Advanced English Dictionary"
Name: "{autodesktop}\Unravel"; Filename: "{app}\Unravel.exe"; Tasks: desktopicon
Name: "{userstartup}\Unravel"; Filename: "{app}\Unravel.exe"; Parameters: "--tray"; Tasks: startup

[Run]
Filename: "{app}\Unravel.exe"; Description: "Start Unravel now"; Flags: nowait postinstall skipifsilent

[InstallDelete]
; 1.0.1 replaced the American voice; remove the 1.0.0 model when updating over it.
Type: files; Name: "{app}\speech\voices\en_US-ljspeech-high.onnx"
Type: files; Name: "{app}\speech\voices\en_US-ljspeech-high.onnx.json"
Type: files; Name: "{app}\speech\voices\en_US-ljspeech-high.MODEL_CARD.txt"

[UninstallDelete]
Type: filesandordirs; Name: "{app}\speech"
Type: filesandordirs; Name: "{app}\data"

[Messages]
FinishedLabel=Unravel has been installed. Your personal data (favorites, notes, lists and progress) is stored in %LOCALAPPDATA%\Unravel and is kept if you uninstall or update.
