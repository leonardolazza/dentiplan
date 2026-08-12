using System;
using BudgetManager.Models.DTOs;

namespace BudgetManager.Services.Implementations
{
    /// <summary>
    /// Cálculos puros sobre importes de presupuesto, sin dependencias de BD ni de EF.
    /// Testeable directamente pasando los montos.
    /// </summary>
    public static class CalculadoraSaldos
    {
        /// <summary>
        /// Descompone el saldo de un presupuesto en sus dos componentes explicitos (ID-012):
        /// lo que resta pagar y lo que esta a favor del cliente. Un pago de mas NO deja un
        /// "-X" implicito: el pendiente queda en 0 y el excedente se expone como SaldoAFavor.
        /// </summary>
        public static SaldoPresupuestoDto CalcularSaldo(decimal montoTotal, decimal totalPagado)
        {
            decimal diferencia = montoTotal - totalPagado;
            if (diferencia >= 0)
                return new SaldoPresupuestoDto { SaldoPendiente = diferencia, SaldoAFavor = 0m };

            // Pagaron de mas: pendiente 0, el excedente queda a favor del cliente.
            return new SaldoPresupuestoDto { SaldoPendiente = 0m, SaldoAFavor = -diferencia };
        }

        /// <summary>
        /// Saldo pendiente de un presupuesto: monto total menos lo ya pagado.
        /// Por compatibilidad devuelve el pendiente (>= 0); el saldo a favor se consulta
        /// por separado via <see cref="CalcularSaldo"/>.
        /// </summary>
        public static decimal CalcularSaldoPendiente(decimal montoTotal, decimal totalPagado)
        {
            return Math.Max(0m, montoTotal - totalPagado);
        }
    }
}
