using System;

namespace BudgetManager.Models.Entities
{
    public class Pago
    {
        public int Id { get; set; }
        public int IdPresupuesto { get; set; }
        public decimal MontoPagado { get; set; }
        public DateTime FechaPago { get; set; } = DateTime.Now;
        public string Modalidad { get; set; } = "Efectivo";
        public bool Activo { get; set; } = true;

        public Presupuesto? Presupuesto { get; set; }
    }
}
