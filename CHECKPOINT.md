# CHECKPOINT — Gestor de Presupuestos (DentiPlan)

> **Para retomar:** abrí una sesión nueva y decile a Hermes **"leelo"**.
> Última actualización: 2026-08-13 · commit `c2496d4` — auditoría de Altas y Medios cerrada, instalador v1.1.0 regenerado.

---

## 0. Lo primero que tenés que saber (pitfalls)

Estas cosas ya hicieron perder tiempo. No las repitas:

| Situación | Qué hacer |
|---|---|
| **Levantar la app** | Usar `BudgetManager\bin\Debug\net9.0-windows\BudgetManager.exe`. **NO** `dotnet run`: deja un proceso intermedio que al matarlo reporta un `exit 127` falso. |
| **Compilar** | Cerrar la app primero, o el build falla con `MSB3027` (el `.exe` queda bloqueado). |
| **Llegar a la pestaña "Editar"** | Las pestañas del `TabControl` están ocultas a propósito (`Visibility=Collapsed`). Se llega **seleccionando una fila del DataGrid** (`SelectionChanged` → `CargarPresupuestoEnEditor`). No hay tab clickeable. |
| **La base de datos** | Ya **NO es SQL Server**. Es SQLite embebida en `%LocalAppData%\DentiPlan\BudgetManager.db`. Olvidate de `sqlcmd`: se consulta con el módulo `sqlite3` de Python o con EF. |
| **Restaurar un archivo en un experimento** | `mv` conserva el mtime viejo → MSBuild cree que nada cambió y sirve la **DLL anterior**. Tras restaurar: `touch` al archivo y `dotnet build -t:Rebuild`. Nunca cerrar con `--no-build`. |
| **`taskkill` desde git-bash** | `taskkill //IM` falla (MSYS mangling). Usar `MSYS_NO_PATHCONV=1 taskkill /IM BudgetManager.exe`. |

---

## 1. El proyecto

**Gestor de presupuestos odontológicos** — C#/WPF, `net9.0-windows`.

```
C:\Users\Leo\Desktop\gestor de presupuestos\
├── BudgetManager.sln       # solución (build/test desde la raíz)
├── BudgetManager\          # app WPF
├── BudgetManager.Tests\    # xUnit + SQLite real en archivo temporal
├── graphify-out\           # grafo de código (gitignored)
├── publish\                # build self-contained (gitignored)
├── installer\              # salida de Inno Setup (gitignored)
└── Distribucion\           # entregables (gitignored)
```

**Stack:** EF Core 9.0.2 · **SQLite embebida** · FluentValidation 11.9.2 · PdfSharp 6.1.1 · Inno Setup

**Arquitectura:** `MainWindow` → `Coordinadores` → `Controllers` → `Services` → `Repositories` → `BudgetDbContext`
Con `IUnitOfWork` / `UnitOfWorkFactory` para transacciones compartidas.

<!-- AUTO:cuentas:start -->
**Datos en la BD** (SQLite, filas activas): clientes 1 · presupuestos 1 · cuotas 4 · pagos 1 · anotaciones 0
<!-- AUTO:cuentas:end -->

---

## 2. Estado actual — todo verde

<!-- AUTO:estado:start -->
```
git log --oneline
  c2496d4 chore(saas): saca los artefactos de distribucion del repo (~115MB)
  e4bd936 docs(saas): M-03 corrige comentario obsoleto de SQL Server en UnitOfWork
  df3dc88 fix(saas): M-01 retencion de backups (conserva las 20 copias mas recientes)
  788f97b chore(saas): agrega BudgetManager.sln en la raiz
  68a299f docs(saas): ID-035/ID-016 cifrado de la DB descartado (proyecto local del cliente)
  8b3376a fix(saas): ID-029 unifica el borrado en cascada de cliente
  c199d70 fix(saas): ID-027 habilita foreign_keys de SQLite por conexion
  3e6c160 fix(saas): ID-026 despliegue a otra PC (rutas perfil + limpieza de datos de dev)

Superado: 250, Total: 250
git status    -> limpio (salvo este CHECKPOINT.md, pendiente de commit)
```
<!-- AUTO:estado:end -->

