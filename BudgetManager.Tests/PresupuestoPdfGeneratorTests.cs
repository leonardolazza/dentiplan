using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BudgetManager;
using BudgetManager.Models.DTOs;
using FluentAssertions;
using Xunit;

namespace BudgetManager.Tests
{
    /// <summary>
    /// PDF de historia del paciente: filas de presupuestos sin saldos negativos (ID-023: un pago
    /// de más es "A favor $ X"), resumen de cuenta, detalle del presupuesto de cada pago y
    /// generación completa con textos largos, alertas y varias páginas.
    /// </summary>
    public class PresupuestoPdfGeneratorTests
    {
        private static readonly CultureInfo EsAr = CultureInfo.CreateSpecificCulture("es-AR");

        // Columnas: N°, Fecha, Descripción (+ estado), Total, Pagado, Saldo

        [Fact]
        public void FilaPresupuesto_pago_de_mas_muestra_saldo_a_favor_sin_negativos()
        {
            var p = new PresupuestoDetalleDto { Id = 1, Descripcion = "Tratamiento", MontoTotal = 1000m, TotalPagado = 1234.56m };

            var fila = PresupuestoPdfGenerator.FilaPresupuesto(p, EsAr);

            fila.Should().HaveCount(6);
            fila[5].Should().Be("A favor $ 234,56");
            fila.Should().NotContain(c => c.Contains("-$") || c.Contains("$ -"));
        }

        [Fact]
        public void FilaPresupuesto_pago_parcial_muestra_lo_que_falta()
        {
            var p = new PresupuestoDetalleDto { Id = 2, Descripcion = "Tratamiento", MontoTotal = 1000m, TotalPagado = 500m };

            var fila = PresupuestoPdfGenerator.FilaPresupuesto(p, EsAr);

            fila[3].Should().Be("$ 1.000,00");
            fila[4].Should().Be("$ 500,00");
            fila[5].Should().Be("$ 500,00");
        }

        [Fact]
        public void FilaPresupuesto_pago_exacto_queda_en_cero()
        {
            var p = new PresupuestoDetalleDto { Id = 3, MontoTotal = 1000m, TotalPagado = 1000m };
            PresupuestoPdfGenerator.FilaPresupuesto(p, EsAr)[5].Should().Be("$ 0,00");
        }

        [Fact]
        public void FilaPresupuesto_incluye_fecha_y_estado_bajo_la_descripcion()
        {
            var p = new PresupuestoDetalleDto
            {
                Id = 4, Descripcion = "Corona", Estado = "En tratamiento",
                FechaCreacion = new DateTime(2026, 12, 8), MontoTotal = 1m
            };

            var fila = PresupuestoPdfGenerator.FilaPresupuesto(p, EsAr);

            fila[0].Should().Be("4");
            fila[1].Should().Be("08/12/2026");
            fila[2].Should().Be("Corona\nEstado: En tratamiento");
        }

        [Fact]
        public void ResumenCuenta_suma_total_pagado_pendiente_y_a_favor()
        {
            var r = PresupuestoPdfGenerator.ResumenCuenta(new[]
            {
                new PresupuestoDetalleDto { MontoTotal = 1000m, TotalPagado = 400m },
                new PresupuestoDetalleDto { MontoTotal = 500m, TotalPagado = 700m },
            });

            r.total.Should().Be(1500m);
            r.pagado.Should().Be(1100m);
            r.pendiente.Should().Be(600m);
            r.aFavor.Should().Be(200m);
        }

        [Theory]
        [InlineData("• 03.02 - Tratamiento multirradicular (dos conductos) (235.084,00)\n• 05.02 - Consulta", "#4 · Tratamiento multirradicular (dos conductos)")]
        [InlineData("Extraccion simple", "#4 · Extraccion simple")]
        [InlineData("", "#4")]
        public void DetallePresupuestoDePago_muestra_la_primera_prestacion_sin_codigo_ni_precio(string desc, string esperado)
        {
            PresupuestoPdfGenerator.DetallePresupuestoDePago(4, new Dictionary<int, string> { [4] = desc })
                .Should().Be(esperado);
        }

