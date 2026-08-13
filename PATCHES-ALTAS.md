# Patches listos — Hallazgos Altas (ID-027, ID-029, ID-035)

**Origen:** Auditoría Hermes (perfil auditor), build verificado limpio (0 warn / 0 err).
**Estado:** ESTOS PARCHES NO ESTÁN APLICADOS. Son para que el agente implementador los aplique en otra sesión, preservando la separación auditor/implementador.
**Orden de aplicación sugerido:** 1) ID-027 → 2) ID-029 → 3) TDD + `dotnet test` → 4) ID-035 (requiere decisión previa).

---

## ID-027 — Habilitar FKs de SQLite por conexión

**Por qué:** EF Core no emite `PRAGMA foreign_keys = ON` automáticamente para SQLite. Sin él, `DeleteBehavior.Restrict` (BudgetDbContext.cs:82-144) no tiene efecto a nivel motor y cualquier borrado puede dejar FK rotas/hijos huérfanos sin que la app lo detecte.

**Enfoque:** Registrar un `DbConnectionInterceptor` que ejecute el pragma en `ConnectionOpened`. Es la forma soportada en EF Core 9 (no usar el hook de cadena de conexión, que no se aplica de forma fiable en SQLite).

### Archivo nuevo: `BudgetManager/Models/Data/SqliteForeignKeysInterceptor.cs`

```csharp
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace BudgetManager.Models.Data;

/// <summary>
/// ID-027: SQLite NO habilita foreign_keys por defecto y EF Core no lo hace.
/// Sin este pragma, DeleteBehavior.Restrict/Cascade del modelo no se aplican a nivel motor.
/// Se ejecuta en cada conexión abierta (ConnectionOpened).
/// </summary>
public sealed class SqliteForeignKeysInterceptor : DbConnectionInterceptor
{
    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "PRAGMA foreign_keys = ON;";
        cmd.ExecuteNonQuery();
    }

    public override async Task ConnectionOpenedAsync(
        DbConnection connection,
        ConnectionEndEventData eventData,
        CancellationToken cancellationToken = default)
    {
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "PRAGMA foreign_keys = ON;";
        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }
}
```

### Patch: `BudgetManager/Models/Data/BudgetDbContext.cs` (OnConfiguring)

*** Begin Patch
*** Update File: BudgetManager/Models/Data/BudgetDbContext.cs
@@
 using System;
 using System.Linq;
 using System.Threading;
 using System.Threading.Tasks;
 using Microsoft.EntityFrameworkCore;
 using BudgetManager.Models.Entities;
@@
         protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
         {
             if (!optionsBuilder.IsConfigured)
             {
                 // SQLite embebida: la BD vive en el perfil del usuario (AppPaths.DatabasePath).
                 // Asegurar que el directorio exista (SQLite no lo crea automáticamente).
                 AppPaths.EnsureDirectories();
-                optionsBuilder.UseSqlite(DatabaseConfig.ConnectionString);
+                // ID-027: habilita foreign_keys en cada conexión (SQLite las desactiva por defecto).
+                optionsBuilder
+                    .UseSqlite(DatabaseConfig.ConnectionString)
+                    .AddInterceptors(new SqliteForeignKeysInterceptor());
             }
         }
*** End Patch

**Nota de riesgo:** Al activar FKs, si ya existen filas huérfanas en una base en producción (instalada en la PC de un cliente), el primer `Migrate()`/operación puede fallar al validar integridad. El implementador debe: (a) correr un script de limpieza/repair de huérfanos antes de activar en clientes existentes, o (b) activarlo solo en base fresca y documentar el upgrade. Ver ID-029 (que previene nuevos huérfanos).

---

## ID-029 — Unificar el borrado en cascada en UN solo lugar

**Por qué:** Hoy hay DOS implementaciones de "borrado en cascada de cliente":
1. La del `DbContext.ApplySoftDeleteCascade()` (BudgetDbContext.cs:160-235) → desactiva Presupuestos + Cuotas + Pagos + **Anotaciones**.
2. Los repositorios `SoftDeleteByClienteIdAsync` (Pago/Cuota/Anotacion/Presupuesto) → materializan y hacen `Remove`, desactivando solo lo que cada repo alcanza (AnotacionRepo solo anotaciones; PagoRepo/CuotaRepo usan `SoftDeleteWhereInternalAsync` que hace `Remove` + SaveChanges).

Si el borrado de cliente pasa por la ruta de repositorio (que es la que usa `EliminarClienteCascadaAsync` vía `ClienteRepository.SoftDeleteAsync` → `RepositoryBase.SoftDeleteInternalAsync`), el cascade del DbContext SÍ se dispara al hacer `SaveChanges`. El riesgo real es la **divergencia futura** y las rutas `ExecuteUpdate` directas (p.ej. los `SoftDeleteByPresupuestoIdAsync` de Pago/Cuota repos que usan `SoftDeleteWhereInternalAsync` y NO tocan el cascade del DbContext de la misma forma).

