using FluentValidation;
using BudgetManager.Models.DTOs;

namespace BudgetManager.Models.Validators
{
    public class CreatePagoDtoValidator : AbstractValidator<CreatePagoDto>
    {
        public CreatePagoDtoValidator()
        {
            RuleFor(x => x.IdPresupuesto)
                .GreaterThan(0).WithMessage("Debe seleccionar un presupuesto válido.");

            RuleFor(x => x.MontoPagado)
                .GreaterThan(0).WithMessage("El monto a pagar debe ser mayor a cero.");
        }
    }
}
