# Changelog

Todas las entradas de cambios notables de este proyecto se documentan en este archivo.

El formato está basado en [Keep a Changelog](https://keepachangelog.com/es-ES/1.0.0/),
y este proyecto sigue [Semantic Versioning](https://semver.org/lang/es/).

## [1.1.0] - 2026-08-12

### Fixed (auditoría de código)
- **ID-001:** `PagoService.RegistrarPagoAsync` ahora es atómico: la lectura del saldo, la
  validación y el insert del pago corren dentro de una transacción compartida
  (`IUnitOfWorkFactory`), de modo que dos pagos concurrentes no dejan saldo negativo.
- **ID-002:** `GlobalExceptionHandler` distingue `AppException` (dominio, ya informada) de un
  bug inesperado; para estos últimos dispara el evento `UnexpectedError` para que la UI revierta
  el estado afectado en lugar de silenciar la operación.
- **ID-003:** los handlers de UI `async void` se envuelven en `Helpers.SafeAsync`, que informa al
  usuario y registra el fallo (sin depender solo del handler global).
- **ID-004:** el backup de cierre ya no es fire-and-forget: `MainWindow_Closing` espera a que
  termine el backup antes de cerrar.
- **ID-005:** `BackupService` hace `wal_checkpoint(TRUNCATE)` y copia atómica, evitando respaldos
  inconsistentes por el WAL de SQLite.
- **ID-006:** los `catch` silenciosos de IO/config (en `AppPaths`, `DatabaseConfig`, `Program.cs`)
  ahora registran el error en `logs/error.log`.
- **ID-007:** el reporte por mes filtra por rango de fechas (SARGable) en lugar de `.Month/.Year`.
- **ID-009:** el soft-delete en cascada usa `ExecuteUpdate` (sin materializar entidades) y solo
  afecta filas activas.
- **ID-010:** `DecimalExtensions.ParseMonto` no asume "miles" cuando hay 3 decimales sin grupo de
  miles válido; esos montos se rechazan.
- **ID-014:** `AplicarFiltro` usa `Contains(..., OrdinalIgnoreCase)` en lugar de `.ToLower()` por
  celda en cada tecla.
- **ID-015:** antes de `Process.Start` sobre un PDF se valida existencia y tamaño.

### Changed
- **ID-011:** `FechaPago` se asigna en `PagoService` (y `AnotacionService`), no en la UI.
- **ID-008:** nueva migración `AddIndicesFechaPagoMesAviso` con índices en
  `Pagos.fecha_pago` y `Presupuestos.mes_aviso`.

### Documented (no implementado)
- **ID-016:** cifrado de la base de datos (datos de pacientes en claro, Ley 25.326). Se dejó
  como hallazgo documentado a la espera de definir la infraestructura de claves. Véase
  `docs/AUDITORIA-ID016-CIFRADO.md`. La opción canónica futura es SQLCipher (AES-256).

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
