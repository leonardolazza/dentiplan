using FluentValidation;
using BudgetManager.Models.DTOs;

namespace BudgetManager.Models.Validators
{
    public class CreateCuotaDtoValidator : AbstractValidator<CreateCuotaDto>
    {
        public CreateCuotaDtoValidator()
        {
            RuleFor(x => x.Concepto)
                .NotEmpty().WithMessage("El concepto de la cuota es obligatorio.");

            RuleFor(x => x.Monto)
                .GreaterThanOrEqualTo(0).WithMessage("El monto de la cuota no puede ser negativo.");

            RuleFor(x => x.Modalidad)
                .NotEmpty().WithMessage("La modalidad de pago es obligatoria.");
        }
    }
}
