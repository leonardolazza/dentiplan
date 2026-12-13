using System;
using System.Collections.Generic;
using System.Linq;

namespace BudgetManager.Models.DTOs
{
    public class PresupuestoDto
    {
        public int Id { get; set; }
        public int IdCliente { get; set; }
        public string Descripcion { get; set; } = string.Empty;
        public decimal MontoTotal { get; set; }
        public int MesAviso { get; set; }
        public string? Tratamiento { get; set; }
        public string? Estado { get; set; }
        public string? Doctor { get; set; }
        public int ValidezDias { get; set; } = 15;
        public DateTime FechaCreacion { get; set; } = DateTime.Today;
        public bool Activo { get; set; } = true;

        /// <summary>Indica si el presupuesto está en estado "Presupuestado" y ya venció su plazo de validez.</summary>
        public bool EstaVencido => EvaluarVencimiento(Estado, FechaCreacion, ValidezDias, DateTime.Today);

        public static bool EvaluarVencimiento(string? estado, DateTime fechaCreacion, int validezDias, DateTime hoy)
        {
            if (fechaCreacion == default || validezDias <= 0) return false;
            if (!string.Equals(estado?.Trim(), "Presupuestado", StringComparison.OrdinalIgnoreCase)) return false;
            return hoy.Date > fechaCreacion.Date.AddDays(validezDias);
        }
    }

    public class PresupuestoDetalleDto
    {
        public int Id { get; set; }
        public int IdCliente { get; set; }
        public string? Dni { get; set; }
        public string Cliente { get; set; } = string.Empty;
        public string Contacto { get; set; } = string.Empty;
        public string Descripcion { get; set; } = string.Empty;
        public string? Estado { get; set; }
        public int ValidezDias { get; set; } = 15;
        public DateTime FechaCreacion { get; set; } = DateTime.Today;
        public decimal MontoTotal { get; set; }
        public decimal TotalPagado { get; set; }
        public decimal SaldoRestante => MontoTotal - TotalPagado;
        /// <summary>
        /// Saldo crudo del presupuesto: MontoTotal - TotalPagado. Es un cálculo directo y
        /// PUEDE SER NEGATIVO cuando hubo un pago de más (saldo a favor del cliente).
        /// NO representa "lo que el cliente debe": para eso usar
        /// <see cref="CalculadoraSaldos.CalcularSaldo"/> / <see cref="SaldoPresupuestoDto"/>
        /// (SaldoPendiente &gt;= 0, SaldoAFavor &gt;= 0). Los consumidores que necesiten
        /// pendiente/a-favor deben usar SaldoPresupuestoDto; este campo queda solo para
        /// listados/alertas que ya filtran con &gt; 0.01m (ID-025).
        /// </summary>
        public int MesAviso { get; set; }

        /// <summary>
        /// Plan de pagos (fecha y monto de cada cuota activa). Lo carga el listado general para
        /// calcular pagos atrasados y vencimientos de la semana (ver <c>Services.PanelDelDia</c>).
        /// </summary>
        public List<CuotaResumenDto> Cuotas { get; set; } = new();

        /// <summary>
        /// Saldo listo para mostrar en el listado: "$ 1.234,00" si el cliente debe, o
        /// "A favor $ 500,00" si pagó de más. Nunca muestra un "-X" (ID-012). Para ordenar
        /// la columna se sigue usando <see cref="SaldoRestante"/> (numérico).
        /// </summary>
        public string SaldoRestanteTexto => SaldoRestante >= 0
            ? "$ " + Helpers.DecimalExtensions.FormatMonto(SaldoRestante)
            : "A favor $ " + Helpers.DecimalExtensions.FormatMonto(-SaldoRestante);

        /// <summary>Indica si el presupuesto está en estado "Presupuestado" y ya superó su fecha de validez.</summary>
        public bool EstaVencido => PresupuestoDto.EvaluarVencimiento(Estado, FechaCreacion, ValidezDias, DateTime.Today);

