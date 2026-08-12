using System;
using System.IO;
using System.Threading.Tasks;
using BudgetManager.Helpers;
using BudgetManager.Models.Data;
using FluentAssertions;
using Xunit;

namespace BudgetManager.Tests
{
    /// <summary>
    /// ID-003: el helper SafeAsync debe capturar excepciones de handlers async void, dejar
    /// traza en el log y NO propagar la excepción (que de otro modo escaparía al Dispatcher
    /// y terminaría en el GlobalExceptionHandler silenciando la operación).
    /// </summary>
    [Collection("ErrorLogCompartido")]
    public class SafeAsyncTests
    {
        [Fact]
        public async Task RunAsync_no_propaga_excepcion_y_registra_log()
        {
            // El GlobalExceptionHandler escribe a AppPaths.ErrorLogPath (%LocalAppData%/DentiPlan/logs/error.log).
            var logPath = AppPaths.ErrorLogPath;
            try
            {
                if (File.Exists(logPath)) File.Delete(logPath);

                Func<Task> operacionQueFalla = () => throw new InvalidOperationException("fallo de handler ui");

                // No debe lanzar (el async void del caller queda en silencio).
                Func<Task> act = async () => await SafeAsync.RunAsync(operacionQueFalla, "TestUI");
                await act.Should().NotThrowAsync();

                // Debe haber dejado traza del fallo para diagnóstico.
                File.Exists(logPath).Should().BeTrue("SafeAsync debe registrar el fallo en error.log");
                File.ReadAllText(logPath).Should().Contain("fallo de handler ui");
            }
            finally
            {
                try { if (File.Exists(logPath)) File.Delete(logPath); } catch { }
                var logDir = Path.GetDirectoryName(logPath);
                if (logDir != null && Directory.Exists(logDir) && Directory.GetFiles(logDir).Length == 0)
                    try { Directory.Delete(logDir); } catch { }
            }
        }

        [Fact]
        public async Task RunAsync_ejecuta_operacion_exitosa()
        {
            bool ejecutado = false;
            await SafeAsync.RunAsync(async () => { await Task.Delay(1); ejecutado = true; });
            ejecutado.Should().BeTrue();
        }
    }
}
