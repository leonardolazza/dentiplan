using System;

namespace BudgetManager.Services.Implementations
{
    /// <summary>
    /// Cálculos puros sobre importes de presupuesto, sin dependencias de BD ni de EF.
    /// Testeable directamente pasando los montos.
    /// </summary>
    public static class CalculadoraSaldos
    {
        /// <summary>
        /// Saldo pendiente de un presupuesto: monto total menos lo ya pagado.
        /// No valida signo; si se pagó de más devuelve un valor negativo.
        /// </summary>
        public static decimal CalcularSaldoPendiente(decimal montoTotal, decimal totalPagado)
        {
            return montoTotal - totalPagado;
        }
    }
}
