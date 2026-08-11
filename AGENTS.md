# AGENTS.md — Proyecto SaaS Desktop (C# / Entity Framework / SQLite)

Este archivo define cómo el agente de IA (Hermes) debe trabajar en este proyecto.
Basado en el flujo probado de "Cy" (ejecutor de código), adaptado a este stack.

## Stack
- **Lenguaje:** C# (.NET 9, WPF, Windows).
- **ORM:** Entity Framework Core 9.
- **Base de datos:** SQLite embebida (un único archivo en `%LocalAppData%\DentiPlan`, sin servidor).
- **UI:** WPF (Windows, escritorio).
- **Validación:** FluentValidation.
- **PDF:** PdfSharp.
- **Entrega:** producto empaquetado e instalable (Inno Setup; self-contained, sin SQL Server ni .NET en destino).

## Cómo trabaja el agente
- Escribe y verifica código; no configura el entorno salvo que se pida.
- **TDD obligatorio:** antes de implementar, escribe el test (xUnit o NUnit).
  Corre `dotnet test` y no sigue hasta que esté verde.
- **Commits Conventional Commits con scope del proyecto:**
  `feat(saas):`, `fix(saas):`, `chore(saas):`, `docs(saas):`, `refactor(saas):`.
  Solo commitea cuando los tests pasan.
- **Sin overengineering:** no agregar capas, abstracciones ni paquetes que el MVP no necesite.
  Lo que se testea es lo que se entrega.
- **Verificación de humo:** antes de cada commit importante, `dotnet build` debe compilar
  limpio y `dotnet test` debe pasar.

## Arquitectura
- **Entity Framework Core + SQLite:** el `DbContext` (`BudgetManager/Models/Data/BudgetDbContext.cs`)
  es la única fuente de acceso a datos. Los servicios de negocio son clases que reciben
  repositorios (o `UnitOfWork`) vía interfaces, sin acoplar la UI a la base de datos.
- **SQLite:** `Microsoft.EntityFrameworkCore.Sqlite`. Migraciones EF versionan el schema.
  La DB vive en el perfil del usuario (`AppPaths.DatabasePath` = `%LocalAppData%\DentiPlan\BudgetManager.db`),
  no hardcodeada; se crea en runtime al primer arranque.
- **Separación de capas (capas reales del proyecto, no `Core/Data/UI`):**
  - `Models/` — entidades, DTOs, validadores, `DbContext` (capa de datos).
  - `Repositories/` — acceso a datos (repositorios + `UnitOfWork`), EF puro.
  - `Services/` — lógica de negocio; reciben repositorios vía interfaces.
  - `Controllers/` — fachada estilo MVC entre la UI y los servicios.
  - `Coordinadores/` — orquestan la UI (WPF) con los controladores.
  - `UI` (`MainWindow` + controles) — única capa que toca la vista; llama a los coordinadores/controladores.
- **Tests:** `BudgetManager.Tests` (xUnit + FluentAssertions). Integración con SQLite real en
  archivo temporal único (`SqliteTestDatabase`). Sin InMemory para validar transacciones.

## Empaquetado (decisión temprana, no postergar)
- `dotnet publish -c Release` para generar el build distribuible.
- Instalador Windows: **NSIS** (control total) o **Velopack / Squirrel.Windows** (auto-updates).
  Evitar ClickOnce si se quiere control de actualizaciones.
- El instalador NO debe requerir Docker ni servidor.
- La DB de SQLite se crea/ubica en runtime en el perfil del usuario, no se entrega vacía hardcodeada.

## Documentación canónica (crear al iniciar, mantenerla)
- `README.md` (estilo Standard Readme): badges (build, licencia), Background, Install
  (cómo correr en dev y cómo instalar el paquete), Usage, Arquitectura, Contributing.
- `CHANGELOG.md` (formato Keep a Changelog, manual, por release).
- `CONTRIBUTING.md`: reglas de commits y TDD.
- `docs/CODE-DOCUMENTATION.md`: estándar de documentación de código en C#
  (XML doc comments en miembros públicos: `/// <summary>...</summary>`).
- `diagramas/`: diagrama de mecanismo (flujo de dato UI → servicio → DbContext → SQLite), no de cajas.
  Usar mermaid (`.mmd`) o JSON Canvas de Obsidian.

## Licencia
- Definir al iniciar. MIT si se quiere libre; GPL/GPLv3 si se quiere evitar que lo privaticen.
- Agregar `LICENSE` + badge en README.

## Antes de asumir sintaxis
- Verificar con `--help` o la documentación oficial en la instalación real
  (comandos `dotnet`, EF, NSIS/Velopack). No asumir guías viejas.

## Flujo de arranque
1. Verificar el estado real del proyecto (si ya existe).
2. Si no existe: crear scaffold mínimo (`.sln`, proyectos, `DbContext` con migración inicial, un test verde).
3. Proponer el primer servicio de negocio con TDD.
4. Confirmar con el humano antes de empaquetar / definir instalador.
