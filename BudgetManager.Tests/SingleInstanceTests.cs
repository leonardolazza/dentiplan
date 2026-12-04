using System;
using System.Reflection;
using System.Threading;
using BudgetManager;
using FluentAssertions;
using Xunit;

namespace BudgetManager.Tests
{
    /// <summary>
    /// ID-005: la app debe ser instancia unica en la PC del cliente (evitar dos .db SQLite
    /// abiertas -> lock/contention/corrupcion). Se testea la logica de deteccion del Mutex.
    /// Los miembros internal de Program se invocan por reflection (sin InternalsVisibleTo,
    /// que AGENTS.md prohiBe).
    /// </summary>
    public class SingleInstanceTests
    {
        private static readonly string NombreMutex =
            (string)typeof(Program)
                .GetField("NombreMutexInstancia", BindingFlags.NonPublic | BindingFlags.Static)!
                .GetValue(null)!;

        private static bool YaHayInstanciaActiva(out Mutex? mutex)
        {
            var m = typeof(Program)
                .GetMethod("YaHayInstanciaActiva", BindingFlags.NonPublic | BindingFlags.Static)!;
            var args = new object?[] { null };   // corresponde al parametro 'out Mutex?'
            var r = (bool)m.Invoke(null, args)!;
            mutex = args[0] as Mutex;
            return r;
        }

        [Fact]
        public void YaHayInstanciaActiva_devuelve_false_si_es_la_primera()
        {
            var result = YaHayInstanciaActiva(out var mutex);
            try
            {
                result.Should().BeFalse("no habia otra instancia tomando el mutex");
                mutex.Should().NotBeNull("queda tomado por esta instancia");
            }
            finally
            {
                try { mutex?.ReleaseMutex(); } catch { /* ignore */ }
                try { mutex?.Close(); } catch { /* ignore */ }
            }
        }

        [Fact]
        public void YaHayInstanciaActiva_devuelve_true_si_otro_proceso_tiene_el_mutex()
        {
            using var tomadoPorOtro = new Mutex(true, NombreMutex);
            try
            {
                var result = YaHayInstanciaActiva(out var mutex);
                result.Should().BeTrue("otro proceso ya tiene el mutex de instancia unica");
                mutex.Should().BeNull("no debe quedar tomado por nosotros");
            }
            finally
            {
                try { tomadoPorOtro.ReleaseMutex(); } catch { /* ignore */ }
            }
        }
    }
}
