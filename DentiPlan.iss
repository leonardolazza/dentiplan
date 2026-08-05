; DentiPlan - Instalador (asistente paso a paso)
; Generado para publicar la app self-contained en otros equipos.
; Compilar con: ISCC.exe DentiPlan.iss

#define MyAppName "DentiPlan"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "leonardo lazzaroni"
#define MyAppExeName "BudgetManager.exe"

[Setup]
; NOTA: el AppId debe ser único y estable (no cambiar entre versiones).
AppId={{8F3C2A1B-6E49-4D2C-9B7A-1C5D0E3F2A8B}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
;VersionInfo
VersionInfoVersion={#MyAppVersion}
VersionInfoCompany={#MyAppPublisher}
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
; El usuario puede elegir la carpeta de instalación (pantalla SelectDir).
AllowNoIcons=no
; Licencia opcional: si existe se muestra; si no, se omite la página.
; LicenseFile=
OutputDir=installer
OutputBaseFilename={#MyAppName}-Setup
SetupIconFile=BudgetManager\Recursos\LogoDentiPlan.ico
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
; Arquitectura: la app es x64 self-contained.
ArchitecturesInstallIn64BitMode=x64
PrivilegesRequired=admin
; El instalador mismo lleva el icono.
UninstallDisplayIcon={app}\{#MyAppExeName}
UninstallDisplayName={#MyAppName}

[Languages]
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"

[Files]
; Toda la carpeta de publicación self-contained.
Source: "publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{group}\Desinstalar {#MyAppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Tasks]
Name: "desktopicon"; Description: "Crear icono en el escritorio"; GroupDescription: "Opciones adicionales:"

[Run]
; No ejecuta la app automáticamente; el usuario la abre desde el acceso directo.
Filename: "{app}\{#MyAppExeName}"; Description: "Iniciar {#MyAppName}"; Flags: nowait postinstall skipifsilent
