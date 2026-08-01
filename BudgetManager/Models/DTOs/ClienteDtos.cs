namespace BudgetManager.Models.DTOs
{
    public class ClienteDto
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public string Contacto { get; set; } = string.Empty;
        public string? Dni { get; set; }
        public bool Activo { get; set; } = true;
    }

    public class CreateClienteDto
    {
        public string Nombre { get; set; } = string.Empty;
        public string Contacto { get; set; } = string.Empty;
        public string? Dni { get; set; }
    }

    public class UpdateClienteDniDto
    {
        public int IdCliente { get; set; }
        public string NuevoDni { get; set; } = string.Empty;
    }
}
