using BudgetManager.Helpers;
using FluentAssertions;
using Xunit;

namespace BudgetManager.Tests
{
    /// <summary>
    /// Tests de la lógica de formato/parseo de montos en cultura argentina.
    /// Valida el requerimiento: al ingresar un monto se muestre como "500.000,00".
    /// </summary>
    public class DecimalExtensionsTests
    {
        [Fact]
        public void FormatMonto_usa_formato_argentino()
        {
            DecimalExtensions.FormatMonto(500000m).Should().Be("500.000,00");
            DecimalExtensions.FormatMonto(1234.5m).Should().Be("1.234,50");
            DecimalExtensions.FormatMonto(0m).Should().Be("0,00");
            DecimalExtensions.FormatMonto(9999999.99m).Should().Be("9.999.999,99");
            DecimalExtensions.FormatMonto(2500.3m).Should().Be("2.500,30");
        }

        [Fact]
        public void ParseMonto_tolera_esAR_y_legacy()
        {
            DecimalExtensions.ParseMonto("500.000,00").Should().Be(500000m);
            DecimalExtensions.ParseMonto("500,00").Should().Be(500m);
            DecimalExtensions.ParseMonto("1.234,50").Should().Be(1234.5m);
            DecimalExtensions.ParseMonto("2500.3").Should().Be(2500.3m);
            DecimalExtensions.ParseMonto("1234.56").Should().Be(1234.56m); // legacy punto decimal
            DecimalExtensions.ParseMonto(" 900.500,75 ").Should().Be(900500.75m);
            DecimalExtensions.ParseMonto("0,").Should().Be(0m);
            DecimalExtensions.ParseMonto("").Should().Be(0m);
            DecimalExtensions.ParseMonto("abc").Should().Be(0m);
        }

        [Fact]
        public void ParseMonto_entrada_nula_devuelve_cero()
        {
            DecimalExtensions.ParseMonto(null).Should().Be(0m);
        }

        [Fact]
        public void ParseMonto_no_interpreta_punto_como_decimal_en_formato_esAR()
        {
            // "500.000" en es-AR es quinientos mil (punto = miles), NO 500 con decimal 000.
            DecimalExtensions.ParseMonto("500.000").Should().Be(500000m);
        }

        [Fact]
        public void Roundtrip_formato_then_parseo_es_estable()
        {
            decimal valor = 1234567.89m;
            string texto = DecimalExtensions.FormatMonto(valor);
            texto.Should().Be("1.234.567,89");
            DecimalExtensions.ParseMonto(texto).Should().Be(valor);
        }
    }
}
