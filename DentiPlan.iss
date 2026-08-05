; DentiPlan - Instalador completo (todo en uno)
; Incluye la app (self-contained, .NET embebido) + SQL Server Express (se instala solo si falta).
; Detecta si ya existe la instancia SQLEXPRESS y la omite (no da error).
; El asistente muestra el logo y el nombre DentiPlan.
; Compilar con: ISCC.exe DentiPlan.iss

#define MyAppName "DentiPlan"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "leonardo lazzaroni"
#define MyAppExeName "BudgetManager.exe"

[Setup]
AppId={{8F3C2A1B-6E49-4D2C-9B7A-1C5D0E3F2A8B}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
VersionInfoVersion={#MyAppVersion}
VersionInfoCompany={#MyAppPublisher}
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
AllowNoIcons=no
OutputDir=installer
OutputBaseFilename={#MyAppName}-Setup
SetupIconFile=BudgetManager\Recursos\LogoDentiPlan.ico
WizardSmallImageFile=BudgetManager\Recursos\LogoDentiPlan.png
WizardImageFile=installer-deps\DentiPlan-Wizard.png
WizardImageStretch=no
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
ArchitecturesInstallIn64BitMode=x64os
PrivilegesRequired=admin
UninstallDisplayIcon={app}\{#MyAppExeName}
UninstallDisplayName={#MyAppName}

[Languages]
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"

[Files]
; App self-contained (runtime .NET embebido). No requiere .NET instalado en destino.
Source: "publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
; SQL Server Express (solo se extrae a temp y se ejecuta si falta la instancia SQLEXPRESS)
Source: "installer-deps\SQLEXPR_x64_ENU.exe"; DestDir: "{tmp}"; Flags: deleteafterinstall

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{group}\Desinstalar {#MyAppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Tasks]
Name: "desktopicon"; Description: "Crear icono en el escritorio"; GroupDescription: "Opciones adicionales:"

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Iniciar {#MyAppName}"; Flags: nowait postinstall skipifsilent

[Code]
var
  InstallSQL: Boolean;

function SQLExpressInstalled(): Boolean;
var
  Instances: string;
begin
  // Consulta el registro nativo (x64) de instancias de SQL Server
  if RegQueryStringValue(HKEY_LOCAL_MACHINE,
       'SOFTWARE\Microsoft\Microsoft SQL Server',
       'InstalledInstances', Instances) then
  begin
    Result := Pos('SQLEXPRESS', Uppercase(Instances)) > 0;
  end
  else
    Result := False;
end;

procedure InitializeWizard();
begin
  InstallSQL := not SQLExpressInstalled();
  if InstallSQL then
  begin
    // Aviso previo: la instalacion de SQL Server Express puede tardar varios minutos
    MsgBox('No se detecto la instancia SQL Server Express (SQLEXPRESS) en este equipo.' + #13#10 +
           'El instalador la configurara automaticamente. Este paso puede tardar varios minutos.' + #13#10 +
           'No cierre el asistente.',
           mbInformation, MB_OK);
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  ResultCode: Integer;
  Params: string;
begin
  if CurStep = ssInstall then
  begin
    if InstallSQL then
    begin
      WizardForm.StatusLabel.Caption := 'Instalando SQL Server Express (puede tardar varios minutos)...';
      // Instalador de SQL Server Express. Requiere el binario completo en installer-deps.
      Params := '/Q /ACTION=Install /FEATURES=SQL /INSTANCENAME=SQLEXPRESS ' +
                '/SQLSVCACCOUNT="NT AUTHORITY\NETWORK SERVICE" ' +
                '/SQLSYSADMINACCOUNTS="BUILTIN\Administrators" ' +
                '/AGTSVCACCOUNT="NT AUTHORITY\NETWORK SERVICE" ' +
                '/TCPENABLED=1 /UPDATEENABLED=0 /IACCEPTSQLSERVERLICENSETERMS';
      if Exec(ExpandConstant('{tmp}\SQLEXPR_x64_ENU.exe'), Params,
              '', SW_SHOWNORMAL, ewWaitUntilTerminated, ResultCode) then
      begin
        if ResultCode = 3010 then
        begin
          // Reinicio requerido por SQL Server
          MsgBox('SQL Server Express se instalo pero requiere reiniciar el equipo.' + #13#10 +
                 'Reinicie antes de abrir DentiPlan la primera vez.',
                 mbInformation, MB_OK);
        end
        else if ResultCode <> 0 then
        begin
          MsgBox('La instalacion de SQL Server Express finalizo con codigo ' + IntToStr(ResultCode) +
                 '. Si DentiPlan no se conecta, instale SQL Server Express manualmente.',
                 mbError, MB_OK);
        end;
      end
      else
      begin
        MsgBox('No se pudo iniciar el instalador de SQL Server Express. ' +
               'Instalelo manualmente para que DentiPlan funcione.',
               mbError, MB_OK);
      end;
    end;
  end;
end;
