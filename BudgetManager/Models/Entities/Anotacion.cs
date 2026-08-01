using System;

namespace BudgetManager.Models.Entities
{
    public class Anotacion
    {
        public int Id { get; set; }
        public int IdCliente { get; set; }
        public string Texto { get; set; } = string.Empty;
        public DateTime FechaRegistro { get; set; } = DateTime.Now;
        public bool Activo { get; set; } = true;

        public Cliente? Cliente { get; set; }
    }
}
