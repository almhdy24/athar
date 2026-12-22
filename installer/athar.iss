; Athar (أثر) installer — Inno Setup 6.
; Built in CI:  iscc /DAppVersion=1.2.3 /DSourceExe=..\publish\Athar.exe installer\athar.iss
; Output:       installer\Output\Athar-Setup-<version>.exe

#ifndef AppVersion
  #define AppVersion "0.0.0-dev"
#endif
#ifndef NumVersion
  #define NumVersion "0.0.0"
#endif
#ifndef SourceExe
  #define SourceExe "..\publish\Athar.exe"
#endif

#define AppName "Athar"
#define AppNameAr "أثر"
#define Publisher "Elmahdi Dev"
#define PublisherURL "https://almhdy24.com"
#define RepoURL "https://github.com/almhdy24/athar"

[Setup]
; Stable AppId: never change it, upgrades and uninstall rely on it.
AppId={{6C1F4A52-3B9E-4E0B-9F2D-7A41C8E5D0A3}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppNameAr} ({#AppName}) {#AppVersion}
AppPublisher={#Publisher}
AppPublisherURL={#PublisherURL}
AppSupportURL={#RepoURL}/issues
AppUpdatesURL={#RepoURL}/releases
AppCopyright=Copyright (c) 2026 {#Publisher}
VersionInfoVersion={#NumVersion}
VersionInfoCompany={#Publisher}
VersionInfoProductName={#AppName}
VersionInfoDescription=Athar Setup
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
; Per-machine install into Program Files (the app itself requires administrator to read raw volumes).
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.14393
OutputDir=Output
OutputBaseFilename=Athar-Setup-{#AppVersion}
SetupIconFile=Athar.ico
UninstallDisplayIcon={app}\Athar.exe
UninstallDisplayName={#AppNameAr} ({#AppName}) {#AppVersion}
LicenseFile=..\LICENSE
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ShowLanguageDialog=yes
UsePreviousLanguage=no
CloseApplications=yes

[Languages]
Name: "ar"; MessagesFile: "Arabic.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
ar.LaunchAfter=تشغيل أثر الآن
en.LaunchAfter=Launch Athar now
ar.AppComment=استرجاع الملفات المحذوفة دون الكتابة على القرص الذي حُذفت منه
en.AppComment=Safe, read-only deleted-file recovery
ar.WebsiteLink=موقع Elmahdi Dev
en.WebsiteLink=Elmahdi Dev website

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#SourceExe}"; DestDir: "{app}"; DestName: "Athar.exe"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion
Source: "..\src\Athar.App\Fonts\OFL.txt"; DestDir: "{app}"; DestName: "FONT-LICENSE-OFL.txt"; Flags: ignoreversion

[Icons]
Name: "{group}\{#AppNameAr} ({#AppName})"; Filename: "{app}\Athar.exe"; Comment: "{cm:AppComment}"
Name: "{group}\{cm:WebsiteLink}"; Filename: "{#PublisherURL}"
Name: "{group}\{cm:UninstallProgram,{#AppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#AppNameAr} ({#AppName})"; Filename: "{app}\Athar.exe"; Comment: "{cm:AppComment}"; Tasks: desktopicon

[Run]
; The exe requests elevation through its manifest; shellexec lets Windows show the UAC prompt properly.
Filename: "{app}\Athar.exe"; Description: "{cm:LaunchAfter}"; Flags: nowait postinstall skipifsilent shellexec
