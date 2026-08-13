; DentiPlan - Instalador completo (todo en uno)
; Aplicación WPF self-contained (.NET embebido) + base de datos SQLite embebida.
; NO requiere SQL Server ni .NET instalado en destino: la DB se crea en el perfil
; del usuario (%LocalAppData%\DentiPlan) al primer arranque.
; El asistente muestra el logo y el nombre DentiPlan.
; Compilar con: ISCC.exe DentiPlan.iss

#define MyAppName "DentiPlan"
#define MyAppVersion "1.1.0"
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
OutputBaseFilename={#MyAppName}-Setup-{#MyAppVersion}
SetupIconFile=BudgetManager\Recursos\LogoDentiPlan.ico
WizardSmallImageFile=BudgetManager\Recursos\LogoDentiPlan.png
WizardImageFile=installer-deps\DentiPlan-Wizard.png
WizardImageStretch=no
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
; Solo x64: la app se publica self-contained para win-x64 (SQLite no requiere servidor).
ArchitecturesInstallIn64BitMode=x64os
ArchitecturesAllowed=x64os
; Requiere Windows 10 1809+ (runtime .NET 9).
MinVersion=10.0.17763
; Updates limpios sobre instalación previa (mismo AppId).
UsePreviousAppDir=yes
DisableProgramGroupPage=auto
PrivilegesRequired=admin
UninstallDisplayIcon={app}\{#MyAppExeName}
UninstallDisplayName={#MyAppName}

[Languages]
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"

[Files]
; App self-contained (runtime .NET embebido). No requiere .NET ni SQL Server instalados.
; ID-026: defensa en profundidad — NUNCA empaquetar la base de datos, ni archivos WAL/SHM,
; ni las carpetas Backups/logs. La BD se crea vacía en el perfil del usuario (%LocalAppData%\DentiPlan)
; al primer arranque; empaquetar un .db arrastraría los datos del equipo de desarrollo al cliente.
Source: "publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs; Excludes: "Backups\* logs\* *.db *.shm *.wal"
; Icono del logo para los accesos directos
Source: "BudgetManager\Recursos\LogoDentiPlan.ico"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\LogoDentiPlan.ico"
Name: "{group}\Desinstalar {#MyAppName}"; Filename: "{uninstallexe}"; IconFilename: "{app}\LogoDentiPlan.ico"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\LogoDentiPlan.ico"; Tasks: desktopicon

[Tasks]
Name: "desktopicon"; Description: "Crear icono en el escritorio"; GroupDescription: "Opciones adicionales:"

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Iniciar {#MyAppName}"; Flags: nowait postinstall skipifsilent
