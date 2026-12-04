# DentiPlan — Gestor de Presupuestos Odontológicos

[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)
[![Build](https://img.shields.io/badge/build-passing-brightgreen.svg)](#install)
[![.NET](https://img.shields.io/badge/.NET-9.0-blue.svg)](https://dotnet.microsoft.com/)

**DentiPlan** es una aplicación de escritorio para gestionar presupuestos odontológicos:
pacientes, presupuestos (con múltiples prestaciones), planes de cuotas, historial de pagos,
anotaciones clínicas, reportes de ingresos y respaldos automatizados.

## Background

El sistema nació para un consultorio odontológico que necesitaba registrar presupuestos
por tratamiento, seguir el plan de cuotas y los pagos parciales, y mantener un historial
de anotaciones por paciente. La base de datos es **SQLite embebida** (un único archivo en
el perfil del usuario `%LocalAppData%\DentiPlan\BudgetManager.db`), de modo que no requiere
instalar ningún motor de base de datos ni servidor: la app es portable y el respaldo es una
copia íntegra del archivo `.db`.

## Funcionalidades Principales

- **Gestión de pacientes y reutilización por DNI:** al ingresar el DNI en un nuevo presupuesto,
  si el paciente ya existe se autocompletan su Nombre y Contacto y el presupuesto se vincula
  a su historial clínico sin duplicar registros.
- **Presupuestos y carrito de prestaciones:** autocompletado predictivo sobre el nomenclador
  odontológico con botón **`+ Sumar`** para acumular múltiples prestaciones en un mismo
  presupuesto (calculando automáticamente el monto total, la seña del 40% y 3 cuotas del 20%).
- **Editor de aranceles (`aranceles.json`):** edición individual de precios o **ajuste masivo
  por porcentaje (%)** (sobre todo el nomenclador o filtrando por capítulo, con redondeo a
  múltiplos de \$100, \$500 o \$1.000, y restauración a precios base).
- **Gestión e historial de pagos:** registro de pagos con medio de pago (*Efectivo*,
  *Transferencia*, *Tarjeta*), grilla de pagos por presupuesto, **anulación de pagos**
  (soft-delete transaccional con recálculo de saldo) y emisión de **Recibo de Pago en PDF**.
- **Alertas de deudores por mes:** panel agrupado por mes de aviso con acceso directo de cobro.
- **Reportes de ingresos:** gráfico de barras nativo con la evolución de los últimos 12 meses,
  desglose en vivo por medio de pago (*Efectivo*, *Transferencia*, *Tarjeta*), y exportación a
  **Excel (CSV UTF-8 con BOM)** y **PDF**.
- **Documentación clínica en PDF personalizada:** configuración del consultorio (`consultorio.json`:
  nombre, profesional titular, matrícula, dirección, teléfono, email y logo opcional) aplicada
  automáticamente en el encabezado y pie de Presupuestos, Recibos de Pago, Reportes de Ingresos
  e **Historia del Paciente**.
- **Control de presupuestos vencidos:** registro automático de `FechaCreacion`, aviso visual
  **`⚠ Vencido`** en listado y editor cuando un presupuesto en estado *Presupuestado* supera
  su plazo de validez, y botón **Recalcular** con los aranceles vigentes del nomenclador.
- **Dashboard de KPIs en vivo:** tarjetas en la pantalla principal con *Cobrado este mes*,
  *Saldo pendiente total* y resumen de *Presupuestos activos / saldados / vencidos*.
- **Backups automatizados y restauración segura:** backup automático con checkpoint WAL al
  cerrar la app (con retención de las últimas 20 copias), menú para **generar backup ahora**,
  **exportar a USB/Drive**, **abrir carpeta de backups** y **restaurar desde `.db`** (con
  verificación `PRAGMA integrity_check` y backup preventivo automático).

## Stack

- **Lenguaje:** C# / .NET 9 (WPF, Windows).
- **ORM:** Entity Framework Core 9 (Code-First + Migraciones).
- **Base de datos:** SQLite embebida (`Microsoft.EntityFrameworkCore.Sqlite`).
- **Validación:** FluentValidation.
- **PDF:** PdfSharp 6.
- **Tests:** xUnit + FluentAssertions (294 tests unitarios y de integración con SQLite real).
- **Empaquetado:** Inno Setup (`DentiPlan.iss`) → instalador self-contained (`v1.2.0`).

## Install

### En desarrollo

```bash
# Requiere .NET 9 SDK
git clone <repo>
cd dentiplan-main
dotnet build BudgetManager/BudgetManager.csproj -c Debug
dotnet test BudgetManager.Tests/BudgetManager.Tests.csproj   # 294 tests verdes
# Ejecutar el binario compilado:
#   BudgetManager/bin/Debug/net9.0-windows/DentiPlan.exe
```

La primera ejecución crea la base de datos y aplica las migraciones automáticamente en
`%LocalAppData%\DentiPlan\BudgetManager.db` (en modo `DEBUG`, si la base está vacía,
siembra datos de prueba iniciales desde `DatosDePrueba.cs`).

### Paquete de instalación (Windows)

```bash
# 1) Publicar build distribuible (runtime .NET embebido)
dotnet publish BudgetManager/BudgetManager.csproj -c Release -r win-x64 --self-contained true -o publish

# 2) Compilar el instalador con Inno Setup
#    (ISCC.exe debe estar en el PATH o en 'C:\Program Files (x86)\Inno Setup 6')
ISCC.exe DentiPlan.iss
# Genera: installer/DentiPlan-Setup-<version>.exe
```

El instalador copia la app self-contained y crea accesos directos. No requiere SQL Server
ni .NET instalados en la máquina destino.

> **Los artefactos de distribución no se versionan.** `publish/`, `installer/` y
> `Distribucion/` están en `.gitignore`: son entregables regenerables (~115 MB por
> release) y los binarios no delta-comprimen, así que inflarían el repo de forma
> permanente. Se reconstruyen con los dos comandos de arriba y se entregan por fuera
> de git (GitHub Release, Drive o USB).

## Usage

1. Abrir **DentiPlan**.
2. En **1. Datos del Cliente**, ingresar el **DNI** (si ya existe, autocompleta sus datos) o
   completar Nombre y Contacto para un paciente nuevo.
3. En **2. Datos del Presupuesto**, buscar tratamientos del nomenclador (usando **`+ Sumar`**
   si incluye varias prestaciones) y definir el plan de **cuotas**.
4. Seleccionar cualquier presupuesto del listado para **editar datos del paciente/presupuesto**,
   **registrar o anular pagos**, **emitir recibos o presupuestos en PDF**, cargar
   **anotaciones** o descargar la **Historia del Paciente**.
5. Desde la barra superior, acceder a **Backup ▾** (generar, exportar a USB, restaurar),
   **Reportes de Ingresos** (con exportación a CSV/Excel y PDF) y **Editar Aranceles**
   (edición individual o ajuste masivo por porcentaje).

## Arquitectura

Separación estricta por capas (sin acoplar la UI a la base de datos):

- `BudgetManager/Models` — entidades (`Cliente`, `Presupuesto`, `Cuota`, `Pago`, `Anotacion`),
  DTOs, validadores (`FluentValidation`), catálogo de tratamientos (`CatalogoTratamientos`) y
  `BudgetDbContext` + `Migrations`.
- `BudgetManager/Repositories` — acceso a datos (`RepositoryBase` + repositorios por entidad +
  `UnitOfWork`), EF Core puro.
- `BudgetManager/Services` — lógica de negocio (`PresupuestoService`, `PresupuestoQueryService`,
  `ClienteService`, `PagoService`, `AnotacionService`, `BackupService`, `CalculadoraSaldos`,
  `AgrupadorDeudores`); reciben repositorios y `IUnitOfWorkFactory` vía interfaces.
- `BudgetManager/Controllers` — fachada estilo MVC entre la UI y los servicios; validan DTOs y
  envuelven respuestas en `OperationResult<T>`.
- `BudgetManager/Coordinadores` — (`PresupuestoCoordinator`, `EditorCoordinator`) orquestan la
  interacción con las vistas a través de contratos (`IPresupuestoView`, `IEditorView`),
  permitiendo testear toda la lógica de presentación sin instanciar controles WPF.
- `BudgetManager.Tests` — suite de 294 tests unitarios y de integración (con SQLite real en
  archivo temporal único por test vía `SqliteTestDatabase`).

El `DbContext` (`BudgetManager/Models/Data/BudgetDbContext.cs`) es la única fuente de
acceso a datos; usa borrado lógico (`Activo`) en cascada. Ver
[`diagramas/mecanismo.mmd`](diagramas/mecanismo.mmd) para el flujo de datos.

## Contributing

Ver [`CONTRIBUTING.md`](CONTRIBUTING.md): commits Conventional Commits con scope y TDD
obligatorio (rojo → verde). Ver [`docs/CODE-DOCUMENTATION.md`](docs/CODE-DOCUMENTATION.md)
para el estándar de documentación de código (XML doc comments).

## License

[MIT](LICENSE) — Copyright (c) 2026 leonardo lazzaroni.
