using System.Collections.Generic;

namespace BudgetManager.Models.DTOs
{
    public class PresupuestoDto
    {
        public int Id { get; set; }
        public int IdCliente { get; set; }
        public string Descripcion { get; set; } = string.Empty;
        public decimal MontoTotal { get; set; }
        public int MesAviso { get; set; }
        public string? Tratamiento { get; set; }
        public string? Estado { get; set; }
        public string? Doctor { get; set; }
        public int ValidezDias { get; set; } = 15;
        public bool Activo { get; set; } = true;
    }

    public class PresupuestoDetalleDto
    {
        public int Id { get; set; }
        public int IdCliente { get; set; }
        public string? Dni { get; set; }
        public string Cliente { get; set; } = string.Empty;
        public string Contacto { get; set; } = string.Empty;
        public string Descripcion { get; set; } = string.Empty;
        public decimal MontoTotal { get; set; }
        public decimal TotalPagado { get; set; }
        public decimal SaldoRestante => MontoTotal - TotalPagado;
        public int MesAviso { get; set; }
    }

    public class CreatePresupuestoDto
    {
        public int IdCliente { get; set; }
        public string Descripcion { get; set; } = string.Empty;
        public decimal MontoTotal { get; set; }
        public int MesAviso { get; set; }
        public string? Tratamiento { get; set; }
        public string? Estado { get; set; }
        public string? Doctor { get; set; }
        public int ValidezDias { get; set; } = 15;
    }

    public class UpdatePresupuestoDto
    {
        public int Id { get; set; }
        public int IdCliente { get; set; }
        public string? NuevoDni { get; set; }
        public string Descripcion { get; set; } = string.Empty;
        public decimal MontoTotal { get; set; }
        public int MesAviso { get; set; }
        public string? Tratamiento { get; set; }
        public string? Estado { get; set; }
        public string? Doctor { get; set; }
        public int ValidezDias { get; set; } = 15;
        public List<CreateCuotaDto> Cuotas { get; set; } = new List<CreateCuotaDto>();
    }

    public class CreatePresupuestoUnificadoDto
    {
        public CreateClienteDto Cliente { get; set; } = new CreateClienteDto();
        public CreatePresupuestoDto Presupuesto { get; set; } = new CreatePresupuestoDto();
        public List<CreateCuotaDto> Cuotas { get; set; } = new List<CreateCuotaDto>();
    }
}
