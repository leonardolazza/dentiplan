using System;
using System.Collections.Generic;
using System.Linq;

namespace BudgetManager.Models.Entities
{
    /// <summary>
    /// Tipos de anotación. Se guardan como texto en la columna "tipo" para que una base vieja
    /// o un backup siga siendo legible sin tablas extra.
    /// </summary>
    public static class TiposAnotacion
    {
        public const string General = "General";
        public const string Clinica = "Clínica";
        public const string Pago = "Pago";
        public const string Turno = "Turno";
        public const string Administrativa = "Administrativa";

        /// <summary>Todos los tipos válidos, en el orden en que se muestran en la UI.</summary>
        public static readonly IReadOnlyList<string> Todos = new[] { General, Clinica, Pago, Turno, Administrativa };

        /// <summary>Indica si el texto es uno de los tipos válidos (sin distinguir mayúsculas).</summary>
        public static bool EsValido(string? tipo) =>
            tipo != null && Todos.Any(t => string.Equals(t, tipo, StringComparison.OrdinalIgnoreCase));

        /// <summary>Devuelve el tipo con su escritura oficial, o General si no se reconoce.</summary>
        public static string Normalizar(string? tipo) =>
            Todos.FirstOrDefault(t => string.Equals(t, tipo?.Trim(), StringComparison.OrdinalIgnoreCase)) ?? General;

        /// <summary>
        /// Ícono que acompaña al tipo en las listas. Solo símbolos que WPF dibuja con las fuentes
        /// de Windows (el estetoscopio 🩺 sale como un cuadrado vacío, por eso Clínica usa ⚕).
        /// </summary>
        public static string Icono(string? tipo) => Normalizar(tipo) switch
        {
            Clinica => "⚕",
            Pago => "💲",
            Turno => "📅",
            Administrativa => "📁",
            _ => "📝"
        };
    }
}
