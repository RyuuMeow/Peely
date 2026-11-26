#define AppName "Peely"
[Setup]
AppId={{86E3B588-8D31-46DB-8F10-996A13D17977}
AppName={#AppName}
AppVersion={#AppVersion}
VersionInfoVersion={#AppVersion}.0
AppPublisher=RyuuMeow
AppPublisherURL=https://github.com/RyuuMeow/Peely
AppSupportURL=https://github.com/RyuuMeow/Peely/issues
DefaultDirName={localappdata}\Programs\Peely
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.22000
DisableProgramGroupPage=yes
UninstallDisplayIcon={app}\Peely.exe
SetupIconFile=..\Peely.ico
AppMutex=Local\Peely.Desktop
OutputDir={#ReleaseDir}
OutputBaseFilename=Peely-{#AppVersion}-win-x64-Setup
Compression=lzma2/fast
SolidCompression=yes
WizardStyle=modern

[Files]
Source: "{#Payload}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\Peely"; Filename: "{app}\Peely.exe"

[Code]
procedure CurUninstallStepChanged(Step: TUninstallStep);
var
  Value: String;
begin
  if Step = usUninstall then
    if RegQueryStringValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'Peely', Value) then
      if CompareText(Value, '"' + ExpandConstant('{app}\Peely.exe') + '"') = 0 then
        RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'Peely');
end;
