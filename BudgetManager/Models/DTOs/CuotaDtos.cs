using System;

namespace BudgetManager.Models.DTOs
{
    public class CuotaDto
    {
        public int Id { get; set; }
        public int IdPresupuesto { get; set; }
        public string Concepto { get; set; } = string.Empty;
        public DateTime? FechaLimite { get; set; }
        public decimal Monto { get; set; }
        public string Modalidad { get; set; } = string.Empty;
        public bool Activo { get; set; } = true;
    }

    public class CreateCuotaDto
    {
        public int IdPresupuesto { get; set; }
        public string Concepto { get; set; } = string.Empty;
        public DateTime? FechaLimite { get; set; }
        public decimal Monto { get; set; }
        public string Modalidad { get; set; } = "Efectivo";
    }
}
