using System;
using BudgetManager.Models.Entities;

namespace BudgetManager.Models.DTOs
{
    public class AnotacionDto
    {
        public int Id { get; set; }
        public int IdCliente { get; set; }
        public string Texto { get; set; } = string.Empty;
        public DateTime FechaRegistro { get; set; } = DateTime.Now;
        public bool Activo { get; set; } = true;
        public string Tipo { get; set; } = TiposAnotacion.General;
        public DateTime? FechaModificacion { get; set; }

        /// <summary>Tipo con su ícono, para listas: "🩺 Clínica".</summary>
        public string TipoVisual => $"{TiposAnotacion.Icono(Tipo)} {TiposAnotacion.Normalizar(Tipo)}";

        /// <summary>Texto para listas, con la marca de edición si se editó.</summary>
        public string TextoVisual =>
            Texto +
            (FechaModificacion.HasValue ? $"  (editada {FechaModificacion.Value:dd/MM/yyyy HH:mm})" : "");
    }

    public class CreateAnotacionDto
    {
        public int IdCliente { get; set; }
        public string Texto { get; set; } = string.Empty;
        public DateTime FechaRegistro { get; set; } = DateTime.Now;
        public string Tipo { get; set; } = TiposAnotacion.General;
    }

    /// <summary>Edición de una nota existente: texto y tipo.</summary>
    public class UpdateAnotacionDto
    {
        public int Id { get; set; }
        public string Texto { get; set; } = string.Empty;
        public string Tipo { get; set; } = TiposAnotacion.General;
    }
}