Único warning: `SingleInstanceTests.cs(28,21): CS8605` — **preexistente, en un test**, no es del código de producción.

**Grafo:** 1827 nodos · 4357 aristas · 94 comunidades, alineado con el commit `e4bd936`.

---

## 3. Trabajo de la última sesión (2026-08-12/13)

### a) Hallazgos Altas de la auditoría — cerrados

| ID | Qué era | Cómo se resolvió |
|---|---|---|
| **027** | SQLite no activa `foreign_keys` por defecto y EF Core tampoco → el `DeleteBehavior.Restrict` del modelo no se aplicaba en el motor. | `Models/Data/SqliteForeignKeysInterceptor.cs`: emite `PRAGMA foreign_keys = ON` en `ConnectionOpened`/`Async`, registrado en `OnConfiguring`. |
| **029** | Dos implementaciones divergentes del borrado en cascada de cliente. | Los 4 repos (`Pago`/`Cuota`/`Anotacion`/`Presupuesto`) usan `ExecuteUpdateAsync` sobre filas `Activo=true` con `IgnoreQueryFilters`. **Firmas intactas** → los tests viejos siguen verdes. |
| **035/016** | Cifrado de la DB pendiente. | **Descartado por decisión de producto**: app local mono-usuario, los datos no salen de la PC. Se borró `ID016-cifrado-pendiente/` (código muerto, nunca integrado). Mitigación recomendada: BitLocker. |

### b) Auditoría de Medios — hecha con el grafo (0 tokens)

Sondas de arquitectura sobre `graph.json`: violaciones de capa, god objects, simetría de capas, CRUD duplicado. **La arquitectura salió sana**: 0 violaciones reales de capa, simetría completa por entidad, sin `.Result`/`.Wait()` (deadlock en WPF), sin SQL interpolado, dinero siempre en `decimal`.

| ID | Hallazgo | Estado |
|---|---|---|
| **M-01** | `BackupNowAsync()` corre en **cada cierre** de la app y nunca borraba los viejos → ~1400 `.db` al año en la PC del cliente. | **RESUELTO**: `PurgarBackupsAntiguos()` conserva las 20 más recientes (`MaxBackupsPorDefecto`) + su `.txt`; el `LEEME.txt` general no se toca. |
| **M-03** | `UnitOfWork.cs:21` decía "SQL Server" (migró a SQLite hace tiempo). | **RESUELTO** (solo doc). |

Descartados tras verificar en el código (el grafo dice *dónde mirar*, no qué pasa):
- **Rollback + `ExecuteUpdate`**: sospeché que la cascada no respetaba el rollback. Escribí un test que lo probó → **sí lo respeta**. Sonda borrada, hallazgo descartado en vez de reportado.
- `Cuota` sin Service/Controller → correcto: es entidad dependiente del presupuesto, sin CRUD propio.
- CRUD duplicado entre repos (`InsertAsync` ×5) → ya lo justifica `RepositoryBase<T>`.
- Los `catch {}` vacíos → todos con comentario justificando por qué no deben propagar.

### c) Instalador v1.1.0 regenerado

Los fixes viajaban solo en el código, no en el `.exe` del cliente. Se republicó y recompiló.

- `Distribucion/DentiPlan-Setup-1.1.0.exe` (51,6 MB) + `DentiPlan-Portable-1.1.0.zip` (68,4 MB, 425 archivos).
- **Verificado que el fix está en el binario**, no asumido: los símbolos `PurgarBackupsAntiguos` y `MaxBackupsPorDefecto` aparecen en `BudgetManager.dll` (dentro del ZIP también).
- ID-026 OK: sin `.db`/`.wal`/`.shm`/`Backups`/`logs` en el paquete; `aranceles.json` va como semilla `{}`.
- Cadena de procedencia monótona: commit (00:03) → publish (00:11) → setup (00:15) → distribución (00:16), MD5 idéntico entre `installer/` y `Distribucion/`.

