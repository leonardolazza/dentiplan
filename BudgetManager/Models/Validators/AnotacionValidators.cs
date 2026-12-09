using FluentValidation;
using BudgetManager.Models.DTOs;
using BudgetManager.Models.Entities;

namespace BudgetManager.Models.Validators
{
    public class CreateAnotacionDtoValidator : AbstractValidator<CreateAnotacionDto>
    {
        /// <summary>
        /// Largo máximo del texto de una anotación. Lo usa también la UI
        /// (<c>AnotacionesDetalleWindow</c>) como <c>MaxLength</c> del cuadro de texto,
        /// para que la validación y el control nunca queden desalineados.
        /// </summary>
        public const int MaxLargoTexto = 1000;

        public CreateAnotacionDtoValidator()
        {
            RuleFor(x => x.IdCliente)
                .GreaterThan(0).WithMessage("Debe seleccionar un cliente válido.");

            RuleFor(x => x.Texto)
                .NotEmpty().WithMessage("El contenido de la anotación es obligatorio.")
                .MaximumLength(MaxLargoTexto)
                .WithMessage($"La anotación no puede superar los {MaxLargoTexto} caracteres.");

            RuleFor(x => x.Tipo)
                .Must(TiposAnotacion.EsValido).WithMessage(MensajeTipoInvalido);
        }

        /// <summary>Mensaje para un tipo que no está en <see cref="TiposAnotacion.Todos"/>.</summary>
        public static readonly string MensajeTipoInvalido =
            "El tipo de nota debe ser uno de: " + string.Join(", ", TiposAnotacion.Todos) + ".";
    }

    public class UpdateAnotacionDtoValidator : AbstractValidator<UpdateAnotacionDto>
    {
        public UpdateAnotacionDtoValidator()
        {
            RuleFor(x => x.Id)
                .GreaterThan(0).WithMessage("Debe indicar una anotación válida.");

            RuleFor(x => x.Texto)
                .NotEmpty().WithMessage("El contenido de la anotación es obligatorio.")
                .MaximumLength(CreateAnotacionDtoValidator.MaxLargoTexto)
                .WithMessage($"La anotación no puede superar los {CreateAnotacionDtoValidator.MaxLargoTexto} caracteres.");

            RuleFor(x => x.Tipo)
                .Must(TiposAnotacion.EsValido).WithMessage(CreateAnotacionDtoValidator.MensajeTipoInvalido);
        }
    }
}
