; DentiPlan - Instalador completo (todo en uno, offline)
; Incluye la app (self-contained) + SQL Server Express (se instala solo si falta).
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
; App self-contained (runtime .NET embebido)
Source: "publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
; SQL Server Express (solo se extrae a temp y se ejecuta si falta la instancia)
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
    MsgBox('No se detecto SQL Server Express en este equipo.' + #13#10 +
           'El instalador configurara SQL Server Express (instancia SQLEXPRESS) automaticamente.' + #13#10 +
           'Este paso puede tardar varios minutos. No cierre el asistente.',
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
      // Se usa el instalador web de SQL Server Express (SSEI): descarga e instala
      // la instancia SQLEXPRESS silenciosamente. Requiere conexion a internet en el equipo destino.
      Params := '/Action=Install /Language=En /Quiet /SQLINSTANCENAME=SQLEXPRESS /IACCEPTSQLSERVERLICENSETERMS';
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
