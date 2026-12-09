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

    /// <summary>
    /// Fecha y monto de una cuota del plan, sin el resto de los datos: lo que necesita el
    /// encabezado para saber qué está atrasado o vence esta semana.
    /// </summary>
    public class CuotaResumenDto
    {
        public DateTime? FechaLimite { get; set; }
        public decimal Monto { get; set; }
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
