using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BudgetManager.Models.DTOs;

namespace BudgetManager.Services
{
    /// <summary>
    /// Agrupa deudores (presupuestos con saldo pendiente) por su <see cref="PresupuestoDetalleDto.MesAviso"/>.
    /// Es una clase pura, sin dependencias de WPF ni de la BD, para poder testear la lógica de agrupado.
    /// </summary>
    public static class AgrupadorDeudores
    {
        /// <summary>
        /// Toma la lista completa de presupuestos y devuelve los que tienen saldo pendiente
        /// (SaldoRestante &gt; 0.01m), agrupados por MesAviso. El mes actual va primero y marcado
        /// como <see cref="GrupoDeudorMes.EsMesActual"/>. Los meses se ordenan cronológicamente.
        /// </summary>
        /// <param name="presupuestos">Listado general de presupuestos (activos). Puede ser null.</param>
        /// <param name="mesActual">Mes actual (1-12). Por defecto el mes de hoy.</param>
        public static List<GrupoDeudorMes> AgruparPorMes(
            IEnumerable<PresupuestoDetalleDto>? presupuestos,
            int mesActual = -1)
        {
            if (mesActual < 1 || mesActual > 12)
                mesActual = DateTime.Now.Month;

            if (presupuestos == null)
                return new List<GrupoDeudorMes>();

            var deudores = presupuestos
                .Where(p => p != null && p.SaldoRestante > 0.01m)
                .ToList();

            if (deudores.Count == 0)
                return new List<GrupoDeudorMes>();

            var cultura = new CultureInfo("es-ES");
            var grupos = deudores
                .GroupBy(d => NormalizarMes(d.MesAviso, mesActual))
                .Select(g => new GrupoDeudorMes
                {
                    Mes = g.Key,
                    MesNombre = cultura.DateTimeFormat.GetMonthName(g.Key),
                    EsMesActual = g.Key == mesActual,
                    Deudores = g.OrderByDescending(d => d.SaldoRestante).ToList()
                })
                .OrderBy(g => g.Mes == mesActual ? 0 : 1)   // mes actual primero
                .ThenBy(g => g.Mes)                          // luego orden cronológico
                .ToList();

            return grupos;
        }

        /// <summary>
        /// Fuerza un MesAviso (1-12) válido; si viene fuera de rango, lo mapea al mes actual.
        /// Evita que datos sucios (0, negativos o &gt;12) rompan el agrupado.
        /// </summary>
        private static int NormalizarMes(int mesAviso, int mesActual)
        {
            if (mesAviso >= 1 && mesAviso <= 12)
                return mesAviso;
            return mesActual;
        }
    }
}
