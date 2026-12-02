; AF.MIXER – Windows-Installer für Inno Setup 6.6 oder neuer (auch Inno Setup 7).
; AF.MIXER – Windows installer for Inno Setup 6.6 or later (also Inno Setup 7).
;
; Wird beim Release-Build von AF.Mixer.App übersetzt (installer\AF.Mixer.Installer.targets); dort kommen
; /DPublishDir, /DAppVersion, /DNumericVersion, /DOutputDir und /DRepoRoot her.
;
; Installiert ohne Administratorrechte nach %LOCALAPPDATA%\Programs\AF.MIXER (im Dialog auch für alle Benutzer
; nach C:\Program Files\AF.MIXER). Einstellungen (%APPDATA%\AF.MIXER), Diagnose (%LOCALAPPDATA%\AF.MIXER),
; eigene Klänge und Projekte bleiben beim Deinstallieren erhalten.
;
; Bilder: installer\assets (erzeugt von design\brand\generate_assets.py); Setup wählt je DPI-Stufe das passende,
; im dunklen Windows-Design die dunkle Variante.

#if Ver < EncodeVer(6, 6, 0, 0)
  #error Inno Setup 6.6 oder neuer wird benötigt (PNG-Bilder und dunkles Design).
#endif
#ifndef PublishDir
  #error PublishDir fehlt – das Setup entsteht beim Release-Build von AF.Mixer.App.
#endif
#ifndef AppVersion
  #define AppVersion "0.1.0"
#endif
#ifndef NumericVersion
  #define NumericVersion "0.1.0"
#endif
#ifndef OutputDir
  #define OutputDir "..\artifacts\installer"
#endif
#ifndef RepoRoot
  #define RepoRoot ".."
#endif

#define AppName "AF.MIXER"
#define AppExeName "AF.Mixer.exe"
#define AppPublisher "AF.MIXER contributors"
#define AppAssets RepoRoot + "\src\AF.Mixer.App\Assets"
#define ProjectExtension ".afmix"
#define ProjectProgId "AFMIXER.Project"
#define ProjectIconName "AF.Mixer.Project.ico"

[Setup]
; Die AppId bleibt für alle Versionen gleich, damit Updates die vorhandene Installation ersetzen.
AppId={{5802BBB0-3BB6-4885-9338-7725ADD9BEE0}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppPublisher}
AppCopyright=Copyright (C) 2026 AF.MIXER contributors. GPL-3.0-or-later.
VersionInfoVersion={#NumericVersion}
VersionInfoProductName={#AppName}
VersionInfoDescription={#AppName} Setup
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
DisableWelcomePage=no
LicenseFile={#RepoRoot}\LICENSE
UninstallDisplayIcon={app}\{#AppExeName}
UninstallDisplayName={#AppName}
OutputDir={#OutputDir}
OutputBaseFilename=AF.MIXER-{#AppVersion}-setup-x64
Compression=lzma2/ultra64
SolidCompression=yes
LZMANumBlockThreads=4
; Aussehen: modern, folgt dem hellen oder dunklen Windows-Design.
WizardStyle=modern dynamic
SetupIconFile={#AppAssets}\AF.Mixer.ico
WizardImageFile=assets\wizard-large-light-*.png
WizardImageFileDynamicDark=assets\wizard-large-dark-*.png
WizardSmallImageFile=assets\wizard-small-*.png
; 64-Bit-Programm: läuft auf x64 und auf Arm64-Windows 11 (Emulation).
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
; Ohne Administratorrechte; im Dialog wählbar „für alle Benutzer“.
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
UsedUserAreasWarning=no
ChangesAssociations=yes
; Läuft AF.MIXER noch, bietet Setup an, es zu schließen.
CloseApplications=yes
RestartApplications=no
ShowLanguageDialog=auto
LanguageDetectionMethod=uilanguage

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "de"; MessagesFile: "compiler:Languages\German.isl"

[CustomMessages]
en.ProjectFileType=AF.MIXER project
de.ProjectFileType=AF.MIXER-Projekt
en.FileAssociationGroup=File types:
de.FileAssociationGroup=Dateitypen:
en.AssociateProjects=Open %1 project files with AF.MIXER
de.AssociateProjects=%1-Projektdateien mit AF.MIXER öffnen

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked
Name: "associate"; Description: "{cm:AssociateProjects,{#ProjectExtension}}"; GroupDescription: "{cm:FileAssociationGroup}"

[Files]
; Selbstständig veröffentlicht (mit .NET-Laufzeit): keine separate .NET-Installation nötig.
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#AppAssets}\{#ProjectIconName}"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExeName}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExeName}"; Tasks: desktopicon

[Registry]
; Dateizuordnung .afmix (HKA = für den aktuellen Benutzer bzw. bei Installation für alle in HKLM).
Root: HKA; Subkey: "Software\Classes\{#ProjectExtension}"; ValueType: string; ValueName: ""; ValueData: "{#ProjectProgId}"; Flags: uninsdeletevalue; Tasks: associate
Root: HKA; Subkey: "Software\Classes\{#ProjectExtension}\OpenWithProgids"; ValueType: string; ValueName: "{#ProjectProgId}"; ValueData: ""; Flags: uninsdeletevalue; Tasks: associate
Root: HKA; Subkey: "Software\Classes\{#ProjectProgId}"; ValueType: string; ValueName: ""; ValueData: "{cm:ProjectFileType}"; Flags: uninsdeletekey; Tasks: associate
Root: HKA; Subkey: "Software\Classes\{#ProjectProgId}\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: "{app}\{#ProjectIconName}"; Tasks: associate
Root: HKA; Subkey: "Software\Classes\{#ProjectProgId}\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#AppExeName}"" ""%1"""; Tasks: associate
Root: HKA; Subkey: "Software\Classes\Applications\{#AppExeName}\SupportedTypes"; ValueType: string; ValueName: "{#ProjectExtension}"; ValueData: ""; Flags: uninsdeletekey; Tasks: associate

[Run]
Filename: "{app}\{#AppExeName}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent
