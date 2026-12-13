using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using BudgetManager.Models.DTOs;

namespace BudgetManager.Services
{
    /// <summary>Situación de una cuota del plan de pagos.</summary>
    public enum EstadoCuota
    {
        /// <summary>Pagada completa.</summary>
        Pagada,
        /// <summary>Tiene algo pagado, falta el resto y todavía no venció.</summary>
        Parcial,
        /// <summary>Ya venció y falta pagar (todo o una parte).</summary>
        Vencida,
        /// <summary>Todavía no venció y no tiene pagos.</summary>
        PorVencer
    }

    /// <summary>Una cuota con lo que se le aplicó de los pagos.</summary>
    public class CuotaEstadoDto
    {
        public string Concepto { get; set; } = string.Empty;
        public DateTime Fecha { get; set; }
        public decimal Monto { get; set; }
        public decimal Pagado { get; set; }
        public decimal Falta { get; set; }
        public EstadoCuota Estado { get; set; }

        public string TextoEstado => EstadoCuentas.TextoEstado(Estado, Pagado);
        public string FechaTexto => Fecha.ToString("dd/MM/yyyy");
        public string MontoTexto => EstadoCuentas.Pesos(Monto);
        public string PagadoTexto => Pagado > 0 ? EstadoCuentas.Pesos(Pagado) : "—";
        public string FaltaTexto => Falta > 0 ? EstadoCuentas.Pesos(Falta) : "—";
    }

    /// <summary>Una fila de la pestaña "Por paciente" (un presupuesto) con su plan de cuotas.</summary>
    public class CuentaPacienteDto
    {
        public int IdPresupuesto { get; set; }
        public int IdCliente { get; set; }
        public string Cliente { get; set; } = string.Empty;
        public string Dni { get; set; } = string.Empty;
        public string Descripcion { get; set; } = string.Empty;
        public string DescripcionCompleta { get; set; } = string.Empty;
        public decimal MontoTotal { get; set; }
        public decimal Pagado { get; set; }
        /// <summary>Lo que falta pagar (nunca negativo).</summary>
        public decimal Saldo { get; set; }
        /// <summary>Lo pagado de más, si lo hay.</summary>
        public decimal SaldoAFavor { get; set; }
        public decimal Atrasado { get; set; }
        public int PorcentajePagado { get; set; }
        public string ProximaCuota { get; set; } = string.Empty;
        /// <summary>"Saldado", "Atrasado", "AlDia" o "SinPagos" (colorea la fila).</summary>
        public string EstadoCobro { get; set; } = string.Empty;
        public bool TienePlan => Cuotas.Count > 0;
        public List<CuotaEstadoDto> Cuotas { get; set; } = new();

        public string MontoTotalTexto => EstadoCuentas.Pesos(MontoTotal);
        public string PagadoTexto => EstadoCuentas.Pesos(Pagado);
        public string SaldoTexto => SaldoAFavor > 0 ? "A favor " + EstadoCuentas.Pesos(SaldoAFavor) : EstadoCuentas.Pesos(Saldo);
        public string AtrasadoTexto => Atrasado > 0 ? EstadoCuentas.Pesos(Atrasado) : "—";
        public string AvanceTexto => $"{PorcentajePagado} %";
        public string SinPlanTexto => TienePlan ? string.Empty : "Este presupuesto no tiene plan de cuotas con fechas.";
    }

    /// <summary>Una columna de la pestaña "Por mes".</summary>
    public class MesCobranzaDto
    {
        public int Anio { get; set; }
        public int Mes { get; set; }
        /// <summary>"Dic 2026", "Antes" (todo lo anterior a la ventana) o "Después" (todo lo posterior).</summary>
        public string Titulo { get; set; } = string.Empty;
        public bool EsAnterior { get; set; }
        public bool EsPosterior { get; set; }
        public bool EsMesActual { get; set; }

        /// <summary>Suma de las cuotas que vencen en el mes.</summary>
        public decimal Esperado { get; set; }
        /// <summary>Lo que de esas cuotas ya está pagado.</summary>
        public decimal Pagado { get; set; }
        /// <summary>Lo que falta de esas cuotas.</summary>
        public decimal Falta { get; set; }
        /// <summary>Lo que falta de cuotas ya vencidas (meses pasados o días pasados del mes actual).</summary>
        public decimal Vencido { get; set; }
    }

    /// <summary>Una celda (presupuesto × mes) de la pestaña "Por mes".</summary>
    public class CeldaMesDto
    {
        public decimal Monto { get; set; }
        public decimal Pagado { get; set; }
        public decimal Falta { get; set; }
        /// <summary>"" (sin cuotas), "Pagada", "Parcial", "Vencida" o "PorVencer".</summary>
        public string Estado { get; set; } = string.Empty;
        public string Texto { get; set; } = string.Empty;
        public string Detalle { get; set; } = string.Empty;
    }

    /// <summary>Una fila (presupuesto) de la pestaña "Por mes". La última fila es el total.</summary>
    public class FilaCalendarioDto
    {
        public int IdPresupuesto { get; set; }
        public string Cliente { get; set; } = string.Empty;
        public bool EsTotal { get; set; }
        public List<CeldaMesDto> Celdas { get; set; } = new();
        public decimal Falta { get; set; }
        public string FaltaTexto => Falta > 0 ? EstadoCuentas.Pesos(Falta) : "—";
    }

    /// <summary>Números del encabezado de la ventana.</summary>
    public class ResumenEstadoCuentasDto
    {
        public decimal SaldoTotal { get; set; }
        public decimal Atrasado { get; set; }
        /// <summary>Lo que falta de las cuotas que vencen este mes (vencidas o no).</summary>
        public decimal ACobrarEsteMes { get; set; }
        /// <summary>Lo que falta de las cuotas de los 3 meses siguientes al actual.</summary>
        public decimal ACobrarProximos3Meses { get; set; }
        public int PresupuestosConSaldo { get; set; }
        public int PacientesConSaldo { get; set; }
        public int PacientesAtrasados { get; set; }
        public int PresupuestosSinPlan { get; set; }
        public decimal SaldoSinPlan { get; set; }
    }

    /// <summary>Resultado de la pestaña "Por mes".</summary>
    public class CalendarioCobranzaDto
    {
        public List<MesCobranzaDto> Meses { get; set; } = new();
        /// <summary>Una fila por presupuesto con plan; la última es el TOTAL.</summary>
        public List<FilaCalendarioDto> Filas { get; set; } = new();
    }

    /// <summary>
    /// Cálculos de la ventana "Estado de cuentas". Clase pura (sin WPF ni base) para testearla.
    ///
    /// Igual que en el encabezado (ver <see cref="PanelDelDia"/>), los pagos no se asignan a una
    /// cuota en particular: se aplican a las cuotas en orden de vencimiento. Así los números de
    /// esta ventana coinciden con las tarjetas de la pantalla principal.
    /// </summary>
    public static class EstadoCuentas
    {
        private const decimal Tolerancia = 0.01m;
        private static readonly CultureInfo EsAR = new("es-AR");

        /// <summary>Meses antes del actual que muestra la pestaña "Por mes".</summary>
        public const int MesesAtras = 3;
        /// <summary>Meses después del actual que muestra la pestaña "Por mes".</summary>
        public const int MesesAdelante = 6;

        // Fijos (no de la cultura): según la versión de Windows, septiembre puede salir "sept.".
        private static readonly string[] MesesCortos = { "Ene", "Feb", "Mar", "Abr", "May", "Jun", "Jul", "Ago", "Sep", "Oct", "Nov", "Dic" };

        public static string Pesos(decimal valor) => "$ " + valor.ToString("N2", EsAR);

        public static string TextoEstado(EstadoCuota estado, decimal pagado) => estado switch
        {
            EstadoCuota.Pagada => "✓ Pagada",
            EstadoCuota.Parcial => "Pago parcial",
            EstadoCuota.Vencida => pagado > 0 ? "⚠ Vencida (parcial)" : "⚠ Vencida",
            _ => "Por vencer"
        };

        public static EstadoCuota Clasificar(DateTime fecha, decimal pagado, decimal falta, DateTime hoy)
        {
            if (falta <= Tolerancia) return EstadoCuota.Pagada;
            if (fecha.Date < hoy.Date) return EstadoCuota.Vencida;
            return pagado > Tolerancia ? EstadoCuota.Parcial : EstadoCuota.PorVencer;
        }

        /// <summary>Plan de cuotas del presupuesto con lo pagado aplicado en orden de vencimiento.</summary>
        public static List<CuotaEstadoDto> CuotasDe(PresupuestoDetalleDto? p, DateTime hoy)
        {
            var lista = new List<CuotaEstadoDto>();
            if (p?.Cuotas == null) return lista;

            decimal restante = Math.Max(0m, p.TotalPagado);
            int numero = 0;
            foreach (var c in p.Cuotas.Where(c => c.FechaLimite.HasValue && c.Monto > 0).OrderBy(c => c.FechaLimite))
            {
                decimal pagado = Math.Min(c.Monto, restante);
                restante -= pagado;
                decimal falta = c.Monto - pagado;
                if (falta <= Tolerancia) { falta = 0m; pagado = c.Monto; }

                var fecha = c.FechaLimite!.Value.Date;
                lista.Add(new CuotaEstadoDto
                {
                    Concepto = string.IsNullOrWhiteSpace(c.Concepto)
                        ? (numero == 0 ? "Pago inicial" : $"Cuota {numero}")
                        : c.Concepto.Trim(),
                    Fecha = fecha,
                    Monto = c.Monto,
                    Pagado = pagado,
                    Falta = falta,
                    Estado = Clasificar(fecha, pagado, falta, hoy)
                });
                numero++;
            }
            return lista;
        }