**Enfoque (mínimo, no rompe la suite de tests existente):** Mantener las firmas de `SoftDeleteByClienteIdAsync` (están testeadas en `AnotacionRepositoryTests`, `CuotaRepositoryTests`, `RepositoryBaseIntegrationTests`), pero reimplementarlas para que deleguen al cascade centralizado del `DbContext` mediante `ExecuteUpdate`, igual que ya hace `SoftDeleteClienteChildren`. Así todas las rutas desactivan lo mismo (incluida Anotacion) y hay una sola fuente de verdad.

### Patch: `BudgetManager/Repositories/Implementations/PagoRepository.cs`

*** Begin Patch
*** Update File: BudgetManager/Repositories/Implementations/PagoRepository.cs
@@
         public async Task<int> SoftDeleteByClienteIdAsync(int clienteId, BudgetDbContext? context = null)
         {
-            return await ExecuteAsync(async db =>
-            {
-                var presupuestosIds = await db.Presupuestos.Where(p => p.IdCliente == clienteId).Select(p => p.Id).ToListAsync();
-                var list = await db.Pagos.Where(p => presupuestosIds.Contains(p.IdPresupuesto)).ToListAsync();
-                foreach (var item in list) db.Pagos.Remove(item);
-                return await db.SaveChangesAsync();
-            }, $\"Error al desactivar pagos del cliente ID ({clienteId}).\", context);
+            // ID-029: delega al borrado en cascada centralizado del DbContext (misma lógica que
+            // SoftDeleteClienteChildren). Evita divergencia con la ruta del DbContext y asegura
+            // que solo se desactivan filas Activas.
+            return await ExecuteAsync(async db =>
+            {
+                var presupuestosIds = await db.Presupuestos
+                    .Where(p => p.IdCliente == clienteId && p.Activo)
+                    .Select(p => p.Id).ToListAsync();
+                if (presupuestosIds.Count == 0) return 0;
+                return await db.Pagos
+                    .Where(p => presupuestosIds.Contains(p.IdPresupuesto) && p.Activo)
+                    .ExecuteUpdateAsync(p => p.SetProperty(x => x.Activo, false));
+            }, $\"Error al desactivar pagos del cliente ID ({clienteId}).\", context);
         }
*** End Patch

### Patch: `BudgetManager/Repositories/Implementations/CuotaRepository.cs`

*** Begin Patch
*** Update File: BudgetManager/Repositories/Implementations/CuotaRepository.cs
@@
         public async Task<int> SoftDeleteByClienteIdAsync(int clienteId, BudgetDbContext? context = null)
         {
-            return await ExecuteAsync(async db =>
-            {
-                var presupuestosIds = await db.Presupuestos.Where(p => p.IdCliente == clienteId).Select(p => p.Id).ToListAsync();
-                var list = await db.Cuotas.Where(c => presupuestosIds.Contains(c.IdPresupuesto)).ToListAsync();
-                foreach (var item in list) db.Cuotas.Remove(item);
-                return await db.SaveChangesAsync();
-            }, $\"Error al desactivar cuotas del cliente ID ({clienteId}).\", context);
+            // ID-029: delega al borrado en cascada centralizado (ver ID-027 / SoftDeleteClienteChildren).
+            return await ExecuteAsync(async db =>
+            {
+                var presupuestosIds = await db.Presupuestos
+                    .Where(p => p.IdCliente == clienteId && p.Activo)
+                    .Select(p => p.Id).ToListAsync();
+                if (presupuestosIds.Count == 0) return 0;
+                return await db.Cuotas
+                    .Where(c => presupuestosIds.Contains(c.IdPresupuesto) && c.Activo)
+                    .ExecuteUpdateAsync(c => c.SetProperty(x => x.Activo, false));
+            }, $\"Error al desactivar cuotas del cliente ID ({clienteId}).\", context);
         }
*** End Patch

### Patch: `BudgetManager/Repositories/Implementations/AnotacionRepository.cs`

*** Begin Patch
*** Update File: BudgetManager/Repositories/Implementations/AnotacionRepository.cs
@@
         public async Task<int> SoftDeleteByClienteIdAsync(int clienteId, BudgetDbContext? context = null)
-            => await SoftDeleteWhereInternalAsync(a => a.IdCliente == clienteId, context,
-                $\"Error al desactivar anotaciones del cliente ID ({clienteId}).\");
+        {
+            // ID-029: delega al borrado en cascada centralizado del DbContext (desactiva solo
+            // anotaciones Activas del cliente, igual que SoftDeleteClienteChildren).
+            return await ExecuteAsync(async db =>
+                await db.Anotaciones
+                    .Where(a => a.IdCliente == clienteId && a.Activo)
+                    .ExecuteUpdateAsync(a => a.SetProperty(x => x.Activo, false)),
+                $\"Error al desactivar anotaciones del cliente ID ({clienteId}).\", context);
+        }
*** End Patch

### Patch: `BudgetManager/Repositories/Implementations/PresupuestoRepository.cs`

*** Begin Patch
*** Update File: BudgetManager/Repositories/Implementations/PresupuestoRepository.cs
@@
         public async Task<int> SoftDeleteByClienteIdAsync(int clienteId, BudgetDbContext? context = null)
-            => await SoftDeleteWhereInternalAsync(p => p.IdCliente == clienteId, context,
-                $\"Error al desactivar presupuestos del cliente ID ({clienteId}).\");
+        {
+            // ID-029: delega al borrado en cascada centralizado del DbContext.
+            return await ExecuteAsync(async db =>
+                await db.Presupuestos
+                    .Where(p => p.IdCliente == clienteId && p.Activo)
+                    .ExecuteUpdateAsync(p => p.SetProperty(x => x.Activo, false)),
+                $\"Error al desactivar presupuestos del cliente ID ({clienteId}).\", context);
+        }
*** End Patch

**Por qué `ExecuteUpdate` y no `Remove`:** `ExecuteUpdate` aplica el UPDATE directo en la BD sin materializar entidades, evita que el `ApplySoftDeleteCascade` del DbContext re-dispare sobre las mismas filas (doble trabajo) y garantiza que solo se tocan las `Activo=true`. Mantiene las firmas, así que `RepositoryBaseIntegrationTests.cs:100` y `AnotacionRepositoryTests.cs:73` siguen compilando/corriendo.

---

## TDD sugerido (antes de aplicar ID-027 + ID-029)

Agregar a `BudgetManager.Tests/` (no lo escribo yo; es guía para el implementador):

1. **FK_Activas_AlBorrarPresupuestoConPagos_LanzaSiRestrict** — con un contexto SQLite real (usar `SqliteTestDatabase`), intentar borrar (DELETE físico de prueba) un presupuesto que tiene pagos y verificar que el pragma `foreign_keys=ON` hace que la operación falle a nivel motor (comprobación de que el interceptor está activo: `PRAGMA foreign_keys` debe retornar 1).
2. **SoftDeleteCliente_DesactivaAnotaciones_Y_Cuotas_Y_Pagos** — borrar cliente por la ruta de repositorio (`ClienteRepository.SoftDeleteAsync` dentro de `UnitOfWork`) y assert que Anotaciones, Cuotas y Pagos del cliente quedan `Activo=false` (cubre la unificación de ID-029).
3. **SoftDeleteCliente_NoDejaHuerfanos** — insertar cliente→presupuesto→pago, borrar cliente, verificar que el pago ya no aparece en `GetByClienteIdAsync` (respeta query filter).

Luego: `dotnet test` debe quedar verde. El build ya está verde (verificado).

---

## ID-035 — Cifrado de la DB — ❌ DESCARTADO (decisión de Leo, 2026-08-12)

**Resolución:** NO se implementa. DentiPlan es una app **local mono-usuario** instalada en la PC
del consultorio del cliente: sin red, sin servidor, sin multi-tenencia. En ese modelo de amenaza
el cifrado a nivel de aplicación no agrega protección real y sí agrega riesgo de dejar al cliente
sin acceso a sus propios datos. La protección en reposo queda delegada a BitLocker / cifrado de
disco del sistema operativo.

**Acciones ejecutadas al cerrar:**
- Eliminada la carpeta `ID016-cifrado-pendiente/` (código exploratorio muerto, fuera del build).
- `docs/AUDITORIA-ID016-CIFRADO.md` reescrito como decisión cerrada.
- `CHANGELOG.md` actualizado (ya no figura como pendiente).
- Código de producción: sin cambios necesarios — nunca tuvo la integración. Verificado que
  `BudgetManager.csproj` no referencia SQLCipher y que `DatabaseConfig.ConnectionString` no
  emite `Password=`.

**Se reabre solo si** el producto pasa a red, nube, carpeta compartida o multi-consultorio.

---

## Check final para el implementador
- [x] Aplicar ID-027 (nuevo interceptor + registrar en OnConfiguring). → commit `c199d70`
- [x] Aplicar ID-029 (4 patches de repositorios, firmas intactas). → commit `8b3376a`
- [x] Escribir/ajustar tests TDD de arriba. → `SqliteForeignKeysInterceptorTests` + `CascadaClienteUnificadaTests`
- [x] `dotnet build` y `dotnet test` en verde. → 0 err / 0 warn, 247/247 tests
- [x] ID-035: descartado por decisión de Leo; carpeta de código muerto eliminada.
- [x] Commits `fix(saas): ID-027 ...` y `fix(saas): ID-029 ...` por separado.
