using System;

namespace BudgetManager.Models.DTOs
{
    public class PagoDto
    {
        public int Id { get; set; }
        public int IdPresupuesto { get; set; }
        public decimal MontoPagado { get; set; }
        public DateTime FechaPago { get; set; } = DateTime.Now;
        public string Modalidad { get; set; } = "Efectivo";
        public bool Activo { get; set; } = true;
    }

    public class CreatePagoDto
    {
        public int IdPresupuesto { get; set; }
        public decimal MontoPagado { get; set; }
        public DateTime FechaPago { get; set; } = DateTime.Now;
        public string Modalidad { get; set; } = "Efectivo";
    }

    /// <summary>
    /// Fila de ingreso para el reporte mensual: un pago realizado, con el paciente
    /// y el tratamiento del presupuesto al que pertenece.
    /// </summary>
    public class ReporteIngresoDto
    {
        public int Id { get; set; }
        public int IdPresupuesto { get; set; }
        public DateTime FechaPago { get; set; }
        public string NombreCliente { get; set; } = string.Empty;
        public string Tratamiento { get; set; } = string.Empty;
        public string Modalidad { get; set; } = "Efectivo";
        public decimal MontoPagado { get; set; }
    }

    /// <summary>
    /// Total de ingresos correspondiente a un mes/ano, para graficos de tendencia.
    /// </summary>
    public class IngresoMensualDto
    {
        public int Anio { get; set; }
        public int Mes { get; set; }
        public decimal Total { get; set; }
    }
}
