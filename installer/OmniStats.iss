#ifndef AppVersion
  #define AppVersion "0.3.0-preview.3"
#endif
[Setup]
AppId=OmniStats.Desktop
AppName=OmniStats
AppVersion={#AppVersion}
AppPublisher=Hiago
AppPublisherURL=https://github.com/hiagopsilva/omniStats
DefaultDirName={localappdata}\Programs\OmniStats
DefaultGroupName=OmniStats
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\dist\setup
OutputBaseFilename=OmniStats-Setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
SetupIconFile=..\apps\desktop\Assets\OmniStats.ico
CloseApplications=yes
RestartApplications=no
UsePreviousTasks=no
AppMutex=Local\OmniStats.Desktop
UninstallDisplayIcon={app}\OmniStats.exe

[Languages]
Name: "brazilianportuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"

[Tasks]
Name: "startup"; Description: "Iniciar o OmniStats ao entrar no Windows"
Name: "flash"; Description: "Gravar/atualizar firmware do ESP32 classico (4 MB) pela porta selecionada"; Flags: unchecked

[Files]
Source: "..\dist\desktop\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\dist\flash\*"; DestDir: "{app}\firmware"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\README.md"; DestDir: "{app}"; Flags: ignoreversion

[Registry]
Root: HKCU; Subkey: "Software\OmniStats"; ValueType: string; ValueName: "Port"; ValueData: "{code:GetPort}"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "OmniStats"; ValueData: """{app}\OmniStats.exe"" --tray --port {code:GetPort}"; Tasks: startup; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "OmniStats"; Tasks: not startup; Flags: deletevalue

[Icons]
Name: "{group}\OmniStats"; Filename: "{app}\OmniStats.exe"; Parameters: "--tray --port {code:GetPort}"
Name: "{group}\Desinstalar OmniStats"; Filename: "{uninstallexe}"

[Run]
Filename: "{app}\OmniStats.exe"; Parameters: "--tray --port {code:GetPort}"; Description: "Iniciar OmniStats"; Flags: nowait postinstall skipifsilent

[Code]
var
  PortPage: TInputQueryWizardPage;

procedure InitializeWizard;
var PreviousPort: String;
begin
  PortPage := CreateInputQueryPage(wpSelectDir, 'Conexao USB', 'Informe a porta COM do ESP32',
    'Confira a porta no Gerenciador de Dispositivos. Feche o Monitor Serial e outros programas que usem essa porta.');
  PortPage.Add('Porta COM:', False);
  if RegQueryStringValue(HKCU, 'Software\OmniStats', 'Port', PreviousPort) then
    PortPage.Values[0] := PreviousPort;
end;

function GetPort(Param: String): String;
begin
  Result := Uppercase(Trim(PortPage.Values[0]));
end;

function NextButtonClick(CurPageID: Integer): Boolean;
var P: String; I: Integer;
begin
  Result := True;
  if CurPageID = PortPage.ID then begin
    P := GetPort('');
    Result := (Length(P) >= 4) and (Copy(P, 1, 3) = 'COM');
    for I := 4 to Length(P) do
      if Pos(P[I], '0123456789') = 0 then Result := False;
    if not Result then MsgBox('Informe uma porta valida, por exemplo COM9.', mbError, MB_OK);
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var Code: Integer; Params: String;
begin
  if (CurStep = ssPostInstall) and WizardIsTaskSelected('flash') then begin
    if MsgBox('Confirme: o ESP32 classico de 4 MB esta na porta ' + GetPort('') +
      '. A gravacao substituira seu firmware atual. Continuar?', mbConfirmation, MB_YESNO) = IDYES then begin
      Exec(ExpandConstant('{app}\OmniStats.exe'), '--notify-update --port ' + GetPort(''), '', SW_HIDE, ewWaitUntilTerminated, Code);
      Params := '--chip esp32 --port ' + GetPort('') + ' --baud 115200 --before default-reset --after hard-reset write-flash 0x0 "' +
        ExpandConstant('{app}\firmware\omnistats-full.bin') + '"';
      if not Exec(ExpandConstant('{app}\firmware\esptool.exe'), Params, ExpandConstant('{app}\firmware'), SW_SHOW, ewWaitUntilTerminated, Code) then
        MsgBox('Nao foi possivel iniciar a gravacao. O aplicativo Windows foi instalado.', mbError, MB_OK)
      else if Code <> 0 then
        MsgBox('Falha ao gravar firmware. Confira a porta, cabo, driver e botao BOOT. Execute o instalador novamente para tentar. O aplicativo Windows foi instalado.', mbError, MB_OK)
      else
        MsgBox('Firmware gravado com sucesso.', mbInformation, MB_OK);
    end;
  end;
end;
