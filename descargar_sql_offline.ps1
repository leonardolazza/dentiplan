# Descarga los medios COMPLETOS de SQL Server Express (OFFLINE) usando el SSEI.
# Ejecutar COMO ADMINISTRADOR (clic derecho -> Ejecutar con PowerShell).
# Al terminar, mueve el exe del motor a installer-deps\SQLEXPR_x64_ENU.exe
# para que el instalador DentiPlan quede 100% offline.

$ErrorActionPreference = 'Stop'
$base = 'C:\Users\Leo\Desktop\gestor de presupuestos'
$ssei = Join-Path $base 'installer-deps\SQL2025-SSEI-Expr.exe'
$media = Join-Path $base 'installer-deps\sqlmedia'
$dest = Join-Path $base 'installer-deps\SQLEXPR_x64_ENU.exe'

if (-not (Test-Path $ssei)) { Write-Error "No se encontro $ssei"; exit 1 }

New-Item -ItemType Directory -Force -Path $media | Out-Null
Write-Output "Descargando medios de SQL Server Express (offline)... esto puede tardar varios minutos."
& $ssei /Action=Download /MediaPath="$media" /Language=En /Quiet
Write-Output "Descarga finalizada. Buscando el exe del motor..."

# El exe del motor suele llamarse SQLEXPR_x64_ENU.exe dentro de los medios
$motor = Get-ChildItem -Path $media -Recurse -Filter 'SQLEXPR_x64_ENU.exe' | Select-Object -First 1
if (-not $motor) {
    # En SQL 2025 los medios pueden tener otro nombre; buscar cualquier *SQLEXPR*.exe
    $motor = Get-ChildItem -Path $media -Recurse -Filter '*SQLEXPR*.exe' | Select-Object -First 1
}
if (-not $motor) {
    Write-Error "No se encontro el exe del motor en $media. Revisa manualmente."
    exit 1
}

# Mover el motor al destino esperado por el instalador
if (Test-Path $dest) { Remove-Item -Force $dest }
Move-Item -Path $motor.FullName -Destination $dest -Force
Write-Output ("Listo. Motor SQL en: $dest (" + (Get-Item $dest).Length + " bytes)")
Write-Output "Ahora podés recompilar el instalador DentiPlan (el setup quedara offline)."
