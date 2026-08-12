using System;
using System.Globalization;
using System.Threading;
using BudgetManager;
using BudgetManager.Helpers;
using FluentAssertions;
using Xunit;

namespace BudgetManager.Tests
{
    /// <summary>
    /// ID-004: la cultura es-AR debe aplicarse siempre, incluso en la PC de otro cliente donde
    /// el SO puede ser en-US. El parseo/formato de montos no debe depender de la cultura del SO.
    /// </summary>
    public class CulturaTests
    {
        [Fact]
        public void ParseMonto_es_inmune_a_la_cultura_del_SO()
        {
            // Simula la PC del cliente con cultura en-US.
            var culturaOriginal = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo("en-US");
                Thread.CurrentThread.CurrentUICulture = new CultureInfo("en-US");
                CultureInfo.DefaultThreadCurrentCulture = new CultureInfo("en-US");
                CultureInfo.DefaultThreadCurrentUICulture = new CultureInfo("en-US");

                // ParseMonto usa cultura es-AR explicita (no la del hilo).
                DecimalExtensions.ParseMonto("1.234,56").Should().Be(1234.56m);
                DecimalExtensions.ParseMonto("500.000,00").Should().Be(500000m);
                DecimalExtensions.ParseMonto("2500,30").Should().Be(2500.30m);
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = culturaOriginal;
                Thread.CurrentThread.CurrentUICulture = culturaOriginal;
                CultureInfo.DefaultThreadCurrentCulture = culturaOriginal;
                CultureInfo.DefaultThreadCurrentUICulture = culturaOriginal;
            }
        }

        [Fact]
        public void ConfigurarCultura_fija_es_AR_en_todos_los_hilos()
        {
            // Partimos de en-US para simular otro cliente.
            var original = CultureInfo.DefaultThreadCurrentCulture ?? CultureInfo.InvariantCulture;
            try
            {
                CultureInfo.DefaultThreadCurrentCulture = new CultureInfo("en-US");
                CultureInfo.DefaultThreadCurrentUICulture = new CultureInfo("en-US");

                // Ejecuta la misma logica que Program.Main al arrancar (metodo internal via reflection,
                // sin InternalsVisibleTo: AGENTS.md lo prohiBe).
                typeof(Program)
                    .GetMethod("ConfigurarCultura", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!
                    .Invoke(null, null);

                CultureInfo.DefaultThreadCurrentCulture.Name.Should().Be("es-AR",
                    "DefaultThreadCurrentCulture debe quedar en es-AR para hilos del pool");
                CultureInfo.DefaultThreadCurrentUICulture.Name.Should().Be("es-AR");
                // ToString('C2') en cualquier hilo nuevo respeta es-AR.
                1234.56m.ToString("C2").Should().Be("$ 1.234,56");
            }
            finally
            {
                CultureInfo.DefaultThreadCurrentCulture = original;
                CultureInfo.DefaultThreadCurrentUICulture = original;
            }
        }
    }
}