        /// <summary>
        /// Filas de la pestaña "Por paciente". Orden: primero los atrasados (más atraso arriba),
        /// después los que tienen saldo y al final los saldados; dentro de cada grupo, por nombre.
        /// </summary>
        public static List<CuentaPacienteDto> Cuentas(IEnumerable<PresupuestoDetalleDto>? listado, DateTime hoy)
        {
            return (listado ?? Enumerable.Empty<PresupuestoDetalleDto>())
                .Where(p => p != null)
                .Select(p =>
                {
                    var cuotas = CuotasDe(p, hoy);
                    decimal saldo = Math.Max(0m, p.MontoTotal - p.TotalPagado);
                    return new CuentaPacienteDto
                    {
                        IdPresupuesto = p.Id,
                        IdCliente = p.IdCliente,
                        Cliente = p.Cliente ?? string.Empty,
                        Dni = p.Dni ?? string.Empty,
                        Descripcion = PanelDelDia.ResumirDescripcion(p.Descripcion),
                        DescripcionCompleta = p.Descripcion ?? string.Empty,
                        MontoTotal = p.MontoTotal,
                        Pagado = p.TotalPagado,
                        Saldo = saldo,
                        SaldoAFavor = Math.Max(0m, p.TotalPagado - p.MontoTotal),
                        Atrasado = PanelDelDia.MontoAtrasado(p, hoy),
                        PorcentajePagado = PanelDelDia.PorcentajePagado(p),
                        ProximaCuota = PanelDelDia.TextoProximaCuota(p, hoy),
                        EstadoCobro = PanelDelDia.CalcularEstadoCobro(p, hoy).ToString(),
                        Cuotas = cuotas
                    };
                })
                .OrderBy(c => c.Atrasado > Tolerancia ? 0 : c.Saldo > Tolerancia ? 1 : 2)
                .ThenByDescending(c => c.Atrasado)
                .ThenBy(c => c.Cliente, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }

        /// <summary>Filtro de la pestaña "Por paciente" (texto en nombre, DNI o descripción).</summary>
        public static bool CumpleFiltro(CuentaPacienteDto c, string? texto, bool soloConSaldo, bool soloAtrasados)
        {
            if (soloConSaldo && c.Saldo <= Tolerancia) return false;
            if (soloAtrasados && c.Atrasado <= Tolerancia) return false;
            if (string.IsNullOrWhiteSpace(texto)) return true;

            var t = texto.Trim();
            var cmp = CultureInfo.CurrentCulture.CompareInfo;
            const CompareOptions opciones = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;
            return cmp.IndexOf(c.Cliente, t, opciones) >= 0
                || cmp.IndexOf(c.Dni, t, opciones) >= 0
                || cmp.IndexOf(c.DescripcionCompleta, t, opciones) >= 0;
        }

        public static ResumenEstadoCuentasDto Resumen(IEnumerable<PresupuestoDetalleDto>? listado, DateTime hoy)
        {
            var items = (listado ?? Enumerable.Empty<PresupuestoDetalleDto>()).Where(p => p != null).ToList();
            var inicioMes = new DateTime(hoy.Year, hoy.Month, 1);
            var inicioSiguiente = inicioMes.AddMonths(1);
            var finProximos = inicioSiguiente.AddMonths(3);

            var r = new ResumenEstadoCuentasDto();
            var conSaldo = new HashSet<int>();
            var atrasados = new HashSet<int>();
            foreach (var p in items)
            {
                decimal saldo = Math.Max(0m, p.MontoTotal - p.TotalPagado);
                r.SaldoTotal += saldo;
                if (saldo > Tolerancia)
                {
                    r.PresupuestosConSaldo++;
                    conSaldo.Add(p.IdCliente);
                }

                decimal atrasado = PanelDelDia.MontoAtrasado(p, hoy);
                r.Atrasado += atrasado;
                if (atrasado > Tolerancia) atrasados.Add(p.IdCliente);

                var cuotas = CuotasDe(p, hoy);
                if (cuotas.Count == 0 && saldo > Tolerancia)
                {
                    r.PresupuestosSinPlan++;
                    r.SaldoSinPlan += saldo;
                }
                r.ACobrarEsteMes += cuotas.Where(c => c.Fecha >= inicioMes && c.Fecha < inicioSiguiente).Sum(c => c.Falta);
                r.ACobrarProximos3Meses += cuotas.Where(c => c.Fecha >= inicioSiguiente && c.Fecha < finProximos).Sum(c => c.Falta);
            }
            r.PacientesConSaldo = conSaldo.Count;
            r.PacientesAtrasados = atrasados.Count;
            return r;
        }

        /// <summary>
        /// Pestaña "Por mes": columnas desde <paramref name="mesesAtras"/> meses antes del actual hasta
        /// <paramref name="mesesAdelante"/> después. Lo anterior se junta en "Antes" y lo posterior en
        /// "Después" (solo si hay algo), así los totales cierran con el saldo. Solo entran los
        /// presupuestos con plan de cuotas que tengan algo en la ventana o algo pendiente.
        /// </summary>
        public static CalendarioCobranzaDto Calendario(
            IEnumerable<PresupuestoDetalleDto>? listado, DateTime hoy,
            int mesesAtras = MesesAtras, int mesesAdelante = MesesAdelante)
        {
            var dia = hoy.Date;
            var inicioActual = new DateTime(dia.Year, dia.Month, 1);
            var desde = inicioActual.AddMonths(-mesesAtras);
            var hasta = inicioActual.AddMonths(mesesAdelante + 1); // exclusivo

            var cuentas = (listado ?? Enumerable.Empty<PresupuestoDetalleDto>())
                .Where(p => p != null)
                .Select(p => (p, cuotas: CuotasDe(p, dia)))
                .Where(x => x.cuotas.Count > 0)
                .Where(x => x.cuotas.Any(c => c.Falta > 0) || x.cuotas.Any(c => c.Fecha >= desde && c.Fecha < hasta))
                .OrderBy(x => x.p.Cliente, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(x => x.p.Id)
                .ToList();

            bool hayAntes = cuentas.Any(x => x.cuotas.Any(c => c.Fecha < desde && c.Falta > 0));
            bool hayDespues = cuentas.Any(x => x.cuotas.Any(c => c.Fecha >= hasta));

            var meses = new List<MesCobranzaDto>();
            if (hayAntes)
                meses.Add(new MesCobranzaDto { Titulo = "Antes", EsAnterior = true });
            for (var m = desde; m < hasta; m = m.AddMonths(1))
            {
                meses.Add(new MesCobranzaDto
                {
                    Anio = m.Year,
                    Mes = m.Month,
                    Titulo = $"{MesesCortos[m.Month - 1]} {m.Year}",
                    EsMesActual = m == inicioActual
                });
            }
            if (hayDespues)
                meses.Add(new MesCobranzaDto { Titulo = "Después", EsPosterior = true });

            int IndiceDe(DateTime fecha)
            {
                if (fecha < desde) return hayAntes ? 0 : -1;
                if (fecha >= hasta) return hayDespues ? meses.Count - 1 : -1;
                int i = (fecha.Year - desde.Year) * 12 + fecha.Month - desde.Month;
                return i + (hayAntes ? 1 : 0);
            }

            var resultado = new CalendarioCobranzaDto { Meses = meses };
            foreach (var (p, cuotas) in cuentas)
            {
                var fila = new FilaCalendarioDto
                {
                    IdPresupuesto = p.Id,
                    Cliente = $"{p.Cliente} · N° {p.Id}",
                    Celdas = meses.Select(_ => new CeldaMesDto()).ToList()
                };

                var conVencida = new bool[meses.Count];
                foreach (var c in cuotas)
                {
                    if (c.Fecha < desde && c.Falta <= 0) continue; // cuotas viejas ya pagadas: no hace falta mostrarlas
                    int i = IndiceDe(c.Fecha);
                    if (i < 0) continue;
                    var celda = fila.Celdas[i];
                    celda.Monto += c.Monto;
                    celda.Pagado += c.Pagado;
                    celda.Falta += c.Falta;
                    celda.Detalle += (celda.Detalle.Length > 0 ? "\n" : "") +
                                     $"{c.Concepto} · vence {c.FechaTexto} · {Pesos(c.Monto)} · {c.TextoEstado}";
                    if (c.Estado == EstadoCuota.Vencida) conVencida[i] = true;

                    var mes = meses[i];
                    mes.Esperado += c.Monto;
                    mes.Pagado += c.Pagado;
                    mes.Falta += c.Falta;
                    if (c.Estado == EstadoCuota.Vencida) mes.Vencido += c.Falta;
                }

                for (int i = 0; i < fila.Celdas.Count; i++)
                {
                    var celda = fila.Celdas[i];
                    if (celda.Monto <= 0) continue;
                    // El estado "peor" de las cuotas de la celda: vencida > parcial > por vencer > pagada.
                    celda.Estado = celda.Falta <= Tolerancia ? EstadoCuota.Pagada.ToString()
                        : conVencida[i] ? EstadoCuota.Vencida.ToString()
                        : celda.Pagado > Tolerancia ? EstadoCuota.Parcial.ToString()
                        : EstadoCuota.PorVencer.ToString();
                    celda.Texto = celda.Falta > 0 ? Pesos(celda.Falta) : "✓ " + Pesos(celda.Monto);
                }

                fila.Falta = fila.Celdas.Sum(c => c.Falta);
                resultado.Filas.Add(fila);
            }

            // Fila de totales: lo que falta en cada mes (o lo esperado si todo está pagado).
            var total = new FilaCalendarioDto { Cliente = "TOTAL", EsTotal = true };
            foreach (var mes in meses)
            {
                total.Celdas.Add(new CeldaMesDto
                {
                    Monto = mes.Esperado,
                    Pagado = mes.Pagado,
                    Falta = mes.Falta,
                    Estado = mes.Esperado <= 0 ? string.Empty : mes.Vencido > Tolerancia ? "Vencida" : mes.Falta > Tolerancia ? "PorVencer" : "Pagada",
                    Texto = mes.Esperado <= 0 ? string.Empty : mes.Falta > 0 ? Pesos(mes.Falta) : "✓ " + Pesos(mes.Esperado),
                    Detalle = mes.Esperado <= 0 ? string.Empty :
                        $"{mes.Titulo}\nEsperado: {Pesos(mes.Esperado)}\nPagado: {Pesos(mes.Pagado)}\nFalta: {Pesos(mes.Falta)}" +
                        (mes.Vencido > 0 ? $"\nVencido sin pagar: {Pesos(mes.Vencido)}" : string.Empty)
                });
            }
            total.Falta = meses.Sum(m => m.Falta);
            resultado.Filas.Add(total);
            return resultado;
        }

        // ------------------------------------------------------------------
        //  Exportación a Excel (CSV con ; y UTF-8, como el reporte de ingresos)
        // ------------------------------------------------------------------

        public static string ConstruirCsv(
            ResumenEstadoCuentasDto resumen,
            IEnumerable<CuentaPacienteDto> cuentas,
            CalendarioCobranzaDto calendario,
            DateTime hoy)
        {
            string N(decimal v) => v.ToString("0.00", EsAR);
            var sb = new StringBuilder();
            sb.AppendLine($"Estado de cuentas al {hoy:dd/MM/yyyy}");
            sb.AppendLine();
            sb.AppendLine("RESUMEN");
            sb.AppendLine($"Saldo pendiente total;{N(resumen.SaldoTotal)}");
            sb.AppendLine($"Atrasado;{N(resumen.Atrasado)}");
            sb.AppendLine($"A cobrar este mes;{N(resumen.ACobrarEsteMes)}");
            sb.AppendLine($"A cobrar los próximos 3 meses;{N(resumen.ACobrarProximos3Meses)}");
            sb.AppendLine($"Presupuestos con saldo;{resumen.PresupuestosConSaldo}");
            sb.AppendLine();

            var lista = cuentas?.ToList() ?? new List<CuentaPacienteDto>();
            sb.AppendLine("POR PACIENTE");
            sb.AppendLine("N°;Paciente;DNI;Descripción;Total;Pagado;Saldo;Atrasado;% pagado;Próxima cuota");
            foreach (var c in lista)
                sb.AppendLine(string.Join(";", c.IdPresupuesto, Csv(c.Cliente), Csv(c.Dni), Csv(c.Descripcion),
                    N(c.MontoTotal), N(c.Pagado), N(c.Saldo), N(c.Atrasado), c.PorcentajePagado, Csv(c.ProximaCuota)));
            sb.AppendLine();

            sb.AppendLine("CUOTAS");
            sb.AppendLine("N°;Paciente;Cuota;Vence;Monto;Pagado;Falta;Estado");
            foreach (var c in lista)
                foreach (var q in c.Cuotas)
                    sb.AppendLine(string.Join(";", c.IdPresupuesto, Csv(c.Cliente), Csv(q.Concepto), q.FechaTexto,
                        N(q.Monto), N(q.Pagado), N(q.Falta), Csv(q.TextoEstado)));
            sb.AppendLine();

            sb.AppendLine("POR MES (lo que falta cobrar de las cuotas de cada mes)");
            var meses = calendario?.Meses ?? new List<MesCobranzaDto>();
            sb.AppendLine("Paciente;" + string.Join(";", meses.Select(m => Csv(m.Titulo))) + ";Total que falta");
            foreach (var f in calendario?.Filas ?? new List<FilaCalendarioDto>())
                sb.AppendLine(Csv(f.Cliente) + ";" + string.Join(";", f.Celdas.Select(c => c.Monto > 0 ? N(c.Falta) : "")) + ";" + N(f.Falta));
            sb.AppendLine();
            sb.AppendLine("Mes;Esperado;Pagado;Falta;Vencido sin pagar");
            foreach (var m in meses)
                sb.AppendLine($"{Csv(m.Titulo)};{N(m.Esperado)};{N(m.Pagado)};{N(m.Falta)};{N(m.Vencido)}");
            return sb.ToString();
        }

        private static string Csv(string? valor)
        {
            if (string.IsNullOrEmpty(valor)) return string.Empty;
            var v = valor.Replace("\r", " ").Replace("\n", " ");
            return v.IndexOfAny(new[] { ';', '"' }) >= 0 ? "\"" + v.Replace("\"", "\"\"") + "\"" : v;
        }
    }
}
