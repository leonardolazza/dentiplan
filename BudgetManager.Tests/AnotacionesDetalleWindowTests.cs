using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BudgetManager.Models.DTOs;
using BudgetManager.Models.Validators;
using FluentAssertions;
using Xunit;

namespace BudgetManager.Tests
{
    /// <summary>
    /// Cubre AnotacionesDetalleWindow sin instanciar WPF (el pack URI del Icon no resuelve
    /// fuera del ejecutable real): se lee el .xaml como archivo y se prueba la lógica pura
    /// del code-behind. El contrato del controller real se cubre en AnotacionControllerTests.
    /// </summary>
    public class AnotacionesDetalleWindowTests
    {
        private static string Xaml
        {
            get
            {
                // El test corre desde BudgetManager.Tests/bin/Debug/net9.0-windows: subimos
                // cuatro niveles hasta la raíz del repo y leemos el .xaml del proyecto.
                var raiz = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
                return File.ReadAllText(Path.Combine(raiz, "BudgetManager", "AnotacionesDetalleWindow.xaml"));
            }
        }

        // ---- ArmarMensajeError ----

        [Fact]
        public void ArmarMensajeError_resultado_nulo_da_mensaje_por_defecto()
        {
            AnotacionesDetalleWindow.ArmarMensajeError(null)
                .Should().Be("No se pudo agregar la anotación.");
        }

        [Fact]
        public void ArmarMensajeError_sin_errores_devuelve_solo_el_mensaje()
        {
            var res = OperationResult<int>.Fail("El cliente ID 3 no existe o está inactivo.");
            AnotacionesDetalleWindow.ArmarMensajeError(res)
                .Should().Be("El cliente ID 3 no existe o está inactivo.");
        }

        [Fact]
        public void ArmarMensajeError_con_errores_los_lista_con_vinetas_debajo_del_mensaje()
        {
            var res = OperationResult<int>.Fail("Validación fallida al agregar anotación.",
                new List<string> { "Error A", "Error B" });

            AnotacionesDetalleWindow.ArmarMensajeError(res)
                .Should().Be("Validación fallida al agregar anotación.\n• Error A\n• Error B");
        }

        [Fact]
        public void ArmarMensajeError_mensaje_vacio_con_errores_no_deja_linea_en_blanco()
        {
            var res = OperationResult<int>.Fail("", new List<string> { "Error A" });

            AnotacionesDetalleWindow.ArmarMensajeError(res)
                .Should().Be("No se pudo agregar la anotación.\n• Error A");
        }

        // ---- XAML ----

        [Fact]
        public void El_cuadro_de_texto_crece_y_no_tiene_alto_fijo()
        {
            var xaml = Xaml;
            xaml.Should().Contain("x:Name=\"txtNuevaAnotacion\"");
            xaml.Should().Contain("MinHeight=\"34\"");
            xaml.Should().Contain("MaxHeight=\"90\"");
            xaml.Should().Contain("VerticalScrollBarVisibility=\"Auto\"");
        }

        [Fact]
        public void Enter_agrega_y_Esc_cierra()
        {
            var xaml = Xaml;
            xaml.Should().Contain("IsDefault=\"True\"", "Enter en el cuadro de texto debe agregar la nota");
            xaml.Should().Contain("IsCancel=\"True\"", "Esc debe cerrar la ventana");
        }

        [Fact]
        public void El_boton_agregar_usa_el_icono_de_agregar()
        {
            Xaml.Should().Contain("&#xE710;", "E710 es el glifo 'Add' de Segoe MDL2 Assets");
        }

        // ---- Code-behind ----

        [Fact]
        public void Tiene_guarda_contra_doble_guardado()
        {
            typeof(AnotacionesDetalleWindow)
                .GetField("_guardando", BindingFlags.NonPublic | BindingFlags.Instance)
                .Should().NotBeNull("el botón Agregar no debe poder guardar la misma nota dos veces");
        }

        // ---- Validador (el límite lo comparte la UI) ----

        [Fact]
        public void Validador_acepta_texto_en_el_limite()
        {
            var dto = new CreateAnotacionDto
            {
                IdCliente = 1,
                Texto = new string('a', CreateAnotacionDtoValidator.MaxLargoTexto)
            };
            new CreateAnotacionDtoValidator().Validate(dto).IsValid.Should().BeTrue();
        }

        [Fact]
        public void Validador_rechaza_texto_mas_largo_que_el_limite()
        {
            var dto = new CreateAnotacionDto
            {
                IdCliente = 1,
                Texto = new string('a', CreateAnotacionDtoValidator.MaxLargoTexto + 1)
            };
            var r = new CreateAnotacionDtoValidator().Validate(dto);
            r.IsValid.Should().BeFalse();
            r.Errors.Should().ContainSingle()
                .Which.ErrorMessage.Should().Contain(CreateAnotacionDtoValidator.MaxLargoTexto.ToString());
        }
    }
}
