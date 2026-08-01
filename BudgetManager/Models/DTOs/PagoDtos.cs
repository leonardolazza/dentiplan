using System;

namespace BudgetManager.Models.DTOs
{
    public class PagoDto
    {
        public int Id { get; set; }
        public int IdPresupuesto { get; set; }
        public decimal MontoPagado { get; set; }
        public DateTime FechaPago { get; set; } = DateTime.Now;
        public bool Activo { get; set; } = true;
    }

    public class CreatePagoDto
    {
        public int IdPresupuesto { get; set; }
        public decimal MontoPagado { get; set; }
        public DateTime FechaPago { get; set; } = DateTime.Now;
    }
}
