using System.IO;
using System.Reflection;
using BudgetManager.GlobalExceptionHandler;
using FluentAssertions;
using Xunit;

namespace BudgetManager.Tests
{
    /// <summary>
    /// Verifica que el GlobalExceptionHandler registre la excepcion en logs/error.log.
    /// Se invoca el metodo privado RegistrarLog via reflexion (es privado por diseno) para
    /// comprobar que, ante un fallo, queda traza en disco para diagnostico en produccion.
    /// </summary>
    [Collection("ErrorLogCompartido")]
    public class GlobalExceptionHandlerTests
    {
        [Fact]
        public void RegistrarLog_escribe_entrada_en_logs_error_log()
        {
            // ID-026: el log vive en el perfil del usuario (AppPaths.LogsDir), no en BaseDir,
            // para que sea escribible incluso si la app se instala en C:\Program Files.
            var logDir = AppPaths.LogsDir;
            var logPath = AppPaths.ErrorLogPath;

            if (File.Exists(logPath)) File.Delete(logPath);

            // Invocar el metodo privado RegistrarLog(Exception, string) por reflexion.
            var method = typeof(BudgetManager.GlobalExceptionHandler.GlobalExceptionHandler).GetMethod(
                "RegistrarLog", BindingFlags.NonPublic | BindingFlags.Static);
            method.Should().NotBeNull("el handler debe exponer RegistrarLog privado");

            var ex = new System.InvalidOperationException("fallo de prueba para logging");
            method!.Invoke(null, new object[] { ex, "TestOrigen" });

            File.Exists(logPath).Should().BeTrue("debe crearse logs/error.log");
            var contenido = File.ReadAllText(logPath);
            contenido.Should().Contain("fallo de prueba para logging");
            contenido.Should().Contain("TestOrigen");
            contenido.Should().Contain("InvalidOperationException");

            // Limpiar el archivo de log de prueba para no dejar rastro en la carpeta de salida.
            File.Delete(logPath);
            if (Directory.Exists(logDir) && Directory.GetFiles(logDir).Length == 0)
                Directory.Delete(logDir);
        }
    }
}
