using System;
using System.Collections.Generic;
using System.Linq;
using BudgetManager.Models.DTOs;

namespace BudgetManager.Services
{
    /// <summary>Filtros rápidos que se activan tocando las tarjetas del encabezado.</summary>
    public enum FiltroRapido
    {
        Ninguno,
        /// <summary>Presupuestos con saldo pendiente.</summary>
        ConSaldo,
        /// <summary>Pacientes con pagos atrasados (cuotas vencidas sin pagar).</summary>
        Atrasados,
        /// <summary>Presupuestos con cuotas que vencen en los próximos 7 días.</summary>
        VencenEstaSemana,
        /// <summary>Presupuestos en estado "Presupuestado" que superaron su validez.</summary>
        PresupuestosVencidos
    }

    /// <summary>
    /// Cálculos del encabezado: qué cuotas están atrasadas, qué vence esta semana y la comparación
    /// con el mes anterior. Clase pura (sin WPF ni base de datos) para poder testearla.
    ///
    /// Cómo se decide qué cuota está paga: los pagos de un presupuesto no se asignan a una cuota
    /// en particular, así que se aplican en orden de vencimiento. Si el plan es seña 40.000 +
    /// cuota 20.000 y el paciente pagó 50.000, la seña está cubierta y de la cuota faltan 10.000.
    /// </summary>
    public static class PanelDelDia
    {
        private const decimal Tolerancia = 0.01m;

        /// <summary>True si el presupuesto tiene un plan de pagos con fechas y montos cargados.</summary>
        public static bool TienePlanConFechas(PresupuestoDetalleDto p) =>
            p.Cuotas != null && p.Cuotas.Any(c => c.FechaLimite.HasValue && c.Monto > 0);

        /// <summary>
        /// Lo que falta pagar de cada cuota (con fecha), aplicando lo pagado en orden de vencimiento.
        /// Solo devuelve las cuotas con algo pendiente.
        /// </summary>
        public static IEnumerable<(DateTime fecha, decimal faltante)> CuotasImpagas(PresupuestoDetalleDto p)
        {
            if (!TienePlanConFechas(p)) yield break;

            decimal pagado = p.TotalPagado;
            decimal acumulado = 0m;
            foreach (var c in p.Cuotas.Where(c => c.FechaLimite.HasValue && c.Monto > 0).OrderBy(c => c.FechaLimite))
            {
                acumulado += c.Monto;
                decimal faltante = Math.Min(c.Monto, Math.Max(0m, acumulado - pagado));
                if (faltante > Tolerancia)
                    yield return (c.FechaLimite!.Value.Date, faltante);
            }
        }

        /// <summary>Suma de lo impago de las cuotas cuya fecha ya pasó (antes de hoy).</summary>
        public static decimal MontoVencido(PresupuestoDetalleDto p, DateTime hoy) =>
            CuotasImpagas(p).Where(c => c.fecha < hoy.Date).Sum(c => c.faltante);

        /// <summary>
        /// Lo que el paciente tiene atrasado. Con plan de pagos: las cuotas vencidas impagas.
        /// Sin plan (presupuestos viejos): todo el saldo pendiente, como se contaba antes.
        /// </summary>
        public static decimal MontoAtrasado(PresupuestoDetalleDto p, DateTime hoy) =>
            TienePlanConFechas(p) ? MontoVencido(p, hoy) : Math.Max(0m, p.SaldoRestante);

        /// <summary>True si el paciente tiene pagos atrasados (ver <see cref="MontoAtrasado"/>).</summary>
        public static bool EsDeudorAtrasado(PresupuestoDetalleDto p, DateTime hoy) =>
            p != null && MontoAtrasado(p, hoy) > Tolerancia;

        /// <summary>Cuotas impagas que vencen entre hoy y los próximos 6 días (una semana).</summary>
        public static IEnumerable<(DateTime fecha, decimal faltante)> CuotasDeLaSemana(PresupuestoDetalleDto p, DateTime hoy) =>
            CuotasImpagas(p).Where(c => c.fecha >= hoy.Date && c.fecha <= hoy.Date.AddDays(6));

        /// <summary>Indica si un presupuesto entra en el filtro rápido elegido.</summary>
        public static bool CumpleFiltro(PresupuestoDetalleDto p, FiltroRapido filtro, DateTime hoy) => filtro switch
        {
            FiltroRapido.ConSaldo => p.SaldoRestante > Tolerancia,
            FiltroRapido.Atrasados => EsDeudorAtrasado(p, hoy),
            FiltroRapido.VencenEstaSemana => CuotasDeLaSemana(p, hoy).Any(),
            FiltroRapido.PresupuestosVencidos => p.EstaVencido,
            _ => true
        };

        /// <summary>Texto del filtro activo para mostrar junto al buscador.</summary>
        public static string NombreFiltro(FiltroRapido filtro) => filtro switch
        {
            FiltroRapido.ConSaldo => "Con saldo pendiente",
            FiltroRapido.Atrasados => "Con pagos atrasados",
            FiltroRapido.VencenEstaSemana => "Con cuotas que vencen esta semana",
            FiltroRapido.PresupuestosVencidos => "Presupuestos vencidos sin aceptar",
            _ => string.Empty
        };

        /// <summary>Variación porcentual redondeada, o null si el mes anterior fue cero (no hay contra qué comparar).</summary>
        public static decimal? VariacionPorcentual(decimal actual, decimal anterior) =>
            anterior <= 0 ? null : Math.Round((actual - anterior) / anterior * 100m, 0, MidpointRounding.AwayFromZero);

        /// <summary>"▲ 12% vs. noviembre", "▼ 8% vs. noviembre", "= que noviembre" o "" si no hay comparación.</summary>
        public static string TextoVariacion(decimal? variacion, string nombreMesAnterior)
        {
            if (variacion == null) return string.Empty;
            if (variacion.Value == 0) return $"= que {nombreMesAnterior}";
            return variacion.Value > 0
                ? $"▲ {variacion.Value:0}% vs. {nombreMesAnterior}"
                : $"▼ {Math.Abs(variacion.Value):0}% vs. {nombreMesAnterior}";
        }
    }
}
