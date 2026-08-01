using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace BudgetManager.GlobalExceptionHandler
{
    /// <summary>
    /// Capturador global centralizado de excepciones no manejadas para la aplicación WPF.
    /// </summary>
    public static class GlobalExceptionHandler
    {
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

        private static void ManejarExcepcionGlobal(Exception ex, string origen)
        {
            string mensaje = ex is BudgetManager.Exceptions.AppException appEx 
                ? appEx.Message 
                : $"Ocurrió una excepción no controlada [{origen}]: {ex.Message}";

            MessageBox.Show(mensaje, "Aviso de Error Centralizado", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
