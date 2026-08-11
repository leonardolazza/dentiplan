# CHECKPOINT — Gestor de Presupuestos

> **Para retomar:** decile a Hermes **"leelo"** y este archivo lo pone al día.
> Última actualización: 2026-08-11 · commit `c55895c` (HEAD, plan MVVM #5) — fases 1-4 hechas y verificadas, #5 falta ejecutar

---

## 0. Lo primero que tenés que saber (pitfalls)

Estas cosas ya me hicieron perder tiempo. No las repitas:

| Situación | Qué hacer |
|---|---|
| **Levantar la app** | Usar `BudgetManager\bin\Debug\net9.0-windows\BudgetManager.exe`. **NO** `dotnet run`: deja un proceso intermedio que al matarlo reporta un `exit 127` falso y dispara alertas. |
| **Compilar** | Cerrar la app primero (`Stop-Process`), o el build falla con `MSB3027` porque el `.exe` está bloqueado. |
| **Llegar a la pestaña "Editar"** | Las pestañas del `TabControl` están ocultas a propósito (`Visibility=Collapsed`, `MainWindow.xaml:280-285`). Se llega **seleccionando una fila del DataGrid** (`SelectionChanged` → `CargarPresupuestoEnEditor`). No hay tab clickeable. |
| **sqlcmd** | Necesita el flag `-C` (certificado autofirmado de SQL Express). |

---

## 1. El proyecto

**Gestor de presupuestos odontológicos** — C#/WPF, `net9.0-windows`.

```
C:\Users\Leo\Desktop\gestor de presupuestos\
├── BudgetManager\          # app WPF
├── BudgetManager.Tests\    # xUnit + SQLite in-memory
├── graphify-out\           # grafo de código (gitignored)
└── glosario_tratamientos.pdf
```

**Stack:** EF Core 9.0.2 · SQL Server Express (`.\SQLEXPRESS`, base `BudgetManagerDb`) · FluentValidation 11.9.2 · PdfSharp

**Arquitectura:** `MainWindow` → `Controllers` → `Services` → `Repositories` → `BudgetDbContext`
Con `IUnitOfWork` / `UnitOfWorkFactory` para transacciones compartidas.

<!-- AUTO:cuentas:start -->
**Datos en la BD** (verificado con sqlcmd): clientes 25 · presupuestos 11 · cuotas 72 · pagos 6 · anotaciones 5
<!-- AUTO:cuentas:end -->

---

## 2. Estado actual — todo verde

<!-- AUTO:estado:start -->
```
git log --oneline
  c55895c fix(saas): evitar cierre en primera ejecucion por CanConnect antes de Migrate
  9996b04 refactor(saas): migrar capa de datos a SQLite embebida y alinear docs/instalador
  849439b build: script para descargar medios offline de SQL Express como administrador (Modo B)
  ea764bf build: instalador con logo+nombre DentiPlan, deteccion SQL (omite si ya existe) y banner
  848332b build: installer con logica de SQL Express (SSEI embebido, deteccion e instalacion)
  6bfa50e build: instalador Inno Setup self-contained (DentiPlan-Setup.exe) + excepcion gitignore
  893e388 build: instalador Inno Setup (self-contained) + DentiPlan-Setup.exe
  3f8785e ui: titulo de ventana principal DentiPlan vX.Y.Z (dinamico desde el ensamblado)
  25c1143 ui: logo transparente y favicon (.ico) en las 4 ventanas
  f3d8f9c refactor: ruta rep_err.txt a AppPaths.LogsDir (eliminar ultima absoluta hardcodeada)
  37a8719 refactor: centralizar rutas en AppPaths (relativas al ensamblado) y eliminar ruta absoluta hardcodeada del logo
  5ff0cc0 ui: nombre DentiPlan, logo en header y version v1.0.0
  661006e fix: blindar funcionamiento - log de excepciones, deteccion temprana de BD y backup robusto (sqlcmd+conexion)
  48377b0 tests: unit (controllers con stubs) e integracion SQLite (repos Anotacion/Cliente/Cuota) + aislamiento por archivo
  4503089 backup: confirmar antes de generar y crear instructivo con fecha y rango de datos
  8960731 ui: agrandar etiquetas del grafico de ingresos (meses y montos) y tabla de detalle
  0c5d670 revert: volver al sistema de avisos de deudas activas y eliminar recordatorio de cuotas (Fase 5)
  b43e809 feature: grafico ingresos mensuales, backup automatico BD, PDF historia paciente y recordatorio de cuotas
  bb60e22 ui: boton Reportes de Ingresos con mismo estilo gris que Aranceles y separado
  86a1445 pdf: alinear montos del plan de pagos a la derecha (sin espacios raros)
  8528c1e feature: ventana de detalle de anotaciones e historial del cliente
  4991dd8 ui+monto: formato es-AR '500.000,00' en todos los campos de monto
  a432e36 test: cubre el backend del reporte de ingresos (repo/service/controller)
  98c02c2 ui: reporte de ingresos en ventana detalle (reemplaza la pestaña)
  a34c4b0 feature: pantalla de Reportes de Ingresos por mes
  829be19 pdf: cuadro de seguimiento con 9 filas y firmas centradas
  b3e8807 pdf: cero warnings de nullability y firma centrada en pág 2
  af9608a pdf: cuadro de seguimiento de pagos en blanco (pág 2)
  79b2dd6 pdf: elimina credito de autoría del pie de pagina
  6a48345 pdf: titulo PRESUPUESTO y mejor espaciado entre secciones
  59aa7d2 pdf: rediseno profesional con paginacion automatica y ajuste a paginas
  709df1a ui: botones de paginacion con flechas MDL2 y tooltip Anterior/Siguiente
  a0e66cb ui: corrige texto cortado en botones Cobrar/Entendido del banner de alertas
  e6b785f ui: reemplaza emojis por iconos vectoriales Segoe MDL2 (no se cortan)
  e8e1f30 test: quita warning CS1998 en test de CancelarEdicion (void, no async)
  7461116 test: cubre EditorCoordinator (7 metodos + ramas DNI/confirmacion/PDF)
  2fd608f ui: header sin logo, autor 'creado por leonardo lazzaroni', Editar Aranceles siempre visible
  e87cd4b feat: buscador con autocompletado predictivo en editor de aranceles
  f8c3033 feat: editor de precios de aranceles persistido en aranceles.json
  bbe3801 test: cubre ClienteService/PagoService/AnotacionService con stubs en memoria
  1a0de38 test: cubre los 10 FluentValidators (reglas de negocio puras, 0% previo)
  c37f034 refactor: Paso A MVVM - coordinadores de orquestacion y vistas por interfaz
  c4c741f docs: checkpoint corregido con estado real (log 88f36d7, BD 10/11) y protocolo de reanudacion
  88f36d7 docs: plan del refactor MVVM (fase #5) en checkpoint
  36bf4af docs: checkpoint actualizado tras migraciones EF (fase #4)
  f8cf30d test: guardas de migraciones y DatabaseConfig
  b02f98c refactor: migraciones EF + appsettings.json (fase #4)
  470b623 docs: checkpoint actualizado tras reparto de PresupuestoService
  9aa2203 test: cobertura del reparto de PresupuestoService
  c1cde70 refactor: partir PresupuestoService en comandos + PresupuestoQueryService + CalculadoraSaldos
  cc59aa6 docs: checkpoint actualizado tras RepositoryBase
  abcf65c test: integracion de RepositoryBase contra SQLite in-memory
  883f678 refactor: RepositoryBase<T> centraliza ciclo de vida del DbContext y manejo de errores
  2d2e514 docs: checkpoint actualizado tras extraccion parcial de UiHelpers
  b68df60 refactor: extraer utilidades puras de UI a Helpers/UiHelpers
  aa00f9e docs: checkpoint para retomar el trabajo en otra sesion
  cef2f37 feat: autocompletado predictivo de tratamientos desde el nomenclador
  0b36b04 test: cobertura de atomicidad transaccional del UnitOfWork
  b90b54c Estado inicial: gestor de presupuestos odontologicos (WPF/.NET 9)

Superado: 187, Total: 187
git status    -> sucio:
M installer/DentiPlan-Setup.exe
```
<!-- AUTO:estado:end -->

Único warning: `WindowsFontResolver.cs(85,20): CS8603` — **preexistente**, no lo introduje yo.

---

## 3. Trabajo hecho en la sesión anterior

### a) Grafo de código con graphify (coste $0)

Local con Ollama `qwen2.5:7b`. 529 nodos · 1211 aristas · 30 comunidades.

- Nota en Obsidian: `D:\bib.alejandria\Proyectos\Gestor de Presupuestos - Grafo.md`
- Grafo interactivo: `D:\bib.alejandria\Proyectos\attachments\gestor-presupuestos-grafo.html`
- **Cron watchdog** `b2ecac6ecca4`, diario 20:00, `no_agent`, silencioso si no cambia la topología
- Script: `C:\Users\Leo\AppData\Local\hermes\scripts\grafo_presupuestos_watchdog.py`

### b) UnitOfWork (punto 3 del análisis)

**Problema que resolvía:** 4 sitios donde un Service hacía `new BudgetDbContext()` para poder abrir una transacción, rompiendo la capa. Pasaba porque cada repo creaba su propio contexto y no había forma de compartir una transacción.

**Violaciones `Service → DbContext`: 2 → 0.**

Decisión de diseño: **factory**, no UoW inyectado. En WPF los servicios viven lo que dura la app, así que un UoW singleton mantendría un DbContext vivo durante horas acumulando entidades trackeadas. Con la factory, cada operación crea su unidad de vida corta (`await using`).

Mantuve la firma `context = null` de los repos → **cero cambios en los 31 métodos de repositorio**.

Tras una autocrítica, limpié 5 propiedades muertas de `IUnitOfWork` y los 5 parámetros que la factory solo reenviaba.

### c) Autocompletado de tratamientos

111 prestaciones extraídas de `glosario_tratamientos.pdf` (Aranceles Odontológicos Mínimos, Col. de Odontólogos Prov. Bs. As., vigencia 01/07/2026).

- `Models/Catalogos/CatalogoTratamientos.cs` — catálogo + búsqueda predictiva
- `Controls/AutoCompleteTratamientoBox.xaml(.cs)` — UserControl con Popup

**Búsqueda:** insensible a mayúsculas y acentos, palabras en cualquier orden.
Ranking: código (100) > prefijo desc (50) > prefijo palabra (25) > contiene (10) > capítulo (5). Exige que **todas** las palabras coincidan.

Teclado: flechas, Enter, Tab, Escape. Debounce 150 ms. El usuario puede escribir un tratamiento libre — no se fuerza el catálogo.
Al elegir una prestación se sugiere su arancel como monto, **solo si el campo está vacío o en cero**.

---

## 4. Cómo verifiqué (no me creas, reproducilo)

- **Aranceles**: 7 valores contrastados contra el PDF, incluido `04.03.01` que trae un typo en el original (`973.703.,00`).
- **Rollback del UoW — validado por mutación**: saboteé el `catch(AppException)` para que confirmara en vez de revertir → el test falló con `found 1` cliente huérfano. Restaurado, vuelve a verde. **No pasa por casualidad.**
  - Ojo: mi primer intento de sabotaje tocó el `catch(Exception)` genérico y el test siguió pasando — `RepositoryException` hereda de `AppException` y entra por el otro camino.
- **Autocompletado en pantalla, vía UI Automation**:
  - Alta: escribir `corona` → 9 sugerencias, primero las que *empiezan* con "Corona"
  - Edición: escribir `endodoncia` → 8 sugerencias del capítulo ENDODONCIA, **ninguna contiene la palabra** (funciona el fallback por capítulo)
  - El campo llegó precargado con `'limpieza'` desde la BD → **el control no pisa datos existentes**

---

## 5. Pendiente — plan sugerido

Del análisis del grafo, en orden de retorno:

| # | Acción | Esfuerzo | Impacto |
|---|---|---|---|
| 1 | `UiHelpers` estático — **HECHO (parcial)** ver nota | 1 h | 🟢 solo 2 de 5 eran realmente puras |
| 2 | `RepositoryBase<T>` — **HECHO** ver nota | 3 h | 🟠 −569/+183 LOC en repos |
| 3 | Partir `PresupuestoService` — **HECHO** ver nota | 1 día | 🟠 3 responsabilidades separadas, testeable |
| 4 | Migraciones EF + `appsettings.json` — **HECHO** ver nota | 2 h | 🟡 listo para producción |
| 5 | MVVM por pestaña — **PASO A HECHO** (ver detalle); Paso B/C pendientes | 3-4 días (A: 1 sesión) | 🟡 el refactor grande |

### Detalle de los pendientes

**1. `UiHelpers` — CORREGIDO (2026-08-01, sesión "leelo")**
El checkpoint original decía que las 5 funciones eran "utilidades puras". **Falso para 3 de 5** (verificado leyendo los cuerpos):
- `LimpiarEditor` escribe campos de instancia (`_currentEditBudgetId`, etc.) y toca ~18 controles → pertenece al refactor MVVM (#5).
- `LimpiarCamposCuotasEdit` toca 12 controles del Window → idem.
- `RefrescarTodo` llama a `CargarListadoGrid`/`EjecutarAlertaOnLoad` (controllers, paginación) → no es puro.

Las **2 realmente puras** se extrajeron a `BudgetManager/Helpers/UiHelpers.cs` (static, sin estado de instancia):
- `EsEntradaDecimalValida(string?)` — lógica pura del filtro de inputs numéricos.
- `HandleDecimalPreviewTextInput(object, TextCompositionEventArgs)` — wrapper que setea `e.Handled`.
- `IndicePorTexto(IList, string?)` — lógica pura de búsqueda en el combo.
- `SetComboBoxSelectedText(ComboBox?, string?)` — delega en `IndicePorTexto`.

`MainWindow.xaml.cs` ahora delega vía `UiHelpers.*` (4 call sites de combo + el handler de decimales).
**No se ganaron las −150 líneas prometidas**: las 3 impuras quedaron en `MainWindow` porque moverlas empeoraría el código. Ganancia real: ~40 líneas movidas + tests.
Tests nuevos: `BudgetManager.Tests/UiHelpersTests.cs` (15 casos, `Xunit.StaFact` para los que tocan objetos WPF; `EsEntradaDecimalValida` no necesita STA). `Xunit.StaFact` 1.1.11 agregado al csproj de tests.

**2. `RepositoryBase<T>` — HECHO (2026-08-01, sesión "procede")**
`BudgetManager/Repositories/Implementations/RepositoryBase.cs` centraliza el patrón
`try/catch(RepositoryException)/finally(DisposeAsync)` y el `isLocal = context == null`.
Los 5 repos (`Cliente`, `Presupuesto`, `Pago`, `Anotacion`, `Cuota`) heredan y delegan
`GetById`/`GetAll`/`GetPaged`/`Insert`/`SoftDelete`/`SoftDeleteWhere` al base.
- **Se conservan TODAS las firmas de interfaz** (incluido `context = null`) → cero cambios en Services/Controllers.
- Métodos específicos (`UpdateAsync` con mapeo de campos, `GetDetalles*`, `GetTotalPagado*`,
  `SoftDeleteByClienteId` con join a Presupuestos) quedan en la clase concreta vía `ExecuteAsync`.
- **Reducción real: +183 / −569 LOC** (569 líneas de boilerplate eliminadas). El checkpoint
  prometía −60%; el real es menor porque el boilerplate por método es corto y hay lógica
  específica no generalizable sin sobre-ingeniería. ~15 % neto del directorio de repos, no 60 %.
- Tests: `BudgetManager.Tests/RepositoryBaseIntegrationTests.cs` (3 casos, SQLite in-memory).
  Un caso falló al escribirlo porque `context=null` apunta a **SQL Server Express real** (no SQLite):
  comportamiento de producción correcto, no bug del refactor. Confirmado que el contexto
  compartido NO se disposea prematuramente (clave para el UnitOfWork del punto 3 del análisis).
- Build: 0 errores. Tests: 44/44 (41 previos + 3 nuevos). App levantada y responde.

**3. `PresupuestoService` — HECHO (2026-08-01, sesión "procede")**
God object de 309 LOC partido en 3 clases, conservando `IPresupuestoService` y el constructor
público idéntico (cero cambios en `Controller` ni `Program.cs`):
- `PresupuestoService` (274 LOC): fachada + **comandos** (Guardar, GuardarUnificado,
  Actualizar, Eliminar) con transacción vía `IUnitOfWorkFactory`. Crea internamente el
  `PresupuestoQueryService` y delega las lecturas.
- `PresupuestoQueryService` (87 LOC): **solo lecturas** (GetById, cuotas, listado, paged, alertas).
- `CalculadoraSaldos` (20 LOC): **cálculo puro** `CalcularSaldoPendiente(total, pagado)`,
  testeable sin BD.
- `ObtenerSaldoRestanteAsync` lee de la BD y delega el cálculo a `CalculadoraSaldos`.
- Tests: `BudgetManager.Tests/PresupuestoServiceSplitTests.cs` (11 casos). Las lecturas se
  prueban con **stubs en memoria**, NO SQLite, porque las lecturas del servicio usan
  `context=null` -> SQL Server Express (igual hallazgo que en RepositoryBase). Los 44 tests
  previos (incl. `PresupuestoServiceTransaccionTests` contra SQLite) siguen verdes, lo que
  confirma que el reparto no rompió el flujo transaccional.
- Build: 0 errores. Tests: 55/55. App levantada y responde.
- **Nota honesta**: el god object NO se redujo en LOC netas (309 -> 381 sumando las 3 clases);
  el beneficio es separación de responsabilidades y testeabilidad de `CalculadoraSaldos`, no
  menos código. `PresupuestoService` en sí bajó de 309 a 274.

**4. Migraciones EF + `appsettings.json` — HECHO (2026-08-01, sesión "procede")**
- `dotnet-ef` 9.0.2 instalado globalmente (`dotnet tool install --global dotnet-ef`).
- `appsettings.json` con `ConnectionStrings:BudgetManagerDb`. `DatabaseConfig` lo lee con
  `System.Text.Json` (cero nuevas dependencias) y tiene **fallback** al valor hardcodeado si
  el archivo falta/rompe. Se copia al output (`CopyToOutputDirectory`).
- `Program.cs`: `EnsureCreated()` -> `Migrate()` (try/catch + aviso, igual que antes).
- `Microsoft.EntityFrameworkCore.Design` agregado al csproj (requerido por `dotnet ef`).
- **Hallazgo crítico y resuelto**: EF Core 9 genera `datetime2` por defecto en migraciones,
  pero `EnsureCreated` (que creó las tablas de dev) generó `datetime`. La comparación de
  esquemas con `INFORMATION_SCHEMA` entre la BD de dev y una BD de prueba (`_MigTest`) mostró
  esas 3 columnas de fecha distintas (`fecha_pago`, `fecha_registro`, `fecha_limite`). Se
  forzó `HasColumnType("datetime")` en las 3 para que `InitialCreate` reproduzca EXACTAMENTE
  el esquema existente (recomparación: 32/32 columnas idénticas, 0 diferencias).
- **Aplicación sin pérdida de datos**: como la BD de dev ya tenía tablas (vía `EnsureCreated`),
  aplicar `InitialCreate` hubiera fallado (`CREATE TABLE` duplicado). Se sembró
  `__EFMigrationsHistory` con `InitialCreate` (solo metadatos, inocuo) en `BudgetManagerDb`.
  Verificado: la app arranca con `Migrate()`, datos intactos (10 clientes, 11 presupuestos,
  32 cuotas, 6 pagos, 5 anotaciones), 1 fila en `__EFMigrationsHistory`.
- **IMPORTANTE para futuras migraciones**: el modelo ahora usa `datetime` explícito. Si se
  agrega una columna de fecha nueva, especificar `HasColumnType("datetime")` para mantener
  coherencia con el esquema dev. No usar `dotnet ef database update` directo sobre dev sin
  antes regenerar/sembrar el historial.
- Tests: `BudgetManager.Tests/MigrationsTests.cs` (3 guardas: modelo compila, InitialCreate
  existe en el ensamblado, DatabaseConfig devuelve connection string).
- Build: 0 errores. Tests: 58/58. App levantada y responde con `Migrate()`.
- **Nota honesta**: el beneficio es estar listo para producción (esquema versionado). El
  riesgo manejado fue el mismatch `datetime`/`datetime2` y no destruir datos existentes.

**5. MVVM por pestaña** — `MainWindow.xaml.cs` tiene 999 LOC y ~30 handlers; es el god node del grafo.
Ya recibe los 4 Controllers por constructor, así que media pelea está ganada. Los Controllers
devuelven `Result<T>` (`Success`, `Data`, `Message`, `Errors`). Agrupación natural de handlers
(mapeada del código real):

- **Grupo Presupuestos (alta/listado/filtro/paginación/alertas)**: `MainWindow_Loaded`,
  `RefrescarTodo`, `CargarListadoGrid`, `AplicarFiltroPresupuestos`, `TxtPagoBuscar_TextChanged`,
  `TxtPresMonto_TextChanged`, `CmbPageSize_SelectionChanged`, `*`Pagina*`, `EjecutarAlertaOnLoad`,
  `*`Alertas*`, `ConectarAutocompletado*`, `SugerirMonto`, `CargarMeses`, `InicializarFechasPlanPagos`,
  `CargarLogotipo`/`BuscarLogoPath`, `DecimalTextBox_PreviewTextInput` (ya delegado a UiHelpers).
- **Grupo Editor de presupuesto**: `DgvPresupuestos_SelectionChanged`, `CargarPresupuestoEnEditor`,
  `LimpiarCamposCuotasEdit`, `RecargarAnotaciones`, `TxtEditDni_TextChanged`, `LimpiarEditor`,
  `GuardarUnificado_Click`, `GuardarEdicion_Click`, `CancelarEdicion_Click`, `EliminarCliente_Click`,
  `RegistrarPago_Click`, `AgregarAnotacion_Click`, `ExportarPdf_Click`.

**Estrategia recomendada (NO big-bang, por fases con verificación real):**
- **Paso A (HECHO, 2026-08-01):** extraída la lógica de orquestación a dos coordinadores
  (`BudgetManager/Coordinadores/PresupuestoCoordinator.cs`, `EditorCoordinator.cs`) que reciben los
  Controllers **vía interfaces** (`Controllers/Interfaces/IControllers.cs`: `IPresupuestoController`,
  `IClienteController`, `IPagoController`, `IAnotacionController` — los 4 controllers concretos ya las
  implementan) y operan sobre la ventana vía `IPresupuestoView` / `IEditorView` (definidas en
  `Coordinadores/InterfacesVista.cs`). `MainWindow` quedó como **vista tonta**: implementa esas
  interfaces (sus métodos solo leen/escriben controles) y delega los eventos del XAML a los coordinadores.
  - **NO se tocó el `.xaml`** → se preservó `tabForms.SelectedIndex` y `Visibility=Collapsed` (la pestaña
    "Editar" sigue llegando por selección de fila, no clickeable).
  - `MainWindow.xaml.cs`: 999 → **669 LOC** (la vista sigue implementando los métodos de interfaz que
    tocan controles, por eso no bajó a ~200). LOC netas del proyecto **subieron** (~900 en coordinadores
    + interfaces), pero hay separación real de responsabilidades y la orquestación es testeable.
  - **Testeabilidad cumplida:** `BudgetManager.Tests/CoordinatorTests.cs` (5 casos) ejercita los
    coordinadores con **stubs manuales** de controllers (implementan las interfaces) + stub de vista.
    Valida: `CargarInicial` puebla listado+alertas; `GuardarUnificado` éxito → limpia/refresca/info;
    `GuardarUnificado` fallo → advierte y NO limpia; `CargarPresupuesto` → carga vista+anotaciones+tab1;
    `RegistrarPago` → llama controller y recarga. Tests totales: **63/63** (58 previos + 5 nuevos).
  - Build 0 errores. App levantada y verificada por UI Automation: ventana viva, DataGrid con 10 filas
    pobladas (página 1, pageSize 10). La verificación interactiva de filtro/selección por UI Automation
    no pudo ejecutarse en este entorno (el proceso no cede foco a `SetFocus`), pero la lógica de filtro
    y navegación quedó cubierta por los tests de coordinador + el arranque poblado.
- Paso B (medio riesgo): introducir `CommunityToolkit.Mvvm` (NO está en el csproj hoy; requiere
  `dotnet add package`). Convertir los coordinadores en ViewModels con `ObservableObject`/`RelayCommand`
  y bindear el `.xaml` a ellos (cambiar `x:Name` + code-behind por `DataContext` + `{Binding}`).
- Paso C: mover validación de UI a los ViewModels; los DTOs ya usan FluentValidation en el Controller.
- **Riesgo principal**: el `.xaml` usa `Visibility=Collapsed` en TabItems y navegación por
  `tabForms.SelectedIndex` (ver CHECKPOINT §0). Cualquier migración a MVVM debe preservar ese
  comportamiento (la pestaña "Editar" se llega seleccionando una fila, no es clickeable).
- **Próximo paso**: sesión dedicada para Paso B (CommunityToolkit.Mvvm). El Paso A ya dejó la puerta abierta.

### Deuda menor
- `Cuota` es la única entidad sin Service ni Controller (`ICuotaRepository` lo usan `PresupuestoService` y `ClienteService` directo). Decidir: ¿agregado hijo del presupuesto, o entidad de primera clase? Ahora está a mitad de camino.
- 2 archivos `.sql` sin indexar en el grafo (falta `graphifyy[sql]`).
- La nota de Obsidian puede quedar desfasada tras cambios grandes.

---

## 6. Comandos útiles

```bash
cd "C:/Users/Leo/Desktop/gestor de presupuestos"

# cerrar app, compilar, testear
powershell -NoProfile -Command "Get-Process BudgetManager -EA SilentlyContinue | Stop-Process -Force"
dotnet build BudgetManager/BudgetManager.csproj
dotnet test  BudgetManager.Tests/BudgetManager.Tests.csproj

# levantar (NO usar dotnet run)
powershell -NoProfile -Command "Start-Process '.\BudgetManager\bin\Debug\net9.0-windows\BudgetManager.exe'"

# consultar la BD (el -C es obligatorio)
sqlcmd -S '.\SQLEXPRESS' -E -C -d BudgetManagerDb -Q "SELECT COUNT(*) FROM Clientes;"

# regenerar el grafo
export OLLAMA_MODEL=qwen2.5:7b
C:/tools/graphify-venv/Scripts/python.exe -m graphify extract . --code-only --backend ollama
C:/tools/graphify-venv/Scripts/python.exe -m graphify cluster-only . --backend ollama

# refrescar este checkpoint con datos reales (build+test+BD)
python "C:/Users/Leo/AppData/Local/hermes/scripts/checkpoint_refresh.py"
```

---

## 7. Cómo trabaja Leo

- Español siempre.
- Aprueba refactors por fases; espera que se **compile y verifique**, no que se describa.
- Pide "evalúalo" y espera **autocrítica honesta** con nota realista — señalar código muerto y afirmaciones no demostradas, no un resumen triunfalista.
- Valora la verificación real: compilar, correr tests, validar tests por mutación antes de declarar éxito.
- Local-first, privacidad, y ahorrar tokens (consultar el grafo en vez de releer archivos).

---

## 8. Protocolo de reanudación (límite de contexto)

Cuando una sesión se acerque al límite de contexto, Hermes:

1. Ejecuta `checkpoint_refresh.py` (build + test + sqlcmd) y reescribe este archivo con datos reales y frescos.
2. Deja una línea al final: `> 🔁 Manos entregadas: <qué faltó / próximo paso concreto>`.
3. Pide abrir **sesión nueva** y decir **"leelo"** para retomar sin releer todo el proyecto.

La automatización **`checkpoint_refresh`** (cron diario, `no_agent`, silencioso si no cambia) mantiene este archivo actualizado **entre sesiones**, así cualquier nueva sesión arranca con el estado real y no con un snapshot viejo (como el bug de §2 que decía "sucio" y listaba solo 3 commits).

**Nota honesta:** Hermes no puede abrir una ventana de chat nueva por sí mismo; el "nuevo contexto" se logra abriendo una sesión y diciendo "leelo". El cron solo garantiza que el checkpoint esté fresco al retomar. Si se quisiera continuación *sin* que estés presente, eso sería un cron en modo AGENTE (no lo active por defecto: edita tu WPF sin supervisión).
