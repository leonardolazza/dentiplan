# Auditoría — ID-016 / ID-035: Cifrado de la base de datos

**Fecha del hallazgo:** 2026-08-12
**Fecha de la decisión:** 2026-08-12
**Estado:** ✅ CERRADO — **descartado por decisión de producto** (no se implementa).
**Normativa considerada:** Ley 25.326 (Habeas Data, Protección de Datos Personales, Argentina).

## Hallazgo original

La base de datos SQLite embebida (`%LocalAppData%\DentiPlan\BudgetManager.db`) persiste los
datos de los pacientes (nombre, DNI, contacto, historial de presupuestos y pagos) **en claro**.
Cualquier usuario o proceso con acceso al perfil de Windows puede abrir el `.db` y leer los datos.

## Decisión: no se implementa

DentiPlan es una **aplicación local mono-usuario**, instalada en la PC del consultorio del
cliente. No hay servidor, no hay red, no hay multi-tenencia: la base nunca sale de la máquina
donde se instaló. En ese modelo de amenaza, el cifrado a nivel de aplicación no agrega
protección real — quien tiene acceso físico o de administrador a esa PC ya tiene acceso a la
sesión de Windows donde la app corre y descifra.

A cambio, cifrar sí traía costos concretos y verificados:

- **Riesgo de dejar al cliente sin acceso a sus datos.** Con DPAPI atado a la cuenta, un
  reinstalo de Windows, un cambio de perfil o un cambio de PC vuelven el backup irrecuperable.
- **Fricción de arranque** si se opta por passphrase (pantalla de desbloqueo, contraseña que el
  cliente puede olvidar, sin mecanismo de recuperación).
- **Riesgo de despliegue ya comprobado:** cambiar el provider a SQLCipher rompe la apertura de
  las bases planas existentes (ver CHANGELOG 1.1.0, "Not included in this release").

**Mitigación adoptada:** la protección de los datos en reposo queda delegada al sistema
operativo. Se recomienda al cliente tener **BitLocker** (o cifrado de disco equivalente) activo,
que protege el equipo entero — incluyendo backups, logs y archivos temporales — sin ninguno de
los riesgos de pérdida de datos de arriba.

## Consecuencias en el código

El código exploratorio (`DpapiDbKeyProvider`, `IDbKeyProvider`, `DbEncryptionTests`,
`DatabaseConfig.cs.diff`) vivía aislado en `ID016-cifrado-pendiente/`, fuera del build.
**Se eliminó** al cerrar la decisión, para no dejar código muerto que sugiera una capacidad
que el producto no tiene.

El código de producción no requirió cambios: nunca tuvo la integración. Estado verificado:

- `BudgetManager.csproj` → usa `Microsoft.EntityFrameworkCore.Sqlite` (sin SQLCipher).
- `DatabaseConfig.ConnectionString` → `Data Source=...` únicamente, sin `Password=`.

## Si en el futuro cambia el modelo de uso

Este hallazgo debería **reabrirse** si DentiPlan pasa a: compartirse entre varias PCs, sincronizar
o respaldar a la nube, correr sobre una carpeta de red, o alojar datos de más de un consultorio.
En cualquiera de esos escenarios el modelo de amenaza cambia y el cifrado vuelve a ser exigible.
La vía canónica sería SQLCipher (AES-256) vía
`Microsoft.EntityFrameworkCore.Sqlite.Core` + `SQLitePCLRaw.bundle_e_sqlcipher`, con un plan
explícito de migración de las bases planas existentes (`PRAGMA rekey` / `sqlcipher_export`).
