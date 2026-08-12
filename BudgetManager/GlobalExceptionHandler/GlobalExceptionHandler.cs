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
        /// Se dispara ante una excepción INESPERADA (bug, no de dominio). Permite a la capa de
        /// presentación revertir el estado de la vista/coordinador afectado en lugar de dejar la
        /// operación "a medias" en silencio. Las AppException (dominio) NO lo disparan: ya fueron
        /// informadas con su mensaje amigable por el flujo normal del controlador.
        /// </summary>
        public static event Action<Exception>? UnexpectedError;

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
            RegistrarLog(ex, origen);

            if (ex is BudgetManager.Exceptions.AppException appEx)
            {
                // Excepción de dominio: el controlador ya la convirtió en OperationResult con
                // mensaje amigable. Si llega aquí (escapó por un async void), la informamos y nada más.
                // Solo mostramos diálogo si hay una app WPF corriendo (en tests headless no hay UI).
                if (Application.Current != null)
                    MessageBox.Show(appEx.Message, "Aviso", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // Bug inesperado: además del log, avisamos y ofrecemos reiniciar la app de forma
            // controlada para no dejar la operación "a medias". El estado de la vista/coordinador
            // afectado puede revertirse suscribiéndose a UnexpectedError.
            try { UnexpectedError?.Invoke(ex); } catch { /* el suscriptor no debe enmascarar el error */ }

            try
            {
                // Solo ofrecemos reinicio si hay una app WPF corriendo; en tests headless no hay UI.
                if (Application.Current == null) return;

                var reintentar = MessageBox.Show(
                    $"Ocurrió un error inesperado ({origen}). Se recomienda reiniciar la aplicación para evitar datos inconsistentes.\n\n¿Desea reiniciar ahora?",
                    "Error inesperado",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Error);

                if (reintentar == MessageBoxResult.Yes)
                {
                    try
                    {
                        var exe = System.Diagnostics.Process.GetCurrentProcess().MainModule?.FileName;
                        if (!string.IsNullOrEmpty(exe))
                        {
                            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe) { UseShellExecute = true });
                            Application.Current.Shutdown();
                        }
                    }
                    catch
                    {
                        // Si no puede reiniciar, al menos cerrar para no dejar la app corrupta.
                        Application.Current?.Shutdown();
                    }
                }
            }
            catch
            {
                // Entorno sin STA (p.ej. test headless) o sin escritorio: no debe romper el handler.
            }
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