        /// <summary>Texto amigable del estado para el listado principal (marca "Vencido" si corresponde).</summary>
        public string EstadoVisual => EstaVencido ? "⚠ Vencido" : (string.IsNullOrWhiteSpace(Estado) ? "Presupuestado" : Estado);

        // ---- Columnas del listado (ver Services.PanelDelDia) ----

        /// <summary>Descripción en una línea: primera prestación + "N más". La completa va en el tooltip.</summary>
        public string DescripcionCorta => Services.PanelDelDia.ResumirDescripcion(Descripcion);

        /// <summary>Porcentaje pagado (0 a 100) para la barra de avance.</summary>
        public int PorcentajePagado => Services.PanelDelDia.PorcentajePagado(this);
        public string TextoAvance => $"{PorcentajePagado} %";
        public string TooltipPagado =>
            $"Pagado $ {Helpers.DecimalExtensions.FormatMonto(TotalPagado)} de $ {Helpers.DecimalExtensions.FormatMonto(MontoTotal)} ({PorcentajePagado} %)";

        /// <summary>"Saldado", "Atrasado", "AlDia" o "SinPagos": colorea la barra de avance.</summary>
        public string EstadoCobro => Services.PanelDelDia.CalcularEstadoCobro(this, DateTime.Today).ToString();

        /// <summary>Próxima cuota a cobrar ("15/12 · $ 60.855,00", "⚠ Vencida 08/12 · …", "✓ Saldado").</summary>
        public string ProximaCuotaTexto => Services.PanelDelDia.TextoProximaCuota(this, DateTime.Today);

        /// <summary>Para ordenar la columna "Próxima cuota" (sin cuota pendiente = al final).</summary>
        public DateTime ProximaCuotaOrden => Services.PanelDelDia.ProximaCuota(this)?.fecha ?? DateTime.MaxValue;
    }

    /// <summary>Una cuota por cobrar del panel "Próximos vencimientos".</summary>
    public class VencimientoProximoDto
    {
        public int IdPresupuesto { get; set; }
        public string Cliente { get; set; } = string.Empty;
        public DateTime Fecha { get; set; }
        public decimal Monto { get; set; }
        /// <summary>Fecha de referencia ("hoy") con la que se armó el panel.</summary>
        public DateTime Hoy { get; set; } = DateTime.Today;

        public bool Vencida => Fecha.Date < Hoy.Date;

        /// <summary>"Vencida 08/12", "Hoy", "Mañana" o "Vie 12/12".</summary>
        public string TextoFecha
        {
            get
            {
                var dias = (Fecha.Date - Hoy.Date).Days;
                if (dias < 0) return $"Vencida {Fecha:dd/MM}";
                if (dias == 0) return "Hoy";
                if (dias == 1) return "Mañana";
                var cultura = new System.Globalization.CultureInfo("es-AR");
                string dia = cultura.DateTimeFormat.GetAbbreviatedDayName(Fecha.DayOfWeek).TrimEnd('.');
                return $"{char.ToUpper(dia[0])}{dia.Substring(1)} {Fecha:dd/MM}";
            }
        }

        public string TextoMonto => "$ " + Helpers.DecimalExtensions.FormatMonto(Monto);
    }

    /// <summary>
    /// KPIs resumidos para el dashboard superior de la pantalla principal.
    /// </summary>
    public class ResumenDashboardDto
    {
        public decimal CobradoMesActual { get; set; }
        public decimal SaldoPendienteTotal { get; set; }
        public int PresupuestosActivos { get; set; }
        public int PresupuestosSaldados { get; set; }
        public int PresupuestosVencidos { get; set; }

        /// <summary>Presupuestos con saldo pendiente (para la tarjeta "Saldo pendiente").</summary>
        public int PresupuestosConSaldo { get; set; }

        /// <summary>Cobrado el mes anterior y su nombre ("noviembre"), para la comparación.</summary>
        public decimal CobradoMesAnterior { get; set; }
        public string NombreMesAnterior { get; set; } = string.Empty;

