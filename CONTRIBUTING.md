# Contributing — DentiPlan

Gracias por colaborar. Reglas mínimas para mantener el proyecto consistente.

## Commits

Usamos **Conventional Commits** con el scope del proyecto:

- `feat(saas):` nueva funcionalidad
- `fix(saas):` corrección de bug
- `refactor(saas):` refactor sin cambio de comportamiento observable
- `docs(saas):` documentación
- `chore(saas):` mantenimiento / build / tooling
- `test(saas):` tests

Ejemplo: `feat(saas): agregar filtro de presupuestos por estado`

**Solo se commitea cuando `dotnet test` pasa en verde.**

## TDD obligatorio

1. Escribir el test primero (rojo).
2. Implementar lo mínimo para que pase (verde).
3. Refactor sin romper los tests.
4. Antes de cada commit importante: `dotnet build` limpio y `dotnet test` verde.

Los tests de integración usan SQLite real en un archivo temporal único por instancia
(`BudgetManager.Tests/SqliteTestDatabase.cs`); no usar InMemory para validar transacciones.

## Estilo de código

- C# con XML doc comments en miembros públicos (ver `docs/CODE-DOCUMENTATION.md`).
- Sin overengineering: no agregar capas, abstracciones ni paquetes que el MVP no necesite.
- Lo que se testea es lo que se entrega.

## Arquitectura (no acoplar UI a datos)

`UI (WPF/Coordinadores)` → `Controllers` → `Services` → `Repositories` → `DbContext` → SQLite.

## Lenguaje

El producto y los mensajes de la app están en español (es-AR). El código y los identificadores
en inglés; los comentarios pueden estar en español.
