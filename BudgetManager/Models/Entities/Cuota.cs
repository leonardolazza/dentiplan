using System;

namespace BudgetManager.Models.Entities
{
    public class Cuota
    {
        public int Id { get; set; }
        public int IdPresupuesto { get; set; }
        public string Concepto { get; set; } = string.Empty;
        public DateTime? FechaLimite { get; set; }
        public decimal Monto { get; set; }
        public string Modalidad { get; set; } = string.Empty;
        public bool Activo { get; set; } = true;

        public Presupuesto? Presupuesto { get; set; }
    }
}
