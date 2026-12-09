using FluentValidation;
using BudgetManager.Helpers;
using BudgetManager.Models.DTOs;

namespace BudgetManager.Models.Validators
{
    public class CreateClienteDtoValidator : AbstractValidator<CreateClienteDto>
    {
        public CreateClienteDtoValidator()
        {
            RuleFor(x => x.Nombre)
                .NotEmpty().WithMessage("El nombre del cliente es obligatorio.")
                .MaximumLength(200).WithMessage("El nombre del cliente no puede exceder los 200 caracteres.");

            RuleFor(x => x.Contacto)
                .NotEmpty().WithMessage("El contacto del cliente es obligatorio.")
                .MaximumLength(200).WithMessage("El contacto del cliente no puede exceder los 200 caracteres.");

            RuleFor(x => x.Dni)
                .NotEmpty().WithMessage("El DNI del cliente es obligatorio.")
                .Matches(DniHelper.PatronDni).WithMessage(DniHelper.MensajeDniInvalido);
        }
    }

    public class UpdateClienteDniDtoValidator : AbstractValidator<UpdateClienteDniDto>
    {
        public UpdateClienteDniDtoValidator()
        {
            RuleFor(x => x.IdCliente)
                .GreaterThan(0).WithMessage("Debe especificar un ID de cliente válido.");

            RuleFor(x => x.NuevoDni)
                .NotEmpty().WithMessage("El DNI no puede estar vacío.")
                .Matches(DniHelper.PatronDni).WithMessage(DniHelper.MensajeDniInvalido);
        }
    }
}
