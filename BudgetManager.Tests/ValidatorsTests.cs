using System.Collections.Generic;
using BudgetManager.Models.DTOs;
using BudgetManager.Models.Validators;
using FluentAssertions;
using FluentValidation;
using Xunit;

namespace BudgetManager.Tests
{
    /// <summary>
    /// Cubre las reglas de negocio de los FluentValidators (puras, sin BD).
    /// Hacian falta: ningun validador tenia test (0% de cobertura).
    /// </summary>
    public class ValidatorsTests
    {
        private static (bool valido, List<string> errores) Validar<T>(IValidator<T> v, T dto)
        {
            var r = v.Validate(dto);
            var errs = new List<string>();
            foreach (var e in r.Errors) errs.Add(e.ErrorMessage);
            return (r.IsValid, errs);
        }

        // ---- CreateClienteDtoValidator ----
        [Fact]
        public void CreateCliente_valido_pasa()
        {
            var (ok, _) = Validar(new CreateClienteDtoValidator(),
                new CreateClienteDto { Nombre = "Ana", Contacto = "11-2222", Dni = "30111222" });
            ok.Should().BeTrue();
        }

        [Theory]
        [InlineData("", "c", "1")]            // nombre vacio
        [InlineData("Ana", "", "1")]          // contacto vacio
        [InlineData("Ana", "c", "")]          // dni vacio
        [InlineData("Ana", "c", "123456789012345678901234567890123456789012345678901")] // dni >50
        [InlineData("Ana", "c", "12abc")]     // dni con letras
        [InlineData("Ana", "c", "123")]       // dni demasiado corto
        [InlineData("Ana", "c", "123456789")] // dni demasiado largo
        public void CreateCliente_invalido_falla(string nombre, string contacto, string dni)
        {
            var (ok, errs) = Validar(new CreateClienteDtoValidator(),
                new CreateClienteDto { Nombre = nombre, Contacto = contacto, Dni = dni });
            ok.Should().BeFalse();
            errs.Should().NotBeEmpty();
        }

        // ---- UpdateClienteDniDtoValidator ----
        [Fact]
        public void UpdateClienteDni_valido_pasa()
        {
            var (ok, _) = Validar(new UpdateClienteDniDtoValidator(),
                new UpdateClienteDniDto { IdCliente = 1, NuevoDni = "30111223" });
            ok.Should().BeTrue();
        }

        [Theory]
        [InlineData(0, "9")]   // id invalido
        [InlineData(1, "")]    // dni vacio
        [InlineData(1, "12abc")] // dni con letras
        public void UpdateClienteDni_invalido_falla(int id, string dni)
        {
            var (ok, errs) = Validar(new UpdateClienteDniDtoValidator(),
                new UpdateClienteDniDto { IdCliente = id, NuevoDni = dni });
            ok.Should().BeFalse();
            errs.Should().NotBeEmpty();
        }

        // ---- CreatePresupuestoDtoValidator ----
        [Fact]
        public void CreatePresupuesto_valido_pasa()
        {
            var (ok, _) = Validar(new CreatePresupuestoDtoValidator(),
                new CreatePresupuestoDto { Descripcion = "Corona", MontoTotal = 1000m, MesAviso = 6, ValidezDias = 15 });
            ok.Should().BeTrue();
        }

        [Theory]
        [InlineData("", 1000, 6, 15)]     // descripcion vacia
        [InlineData("x", 0, 6, 15)]       // monto <=0
        [InlineData("x", 1000, 0, 15)]    // mes fuera de rango
        [InlineData("x", 1000, 13, 15)]   // mes fuera de rango
        [InlineData("x", 1000, 6, 0)]     // validez <=0
        public void CreatePresupuesto_invalido_falla(string desc, decimal monto, int mes, int validez)
        {
            var (ok, errs) = Validar(new CreatePresupuestoDtoValidator(),
                new CreatePresupuestoDto { Descripcion = desc, MontoTotal = monto, MesAviso = mes, ValidezDias = validez });
            ok.Should().BeFalse();
            errs.Should().NotBeEmpty();
        }

        // ---- UpdatePresupuestoDtoValidator ----
        [Fact]
        public void UpdatePresupuesto_valido_pasa()
        {
            var (ok, _) = Validar(new UpdatePresupuestoDtoValidator(),
                new UpdatePresupuestoDto { Id = 1, Descripcion = "Bridge", MontoTotal = 500m, MesAviso = 3, ValidezDias = 30 });
            ok.Should().BeTrue();
        }

        [Fact]
        public void UpdatePresupuesto_id_cero_falla()
        {
            var (ok, errs) = Validar(new UpdatePresupuestoDtoValidator(),
                new UpdatePresupuestoDto { Id = 0, Descripcion = "Bridge", MontoTotal = 500m, MesAviso = 3, ValidezDias = 30 });
            ok.Should().BeFalse();
            errs.Should().Contain(e => e.Contains("presupuesto válido"));
        }

