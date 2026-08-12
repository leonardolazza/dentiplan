using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace BudgetManager.GlobalExceptionHandler
{
    /// <summary>
    /// Capturador global centralizado de excepciones no manejadas para la aplicación WPF.
    /// Además de informar al usuario vía MessageBox, registra cada excepción en un archivo
    /// de log (logs/error.log junto al ejecutable) para facilitar el diagnóstico en producción.
    /// </summary>
    public static class GlobalExceptionHandler
    {
        private static readonly object _logLock = new();

        /// <summary>
        /// Registra los escuchadores globales de excepciones en la aplicación.
        /// </summary>
        public static void Attach()
        {
            // 1. Excepciones no capturadas en el hilo principal de la interfaz gráfica (WPF Dispatcher)
            if (Application.Current != null)
            {
                Application.Current.DispatcherUnhandledException += OnDispatcherUnhandledException;
            }

            // 2. Excepciones no capturadas en hilos del dominio de aplicación
            AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;

            // 3. Excepciones no observadas en tareas asíncronas (TaskScheduler)
            TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
        }

        private static void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            ManejarExcepcionGlobal(e.Exception, "UI Dispatcher");
            e.Handled = true; // Previene el colapso de la aplicación
        }

        private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            if (e.ExceptionObject is Exception ex)
            {
                ManejarExcepcionGlobal(ex, "AppDomain");
            }
        }

        private static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
        {
            ManejarExcepcionGlobal(e.Exception, "TaskScheduler");
            e.SetObserved();
        }

        /// <summary>
        /// Registra una excepción en logs/error.log. Método público para que helpers de UI
        /// (p.ej. SafeAsync) puedan dejar traza sin depender del dispatcher global.
        /// </summary>
        public static void RegistrarLogPublico(Exception ex, string origen) => RegistrarLog(ex, origen);

        private static void ManejarExcepcionGlobal(Exception ex, string origen)
        {
            string mensaje = ex is BudgetManager.Exceptions.AppException appEx
                ? appEx.Message
                : $"Ocurrió una excepción no controlada [{origen}]: {ex.Message}";

            RegistrarLog(ex, origen);
            MessageBox.Show(mensaje, "Aviso de Error Centralizado", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        /// <summary>
        /// Registra la excepción en logs/error.log (junto al ejecutable), con fecha, origen y stack.
        /// No lanza nunca: si no puede escribir el log, se ignora para no empeorar el fallo.
        /// </summary>
        private static void RegistrarLog(Exception ex, string origen)
        {
            try
            {
                var baseDir = AppContext.BaseDirectory;
                var logDir = AppPaths.LogsDir;
                Directory.CreateDirectory(logDir);
                var logPath = AppPaths.ErrorLogPath;

                var sb = new System.Text.StringBuilder();
                sb.AppendLine("========================================");
                sb.AppendLine($"Fecha     : {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
                sb.AppendLine($"Origen    : {origen}");
                sb.AppendLine($"Tipo      : {ex.GetType().FullName}");
                sb.AppendLine($"Mensaje   : {ex.Message}");
                if (ex.InnerException != null)
                    sb.AppendLine($"Interna   : {ex.InnerException.GetType().FullName}: {ex.InnerException.Message}");
                sb.AppendLine("Stack:");
                sb.AppendLine(ex.StackTrace);
                sb.AppendLine();

                lock (_logLock)
                {
                    File.AppendAllText(logPath, sb.ToString());
                }
            }
            catch
            {
                // No debe enmascarar el error original.
            }
        }
    }
}
