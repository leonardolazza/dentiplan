# Estándar de documentación de código C# — DentiPlan

Todo miembro público (tipos, métodos, propiedades, eventos) debe llevar XML doc comments.
El objetivo es que la documentación se genere desde el código (`dotnet build` con
`<GenerateDocumentationFile>true</GenerateDocumentationFile>`).

## Reglas

1. **Tipos y miembros públicos:** `/// <summary>` obligatorio y en presente, explica
   *qué hace* y *por qué*, no solo el nombre.
2. **Parámetros:** `<param name="x">` cuando el comportamiento no es obvio.
3. **Valores de retorno:** `<returns>` para métodos no void cuando aporta.
4. **Excepciones:** `<exception cref="...">` solo si el miembro las lanza de forma esperada.
5. **Ejemplos:** `<example>` para APIs no triviales (p. ej. formato de connection string).
6. **No documentar lo obvio:** propiedades autoexplicativas (`Id`, `Nombre`) no necesitan
   `<summary>` redundante; sí necesitan uno si el tipo es público.

## Ejemplo

```csharp
/// <summary>
/// Calcula la ruta destino del backup (copia del archivo .db) en la carpeta Backups/,
/// con timestamp. Expone el cálculo para testear la ruta sin copiar el archivo.
/// </summary>
/// <returns>Ruta absoluta del archivo de backup, p. ej.
/// "C:\...\Backups\BudgetManager_20260810_1200.db".</returns>
public string BuildBackupTarget()
```

## Miembros internos

Los miembros `internal`/`private` no requieren XML doc comments, pero un comentario breve
ayuda cuando la lógica es densa (p. ej. borrado lógico en cascada en `BudgetDbContext`).
