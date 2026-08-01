using FluentValidation;
using BudgetManager.Models.DTOs;

namespace BudgetManager.Models.Validators
{
    public class CreatePresupuestoDtoValidator : AbstractValidator<CreatePresupuestoDto>
    {
        public CreatePresupuestoDtoValidator()
        {
            RuleFor(x => x.Descripcion)
                .NotEmpty().WithMessage("La descripción del presupuesto es obligatoria.");

            RuleFor(x => x.MontoTotal)
                .GreaterThan(0).WithMessage("El monto total del presupuesto debe ser mayor a cero.");

            RuleFor(x => x.MesAviso)
                .InclusiveBetween(1, 12).WithMessage("El mes de aviso debe estar entre 1 y 12.");

            RuleFor(x => x.ValidezDias)
                .GreaterThan(0).WithMessage("La validez en días debe ser mayor a cero.");
        }
    }

    public class UpdatePresupuestoDtoValidator : AbstractValidator<UpdatePresupuestoDto>
    {
        public UpdatePresupuestoDtoValidator()
        {
            RuleFor(x => x.Id)
                .GreaterThan(0).WithMessage("Debe indicar un presupuesto válido para actualizar.");

            RuleFor(x => x.Descripcion)
                .NotEmpty().WithMessage("La descripción del presupuesto es obligatoria.");

            RuleFor(x => x.MontoTotal)
                .GreaterThan(0).WithMessage("El monto total debe ser mayor a cero.");

            RuleFor(x => x.MesAviso)
                .InclusiveBetween(1, 12).WithMessage("El mes de aviso debe estar entre 1 y 12.");

            RuleFor(x => x.ValidezDias)
                .GreaterThan(0).WithMessage("La validez en días debe ser mayor a cero.");
        }
    }

    public class CreatePresupuestoUnificadoDtoValidator : AbstractValidator<CreatePresupuestoUnificadoDto>
    {
        public CreatePresupuestoUnificadoDtoValidator()
        {
            RuleFor(x => x.Cliente)
                .NotNull().WithMessage("Los datos del cliente son requeridos.")
                .SetValidator(new CreateClienteDtoValidator());

            RuleFor(x => x.Presupuesto)
                .NotNull().WithMessage("Los datos del presupuesto son requeridos.")
                .SetValidator(new CreatePresupuestoDtoValidator());
        }
    }
}
