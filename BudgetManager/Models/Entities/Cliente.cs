using System.Collections.Generic;

namespace BudgetManager.Models.Entities
{
    public class Cliente
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public string Contacto { get; set; } = string.Empty;
        public string? Dni { get; set; }
        public bool Activo { get; set; } = true;

        public ICollection<Presupuesto> Presupuestos { get; set; } = new List<Presupuesto>();
        public ICollection<Anotacion> Anotaciones { get; set; } = new List<Anotacion>();
    }
}
