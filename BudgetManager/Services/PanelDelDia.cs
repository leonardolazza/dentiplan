using System;
using System.Collections.Generic;
using System.Globalization;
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

    /// <summary>Cómo viene el cobro de un presupuesto (colorea la barra de avance del listado).</summary>
    public enum EstadoCobro
    {
        /// <summary>Sin monto o sin pagos todavía, y nada vencido.</summary>
        SinPagos,
        /// <summary>Tiene pagos y no hay cuotas vencidas impagas.</summary>
        AlDia,
        /// <summary>Tiene cuotas vencidas sin pagar.</summary>
        Atrasado,
        /// <summary>Pagado completo.</summary>
        Saldado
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

        // ------------------------------------------------------------------
        //  Listado: avance de pago, próxima cuota y descripción corta
        // ------------------------------------------------------------------

        private static readonly CultureInfo EsAR = new("es-AR");

        /// <summary>Días hacia adelante que muestra el panel "Próximos vencimientos".</summary>
        public const int DiasProximosVencimientos = 14;

        /// <summary>True si el presupuesto tiene monto y está pagado completo.</summary>
        public static bool EstaSaldado(PresupuestoDetalleDto p) => p.MontoTotal > 0 && p.SaldoRestante <= Tolerancia;

        /// <summary>
        /// Porcentaje pagado (0 a 100). Se redondea hacia abajo para no mostrar "100 %" mientras
        /// falte algo; un pago de más también da 100.
        /// </summary>
        public static int PorcentajePagado(PresupuestoDetalleDto p)
        {
            if (p.MontoTotal <= 0) return 0;
            if (EstaSaldado(p)) return 100;
            var pct = (int)Math.Floor(p.TotalPagado / p.MontoTotal * 100m);
            return Math.Clamp(pct, 0, 99);
        }

        public static EstadoCobro CalcularEstadoCobro(PresupuestoDetalleDto p, DateTime hoy)
        {
            if (EstaSaldado(p)) return EstadoCobro.Saldado;
            if (TienePlanConFechas(p) && MontoVencido(p, hoy) > Tolerancia) return EstadoCobro.Atrasado;
            return p.TotalPagado > Tolerancia ? EstadoCobro.AlDia : EstadoCobro.SinPagos;
        }

        /// <summary>La primera cuota con algo pendiente (puede estar vencida), o null si no hay.</summary>
        public static (DateTime fecha, decimal faltante)? ProximaCuota(PresupuestoDetalleDto p)
        {
            foreach (var c in CuotasImpagas(p)) return c;
            return null;
        }

        /// <summary>
        /// Texto de la columna "Próxima cuota": "15/12 · $ 60.855,00", "Hoy · …", "⚠ Vencida 08/12 · …",
        /// "✓ Saldado", "Sin plan de pagos" (tiene saldo pero no cuotas con fecha) o "—".
        /// </summary>
        public static string TextoProximaCuota(PresupuestoDetalleDto p, DateTime hoy)
        {
            if (EstaSaldado(p)) return "✓ Saldado";
            var c = ProximaCuota(p);
            if (c == null)
                return p.SaldoRestante > Tolerancia ? "Sin plan de pagos" : "—";

            var (fecha, faltante) = c.Value;
            string monto = "$ " + faltante.ToString("N2", EsAR);
            if (fecha < hoy.Date) return $"⚠ Vencida {fecha:dd/MM} · {monto}";
            if (fecha == hoy.Date) return $"Hoy · {monto}";
            return $"{fecha:dd/MM} · {monto}";
        }

        /// <summary>
        /// Descripción en una línea para el listado: la primera prestación y cuántas más hay
        /// ("Tratamiento multirradicular (dos conductos) + 1 más"). Si la descripción no tiene el
        /// formato de prestaciones, la primera línea sin viñeta.
        /// </summary>
        public static string ResumirDescripcion(string? descripcion)
        {
            if (string.IsNullOrWhiteSpace(descripcion)) return string.Empty;

            var (prestaciones, _) = PresupuestoPdfGenerator.ParsearPrestaciones(descripcion);
            if (prestaciones.Count > 0)
            {
                string primera = prestaciones[0].nombre.Trim();
                return prestaciones.Count == 1 ? primera : $"{primera} + {prestaciones.Count - 1} más";
            }

            var lineas = descripcion.Split('\n')
                .Select(l => l.Trim().TrimStart('•', '-', '*').Trim())
                .Where(l => l.Length > 0)
                .ToList();
            if (lineas.Count == 0) return string.Empty;
            return lineas.Count == 1 ? lineas[0] : $"{lineas[0]} + {lineas.Count - 1} más";
        }

        /// <summary>
        /// Cuotas por cobrar para el panel "Próximos vencimientos": primero las vencidas impagas y
        /// después las que vencen en los próximos <paramref name="dias"/> días, ordenadas por fecha.
        /// </summary>
        public static List<VencimientoProximoDto> ProximosVencimientos(
            IEnumerable<PresupuestoDetalleDto>? listado, DateTime hoy, int dias = DiasProximosVencimientos, int maximo = 6)
        {
            var dia = hoy.Date;
            var limite = dia.AddDays(dias);
            return (listado ?? Enumerable.Empty<PresupuestoDetalleDto>())
                .Where(p => p != null)
                .SelectMany(p => CuotasImpagas(p)
                    .Where(c => c.fecha <= limite)
                    .Select(c => new VencimientoProximoDto
                    {
                        IdPresupuesto = p.Id,
                        Cliente = p.Cliente,
                        Fecha = c.fecha,
                        Monto = c.faltante,
                        Hoy = dia
                    }))
                .OrderBy(v => v.Fecha)
                .ThenBy(v => v.Cliente, StringComparer.CurrentCultureIgnoreCase)
                .Take(maximo)
                .ToList();
        }

        /// <summary>Cantidad total de cuotas (vencidas + próximas) que entrarían en el panel, sin el tope.</summary>
        public static int ContarVencimientos(IEnumerable<PresupuestoDetalleDto>? listado, DateTime hoy, int dias = DiasProximosVencimientos) =>
            (listado ?? Enumerable.Empty<PresupuestoDetalleDto>())
                .Where(p => p != null)
                .Sum(p => CuotasImpagas(p).Count(c => c.fecha <= hoy.Date.AddDays(dias)));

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
