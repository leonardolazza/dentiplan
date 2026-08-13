# Prompt para el agente implementador — Resolver hallazgos Altas (ID-027, ID-029, ID-035)

> Sesión objetivo: ejecutor de código (perfil "Cy"), NO auditor. El diagnóstico ya está hecho por Hermes; vos implementás y verificás.

---

## Contexto (leelo primero)

Proyecto: **Gestor de Presupuestos DentiPlan** — app desktop Windows.
- **Stack:** C# / .NET 9 / WPF, Entity Framework Core 9, **SQLite embebida** (1 archivo en `%LocalAppData%\DentiPlan\BudgetManager.db`), FluentValidation, PdfSharp.
- **Convenciones obligatorias (ver `AGENTS.md`):** TDD primero (escribir el test, correr `dotnet test`, no seguir hasta verde), commits Conventional Commits con scope `fix(saas):` / `feat(saas):`, sin overengineering, `dotnet build` limpio + `dotnet test` verde antes de cada commit.
- **Tests:** `BudgetManager.Tests` (xUnit + FluentAssertions). Integración con SQLite **real** en archivo temporal (`SqliteTestDatabase`), NO InMemory.
- El build actual compila limpio (0 warn / 0 err, verificado por Hermes).

El diagnóstico completo y los diffs V4A listos están en **`PATCHES-ALTAS.md`** (raíz del repo). Este prompt es la orden de trabajo.

---

## Objetivo

Resolver los 3 hallazgos de severidad **Alta** de la auditoría:

### 1) ID-027 — Habilitar FKs de SQLite por conexión
- SQLite no activa `foreign_keys` por defecto y EF Core no lo hace. Sin ello, `DeleteBehavior.Restrict` del modelo (BudgetDbContext) no se aplica a nivel motor → borrados pueden dejar hijos huérfanos/FK rotas sin que la app lo note.
- **Hacer:** crear `BudgetManager/Models/Data/SqliteForeignKeysInterceptor.cs` (ya tiene el diff en PATCHES-ALTAS.md) y registrarlo en `OnConfiguring` con `.AddInterceptors(new SqliteForeignKeysInterceptor())`.
- **⚠️ Riesgo de upgrade:** una base de cliente YA instalada con filas huérfanas puede fallar en el primer `Migrate()` al activarse las FKs. Antes de liberar a clientes existentes, limpiá/repair los huérfanos, o documentá el upgrade como "solo base fresca".

### 2) ID-029 — Unificar el borrado en cascada en un solo lugar
- Hoy hay dos implementaciones divergentes de "borrado en cascada de cliente" (la del `DbContext.ApplySoftDeleteCascade` desactiva Presupuestos+Cuotas+Pagos+**Anotaciones**; los repos `SoftDeleteByClienteIdAsync` no coinciden).
- **Hacer:** aplicar los 4 patches de repositorios en PATCHES-ALTAS.md (Pago/Cuota/Anotacion/Presupuesto). **Mantené las firmas intactas** (`SoftDeleteByClienteIdAsync(int, BudgetDbContext?)`) porque están cubiertas por tests existentes (`AnotacionRepositoryTests`, `CuotaRepositoryTests`, `RepositoryBaseIntegrationTests`). Reimplementar usando `ExecuteUpdate` que desactive solo filas `Activo=true`, delegando a la misma lógica del `DbContext`.

### 3) ID-035 — Cifrado de la DB — ❌ RESUELTO: DESCARTADO (Leo, 2026-08-12)
> **Cerrado. No hay trabajo pendiente en este ítem.** Leo decidió no cifrar: DentiPlan es un
> proyecto **local para el cliente** (mono-usuario, sin red ni servidor), así que el cifrado a
> nivel de app no agrega protección real y sí agrega riesgo de pérdida de datos. La protección
> en reposo queda delegada a BitLocker / cifrado de disco del SO.
> La carpeta `ID016-cifrado-pendiente/` **fue eliminada**. Ver `docs/AUDITORIA-ID016-CIFRADO.md`.
> Se reabre solo si el producto pasa a red, nube o multi-consultorio.

---

## Procedimiento (TDD estricto)

1. **Leer** `PATCHES-ALTAS.md` y `AGENTS.md`.
2. Para ID-027 e ID-029: **escribir los tests primero** (guía en PATCHES-ALTAS.md):
   - `FK_Activas_AlBorrarPresupuestoConPagos` — con `SqliteTestDatabase`, verificar que `PRAGMA foreign_keys` retorna 1 tras abrir conexión (el interceptor funciona).
   - `SoftDeleteCliente_DesactivaAnotaciones_Y_Cuotas_Y_Pagos` — borrar cliente vía `ClienteRepository.SoftDeleteAsync` dentro de `UnitOfWork` y assert que Anotaciones/Cuotas/Pagos quedan `Activo=false`.
   - `SoftDeleteCliente_NoDejaHuerfanos` — insertar cliente→presupuesto→pago, borrar cliente, verificar que el pago no aparece en `GetByClienteIdAsync`.
3. Aplicar los patches V4A de ID-027 e ID-029.
4. `dotnet build` → debe quedar limpio. `dotnet test` → debe quedar verde (los tests existentes de repositorios deben seguir pasando con las firmas intactas).
5. Si algo de ID-035 está habilitado por decisión de Leo, integrar y testear `DbEncryptionTests`.
6. **Commits separados** por ID: `fix(saas): ID-027 habilita foreign_keys de SQLite por conexión` y `fix(saas): ID-029 unifica borrado en cascada de cliente`. Solo commitear con build+test verdes.

---

## Restricciones

- No hagas overengineering: aplicá exactamente los diffs, no agregues capas/abstracciones extra.
- No modifiques la UI ni los coordinadores para esto.
- No resuelvas los hallazgos Medios (ID-028/030/032) salvo que se indique explícitamente.
- Si al aplicar un patch algo no encaja (línea cambió), re-leé el archivo actual y ajustá el contexto; no apliques ciegamente.
- Reportá con `dotnet test` real (no asumas). Si un test falla, investigá la causa raíz, no silencies.

---

## Entregable esperado

- Build limpio + `dotnet test` verde (pegá el output).
- Los 2 commits (o 3 si ID-035 procede).
- Un resumen de 5 líneas: qué hiciste, qué tests agregaste, y el estado de ID-035 (resuelto / pendiente-decisión-Leo).
