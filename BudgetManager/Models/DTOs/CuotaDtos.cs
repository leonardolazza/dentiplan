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

    /// <summary>
    /// Cuota cuya fecha limite esta proxima a vencer (o vencida), con el paciente
    /// y presupuesto al que pertenece, para la ventana de recordatorios.
    /// </summary>
    public class CuotaPorVencerDto
    {
        public int Id { get; set; }
        public int IdPresupuesto { get; set; }
        public int IdCliente { get; set; }
        public string NombreCliente { get; set; } = string.Empty;
        public string Concepto { get; set; } = string.Empty;
        public DateTime? FechaLimite { get; set; }
        public decimal Monto { get; set; }
        public string? Modalidad { get; set; }
        /// <summary>Estado calculado en la vista: "Vencida" o "Por vencer". No se persiste.</summary>
        public string? Estado { get; set; }
    }
}
