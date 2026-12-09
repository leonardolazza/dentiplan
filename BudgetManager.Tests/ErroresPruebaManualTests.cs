using System;
using System.IO;
using System.Threading.Tasks;
using BudgetManager.Coordinadores;
using BudgetManager.Helpers;
using BudgetManager.Models.DTOs;
using BudgetManager.Models.Validators;
using FluentAssertions;
using Xunit;

namespace BudgetManager.Tests
{
    /// <summary>
    /// Regresiones de los errores encontrados probando la app a mano (08/12/2026):
    /// pago mayor al saldo sin aviso, año del reporte, formato de montos, DNI con letras,
    /// notas sin refrescar, datos pegados al cambiar el DNI y vencimientos cada 30 días.
    /// </summary>
    public class ErroresPruebaManualTests
    {
        private static string Raiz =>
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));

        private static string LeerFuente(params string[] partes) =>
            File.ReadAllText(Path.Combine(Raiz, Path.Combine(partes)));

        // ---------- 1. Pago mayor al saldo ----------

        [Fact]
        public void AvisoPago_no_hace_falta_si_el_pago_no_supera_el_saldo()
        {
            EditorCoordinator.ArmarAvisoPagoMayorAlSaldo(100m, 250m).Should().BeNull();
            EditorCoordinator.ArmarAvisoPagoMayorAlSaldo(250m, 250m).Should().BeNull();
        }

        [Fact]
        public void AvisoPago_informa_el_excedente_como_saldo_a_favor()
        {
            var aviso = EditorCoordinator.ArmarAvisoPagoMayorAlSaldo(999999m, 182566.80m);

            aviso.Should().NotBeNull();
            aviso.Should().Contain("817.432,20", "el excedente se muestra en formato es-AR");
            aviso.Should().Contain("saldo a favor");
        }

        [Fact]
        public async Task RegistrarPago_mayor_al_saldo_y_el_usuario_cancela_no_registra()
        {
            var pCtl = new StubPresupuestoController { Saldo = 100m };
            var pgCtl = new StubPagoController();
            var view = new StubEditorView { EdicionMontoPagoDevuelto = 500m, ConfirmarImpl = (_, _, _) => false };
            var coord = new EditorCoordinator(pCtl, new StubClienteController(), pgCtl,
                new StubAnotacionController(), view, new PresupuestoCoordinator(pCtl, new StubPresupuestoView()));

            await coord.RegistrarPagoAsync();

            pgCtl.RegistrarLlamado.Should().BeFalse("el usuario no confirmó el pago de más");
        }

        [Fact]
        public async Task RegistrarPago_mayor_al_saldo_y_el_usuario_confirma_registra()
        {
            var pCtl = new StubPresupuestoController { Saldo = 100m };
            var pgCtl = new StubPagoController();
            string? tituloPreguntado = null;
            var view = new StubEditorView
            {
                EdicionMontoPagoDevuelto = 500m,
                ConfirmarImpl = (_, titulo, _) => { tituloPreguntado = titulo; return true; }
            };
            var coord = new EditorCoordinator(pCtl, new StubClienteController(), pgCtl,
                new StubAnotacionController(), view, new PresupuestoCoordinator(pCtl, new StubPresupuestoView()));

            await coord.RegistrarPagoAsync();

            tituloPreguntado.Should().Be("Pago mayor al saldo");
            pgCtl.RegistrarLlamado.Should().BeTrue();
        }

        [Fact]
        public void Listado_muestra_saldo_a_favor_en_vez_de_un_numero_negativo()
        {
            new PresupuestoDetalleDto { MontoTotal = 1000m, TotalPagado = 1500m }.SaldoRestanteTexto
                .Should().Be("A favor $ 500,00");
            new PresupuestoDetalleDto { MontoTotal = 304278m, TotalPagado = 121711.20m }.SaldoRestanteTexto
                .Should().Be("$ 182.566,80");
        }

        // ---------- 2. Año del reporte ----------

        [Fact]
        public void Reporte_abre_en_el_anio_actual()
        {
            var (anios, indice) = ReportesIngresosWindow.AniosParaCombo(2026);

            anios.Should().Equal("2023", "2024", "2025", "2026", "2027");
            anios[indice].Should().Be("2026");
        }

        // ---------- 3. Formato de montos en los controles WPF ----------

        [Fact]
        public void Program_fija_el_idioma_es_AR_para_WPF_antes_de_crear_ventanas()
        {
            var program = LeerFuente("BudgetManager", "Program.cs");
            program.Should().Contain("ConfigurarIdiomaWpf();");
            program.Should().Contain("XmlLanguage.GetLanguage(\"es-AR\")");
            program.IndexOf("ConfigurarIdiomaWpf();", StringComparison.Ordinal)
                .Should().BeLessThan(program.IndexOf("new MainWindow(", StringComparison.Ordinal));
        }

        [Fact]
        public void Los_montos_del_formulario_arrancan_en_formato_es_AR()
        {
            LeerFuente("BudgetManager", "MainWindow.xaml").Should().NotContain("Text=\"0.00\"");
        }

        // ---------- 4. DNI ----------

        [Theory]
        [InlineData("30.111.222", "30111222")]
        [InlineData(" 30 111 222 ", "30111222")]
        [InlineData("30-111-222", "30111222")]
        [InlineData(null, "")]
        public void Dni_se_normaliza_sin_puntos_ni_espacios(string? entrada, string esperado)
        {
            DniHelper.Normalizar(entrada).Should().Be(esperado);
        }

        [Theory]
        [InlineData("30111222", true)]
        [InlineData("4397724", true)]
        [InlineData("12abc", false)]
        [InlineData("123", false)]
        [InlineData("123456789", false)]
        public void Dni_solo_acepta_7_u_8_numeros(string dni, bool valido)
        {
            DniHelper.EsValido(dni).Should().Be(valido);
            new CreateClienteDtoValidator()
                .Validate(new CreateClienteDto { Nombre = "Ana", Contacto = "11", Dni = dni })
                .IsValid.Should().Be(valido);
        }

        [Fact]
        public void Editar_con_un_dni_con_letras_falla()
        {
            var r = new UpdatePresupuestoDtoValidator().Validate(new UpdatePresupuestoDto
            {
                Id = 1, Descripcion = "x", MontoTotal = 100m, MesAviso = 1, ValidezDias = 15, NuevoDni = "12abc"
            });
            r.IsValid.Should().BeFalse();
            r.Errors.Should().Contain(e => e.ErrorMessage == DniHelper.MensajeDniInvalido);
        }

        // ---------- 5. Notas que no se refrescaban ----------

        [Fact]
        public void Al_cerrar_el_detalle_de_anotaciones_se_recarga_el_panel()
        {
            var codigo = LeerFuente("BudgetManager", "MainWindow.xaml.cs");
            int inicio = codigo.IndexOf("BtnVerAnotacionesDetalle_Click", StringComparison.Ordinal);
            int fin = codigo.IndexOf("BtnExportarPdf_Click", inicio, StringComparison.Ordinal);
            var metodo = codigo.Substring(inicio, fin - inicio);

            metodo.Should().Contain("ShowDialog()");
            metodo.IndexOf("RecargarAnotacionesAsync", StringComparison.Ordinal)
                .Should().BeGreaterThan(metodo.IndexOf("ShowDialog()", StringComparison.Ordinal),
                    "las notas se recargan después de cerrar la ventana");
        }

        // ---------- 6. Datos pegados al cambiar el DNI ----------

        [Fact]
        public async Task Dni_que_no_existe_avisa_a_la_vista_para_limpiar_lo_autocompletado()
        {
            var view = new StubPresupuestoView();
            var coord = new PresupuestoCoordinator(new StubPresupuestoController(), view, new StubClienteController());

            await coord.BuscarClienteExistentePorDniAsync("123");      // existe en el stub
            view.UltimoClienteAutocompletado.Should().NotBeNull();

            await coord.BuscarClienteExistentePorDniAsync("99999999"); // no existe
            view.UltimoClienteAutocompletado.Should().BeNull(
                "la vista recibe null y borra Nombre/Contacto que había completado");
        }

        [Fact]
        public void La_vista_borra_nombre_y_contacto_autocompletados_si_el_dni_cambia()
        {
            var codigo = LeerFuente("BudgetManager", "MainWindow.xaml.cs");
            codigo.Should().Contain("_altaAutocompletadaPorDni = true;");
            codigo.Should().Contain("if (_altaAutocompletadaPorDni)");
        }

        // ---------- 8. Vencimientos mensuales ----------

        [Fact]
        public void Plan_de_pagos_vence_el_mismo_dia_de_cada_mes()
        {
            UiHelpers.CalcularVencimientosPlan(new DateTime(2026, 12, 8)).Should().Equal(
                new DateTime(2026, 12, 8), new DateTime(2027, 1, 8),
                new DateTime(2027, 2, 8), new DateTime(2027, 3, 8));
        }

        [Fact]
        public void Plan_de_pagos_ajusta_los_fines_de_mes()
        {
            UiHelpers.CalcularVencimientosPlan(new DateTime(2027, 1, 31))[1]
                .Should().Be(new DateTime(2027, 2, 28));
        }
    }
}
