# Auditoría — ID-016: Cifrado de la base de datos (datos de pacientes en claro)

**Fecha:** 2026-08-12
**Estado:** ⛔ NO implementado — pendiente de decisión de infraestructura de claves.
**Normativa aplicable:** Ley 25.326 (Habeas Data, Protección de Datos Personales, Argentina).

## Hallazgo

La base de datos SQLite embebida (`%LocalAppData%\DentiPlan\BudgetManager.db`) persiste los
datos de los pacientes (nombre, DNI, contacto, historial de presupuestos y pagos) **en claro**.
Cualquier usuario o proceso con acceso al perfil de Windows puede abrir el `.db` y leer los datos
personales sin restricción.

## Decisión

Se decidió **no implementar el cifrado en esta iteración** y dejarlo como hallazgo documentado,
a la espera de definir la **infraestructura de gestión de claves** (dónde vive la clave, cómo se
rota, y si se pide contraseña maestra al arranque). Implementar cifrado sin una strategia de claves
definida daría una falsa sensación de seguridad.

## Opción técnica canónica (cuando se retome)

La vía recomendada por Microsoft para SQLite es **SQLCipher (AES-256)**:

- Reemplazar `Microsoft.EntityFrameworkCore.Sqlite` por
  `Microsoft.EntityFrameworkCore.Sqlite.Core` + `SQLitePCLRaw.bundle_e_sqlcipher`.
- Inyectar la clave vía `SqliteConnectionStringBuilder.Password` en la connection string.
- La clave **NO debe estar hardcodeada**: leerla de `appsettings.json` (`Database:EncryptionKey`)
  o, mejor, de un secret store / prompt maestro en el primer arranque.
- Para no perder la DB existente (actualmente en claro), reencriptar in-place con
  `ATTACH DATABASE ... KEY ...; SELECT sqlcipher_export('encrypted'); DETACH` antes del `Migrate()`.

Referencias:
- https://learn.microsoft.com/en-us/dotnet/standard/data/sqlite/encryption
- https://www.zetetic.net/sqlcipher/sqlcipher-for-dotnet/

## Mitigaciones provisionales (sin cifrado)

- El archivo vive en el perfil del usuario (`%LocalAppData%`), no en una ruta compartida.
- Se recomienda, hasta implementar el cifrado, que el equipo tenga cifrado de disco (BitLocker)
  activo para proteger los datos en reposo a nivel de sistema operativo.

## Criterio de aceptación para implementar (futuro)

- [ ] Definida la ubicación de la clave (secret store / prompt maestro).
- [ ] Test de integración: DB cifrada se abre con clave y falla sin ella.
- [ ] Test de integración: reencriptado de la DB preexistente sin pérdida de datos.
- [ ] Build self-contained + instalador siguen funcionando tras el cambio de provider.
