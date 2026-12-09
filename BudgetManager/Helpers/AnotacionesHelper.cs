using System.Collections.Generic;
using System.Linq;
using BudgetManager.Models.DTOs;
using BudgetManager.Models.Entities;

namespace BudgetManager.Helpers
{
    /// <summary>
    /// Textos de anotaciones compartidos por la ventana de detalle, el panel de edición y el PDF.
    /// </summary>
    public static class AnotacionesHelper
    {
        /// <summary>Línea de la lista compacta del panel: "[08/12/2026 03:41] ⚕ Alérgico a la penicilina".</summary>
        public static string LineaListado(AnotacionDto nota) =>
            $"[{nota.FechaRegistro:dd/MM/yyyy HH:mm}] {TiposAnotacion.Icono(nota.Tipo)} {nota.TextoVisual}";

        /// <summary>
        /// Texto para el PDF (sin emojis, que la fuente del PDF no dibuja):
        /// "[Clínica] Alérgico a la penicilina".
        /// </summary>
        public static string TextoParaPdf(AnotacionDto nota)
        {
            string prefijo = TiposAnotacion.Normalizar(nota.Tipo) != TiposAnotacion.General ? $"[{TiposAnotacion.Normalizar(nota.Tipo)}] " : "";
            return prefijo + (nota.Texto ?? "");
        }

        /// <summary>Vista previa corta de una nota para confirmaciones.</summary>
        public static string Resumen(string? texto, int max = 120)
        {
            var t = (texto ?? "").Trim();
            return t.Length <= max ? t : t.Substring(0, max) + "…";
        }
    }
}