### d) `Distribucion/` fuera del repo

Se venían commiteando **114,5 MB** de binarios. `Distribucion/` e `installer/` pasaron a `.gitignore` (`git rm --cached`, los archivos siguen en disco). Documentado en el README. Los binarios no delta-comprimen: cada release pesaba para siempre en la historia.

---

## 4. Cómo verifiqué (no me creas, reproducilo)

- **M-01 probado en la app real, no solo en tests:** sembré 25 backups falsos, cerré la app (dispara el backup) → 26 pasaron a **20**, con sus 20 `.txt`, `LEEME.txt` intacto y el backup del cierre de 65 KB (copia real, no el fake de 7 bytes).
- **M-01 validado por mutación:** comenté `PurgarBackupsAntiguos();` → **2 de 3 tests fallaron**. Restaurado, vuelve a verde. No pasan por casualidad.
  - Ahí me topé con el pitfall del `mv`/mtime (ver §0): la suite quedó en rojo con el fuente ya restaurado porque MSBuild servía la DLL del mutante. Casi lo reporto como bug.
- **ID-027:** test que verifica `PRAGMA foreign_keys` = 1 tras abrir conexión.
- **ID-029:** 3 tests de cascada (anotaciones/cuotas/pagos desactivados, sin huérfanos en `GetByClienteIdAsync`).
- **`.gitignore`:** verificado que ignora los 3 dirs de artefactos y que **no sobre-ignora** código (`installer-deps/DentiPlan-Wizard.png` es el borde real y sigue versionado), + build y suite en la misma pasada.

---

## 5. Pendiente

| # | Acción | Esfuerzo | Impacto |
|---|---|---|---|
| 1 | **Instalar el setup v1.1.0** en la PC del consultorio | 10 min | 🔴 los fixes no llegan al cliente hasta que se instale |
| 2 | MVVM Paso B (`CommunityToolkit.Mvvm`) | 3-4 días | 🟡 el refactor grande |
| 3 | Limpiar el warning `CS8605` de `SingleInstanceTests.cs:28` | 5 min | 🟢 cosmético |

**Sobre el #1:** el instalador está en `Distribucion/DentiPlan-1.1.0/`. Ya no está en git, así que se pasa por USB/Drive. Leo lo instala él mismo (el agente no tiene elevación UAC).

**Sobre el #2 — MVVM Paso B:** el Paso A ya está hecho (coordinadores + interfaces de vista; `MainWindow.xaml.cs` bajó de 999 a **828 LOC**). El Paso B es meter `CommunityToolkit.Mvvm` (no está en el csproj), convertir los coordinadores en ViewModels con `ObservableObject`/`RelayCommand` y bindear el `.xaml`.
**Riesgo:** el `.xaml` navega por `tabForms.SelectedIndex` con TabItems `Collapsed` (§0). Cualquier migración debe preservarlo.

### Deuda menor
- 2 archivos `.sql` sin indexar en el grafo (falta `graphifyy[sql]`).
- La nota de Obsidian puede quedar desfasada tras cambios grandes.

---

## 6. Comandos útiles

