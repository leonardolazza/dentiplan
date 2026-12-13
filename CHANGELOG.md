# Changelog

Todas las entradas de cambios notables de este proyecto se documentan en este archivo.

El formato está basado en [Keep a Changelog](https://keepachangelog.com/es-ES/1.0.0/),
y este proyecto sigue [Semantic Versioning](https://semver.org/lang/es/).

## [Unreleased]

## [1.3.0] - 2026-12-09

### Removed
- **Alertas fijadas en las anotaciones:** se quitaron la casilla "Fijar como alerta", los
  recuadros rojos de alertas (ventana de anotaciones y panel de edición), la pastilla
  "N pacientes con alertas" del encabezado y la sección de alertas del PDF del historial. Las
  notas que estaban marcadas como alerta siguen como notas comunes. La columna `es_alerta`
  queda en la base sin uso, para no requerir una migración. Las alertas de pagos atrasados no
  cambian.

### Added
- **Herramientas → Estado de cuentas:** todos los saldos en detalle, en una ventana con:
  - resumen: saldo pendiente, atrasado, a cobrar este mes y en los próximos 3 meses;
  - pestaña **Por paciente**: cada presupuesto con total, pagado, %, saldo, atrasado y próxima
    cuota; al seleccionarlo se despliegan sus cuotas (vence, monto, pagado, falta, estado).
    Filtros por texto, "solo con saldo" y "solo atrasados";
  - pestaña **Por mes**: presupuestos × meses (3 atrás y 6 adelante, más "Antes" y "Después"),
    con colores (pagada, parcial, vencida, por vencer), detalle en el tooltip y fila de totales;
  - exportación a **Excel (CSV)** y **PDF**, y "Abrir presupuesto" (o doble clic) para ir al
    editor.
  Los pagos se aplican a las cuotas en orden de vencimiento, igual que en el encabezado.
- **Próximos vencimientos** debajo del listado: cuotas vencidas y de los próximos 14 días
  (hasta 6, con "y N más"). Un clic abre el presupuesto.
- **Atajos de teclado:** Ctrl+N nuevo presupuesto, Ctrl+F buscar, Ctrl+S guardar, Ctrl+P
  exportar PDF (en edición) y Esc para cancelar la edición o borrar la búsqueda.
- **Recibo de pago rediseñado:** recuadro "Recibí de … la suma de …" con el monto grande y en
  letras ("Son pesos ciento veintiún mil setecientos once con 20/100"), concepto con las
  prestaciones del presupuesto, estado de cuenta (total, abonado a la fecha y saldo), una sola
  firma (la de quien recibe) y la leyenda "Documento no válido como factura". Ya no lleva el
  texto de conformidad del presupuesto ni pide la firma del paciente.
- **Presupuesto en PDF rediseñado:** número de presupuesto, DNI, fecha de vencimiento de la
  validez, tabla de prestaciones con código e importe y barra de total; las líneas escritas a
  mano van como "Observaciones". Ya no muestra el estado interno ni repite solo la última
  prestación como "Tratamiento". Conformidad y firmas quedan en la primera hoja; el cuadro de
  seguimiento para completar a mano pasa a una hoja aparte, con más filas y columna de firma.
- **Encabezado nuevo de la pantalla principal:**
  - Saludo con la fecha ("Martes 8 de diciembre de 2026").
  - Indicador de backup con semáforo (verde: menos de 24 h; amarillo: más viejo; rojo: falló o
    nunca se hizo); al tocarlo se abre el menú de backup.
  - Indicador "⚕ N pacientes con alertas" (notas fijadas como alerta).
  - Backup, Editar aranceles y Datos del consultorio agrupados en el menú "Herramientas".
- **Tarjetas que se pueden tocar:** Cobrado este mes (con "▲ 12% vs. noviembre" y una barrita de
  los últimos 6 meses; abre Reportes), Saldo pendiente (filtra los presupuestos con saldo),
  Para cobrar (pagos atrasados y lo que vence esta semana; filtra los atrasados) y Presupuestos
  (filtra los vencidos sin aceptar). Tocar de nuevo la tarjeta, o "✕ Quitar filtro", vuelve a
  mostrar todo.
- **Pagos atrasados según el plan de cuotas:** lo pagado se aplica a las cuotas en orden de
  vencimiento; solo cuenta como atrasado lo que venció y no se pagó. Un presupuesto recién creado
  con cuotas a futuro ya no aparece como deudor. Sin plan de pagos se mantiene la regla anterior.

### Changed
- **Listado principal más claro:**
  - Columna **Pagado** con el monto, el porcentaje y una barra de avance (verde si está
    saldado, naranja si tiene cuotas vencidas). El detalle va en el tooltip.
  - **Descripción en una línea:** la primera prestación y "+ N más"; la descripción completa
    aparece al pasar el mouse.
  - **Próxima cuota** reemplaza a "Mes aviso": "15/12 · $ 60.855,60", "⚠ Vencida 05/12 · …" o
    "✓ Saldado". Se puede ordenar por fecha.
- **Tarjeta roja de pagos atrasados:** se quitó la franja naranja que repetía el mismo dato. El
  detalle por mes ahora se abre con el botón "Por mes ▾" dentro de la tarjeta.
- El panel izquierdo muestra "➕ Nuevo presupuesto" cuando no hay uno seleccionado, con los
  atajos de teclado.
- El panel de deudores que ocupaba media pantalla al abrir la app ahora es una franja de una línea
  ("⚠ 2 pacientes con pagos atrasados · $ 183.066,80") con el detalle por mes plegado.
- El listado general trae el plan de cuotas de cada presupuesto (`PresupuestoDetalleDto.Cuotas`).
- **PDF "Historia del paciente" rediseñado:** DNI del paciente, recuadro de alertas, resumen de
  cuenta (presupuestado, abonado, saldo pendiente y a favor), presupuestos con fecha y estado,
  pagos que indican a qué presupuesto corresponden y anotaciones con su tipo. Los textos largos
  pasan a varios renglones en lugar de encimarse, y una sección vacía dice "No hay pagos
  registrados" en vez de mostrar una tabla vacía.
- **Anotaciones con tipo:** General, Clínica, Pago, Turno o Administrativa, con ícono en las listas.
- **Notas fijadas como alerta:** se muestran siempre en una banda roja arriba del paciente (en el
  panel de edición y en la ventana de anotaciones) y resaltadas en el historial. Para alergias,
  medicación, "cobrar antes de atender", etc.
- **Editar y borrar notas** desde la ventana de anotaciones. Una nota editada muestra
  "(editada dd/MM/aaaa HH:mm)"; el borrado es lógico (la nota deja de verse pero queda en la base).
- El PDF de "Historia del paciente" marca las notas con [ALERTA] y su tipo.
- Migración `AddTipoAlertaEdicionAnotaciones`: columnas `tipo` (por defecto "General"),
  `es_alerta` y `fecha_modificacion`. Las notas existentes quedan como General, sin alerta.
- **Backup automático:** además del backup al cerrar, la app hace uno al abrir y otro cada
  4 horas mientras está abierta (si el último tiene más de 4 horas). Así hay copia aunque la PC
  se apague sin cerrar la app. Corre en segundo plano y no interrumpe; si falla, queda en el log
  y se avisa en el menú Backup.
- **Historial diario:** además de las 20 copias más recientes, se conserva la última copia de
  cada día de los últimos 30 días.
- **Indicador "Último backup"** en el menú Backup y en el tooltip del botón.

### Fixed
- **Estado de cuentas en PDF:** los símbolos ⚠ y ✓ salían como un cuadrado vacío; se quitan del PDF.
- **Tarjeta roja:** el detalle "Por mes" y el texto "Esta semana vencen…" no respondían al clic (lo tomaba la
  tarjeta y aplicaba su filtro). Ahora se atienden antes que el clic de la tarjeta.
- **Listado:** en la fila seleccionada con el listado sin foco, la "Próxima cuota" quedaba blanca sobre gris.
- **PDFs:** la tabla de presupuestos de la historia se salía de la hoja; los títulos de sección se
  pisaban con la tabla anterior; el título del encabezado quedaba cortado arriba; el texto de las
  celdas tocaba el borde. Afecta para bien a todos los PDFs (presupuesto, recibo, reporte).
- **Anotaciones del cliente (`AnotacionesDetalleWindow`):** el botón *Agregar Nota* se
  desactiva mientras guarda, para que un doble clic no duplique la nota; el cuadro de texto
  crece hasta 90 px con scroll en lugar de tener alto fijo; la fila seleccionada se pinta con
  el color del tema; Enter agrega la nota y Esc cierra la ventana.
- Los errores al cargar anotaciones se registran en el log de la aplicación y en la salida
  de depuración (`Debug.WriteLine`), además del aviso al usuario.
- **Pago mayor al saldo:** antes se registraba sin aviso y el listado mostraba un saldo negativo.
  Ahora se pide confirmación indicando cuánto queda como saldo a favor, y el listado y el panel
  muestran "A favor $ X" en lugar de "-$X".
- **Reportes de Ingresos abría en el año anterior** (mostraba $0,00): ahora abre en el año actual.
- **Formato de montos mezclado:** el listado mostraba `$304,278.00` (en-US) y las tarjetas
  `$ 454.278,00`. WPF ahora usa es-AR en todos los controles (`Program.ConfigurarIdiomaWpf`).
- **DNI:** se aceptaban letras ("12abc"). Ahora se exigen 7 u 8 números; los puntos, espacios y
  guiones se quitan solos (`DniHelper`).
- **Notas:** las agregadas en "Ver anotaciones en detalle" no aparecían en el panel hasta reabrir
  el presupuesto.
- **Alta con DNI cambiado:** si el autocompletado había cargado otro paciente, su nombre y
  contacto quedaban en el formulario. Ahora se borran.
- **Vencimientos del plan de pagos:** se sumaban 30/60/90 días y el día se corría
  (8/12 → 7/1 → 6/2). Ahora vencen el mismo día de cada mes.

### Changed
- `CreateAnotacionDtoValidator` limita el texto a `MaxLargoTexto` (1000) caracteres; la ventana
  usa la misma constante como `MaxLength`.
- `AnotacionesDetalleWindowTests` ahora prueba la ventana real (XAML y code-behind) en lugar
  de un stub del controller.

## [1.2.0] - 2026-11-24

### Fixed
- **Migración `AddFechaCreacionPresupuesto` en SQLite sobre bases existentes:** se reemplazó
  `defaultValueSql: "CURRENT_TIMESTAMP"` en `AddColumn` por un `defaultValue` constante seguido de
  `UPDATE Presupuestos SET fecha_creacion = datetime('now', 'localtime')`. Evita el error
  `SQLite Error 1: 'Cannot add a column with non-constant default'` al actualizar instalaciones
  que ya contaban con presupuestos cargados.
- **Blindaje de migraciones SQLite (`MigracionFechaCreacionPresupuestoTests`):** se agregaron
  tests de regresión que aplican todas las migraciones secuencialmente sobre una base con datos
  reales en las 5 tablas y una guarda que prohíbe `AddColumnOperation` con `DefaultValueSql`
  no constante en SQLite.

### Added
- Reutilización de pacientes por DNI con autocompletado de Nombre y Contacto.
- Carrito de prestaciones (`+ Sumar`) en alta y edición de presupuestos.
- Ajuste masivo de aranceles por porcentaje y capítulo con redondeo configurable.
- Medio de pago (*Efectivo*, *Transferencia*, *Tarjeta*), anulación transaccional de pagos,
  emisión de Recibo de Pago en PDF y desglose por medio de pago en Reportes de Ingresos
  (con exportación a CSV/Excel y PDF).
- Configuración de datos y logo del consultorio (`consultorio.json`) para membrete en PDFs.
- Control de presupuestos vencidos (`FechaCreacion` + `ValidezDias`) con recálculo a aranceles vigentes,
  Dashboard de KPIs en vivo y restauración verificada de backups (`PRAGMA integrity_check`).

## [1.1.0] - 2026-08-12

### Fixed (crítico - bug reportado por el cliente)
- **BUG aranceles (Program Files):** el editor de aranceles (`EditorArancelesWindow`)
  no guardaba los cambios y cerraba la aplicación automáticamente cuando la app está
  instalada en `C:\Program Files` (ruta solo-lectura para el usuario común). La escritura
  de `aranceles.json` junto al .exe lanzaba `UnauthorizedAccessException`, la excepción
  escapaba del handler y el `GlobalExceptionHandler` ofrecía "reiniciar" -> `Shutdown()`.
  - `CatalogoTratamientos.GuardarOverrides` ahora hace **fallback a
    `%LocalAppData%\DentiPlan\aranceles.json`** (siempre escribible) si la ruta del exe
    falla. `CargarOverrides` lee exe-primero y cae al perfil como respaldo.
  - `EditorArancelesWindow.BtnGuardar_Click` es un **handler blindado** (todo dentro de un
    único `try/catch` que NUNCA relanza), de modo que el guardado jamás cierra la app.
  - Respeta ID-021: el archivo principal sigue junto al .exe (portable); el perfil es el
    respaldo cuando el exe no es escribible. Verificado con test end-to-end
    (`EditorArancelesReadOnlyExeTests`) que simula el exe en read-only.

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
- **ID-017:** `MainWindow.LeerDatosPdf` (exportación a PDF) usaba `Replace(",", ".")` +
  `TryParse(InvariantCulture)`, lo que convertía "1.234,56" en "1.234.56" y dejaba el monto y
  las 4 cuotas en $0,00. Ahora usa `DecimalExtensions.ParseMonto` (es-AR), unificando el parseo
  con el resto de la app.
- **ID-019:** el gráfico de ingresos de `ReportesIngresosWindow` separó la carga de datos
  (`GetIngresosPorMesAsync`) del dibujo. El `SizeChanged` solo redibuja con los datos ya
  cacheados, evitando re-consultar SQLite decenas de veces por segundo al redimensionar.
- **ID-018:** el editor de aranceles (`EditorArancelesWindow`) ahora (a) rechaza precios
  negativos, (b) construye los overrides en una variable local y solo vuelca al diccionario
  global compartido tras confirmar que la escritura a disco fue exitosa (si falla, memoria y
  disco no divergen), y (c) al cerrar pregunta si hay cambios sin guardar.
- **ID-020:** `CatalogoTratamientos.CargarOverrides` ya no traga la excepción en silencio
  cuando `aranceles.json` está corrupto o sin permiso: mantiene el fallback a precios base
  pero registra la causa (ruta + motivo) en `logs/error.log`.
- **ID-013:** `AnotacionController.GetByClienteIdAsync` ahora devuelve
  `Fail("ID de cliente inválido.")` para `id <= 0`, unificando el criterio con los demás
  controladores (antes devolvía `Ok([])`).
- **ID-023:** el PDF de historia del paciente (`PresupuestoPdfGenerator.GenerarPdfHistoriaPaciente`)
  usaba `MontoTotal - TotalPagado` (podía ser negativo) en la columna "Saldo". Ahora usa
  `CalculadoraSaldos.CalcularSaldo` (mismo criterio que el editor/coordinador): la columna
  "Saldo pend." nunca es negativa y se agrega "Saldo a favor" con el excedente cuando hubo
  un pago de más. Helper `FilaPresupuesto` testeable.
- **ID-024:** **split-brain de `aranceles.json` resuelto (single source of truth).** El fix
  previo (bug del cliente) hacía fallback a `%LocalAppData%` al guardar, pero `CargarOverrides`
  leía **exe-primero**, sepultando los edits del perfil en Program Files. Ahora el **perfil
  prevalece siempre** (fuente de verdad) y el exe es solo plantilla base. Los aranceles
  editados por el usuario en otra PC jamás se pierden. Tests: `CargarOverrides_perfil_prevalece`
  y `Guardar_y_recargar_en_exe_readonly_persiste_edits_en_perfil`.
- **ID-025:** `PresupuestoDetalleDto.SaldoRestante` se documenta como cálculo crudo
  (`MontoTotal - TotalPagado`) que **puede ser negativo** (pago de más = saldo a favor).
  Quien necesite pendiente/a-favor debe usar `SaldoPresupuestoDto`. El filtro de alertas de
  deuda ya usa `> 0.01m`, por lo que el saldo negativo no se muestra como deuda. Test:
  `CargarAlertas_excluye_presupuesto_con_saldo_negativo`.

### Fixed (robustez de despliegue - re-auditoría #3, PC de otro cliente)
- **ID-004 (cultura):** `Program.ConfigurarCultura` fija `CurrentCulture`/`UICulture` **y**
  `DefaultThreadCurrentCulture`/`UICulture` en es-AR, no solo el hilo main. Así un hilo del
  pool (Task.Run/SafeAsync) en una PC con SO en-US no rompe el parseo/formato de montos.
  `DecimalExtensions.ParseMonto`/`FormatMonto` ya usaban cultura es-AR explícita.
- **ID-005 (instancia única):** `Program.Main` usa un `Mutex` nombrado
  (`DentiPlan-SingleInstance-v1`). Si ya corre otra instancia, la trae al frente y sale
  (evita dos `.db` SQLite abiertas -> lock/contention/corrupción). Si el Mutex no se puede
  crear (antivirus), se registra y se continúa (no bloquea el arranque). Se libera en el
  `finally`.
- **ID-006 (permisos de la DB):** `Program.Main` llama `AppPaths.EnsureDirectories()` antes
  de `Migrate()`. Si `%LocalAppData%\DentiPlan` no es escribible, el MessageBox de fallo
  muestra `AppPaths.DatabasePath` (ruta real, no vacía) con instrucción clara.

### Changed
- **ID-011:** `FechaPago` se asigna en `PagoService` (y `AnotacionService`), no en la UI.
- **ID-008:** nueva migración `AddIndicesFechaPagoMesAviso` con índices en
  `Pagos.fecha_pago` y `Presupuestos.mes_aviso`.
- **ID-012:** `PagoService.RegistrarPagoAsync` ya NO rechaza un pago mayor al saldo pendiente;
  el excedente se modela como **saldo a favor** explícito. `CalculadoraSaldos` ahora expone
  `CalcularSaldo` que devuelve `SaldoPresupuestoDto` con `SaldoPendiente` y `SaldoAFavor`
  (ambos >= 0), y `PresupuestoService.ObtenerSaldoRestanteAsync` devuelve ese DTO en lugar
  de un `decimal` que podía ser negativo. Decisión de negocio del usuario: un pago de más es
  válido y queda a favor del cliente, no se deja un "-X" implícito.

### Documented (decisión de negocio / no implementado)
- **ID-016 / ID-035 (cifrado de la DB):** **descartado por decisión de producto.** DentiPlan es
  una app local mono-usuario instalada en la PC del consultorio: la base nunca sale del equipo,
  no hay red ni servidor. En ese modelo de amenaza el cifrado a nivel de app no agrega
  protección real (quien accede a esa PC accede a la sesión donde la app descifra), pero sí
  agrega riesgo de dejar al cliente sin sus datos (DPAPI muere al reinstalar Windows o cambiar
  de PC; una passphrase se puede olvidar sin recuperación). La protección en reposo queda
  delegada a **BitLocker** / cifrado de disco del sistema operativo. Véase
  `docs/AUDITORIA-ID016-CIFRADO.md`. Se reabre si el producto pasa a red, nube o multi-consultorio.
- **ID-021:** ubicación de `aranceles.json`. El usuario decidió **no moverlo** al perfil del
  usuario; sigue junto al ejecutable (portable). Pero por ID-024 el **perfil
  (`%LocalAppData%\DentiPlan\aranceles.json`) es la fuente de verdad** cuando el usuario edita
  precios (especialmente en Program Files, donde el exe es de solo-lectura): se lee primero y
  el exe queda como plantilla base. Así los edits del usuario nunca se pierden.
- **ID-026 (despliegue a otra PC):** `BackupsDir` y `LogsDir` apuntaban a `BaseDir` (junto al
  .exe). En una instalación en `C:\Program Files` el usuario común **no puede escribir** ahí,
  así que los backups y los logs fallaban en silencio en la PC del cliente. Ahora ambos viven en
  `%LocalAppData%\DentiPlan` (junto a la DB y los aranceles), que siempre es escribible,
  consistente con la decisión de diseño de ID-024. Además se limpió la fuga de datos: el
  `publish/` traía `Backups/BudgetManager_20260812_0158.db` — la **base de datos real de
  desarrollo** — que se empaquetaba en el instalador y el zip portable; se regeneró `publish`
  self-contained limpio y `DentiPlan.iss` ahora excluye `*.db/*.shm/*.wal` y las carpetas
  `Backups/`/`logs/`. Verificado: smoke test en perfil vacío arranca la app, crea la DB vacía
  (0 clientes/0 presupuestos/0 pagos) sin `error.log`, y restaura los datos de dev intactos.

### Not included in this release (decision documented)
- **ID-016 (cifrado SQLCipher/DPAPI):** quedó fuera de este release y luego se **descartó de
  forma definitiva** (ver "Documented" arriba y `docs/AUDITORIA-ID016-CIFRADO.md`). El código
  exploratorio (`DpapiDbKeyProvider`/`IDbKeyProvider` + `Password=` en la connection string)
  vivía aislado en `ID016-cifrado-pendiente/`, fuera del build, y **se eliminó** al cerrar la
  decisión. Motivo técnico registrado: el `BudgetDbContext` usa EF Core +
  `Microsoft.EntityFrameworkCore.Sqlite` (sin sqlcipher); con `Password=` activo, `Migrate()`
  crea la DB sin cifrar la primera vez, pero al 2º arranque la connection string ya trae
  `Password=` y SQLCipher no abre una DB plana → la app no arranca ni en la PC del cliente ni en
  la de dev. Reactivarlo exigiría registrar el bundle sqlcipher en EF, cifrar la DB in-place
  (`PRAGMA rekey`) y migrar la base de cada cliente existente.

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
