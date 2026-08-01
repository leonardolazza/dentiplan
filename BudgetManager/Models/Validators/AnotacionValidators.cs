using FluentValidation;
using BudgetManager.Models.DTOs;

namespace BudgetManager.Models.Validators
{
    public class CreateAnotacionDtoValidator : AbstractValidator<CreateAnotacionDto>
    {
        public CreateAnotacionDtoValidator()
        {
            RuleFor(x => x.IdCliente)
                .GreaterThan(0).WithMessage("Debe seleccionar un cliente válido.");

            RuleFor(x => x.Texto)
                .NotEmpty().WithMessage("El contenido de la anotación es obligatorio.");
        }
    }
}
