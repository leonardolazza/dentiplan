using System;
using System.Globalization;
using BudgetManager;
using BudgetManager.Models.DTOs;
using FluentAssertions;
using Xunit;

namespace BudgetManager.Tests
{
    /// <summary>
    /// ID-023: el PDF de historia del paciente NUNCA debe mostrar un saldo negativo.
    /// Un pago de mas es "saldo a favor" explicito (SaldoPresupuestoDto), no "-X".
    /// </summary>
    public class PresupuestoPdfGeneratorTests
    {
        private static readonly CultureInfo EsAr = CultureInfo.CreateSpecificCulture("es-AR");

        [Fact]
        public void FilaPresupuesto_pago_de_mas_muestra_pendiente_0_y_saldo_a_favor()
        {
            var p = new PresupuestoDetalleDto
            {
                Id = 1,
                Descripcion = "Tratamiento",
                MontoTotal = 1000m,
                TotalPagado = 1234.56m
            };

            var fila = PresupuestoPdfGenerator.FilaPresupuesto(p, EsAr);

            // 6 celdas: ID, Desc, Total, Pagado, Saldo pendiente, Saldo a favor
            fila.Should().HaveCount(6);
            fila[4].Should().Be("$ 0,00", "el pendiente nunca es negativo");
            fila[5].Should().Be("$ 234,56", "el excedente (pagado - total) es saldo a favor positivo");
            fila[4].Should().NotContain("-");
        }

        [Fact]
        public void FilaPresupuesto_pago_parcial_muestra_pendiente_y_cero_a_favor()
        {
            var p = new PresupuestoDetalleDto
            {
                Id = 2,
                Descripcion = "Tratamiento",
                MontoTotal = 1000m,
                TotalPagado = 500m
            };

            var fila = PresupuestoPdfGenerator.FilaPresupuesto(p, EsAr);

            fila[4].Should().Be("$ 500,00", "pendiente = total - pagado");
            fila[5].Should().Be("$ 0,00", "no hay saldo a favor");
            fila[4].Should().NotContain("-");
        }

        [Fact]
        public void FilaPresupuesto_pago_exacto_no_muestra_saldo_a_favor()
        {
            var p = new PresupuestoDetalleDto
            {
                Id = 3,
                MontoTotal = 1000m,
                TotalPagado = 1000m
            };

            var fila = PresupuestoPdfGenerator.FilaPresupuesto(p, EsAr);
            fila[4].Should().Be("$ 0,00");
            fila[5].Should().Be("$ 0,00");
        }

        [Fact]
        public void GenerarPdfHistoriaPaciente_pago_de_mas_genera_pdf_valido_sin_lanzar()
        {
            // Smoke de regresion: con un pago de mas, el PDF se genera sin lanzar y es valido.
            // La correccion del saldo (sin negativos) ya se valida en FilaPresupuesto_*.
            var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"historia_test_{Guid.NewGuid():N}.pdf");
            try
            {
                var presus = new[]
                {
                    new PresupuestoDetalleDto { Id = 1, Descripcion = "Tratamiento X", MontoTotal = 1000m, TotalPagado = 1234.56m }
                };
                var ex = Record.Exception(() => PresupuestoPdfGenerator.GenerarPdfHistoriaPaciente(
                    path, "Paciente Test", "contacto", presus,
                    Array.Empty<AnotacionDto>(), Array.Empty<PagoDto>()));

                ex.Should().BeNull("generar el PDF con pago de mas no debe lanzar");
                System.IO.File.Exists(path).Should().BeTrue("el PDF se genero");
                var bytes = System.IO.File.ReadAllBytes(path);
                bytes.Length.Should().BeGreaterThan(100, "el PDF no esta vacio");
                System.Text.Encoding.ASCII.GetString(bytes, 0, 5).Should().Be("%PDF-", "cabecera PDF valida");
            }
            finally
            {
                if (System.IO.File.Exists(path)) System.IO.File.Delete(path);
            }
        }
    }
}