```bash
cd "C:/Users/Leo/Desktop/gestor de presupuestos"

# build y test (hay .sln: corren desde la raíz)
dotnet build --nologo
dotnet test  --nologo

# levantar (NO usar dotnet run; cerrar la app antes de compilar)
MSYS_NO_PATHCONV=1 taskkill /IM BudgetManager.exe
powershell -NoProfile -Command "Start-Process '.\BudgetManager\bin\Debug\net9.0-windows\BudgetManager.exe'"

# consultar la BD (SQLite, ya NO sqlcmd)
python -c "import sqlite3,os; d=os.path.join(os.environ['LOCALAPPDATA'],'DentiPlan','BudgetManager.db'); c=sqlite3.connect(f'file:{d}?mode=ro',uri=True); print(c.execute('SELECT COUNT(*) FROM Clientes').fetchone())"

# regenerar el entregable completo
dotnet publish BudgetManager/BudgetManager.csproj -c Release -r win-x64 --self-contained true -o publish
"C:/Users/Leo/AppData/Local/Programs/Inno Setup 6/ISCC.exe" DentiPlan.iss

# regenerar el grafo
export OLLAMA_MODEL=qwen2.5:7b OLLAMA_API_KEY=dummy
C:/tools/graphify-venv/Scripts/python.exe -m graphify extract . --code-only --backend ollama
C:/tools/graphify-venv/Scripts/python.exe -m graphify cluster-only . --backend ollama

# refrescar este checkpoint con datos reales (build+test+DB)
python "C:/Users/Leo/AppData/Local/hermes/scripts/checkpoint_refresh.py"
```

---

## 7. Cómo trabaja Leo

- Español rioplatense siempre (vos/che/laburo, "corrí", "lo commiteé").
- Aprueba refactors por fases; espera que se **compile y verifique**, no que se describa.
- Pide "evaluá la mejor opción" → quiere **riesgos + mejor opción + confirmación ANTES** de implementar.
- Espera **autocrítica honesta**: señalar código muerto y afirmaciones no demostradas, no un resumen triunfalista.
- Valora la verificación real: compilar, correr tests, **validar por mutación** antes de declarar éxito. Para UI/PDF: renderizar a PNG y mirarlo.
- Local-first, privacidad, y ahorrar tokens (consultar el grafo en vez de releer archivos).

---

## 8. Automatizaciones activas (cron)

| Job | ID | Cuándo | Qué hace |
|---|---|---|---|
| Grafo watchdog | `b2ecac6ecca4` | diario 20:00 | Regenera el grafo; silencioso si la topología no cambió. |
| `checkpoint_refresh` | `f540907a8387` | diario 20:00 | Refresca las anclas `AUTO:` de este archivo (git log, test, DB). |
| Entrenamiento local | `d82387761451` | domingos 03:00 | Destilación del modelo local con las sesiones. |

**Arreglado en esta sesión:** `checkpoint_refresh.py` consultaba la BD con `sqlcmd` contra SQL Express (que ya no existe) — por eso §1 mostraba *"NO disponible (SQL Express caído?)"*. Ahora lee la DB SQLite con el módulo `sqlite3` en modo solo-lectura, y usa el `.sln` para build/test.

---

## 9. Protocolo de reanudación (límite de contexto)

Cuando una sesión se acerque al límite, Hermes:

1. Ejecuta `checkpoint_refresh.py` y reescribe este archivo con datos reales.
2. Deja una línea al final: `> 🔁 Manos entregadas: <qué faltó / próximo paso concreto>`.
3. Pide abrir **sesión nueva** y decir **"leelo"**.

**Nota honesta:** Hermes no puede abrir una ventana de chat nueva por sí mismo; el "nuevo contexto" se logra abriendo una sesión y diciendo "leelo". El cron solo garantiza que el checkpoint esté fresco al retomar.

---

> 🔁 **Manos entregadas:** auditoría de Altas y Medios cerrada, suite 250/250, instalador v1.1.0 regenerado y verificado end-to-end. **Próximo paso concreto: instalar `Distribucion/DentiPlan-1.1.0/DentiPlan-Setup-1.1.0.exe` en la PC del consultorio** — los fixes (retención de backups, FKs, cascada) no llegan al cliente hasta que se instale. Después de eso, el pendiente grande es MVVM Paso B.
