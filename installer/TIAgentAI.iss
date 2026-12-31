; TIAgentAI.iss - Instalador de TIAgent AI
; Compilar con Inno Setup 6.7 o superior (ISCC.exe TIAgentAI.iss)

#define AppName "TIAgent AI"
#ifndef AppVersion
  #define AppVersion "0.14.1"
#endif
#define AppPublisher "Urtzi Del Val"
#define AppURL "https://github.com/urtziDV/TIAGent-AI"

[Setup]
AppId={{437BD35E-422E-43A9-BCF5-DF1CD11AAB5F}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppPublisher}
AppPublisherURL={#AppURL}
AppSupportURL={#AppURL}
AppUpdatesURL={#AppURL}
AppComments=Add-In de IA para TIA Portal V19/V20/V21
AppCopyright=Copyright (c) 2026 Iztru
DefaultDirName={localappdata}\TIAgentAI
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableWelcomePage=no
DisableReadyPage=no
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=dist
OutputBaseFilename=TIAgentAI-Setup-{#AppVersion}
SetupIconFile=..\addin\assets\TIAgentAI.ico
UninstallDisplayIcon={app}\TIAgentAI.ico
LicenseFile=..\LICENSE
InfoAfterFile=INFO_AFTER.txt
Compression=lzma2
SolidCompression=yes
WizardStyle=modern dynamic
ShowLanguageDialog=no
SetupLogging=yes
VersionInfoVersion={#AppVersion}.0
VersionInfoProductVersion={#AppVersion}.0
VersionInfoProductName={#AppName}
VersionInfoDescription=TIAgent AI Setup

[Languages]
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"

[Files]
; Extracción temporal de la detección previa.
Source: "preflight.ps1"; Flags: dontcopy

; Add-In: solo las versiones de TIA detectadas en este equipo.
Source: "..\addin\dist\v19\TIAgentAI.AddIn.addin"; DestDir: "{userappdata}\Siemens\Automation\Portal V19\UserAddIns"; Flags: ignoreversion; Check: ShouldInstallV19
Source: "..\addin\dist\v21\TIAgentAI.AddIn.addin"; DestDir: "{userappdata}\Siemens\Automation\Portal V21\UserAddIns"; Flags: ignoreversion; Check: ShouldInstallV21

; Motor local.
Source: "..\gateway\server.js"; DestDir: "{app}\gateway"; Flags: ignoreversion
Source: "..\gateway\package.json"; DestDir: "{app}\gateway"; Flags: ignoreversion
Source: "..\gateway\lib\*"; DestDir: "{app}\gateway\lib"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\gateway\public\*"; DestDir: "{app}\gateway\public"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\gateway\scripts\*"; DestDir: "{app}\gateway\scripts"; Flags: ignoreversion recursesubdirs createallsubdirs

; Recursos y documentacion local.
Source: "..\addin\assets\TIAgentAI.ico"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "INFO_AFTER.txt"; DestDir: "{app}"; DestName: "LEEME.txt"; Flags: ignoreversion
Source: "..\README.md"; DestDir: "{app}\docs"; Flags: ignoreversion
Source: "..\README_EN.md"; DestDir: "{app}\docs"; Flags: ignoreversion
Source: "..\docs\MANUAL_USUARIO_ES.md"; DestDir: "{app}\docs"; Flags: ignoreversion
Source: "..\docs\USER_MANUAL_EN.md"; DestDir: "{app}\docs"; Flags: ignoreversion
Source: "..\docs\screenshots\*"; DestDir: "{app}\docs\screenshots"; Flags: ignoreversion
Source: "..\docs\gifs\*"; DestDir: "{app}\docs\gifs"; Flags: ignoreversion

[InstallDelete]
Type: files; Name: "{userappdata}\Siemens\Automation\Portal V19\UserAddIns\TiaAgente.AddIn.addin"; Check: ShouldInstallV19
Type: files; Name: "{userappdata}\Siemens\Automation\Portal V21\UserAddIns\TiaAgente.AddIn.addin"; Check: ShouldInstallV21

[UninstallDelete]
Type: filesandordirs; Name: "{app}\logs"
Type: filesandordirs; Name: "{app}\docs"

[Code]
const
  DetectKey = 'Software\TIAgentAI\InstallerDetect';
  McpReleasesURL = 'https://github.com/urtziDV/TIA_Portal_Openness_MCP/releases/latest';

var
  TiaVersions, NodePath, NodeVersion, NodeOk, TiaRunning, McpRoot: String;
  Has19, Has21, Has20: Boolean;
  McpPage: TInputDirWizardPage;
  McpReleasesLink: TNewLinkLabel;
  McpWarned: Boolean;
  PreflightFile: String;
  PowerShellExe: String;

function GetDetectValue(const Name: String): String;
var
  S: String;
begin
  S := '';
  RegQueryStringValue(HKCU, DetectKey, Name, S);
  Result := S;
end;

function RunPreflight(): Boolean;
var
  ResultCode: Integer;
begin
  Result := False;
  PreflightFile := ExpandConstant('{tmp}\preflight.ps1');
  ExtractTemporaryFile('preflight.ps1');
  PowerShellExe := ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe');
  if not Exec(PowerShellExe, '-NoProfile -ExecutionPolicy Bypass -File "' + PreflightFile + '"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode) then
  begin
    Log('No se pudo ejecutar PowerShell para la detección previa.');
    Exit;
  end;
  if ResultCode <> 0 then
  begin
    Log('La detección previa terminó con código ' + IntToStr(ResultCode) + '.');
    Exit;
  end;

  TiaRunning := GetDetectValue('TIA_RUNNING');
  TiaVersions := GetDetectValue('TIA_VERSIONS');
  NodePath := GetDetectValue('NODE_PATH');
  NodeVersion := GetDetectValue('NODE_VERSION');
  NodeOk := GetDetectValue('NODE_OK');
  McpRoot := GetDetectValue('MCP_ROOT');
  Has19 := Pos('19', TiaVersions) > 0;
  Has20 := Pos('20', TiaVersions) > 0;
  Has21 := Pos('21', TiaVersions) > 0;
  Result := True;
end;

function TiaVersionsDisplay(): String;
begin
  Result := TiaVersions;
  StringChangeEx(Result, ',', ', V', True);
  if Result <> '' then Result := 'V' + Result;
end;

function McpDescription(): String;
begin
  Result :=
    'TIA detectado: ' + TiaVersionsDisplay() + ' · Node.js: ' + NodeVersion + #13#10 +
    'Elige la carpeta del proyecto TIA_Portal_Openness_MCP.';
end;

function McpSubCaption(): String;
begin
  if McpRoot <> '' then
    Result := 'Detectada automáticamente: puedes cambiarla.'
  else
    Result := 'No se detectó. Abre la última release del MCP desde el enlace inferior o indica una carpeta válida.';
end;

procedure OpenMcpReleases();
var
  ErrorCode: Integer;
begin
  if not ShellExecAsOriginalUser('open', McpReleasesURL, '', '', SW_SHOWNORMAL, ewNoWait, ErrorCode) then
  begin
    Log('No se pudo abrir el navegador para la release del MCP.');
    MsgBox('No se pudo abrir el navegador. Visita la página de releases del MCP: ' + McpReleasesURL, mbError, MB_OK);
  end;
end;

procedure McpReleasesLinkClick(Sender: TObject; const Link: String; LinkType: TSysLinkType);
begin
  OpenMcpReleases();
end;

function IsValidMcpRoot(const Folder: String): Boolean;
var
  Base: String;
begin
  Result := False;
  if Folder = '' then Exit;
  Base := AddBackslash(Folder);
  Result :=
    FileExists(Base + 'runtime\v19\TiaMcpServer.exe') or
    FileExists(Base + 'runtime\v20\TiaMcpServer.exe') or
    FileExists(Base + 'runtime\v21\TiaMcpServer.exe');
end;

function ShouldInstallV19(): Boolean;
begin
  Result := Has19;
end;

function ShouldInstallV21(): Boolean;
begin
  Result := Has21;
end;

function InitializeSetup(): Boolean;
begin
  if not RunPreflight() then
  begin
    MsgBox('No se pudo ejecutar la detección previa del instalador. Revisa %LOCALAPPDATA%\TIAgentAI\logs\installer-preflight.log.', mbError, MB_OK);
    Result := False;
    Exit;
  end;

  if TiaRunning = '1' then
  begin
    MsgBox('TIA Portal está abierto. Ciérralo por completo (después de guardar el proyecto) y vuelve a ejecutar este instalador.', mbError, MB_OK);
    Result := False;
    Exit;
  end;

  if TiaVersions = '' then
  begin
    MsgBox('No se detectó TIA Portal V19, V20 ni V21 en este equipo.', mbError, MB_OK);
    Result := False;
    Exit;
  end;

  if (not Has19) and (not Has21) then
  begin
    if Has20 then
      MsgBox('Solo se detectó TIA Portal V20. Este instalador incluye paquetes para V19 y V21. El paquete V20 debe compilarse en un equipo con TIA Portal V20 y su SDK de Add-In.', mbError, MB_OK)
    else
      MsgBox('No se encontró una versión de TIA Portal soportada por este instalador (V19 o V21).', mbError, MB_OK);
    Result := False;
    Exit;
  end;

  if Has20 and (Has19 or Has21) then
    SuppressibleMsgBox('Se detectó TIA Portal V20. Este instalador no incluye su paquete; se instalarán V19/V21.', mbInformation, MB_OK, MB_OK);

  if (NodeOk <> '1') or (NodePath = '') then
  begin
    if NodeVersion <> '' then
      MsgBox('Se detectó Node.js ' + NodeVersion + ', pero se necesita Node.js 18 o superior. Instala una versión compatible desde https://nodejs.org y vuelve a ejecutar el instalador.', mbError, MB_OK)
    else
      MsgBox('No se detectó Node.js. Instala Node.js 18 o superior desde https://nodejs.org y vuelve a ejecutar el instalador.', mbError, MB_OK);
    Result := False;
    Exit;
  end;

  Result := True;
end;

procedure InitializeWizard();
begin
  McpPage := CreateInputDirPage(wpSelectTasks,
    'TIA Portal Openness MCP',
    McpDescription(),
    McpSubCaption(),
    False, 'Nueva carpeta');
  McpPage.Add('Carpeta raíz del TIA Portal Openness MCP:');
  McpPage.Values[0] := McpRoot;

  McpReleasesLink := TNewLinkLabel.Create(McpPage);
  McpReleasesLink.Parent := McpPage.Surface;
  McpReleasesLink.AutoSize := False;
  McpReleasesLink.Left := 0;
  McpReleasesLink.Top := McpPage.SurfaceHeight - ScaleY(32);
  McpReleasesLink.Width := McpPage.SurfaceWidth;
  if McpRoot = '' then
    McpReleasesLink.Caption := 'No se detectó el MCP. Abre la <a href="' + McpReleasesURL + '">última release de TIA Portal Openness MCP</a> o indica una carpeta válida.'
  else
    McpReleasesLink.Caption := 'TIA Portal Openness MCP: <a href="' + McpReleasesURL + '">última release</a>.';
  McpReleasesLink.UseVisualStyle := True;
  McpReleasesLink.OnLinkClick := @McpReleasesLinkClick;
  McpReleasesLink.AdjustHeight;
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  if (CurPageID = McpPage.ID) and (not McpWarned) then
  begin
    McpWarned := True;
    if McpRoot = '' then
    begin
      if MsgBox('No se detectó TIA Portal Openness MCP en este equipo.' + #13#10#13#10 +
                'Puedes indicar la carpeta en el siguiente paso, o abrir ahora la página de releases del MCP para descargar la versión más reciente.' + #13#10#13#10 +
                '¿Quieres abrir la página de releases ahora?', mbConfirmation, MB_YESNO) = IDYES then
        OpenMcpReleases();
    end;
  end;
end;

function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if CurPageID = McpPage.ID then
  begin
    if Trim(McpPage.Values[0]) = '' then
    begin
      if MsgBox('No has indicado la carpeta de TIA Portal Openness MCP. ¿Quieres continuar sin configurarlo? Podrás configurarlo más tarde; la página incluye el enlace a la última release del MCP.', mbConfirmation, MB_YESNO) = IDNO then
      begin
        Result := False;
        Exit;
      end;
    end
    else if not IsValidMcpRoot(Trim(McpPage.Values[0])) then
    begin
      MsgBox('La carpeta seleccionada no contiene runtime\v19, runtime\v20 ni runtime\v21 con TiaMcpServer.exe. Selecciona la carpeta raíz correcta de TIA_Portal_Openness_MCP.', mbError, MB_OK);
      Result := False;
      Exit;
    end;
  end;
end;

procedure StopGateways();
var
  ResultCode: Integer;
begin
  if PreflightFile = '' then Exit;
  if not Exec(PowerShellExe, '-NoProfile -ExecutionPolicy Bypass -File "' + PreflightFile + '" -StopGateways', '', SW_HIDE, ewWaitUntilTerminated, ResultCode) then
    Log('No se pudo lanzar el apagado de gateways.');
end;

procedure ConfigureGateway();
var
  ResultCode: Integer;
  Helper: String;
  McpValue: String;
begin
  Helper := ExpandConstant('{app}\gateway\scripts\install-config.js');
  McpValue := Trim(McpPage.Values[0]);
  if not Exec(NodePath, '"' + Helper + '" "' + McpValue + '"', ExpandConstant('{app}\gateway'), SW_HIDE, ewWaitUntilTerminated, ResultCode) then
  begin
    MsgBox('No se pudo ejecutar la configuración del gateway. Revisa los archivos en ' + ExpandConstant('{app}\gateway') + '.', mbError, MB_OK);
    Exit;
  end;
  if ResultCode <> 0 then
  begin
    MsgBox('La configuración del gateway terminó con código ' + IntToStr(ResultCode) + '. Revisa los archivos en ' + ExpandConstant('{app}\gateway') + '.', mbError, MB_OK);
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssInstall then
    StopGateways();
  if CurStep = ssPostInstall then
    ConfigureGateway();
end;
