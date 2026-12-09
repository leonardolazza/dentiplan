using System.Text.RegularExpressions;

namespace BudgetManager.Helpers
{
    /// <summary>
    /// Reglas del DNI argentino en un solo lugar: lo usan la UI (para normalizar lo que se
    /// escribe) y los validadores (para rechazar lo que no es un DNI).
    /// </summary>
    public static class DniHelper
    {
        /// <summary>Patrón de un DNI válido: solo números, de 7 u 8 dígitos.</summary>
        public const string PatronDni = @"^\d{7,8}$";

        /// <summary>Mensaje único para cualquier DNI que no cumpla <see cref="PatronDni"/>.</summary>
        public const string MensajeDniInvalido = "El DNI debe tener 7 u 8 números, sin letras.";

        private static readonly Regex _regexDni = new(PatronDni, RegexOptions.Compiled);

        /// <summary>
        /// Quita puntos, espacios y guiones para que "30.111.222" y "30 111 222" se guarden
        /// igual que "30111222". No corrige letras: eso lo rechaza la validación.
        /// </summary>
        public static string Normalizar(string? dni)
        {
            if (string.IsNullOrWhiteSpace(dni)) return string.Empty;
            return dni.Trim().Replace(".", "").Replace(" ", "").Replace("-", "");
        }

        /// <summary>Indica si el DNI (ya normalizado) es válido.</summary>
        public static bool EsValido(string? dni) => dni != null && _regexDni.IsMatch(dni);
    }
}
