# DentiPlan — Gestor de Presupuestos Odontológicos

[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)
[![Build](https://img.shields.io/badge/build-passing-brightgreen.svg)](#verificación)
[![.NET](https://img.shields.io/badge/.NET-9.0-blue.svg)](https://dotnet.microsoft.com/)

**DentiPlan** es una aplicación de escritorio para gestionar presupuestos odontológicos:
clientes, presupuestos, cuotas, pagos y anotaciones, con generación de PDF y backup
automatizado.

## Background

El sistema nació para un consultorio odontológico que necesitaba registrar presupuestos
por tratamiento, seguir el plan de cuotas y los pagos parciales, y mantener un historial
de anotaciones por paciente. La base de datos es **SQLite embebida** (un único archivo en
el perfil del usuario), de modo que no requiere instalar ningún motor de base de datos ni
servidor: la app es portable y el respaldo es una simple copia del archivo `.db`.

## Stack

- **Lenguaje:** C# / .NET 9 (WPF, Windows).
- **ORM:** Entity Framework Core 9.
- **Base de datos:** SQLite embebida (`Microsoft.EntityFrameworkCore.Sqlite`).
- **Validación:** FluentValidation.
- **PDF:** PdfSharp 6.
- **Tests:** xUnit + FluentAssertions (unitarios + integración con SQLite real).
- **Empaquetado:** Inno Setup (`DentiPlan.iss`) → instalador self-contained.

## Install

### En desarrollo

```bash
# Requiere .NET 9 SDK
git clone <repo>
cd "gestor de presupuestos"
dotnet build BudgetManager/BudgetManager.csproj -c Debug
dotnet test BudgetManager.Tests/BudgetManager.Tests.csproj   # 185 tests verdes
# Ejecutar (no usar 'dotnet run'; levantar el .exe directo):
#   BudgetManager/bin/Debug/net9.0-windows/BudgetManager.exe
```

La primera ejecución crea la base de datos en
`%LocalAppData%\DentiPlan\BudgetManager.db`.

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
2. Registrar **clientes** y sus **anotaciones**.
3. Crear **presupuestos** por tratamiento, con su plan de **cuotas**.
4. Registrar **pagos** parciales y consultar el reporte de ingresos.
5. Desde el botón de backup se genera una copia `.db` en `Backups/` con su instructivo.

## Arquitectura

Separación por capas (sin acoplar la UI a la base de datos):

- `BudgetManager/Models` — entidades, DTOs, validadores (FluentValidation), `DbContext`.
- `BudgetManager/Repositories` — acceso a datos (repositorios + `UnitOfWork`), EF puro.
- `BudgetManager/Services` — lógica de negocio; reciben repositorios vía interfaces.
- `BudgetManager/Controllers` — fachada estilo MVC entre la UI y los servicios.
- `BudgetManager/Coordinadores` — orquestan la UI (WPF) con los controladores.
- `BudgetManager.Tests` — tests unitarios + de integración (SQLite real en archivo temporal).

El `DbContext` (`BudgetManager/Models/Data/BudgetDbContext.cs`) es la única fuente de
acceso a datos; usa borrado lógico (`Activo`) en cascada. Ver
[`diagramas/mecanismo.mmd`](diagramas/mecanismo.mmd) para el flujo de datos.

## Contributing

Ver [`CONTRIBUTING.md`](CONTRIBUTING.md): commits Conventional Commits con scope y TDD
obligatorio (rojo → verde). Ver [`docs/CODE-DOCUMENTATION.md`](docs/CODE-DOCUMENTATION.md)
para el estándar de documentación de código (XML doc comments).

## License

[MIT](LICENSE) — Copyright (c) 2026 leonardo lazzaroni.
