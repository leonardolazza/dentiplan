using System;
using System.Collections.Generic;

namespace BudgetManager.Models.Entities
{
    public class Presupuesto
    {
        public int Id { get; set; }
        public int IdCliente { get; set; }
        public string Descripcion { get; set; } = string.Empty;
        public decimal MontoTotal { get; set; }
        public int MesAviso { get; set; }
        public string? Tratamiento { get; set; }
        public string? Estado { get; set; }
        public string? Doctor { get; set; }
        public int? ValidezDias { get; set; } = 15;
        public DateTime FechaCreacion { get; set; } = DateTime.Today;
        public bool Activo { get; set; } = true;

        public Cliente? Cliente { get; set; }
        public ICollection<Cuota> Cuotas { get; set; } = new List<Cuota>();
        public ICollection<Pago> Pagos { get; set; } = new List<Pago>();
    }
}