        /// <summary>Ingresos de los últimos 6 meses (el último es el mes actual), para la barrita.</summary>
        public List<IngresoMensualDto> UltimosMeses { get; set; } = new();

        /// <summary>Pacientes con pagos atrasados y cuánto suman.</summary>
        public int PacientesAtrasados { get; set; }
        public decimal MontoAtrasado { get; set; }

        /// <summary>Cuotas vencidas sin pagar.</summary>
        public int CuotasVencidas { get; set; }

        /// <summary>Cuotas sin pagar que vencen en los próximos 7 días y cuánto suman.</summary>
        public int CuotasSemana { get; set; }
        public decimal MontoSemana { get; set; }

        /// <summary>Panel "Próximos vencimientos": las primeras cuotas por cobrar (vencidas y de los próximos 14 días).</summary>
        public List<VencimientoProximoDto> ProximosVencimientos { get; set; } = new();

        /// <summary>Total de cuotas que entrarían en el panel (para el "y N más").</summary>
        public int TotalProximosVencimientos { get; set; }
    }

    public class CreatePresupuestoDto
    {
        public int IdCliente { get; set; }
        public string Descripcion { get; set; } = string.Empty;
        public decimal MontoTotal { get; set; }
        public int MesAviso { get; set; }
        public string? Tratamiento { get; set; }
        public string? Estado { get; set; }
        public string? Doctor { get; set; }
        public int ValidezDias { get; set; } = 15;
    }

    public class UpdatePresupuestoDto
    {
        public int Id { get; set; }
        public int IdCliente { get; set; }
        public string? NuevoNombre { get; set; }
        public string? NuevoContacto { get; set; }
        public string? NuevoDni { get; set; }
        public string Descripcion { get; set; } = string.Empty;
        public decimal MontoTotal { get; set; }
        public int MesAviso { get; set; }
        public string? Tratamiento { get; set; }
        public string? Estado { get; set; }
        public string? Doctor { get; set; }
        public int ValidezDias { get; set; } = 15;
        public List<CreateCuotaDto> Cuotas { get; set; } = new List<CreateCuotaDto>();
    }

    public class CreatePresupuestoUnificadoDto
    {
        public CreateClienteDto Cliente { get; set; } = new CreateClienteDto();
        public CreatePresupuestoDto Presupuesto { get; set; } = new CreatePresupuestoDto();
        public List<CreateCuotaDto> Cuotas { get; set; } = new List<CreateCuotaDto>();
    }

    /// <summary>
    /// Vista de agrupación de deudores por mes de aviso (<see cref="PresupuestoDetalleDto.MesAviso"/>).
    /// Se usa para pintar la sección "Deudores" del MainWindow con un Expander por mes.
    /// </summary>
    public class GrupoDeudorMes
    {
        /// <summary>Número de mes (1-12) según MesAviso del presupuesto.</summary>
        public int Mes { get; set; }

        /// <summary>Nombre del mes en español ("Enero", "Febrero", ...).</summary>
        public string MesNombre { get; set; } = string.Empty;

        /// <summary>True si este grupo corresponde al mes actual.</summary>
        public bool EsMesActual { get; set; }

        /// <summary>Deudores (presupuestos con saldo pendiente) de este mes.</summary>
        public List<PresupuestoDetalleDto> Deudores { get; set; } = new List<PresupuestoDetalleDto>();

        /// <summary>Total pendiente del mes (suma de <see cref="PresupuestoDetalleDto.SaldoRestante"/>).</summary>
        public decimal TotalPendiente => Deudores.Sum(d => d.SaldoRestante);

        /// <summary>Texto resumen para el encabezado del Expander: "Enero · 3 deudor(es) · $1.200,00".</summary>
        public string Resumen => $"{MesNombre} · {Deudores.Count} deudor(es) · {TotalPendiente:C2}";
    }
}