        [Fact]
        public void GenerarPdfHistoriaPaciente_con_pago_de_mas_genera_pdf_valido()
        {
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
                EsPdfValido(path).Should().BeTrue();
            }
            finally
            {
                if (System.IO.File.Exists(path)) System.IO.File.Delete(path);
            }
        }

        [Fact]
        public void GenerarPdfHistoriaPaciente_con_textos_largos_alertas_y_varias_paginas()
        {
            var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"historia_larga_{Guid.NewGuid():N}.pdf");
            try
            {
                string descLarga = string.Join("\n", Enumerable.Range(1, 6).Select(i =>
                    $"• 0{i}.02 - Tratamiento multirradicular con una descripción bastante larga número {i} (235.084,00)"));
                var presus = Enumerable.Range(1, 12).Select(i => new PresupuestoDetalleDto
                {
                    Id = i, Descripcion = descLarga, MontoTotal = 304278m, TotalPagado = 121711.20m, Estado = "Presupuestado"
                }).ToList();
                var notas = Enumerable.Range(1, 30).Select(i => new AnotacionDto
                {
                    Texto = $"Nota {i}: " + new string('x', 400) + " correo.larguisimo.sin.espacios@consultorio-odontologico.com.ar",
                    Tipo = i % 2 == 0 ? "Clínica" : "General", FechaRegistro = DateTime.Today.AddDays(-i)
                }).ToList();
                var pagos = Enumerable.Range(1, 25).Select(i => new PagoDto
                {
                    Id = i, IdPresupuesto = (i % 12) + 1, MontoPagado = 1000m * i, FechaPago = DateTime.Today.AddDays(-i)
                }).ToList();

                var ex = Record.Exception(() => PresupuestoPdfGenerator.GenerarPdfHistoriaPaciente(
                    path, "Ana Gomez", "2914001122", presus, notas, pagos, "30111222"));

                ex.Should().BeNull();
                EsPdfValido(path).Should().BeTrue();
            }
            finally
            {
                if (System.IO.File.Exists(path)) System.IO.File.Delete(path);
            }
        }

        // ---------- Presupuesto: prestaciones y validez ----------

        [Fact]
        public void ParsearPrestaciones_separa_codigo_nombre_e_importe_y_deja_el_resto_como_observacion()
        {
            var (prestaciones, observaciones) = PresupuestoPdfGenerator.ParsearPrestaciones(
                "• 03.02 - Tratamiento multirradicular (dos conductos) (235.084,00)\n" +
                "• 05.02 - Consulta preventiva periódica. Cepillado previo y aplicación de flúor (69.194,00)\n" +
                "Paciente prefiere turnos a la tarde");

            prestaciones.Should().HaveCount(2);
            prestaciones[0].codigo.Should().Be("03.02");
            prestaciones[0].nombre.Should().Be("Tratamiento multirradicular (dos conductos)");
            prestaciones[0].importe.Should().Be(235084m);
            prestaciones[1].importe.Should().Be(69194m);
            observaciones.Should().Be("Paciente prefiere turnos a la tarde");
        }

        [Fact]
        public void ParsearPrestaciones_con_texto_libre_no_inventa_prestaciones()
        {
            var (prestaciones, observaciones) = PresupuestoPdfGenerator.ParsearPrestaciones("Extraccion simple");
            prestaciones.Should().BeEmpty();
            observaciones.Should().Be("Extraccion simple");
        }

        [Fact]
        public void TextoValidez_calcula_la_fecha_de_vencimiento()
            => PresupuestoPdfGenerator.TextoValidez(new DateTime(2026, 12, 8), 15)
                .Should().Be("Emitido el 08/12/2026 · válido hasta el 23/12/2026 (15 días)");

        // ---------- Recibo: concepto y monto en letras ----------

        [Fact]
        public void ConceptoDePago_nombra_la_primera_prestacion_y_cuantas_mas_hay()
        {
            PresupuestoPdfGenerator.ConceptoDePago(4,
                    "• 03.02 - Tratamiento multirradicular (dos conductos) (235.084,00)\n• 05.02 - Consulta (69.194,00)", "x")
                .Should().Be("Pago a cuenta del presupuesto N° 4: Tratamiento multirradicular (dos conductos) y 1 prestación más");
            PresupuestoPdfGenerator.ConceptoDePago(5, "Extraccion simple", "x")
                .Should().Be("Pago a cuenta del presupuesto N° 5: Extraccion simple");
            PresupuestoPdfGenerator.ConceptoDePago(6, "", "Corona")
                .Should().Be("Pago a cuenta del presupuesto N° 6: Corona");
        }

        [Theory]
        [InlineData("121711.20", "Son pesos ciento veintiún mil setecientos once con 20/100")]
        [InlineData("1", "Son pesos uno con 00/100")]
        [InlineData("100", "Son pesos cien con 00/100")]
        [InlineData("1000", "Son pesos mil con 00/100")]
        [InlineData("21000", "Son pesos veintiún mil con 00/100")]
        [InlineData("31500.5", "Son pesos treinta y un mil quinientos con 50/100")]
        [InlineData("1000000", "Son pesos un millón con 00/100")]
        [InlineData("2304278", "Son pesos dos millones trescientos cuatro mil doscientos setenta y ocho con 00/100")]
        [InlineData("0.99", "Son pesos cero con 99/100")]
        public void MontoEnLetras_en_castellano(string monto, string esperado)
            => PresupuestoPdfGenerator.MontoEnLetras(decimal.Parse(monto, CultureInfo.InvariantCulture)).Should().Be(esperado);

        // ---------- Generación completa ----------

        [Fact]
        public void GenerarPdf_presupuesto_con_prestaciones_y_plan_genera_pdf_valido()
        {
            var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"presu_{Guid.NewGuid():N}.pdf");
            try
            {
                var cuotas = new[]
                {
                    new CuotaDto { Concepto = "Pago Inicial / Seña", FechaLimite = new DateTime(2026, 12, 8), Monto = 121711.20m, Modalidad = "Efectivo" },
                    new CuotaDto { Concepto = "Cuota 1 (Mes 1)", FechaLimite = new DateTime(2027, 1, 8), Monto = 60855.60m, Modalidad = "Efectivo" },
                    new CuotaDto { Concepto = "Cuota sin monto", Monto = 0m },
                };
                PresupuestoPdfGenerator.GenerarPdf(path, "Ana Gomez", "2914001122", "05.02 - Consulta", "Dra. Prueba",
                    "Presupuestado", 15,
                    "• 03.02 - Tratamiento multirradicular (dos conductos) (235.084,00)\n• 05.02 - Consulta (69.194,00)\nObservación libre",
                    304278m, cuotas, "30111222", 4, new DateTime(2026, 12, 8));
                EsPdfValido(path).Should().BeTrue();
            }
            finally
            {
                if (System.IO.File.Exists(path)) System.IO.File.Delete(path);
            }
        }

        [Fact]
        public void GenerarPdfReciboPago_genera_pdf_valido()
        {
            var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"recibo_{Guid.NewGuid():N}.pdf");
            try
            {
                var pago = new PagoDto { Id = 4, IdPresupuesto = 4, MontoPagado = 121711.20m, FechaPago = new DateTime(2026, 12, 8), Modalidad = "Efectivo" };
                PresupuestoPdfGenerator.GenerarPdfReciboPago(path, "Ana Gomez", "2914001122", 4, "05.02 - Consulta",
                    pago, 182566.80m, "30111222", "• 03.02 - Tratamiento multirradicular (dos conductos) (235.084,00)", 304278m, 121711.20m);
                EsPdfValido(path).Should().BeTrue();
            }
            finally
            {
                if (System.IO.File.Exists(path)) System.IO.File.Delete(path);
            }
        }

        private static bool EsPdfValido(string path)
        {
            if (!System.IO.File.Exists(path)) return false;
            var bytes = System.IO.File.ReadAllBytes(path);
            return bytes.Length > 100 && System.Text.Encoding.ASCII.GetString(bytes, 0, 5) == "%PDF-";
        }
    }
}
