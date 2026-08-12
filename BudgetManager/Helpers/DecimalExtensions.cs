using System.Globalization;

namespace BudgetManager.Helpers
{
    /// <summary>
    /// Formato y parseo de montos en cultura argentina:
    /// salida "500.000,00" (punto = miles, coma = decimales).
    /// </summary>
    public static class DecimalExtensions
    {
        private static readonly CultureInfo _esAR = CultureInfo.GetCultureInfo("es-AR");

        public static string FormatMonto(decimal valor) => valor.ToString("N2", _esAR);

        /// <summary>
        /// Parsea un monto tolerando el formato es-AR ("500.000,00" / "500,50")
        /// y la forma legacy con punto decimal ("500.00" / "2500.3"). Devuelve 0 si no parsea.
        /// Regla: la coma siempre es decimal; el punto es miles, salvo que tras el punto
        /// queden 1-2 dígitos (entonces es decimal legacy, p.ej. "2500.30").
        /// </summary>
        public static decimal ParseMonto(string? texto)
        {
            if (string.IsNullOrWhiteSpace(texto)) return 0m;
            var t = texto.Trim().Replace(" ", "");
            if (t.Length == 0) return 0m;
            if (t.EndsWith(",") || t.EndsWith(".")) t += "0";

            // Caso 1: hay coma -> la coma es decimal, los puntos son separadores de miles.
            if (t.Contains(','))
            {
                var parts = t.Split(',');
                var entero = parts[0].Replace(".", "");
                var dec = parts.Length > 1 ? parts[1] : "0";
                var candidato = entero + "." + dec;
                if (decimal.TryParse(candidato, NumberStyles.Any, CultureInfo.InvariantCulture, out var d))
                    return d;
                return 0m;
            }

            // Caso 2: solo punto -> decidir miles vs decimal segun el grupo a la derecha.
            if (t.Contains('.'))
            {
                var idx = t.LastIndexOf('.');
                var despues = t.Length - idx - 1;

                // 1 o 2 decimales tras el punto: decimal legacy válido (p.ej. "2500.3", "1234.56").
                if (despues == 1 || despues == 2)
                {
                    if (decimal.TryParse(t, NumberStyles.Any, CultureInfo.InvariantCulture, out var dd))
                        return dd;
                    return 0m;
                }

                // 3 decimales: solo es separador de miles si el grupo entero a la izquierda tiene
                // una longitud válida para miles en es-AR (1, 3, 6, 9... dígitos). "123.456" o
                // "1.234" son miles; "1234.567" (4 enteros) NO, es un decimal de 3 dígitos -> inválido.
                bool esMiles = despues == 3 && (idx == 1 || idx % 3 == 0);
                if (esMiles && decimal.TryParse(t.Replace(".", ""), NumberStyles.Any, CultureInfo.InvariantCulture, out var dm))
                    return dm;

                // 3 decimales sin agrupación de miles, o >3 decimales: monto inválido -> rechazar.
                return 0m;
            }

            // Caso 3: solo dígitos.
            if (decimal.TryParse(t, NumberStyles.Any, CultureInfo.InvariantCulture, out var d0))
                return d0;
            return 0m;
        }
    }
}
