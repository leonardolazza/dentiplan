using BudgetManager.Helpers;
using FluentAssertions;
using Xunit;

namespace BudgetManager.Tests
{
    /// <summary>
    /// ID-010: ParseMonto no debe asumir "miles" cuando hay 3 decimales tras el punto que no
    /// corresponden a agrupación de miles en es-AR. "1234.567" (4 enteros + punto + 3) NO es
    /// 1.234.567 (un grupo de miles válido sería 1, 3, 6, 9... dígitos a la izquierda), así que
    /// debe rechazarse (0) en lugar de interpretarse como 1234567. Los casos de 1-2 decimales y
    /// los grupos de miles correctos siguen válidos.
    /// </summary>
    public class DecimalExtensionsEdgeTests
    {
        [Fact]
        public void ParseMonto_tres_decimales_sin_grupo_de_miles_rechaza()
        {
            // 1234.567: a la izquierda del punto hay 4 dígitos -> no es agrupación de miles -> inválido.
            DecimalExtensions.ParseMonto("1234.567").Should().Be(0m, "3 decimales sin miles válido deben rechazarse");
        }

        [Fact]
        public void ParseMonto_miles_con_grupo_valido_de_3()
        {
            DecimalExtensions.ParseMonto("123.456").Should().Be(123456m);   // 123 es grupo de miles válido
            DecimalExtensions.ParseMonto("1.234").Should().Be(1234m);       // 1 es grupo válido
            DecimalExtensions.ParseMonto("500.000").Should().Be(500000m);  // caso ya cubierto
        }

        [Fact]
        public void ParseMonto_un_decimal_y_dos_decimales_siguen_validos()
        {
            DecimalExtensions.ParseMonto("2500.3").Should().Be(2500.3m);    // legacy 1 decimal
            DecimalExtensions.ParseMonto("1234.56").Should().Be(1234.56m); // 2 decimales
            DecimalExtensions.ParseMonto("2500.30").Should().Be(2500.30m);
        }

        [Fact]
        public void ParseMonto_mas_de_tres_decimales_rechaza()
        {
            DecimalExtensions.ParseMonto("1.2345").Should().Be(0m, "4 decimales es inválido");
        }
    }
}
