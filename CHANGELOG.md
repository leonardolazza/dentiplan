# Changelog

Todas las entradas de cambios notables de este proyecto se documentan en este archivo.

El formato está basado en [Keep a Changelog](https://keepachangelog.com/es-ES/1.0.0/),
y este proyecto sigue [Semantic Versioning](https://semver.org/lang/es/).

## [1.0.0] - 2026-08-10

### Changed
- **Migración de SQL Server Express a SQLite embebida.** La base de datos ahora es un
  único archivo (`BudgetManager.db`) en `%LocalAppData%\DentiPlan`, sin necesidad de
  instalar SQL Server. El respaldo es una copia del archivo `.db` (antes usaba `sqlcmd`).
- `DatabaseConfig` resuelve una connection string SQLite legible desde `appsettings.json`
  (con marcador portable `%LocalAppData%`) o un fallback en el perfil del usuario.
- `BackupService` reescrito: copia el `.db` a `Backups/` con instructivo `.txt` (TDD).
- `DentiPlan.iss` simplificado: instalador self-contained sin lógica de SQL Server Express.
- `appsettings.json` apunta a `Data Source=%LocalAppData%\DentiPlan\BudgetManager.db`.

### Added
- Documentación canónica: `README.md`, `CONTRIBUTING.md`, `docs/CODE-DOCUMENTATION.md`,
  `diagramas/mecanismo.mmd`, `LICENSE` (MIT).
- `AppPaths.DatabaseDir` / `AppPaths.DatabasePath` para ubicar la DB en runtime.

### Removed
- Referencias a `Microsoft.Data.SqlClient` y `Microsoft.EntityFrameworkCore.SqlServer`.
- Binario `SQLEXPR_x64_ENU.exe` del instalador y su detección/instalación de SSEI.

## [Previo] - histórico
Versiones anteriores usaban SQL Server Express como motor de base de datos, con detección
e instalación automática vía el instalador Inno Setup. Ver historial de git (`git log`).
