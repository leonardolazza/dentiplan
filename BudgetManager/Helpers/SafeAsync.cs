using System;
using System.Threading.Tasks;
using System.Windows;

namespace BudgetManager.Helpers
{
    /// <summary>
    /// Envoltorio para handlers de UI marcados como <c>async void</c> (eventos de WPF).
    /// Un <c>async void</c> no puede ser esperado por el llamador, así que cualquier excepción
    /// no capturada escapa al Dispatcher y termina en el GlobalExceptionHandler. Este helper
    /// informa al usuario en el momento (no depende del handler global) y registra el fallo,
    /// dejando la operación fallida visible en lugar de silenciarse.
    /// </summary>
    public static class SafeAsync
    {
        /// <summary>
        /// Ejecuta <paramref name="operacion"/> y, si lanza, muestra un MessageBox de error y
        /// registra el detalle en el log de la aplicación. Devuelve la tarea para poder
        /// encadenarla si hiciera falta, pero está pensada para fire-and-forget en eventos.
        /// </summary>
        public static async Task RunAsync(Func<Task> operacion, string titulo = "Error")
        {
            try
            {
                await operacion();
            }
            catch (Exception ex)
            {
                try
                {
                    GlobalExceptionHandler.GlobalExceptionHandler.RegistrarLogPublico(ex, "UIHandler");
                }
                catch
                {
                    // No debe enmascarar el error original.
                }

                string mensaje = ex is Exceptions.AppException appEx
                    ? appEx.Message
                    : $"Ocurrió un error inesperado: {ex.Message}";
                try
                {
                    // Solo mostramos diálogo si hay una app WPF corriendo (en tests headless no hay UI).
                    if (Application.Current != null)
                        MessageBox.Show(mensaje, titulo, MessageBoxButton.OK, MessageBoxImage.Error);
                }
                catch
                {
                    // Entorno sin STA (p.ej. test headless): no debe enmascarar el error original.
                }
            }
        }
    }
}
