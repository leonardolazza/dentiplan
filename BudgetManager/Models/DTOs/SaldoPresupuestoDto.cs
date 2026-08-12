using System;

namespace BudgetManager.Models.DTOs
{
    /// <summary>
    /// Saldo de un presupuesto descompuesto en sus dos componentes explicitos (ID-012):
    /// lo que el cliente debe, y lo que tiene a favor (pago de mas). Nunca se deja un "-X"
    /// implicito: si el total pagado supera el monto, el pendiente es 0 y el a favor es el excedente.
    /// </summary>
    public class SaldoPresupuestoDto
    {
        /// <summary>Monto que el cliente aun debe (>= 0).</summary>
        public decimal SaldoPendiente { get; set; }

        /// <summary>Excedente pagado por sobre el total (>= 0). Cero si no hay saldo a favor.</summary>
        public decimal SaldoAFavor { get; set; }
    }
}
