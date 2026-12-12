; Kelvin kurulum betiği (Inno Setup 6). Derleme: installer\build.ps1
#define AppName "Kelvin"
#define AppVersion "2.0.0"
#define PublishDir "..\src\Kelvin.App\bin\publish\win-x64"

[Setup]
AppId={{6F3B2C1E-8A4D-4E7B-9C52-3D1A7E5B0F84}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=Kelvin
DefaultDirName={autopf}\Kelvin
DefaultGroupName=Kelvin
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=Output
OutputBaseFilename=Kelvin-Kurulum
SetupIconFile=..\src\Kelvin.App\Assets\kelvin.ico
UninstallDisplayIcon={app}\Kelvin.exe
WizardStyle=modern
Compression=lzma2
SolidCompression=yes
CloseApplications=no

[Languages]
Name: "turkish"; MessagesFile: "compiler:Languages\Turkish.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Excludes: "*.pdb"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "redist\PawnIO_setup.exe"; DestDir: "{tmp}"; Flags: deleteafterinstall

[Icons]
Name: "{autoprograms}\Kelvin"; Filename: "{app}\Kelvin.exe"
Name: "{autodesktop}\Kelvin"; Filename: "{app}\Kelvin.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\Kelvin.exe"; Parameters: "--baslangic-kapat"; Flags: runhidden waituntilterminated; StatusMsg: "Eski başlangıç görevi kaldırılıyor..."
Filename: "{app}\Kelvin.exe"; Description: "Kelvin'i başlat"; Flags: postinstall nowait skipifsilent shellexec

[UninstallRun]
Filename: "{app}\Kelvin.exe"; Parameters: "--baslangic-kapat"; Flags: runhidden waituntilterminated; RunOnceId: "KelvinGorevSil"

[Code]
const
  PawnIoKey = 'SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO';

// Waits up to 10 s for the Kelvin mutex to disappear.
function WaitForKelvinExit: Boolean;
var
  I: Integer;
begin
  for I := 1 to 20 do
  begin
    if not CheckForMutexes('Global\Kelvin') then
    begin
      Result := True;
      Exit;
    end;
    Sleep(500);
  end;
  Result := not CheckForMutexes('Global\Kelvin');
end;

// Asks a running Kelvin to exit cleanly (fans back to BIOS). Never kills the process.
procedure CloseRunningKelvin;
var
  Exe: String;
  ResultCode: Integer;
begin
  Exe := ExpandConstant('{app}\Kelvin.exe');
  if not FileExists(Exe) then Exit;
  if not CheckForMutexes('Global\Kelvin') then Exit;
  Exec(Exe, '--cik', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  if WaitForKelvinExit then Exit;
  MsgBox('Kelvin kapatılamadı. Lütfen tepsi menüsünden Çıkış''ı seçip Tamam''a basın.', mbInformation, MB_OK);
  WaitForKelvinExit;
end;

function PawnIoInstalled: Boolean;
begin
  Result := RegKeyExists(HKLM64, PawnIoKey) or RegKeyExists(HKLM32, PawnIoKey);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  CloseRunningKelvin;
  Result := '';
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  ResultCode: Integer;
begin
  if CurStep = ssPostInstall then
  begin
    if not PawnIoInstalled then
    begin
      // PawnIO's own visible wizard; its silent switches are undocumented.
      Exec(ExpandConstant('{tmp}\PawnIO_setup.exe'), '', '', SW_SHOWNORMAL, ewWaitUntilTerminated, ResultCode);
      if not PawnIoInstalled then
        MsgBox('PawnIO sürücüsü kurulmadı. Fan kontrolü ve sıcaklık okuma için gereklidir; kurulumu daha sonra tekrar çalıştırabilirsiniz.', mbInformation, MB_OK);
    end;
  end;
end;

function InitializeUninstall: Boolean;
begin
  CloseRunningKelvin;
  Result := True;
end;