        [Theory]
        [InlineData("", "112233", "30111222")]   // NuevoNombre vacío cuando fue modificado (no null)
        [InlineData("Ana", "", "30111222")]      // NuevoContacto vacío cuando fue modificado (no null)
        [InlineData("Ana", "112233", "")]        // NuevoDni vacío cuando fue modificado (no null)
        public void UpdatePresupuesto_datos_cliente_vacios_cuando_se_modifican_falla(string? nuevoNombre, string? nuevoContacto, string? nuevoDni)
        {
            var (ok, errs) = Validar(new UpdatePresupuestoDtoValidator(),
                new UpdatePresupuestoDto
                {
                    Id = 1,
                    Descripcion = "Bridge",
                    MontoTotal = 500m,
                    MesAviso = 3,
                    ValidezDias = 30,
                    NuevoNombre = nuevoNombre,
                    NuevoContacto = nuevoContacto,
                    NuevoDni = nuevoDni
                });
            ok.Should().BeFalse();
            errs.Should().NotBeEmpty();
        }

        // ---- CreatePresupuestoUnificadoDtoValidator (valida cliente + presupuesto anidados) ----
        [Fact]
        public void CreateUnificado_valido_pasa()
        {
            var dto = new CreatePresupuestoUnificadoDto
            {
                Cliente = new CreateClienteDto { Nombre = "Ana", Contacto = "11", Dni = "30111222" },
                Presupuesto = new CreatePresupuestoDto { Descripcion = "Corona", MontoTotal = 1000m, MesAviso = 6, ValidezDias = 15 }
            };
            var (ok, _) = Validar(new CreatePresupuestoUnificadoDtoValidator(), dto);
            ok.Should().BeTrue();
        }

        [Fact]
        public void CreateUnificado_cliente_invalido_falla()
        {
            var dto = new CreatePresupuestoUnificadoDto
            {
                Cliente = new CreateClienteDto { Nombre = "", Contacto = "11", Dni = "123" }, // nombre vacio
                Presupuesto = new CreatePresupuestoDto { Descripcion = "Corona", MontoTotal = 1000m, MesAviso = 6, ValidezDias = 15 }
            };
            var (ok, errs) = Validar(new CreatePresupuestoUnificadoDtoValidator(), dto);
            ok.Should().BeFalse();
            errs.Should().NotBeEmpty();
        }

        [Fact]
        public void CreateUnificado_presupuesto_monto_cero_falla()
        {
            var dto = new CreatePresupuestoUnificadoDto
            {
                Cliente = new CreateClienteDto { Nombre = "Ana", Contacto = "11", Dni = "123" },
                Presupuesto = new CreatePresupuestoDto { Descripcion = "Corona", MontoTotal = 0, MesAviso = 6, ValidezDias = 15 }
            };
            var (ok, errs) = Validar(new CreatePresupuestoUnificadoDtoValidator(), dto);
            ok.Should().BeFalse();
            errs.Should().NotBeEmpty();
        }

        [Fact]
        public void CreateUnificado_nulos_falla()
        {
            var (ok, errs) = Validar(new CreatePresupuestoUnificadoDtoValidator(), new CreatePresupuestoUnificadoDto());
            ok.Should().BeFalse();
            errs.Should().Contain(e => e.Contains("cliente") || e.Contains("presupuesto"));
        }

        // ---- CreatePagoDtoValidator ----
        [Fact]
        public void CreatePago_valido_pasa()
        {
            var (ok, _) = Validar(new CreatePagoDtoValidator(),
                new CreatePagoDto { IdPresupuesto = 1, MontoPagado = 100m });
            ok.Should().BeTrue();
        }

        [Theory]
        [InlineData(0, 100)]   // presupuesto invalido
        [InlineData(1, 0)]     // monto <=0
        public void CreatePago_invalido_falla(int idP, decimal monto)
        {
            var (ok, errs) = Validar(new CreatePagoDtoValidator(),
                new CreatePagoDto { IdPresupuesto = idP, MontoPagado = monto });
            ok.Should().BeFalse();
            errs.Should().NotBeEmpty();
        }

        // ---- CreateAnotacionDtoValidator ----
        [Fact]
        public void CreateAnotacion_valido_pasa()
        {
            var (ok, _) = Validar(new CreateAnotacionDtoValidator(),
                new CreateAnotacionDto { IdCliente = 1, Texto = "llamar" });
            ok.Should().BeTrue();
        }

        [Theory]
        [InlineData(0, "x")]   // id invalido
        [InlineData(1, "")]    // texto vacio
        public void CreateAnotacion_invalido_falla(int id, string texto)
        {
            var (ok, errs) = Validar(new CreateAnotacionDtoValidator(),
                new CreateAnotacionDto { IdCliente = id, Texto = texto });
            ok.Should().BeFalse();
            errs.Should().NotBeEmpty();
        }

        // ---- CreateCuotaDtoValidator ----
        [Fact]
        public void CreateCuota_valido_pasa()
        {
            var (ok, _) = Validar(new CreateCuotaDtoValidator(),
                new CreateCuotaDto { Concepto = "Sena", Monto = 100m, Modalidad = "Efectivo" });
            ok.Should().BeTrue();
        }

        [Theory]
        [InlineData("", 10, "Efectivo")]        // concepto vacio
        [InlineData("Sena", -5, "Efectivo")]    // monto negativo
        [InlineData("Sena", 10, "")]           // modalidad vacia
        public void CreateCuota_invalido_falla(string concepto, decimal monto, string modalidad)
        {
            var (ok, errs) = Validar(new CreateCuotaDtoValidator(),
                new CreateCuotaDto { Concepto = concepto, Monto = monto, Modalidad = modalidad });
            ok.Should().BeFalse();
            errs.Should().NotBeEmpty();
        }
    }
}
