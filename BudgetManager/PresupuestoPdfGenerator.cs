using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using BudgetManager.Models.DTOs;
using BudgetManager.Services.Implementations;

namespace BudgetManager
{
    /// <summary>
    /// Genera el PDF corporativo del presupuesto odontológico. El layout es secuencial y
    /// pagina automáticamente (encabezado/pie en cada página), de modo que la descripción
    /// y la tabla de cuotas nunca se cortan fuera de los márgenes.
    /// </summary>
    public static class PresupuestoPdfGenerator
    {
        public static void GenerarPdf(
            string filePath,
            string clienteNombre,
            string clienteContacto,
            string tratamiento,
            string doctor,
            string estado,
            int validezDias,
            string descripcion,
            decimal montoTotal,
            IEnumerable<CuotaDto> cuotas,
            string? clienteDni = null,
            int? numeroPresupuesto = null,
            DateTime? fechaEmision = null)
        {
            var culture = CultureInfo.CreateSpecificCulture("es-AR");
            var emision = (fechaEmision ?? DateTime.Today).Date;

            using (var document = new PdfDocument())
            {
                document.Info.Title = "Presupuesto odontológico";
                document.Info.Author = "DentiPlan";

                string subtitulo = numeroPresupuesto.HasValue
                    ? $"Presupuesto odontológico N° {numeroPresupuesto.Value}"
                    : "Presupuesto odontológico";
                var builder = new PdfBuilder(document, culture, "PRESUPUESTO", subtitulo);

                // ---- Datos del paciente (el estado interno no va: el paciente no lo necesita) ----
                builder.DrawSectionTitle("Datos del paciente");
                var datos = new List<(string, string)> { ("Paciente", clienteNombre) };
                if (!string.IsNullOrWhiteSpace(clienteDni)) datos.Add(("DNI", clienteDni!));
                if (!string.IsNullOrWhiteSpace(clienteContacto)) datos.Add(("Contacto", clienteContacto));
                if (!string.IsNullOrWhiteSpace(doctor)) datos.Add(("Profesional", doctor));
                datos.Add(("Validez", TextoValidez(emision, validezDias)));
                builder.DrawFieldTable(datos);

                // ---- Prestaciones: una fila por prestación con su importe ----
                var (prestaciones, observaciones) = ParsearPrestaciones(descripcion);
                builder.DrawSectionTitle("Prestaciones");
                if (prestaciones.Count > 0)
                {
                    double ancho = builder.ContentWidth;
                    builder.DrawGenericTable(
                        new[] { "Código", "Prestación", "Importe" },
                        new[] { 58, ancho - 58 - 105, 105 },
                        prestaciones.Select(p => new[]
                        {
                            p.codigo ?? "",
                            p.nombre,
                            p.importe.HasValue ? p.importe.Value.ToString("C2", culture) : ""
                        }).ToList(),
                        new[] { false, false, true },
                        cerrarConEspacio: false);
                    builder.DrawFilaTotal("TOTAL DEL PRESUPUESTO", montoTotal.ToString("C2", culture));
                }
                else
                {
                    // Descripción libre (sin el formato del catálogo): se muestra tal cual.
                    builder.DrawWrappedText(
                        string.IsNullOrWhiteSpace(descripcion) ? "(sin descripción)" : descripcion.Trim(),
                        builder.FontValue);
                    builder.DrawFilaTotal("TOTAL DEL PRESUPUESTO", montoTotal.ToString("C2", culture));
                }

                if (!string.IsNullOrWhiteSpace(observaciones))
                {
                    builder.DrawSectionTitle("Observaciones");
                    builder.DrawWrappedText(observaciones, builder.FontValue);
                }

                // ---- Plan de pagos (solo cuotas con monto) ----
                var cuotasConMonto = (cuotas ?? Array.Empty<CuotaDto>()).Where(c => c.Monto > 0).ToList();
                if (cuotasConMonto.Count > 0)
                {
                    builder.DrawSectionTitle("Plan de pagos");
                    builder.DrawCuotasTable(cuotasConMonto, montoTotal);
                }

                // ---- Conformidad y firmas: en la misma hoja que el presupuesto ----
                builder.DrawConformityAndSignatures();

                // ---- Anexo: cuadro de seguimiento para completar a mano, en hoja aparte ----
                builder.NewPage();
                builder.DrawSeguimientoPagos(montoTotal, 16);

                builder.FinalizeLastPage();
                document.Save(filePath);
            }
        }

        /// <summary>"08/12/2026 · válido hasta el 23/12/2026 (15 días)".</summary>
        public static string TextoValidez(DateTime emision, int validezDias)
        {
            int dias = validezDias > 0 ? validezDias : 15;
            return $"Emitido el {emision:dd/MM/yyyy} · válido hasta el {emision.AddDays(dias):dd/MM/yyyy} ({dias} días)";
        }

        private static readonly System.Text.RegularExpressions.Regex _regexPrestacion = new(
            @"^\s*[•\-\*]?\s*(?:(?<codigo>\d{1,2}\.\d{2})\s*-\s*)?(?<nombre>.+?)\s*\((?<importe>[\d\.]+,\d{2})\)\s*$");

        /// <summary>
        /// Separa la descripción del presupuesto en prestaciones ("• 03.02 - Nombre (235.084,00)",
        /// el formato que arma "+ Sumar") y observaciones (cualquier otra línea escrita a mano).
        /// </summary>
        public static (List<(string? codigo, string nombre, decimal? importe)> prestaciones, string observaciones)
            ParsearPrestaciones(string? descripcion)
        {
            var prestaciones = new List<(string?, string, decimal?)>();
            var otras = new List<string>();
            var esAr = CultureInfo.CreateSpecificCulture("es-AR");

            foreach (var linea in (descripcion ?? "").Replace("\r", "").Split('\n'))
            {
                if (string.IsNullOrWhiteSpace(linea)) continue;
                var m = _regexPrestacion.Match(linea);
                if (m.Success && decimal.TryParse(m.Groups["importe"].Value, NumberStyles.Number, esAr, out var importe))
                {
                    string? codigo = m.Groups["codigo"].Success ? m.Groups["codigo"].Value : null;
                    prestaciones.Add((codigo, m.Groups["nombre"].Value.Trim(), importe));
                }
                else
                {
                    otras.Add(linea.Trim());
                }
            }
            return (prestaciones, string.Join("\n", otras));
        }

        /// <summary>
        /// Concepto corto de un pago: "Tratamiento multirradicular (dos conductos) y 1 prestación más".
        /// </summary>
        public static string ConceptoDePago(int presupuestoId, string? descripcion, string? tratamientoRespaldo)
        {
            var (prestaciones, observaciones) = ParsearPrestaciones(descripcion);
            string detalle;
            if (prestaciones.Count > 0)
            {
                detalle = prestaciones[0].nombre;
                int resto = prestaciones.Count - 1;
                if (resto == 1) detalle += " y 1 prestación más";
                else if (resto > 1) detalle += $" y {resto} prestaciones más";
            }
            else
            {
                string primera = (observaciones.Split('\n').FirstOrDefault() ?? "").Trim();
                detalle = !string.IsNullOrWhiteSpace(primera) ? primera
                        : (string.IsNullOrWhiteSpace(tratamientoRespaldo) ? "tratamiento odontológico" : tratamientoRespaldo!.Trim());
                if (detalle.Length > 90) detalle = detalle.Substring(0, 90).TrimEnd() + "…";
            }
            return $"Pago a cuenta del presupuesto N° {presupuestoId}: {detalle}";
        }

        // ---------------- Monto en letras (para el recibo) ----------------

        private static readonly string[] _unidades =
        {
            "cero", "uno", "dos", "tres", "cuatro", "cinco", "seis", "siete", "ocho", "nueve",
            "diez", "once", "doce", "trece", "catorce", "quince", "dieciséis", "diecisiete", "dieciocho", "diecinueve",
            "veinte", "veintiuno", "veintidós", "veintitrés", "veinticuatro", "veinticinco", "veintiséis", "veintisiete", "veintiocho", "veintinueve"
        };
        private static readonly string[] _decenas = { "", "", "", "treinta", "cuarenta", "cincuenta", "sesenta", "setenta", "ochenta", "noventa" };
        private static readonly string[] _centenas = { "", "ciento", "doscientos", "trescientos", "cuatrocientos", "quinientos", "seiscientos", "setecientos", "ochocientos", "novecientos" };

        private static string MenorDeMil(int n)
        {
            if (n == 0) return "";
            if (n == 100) return "cien";
            var partes = new List<string>();
            if (n / 100 > 0) partes.Add(_centenas[n / 100]);
            int r = n % 100;
            if (r > 0)
                partes.Add(r < 30 ? _unidades[r] : _decenas[r / 10] + (r % 10 > 0 ? " y " + _unidades[r % 10] : ""));
            return string.Join(" ", partes);
        }

        /// <summary>Delante de "mil" o "millones": "uno" pasa a "un" y "veintiuno" a "veintiún".</summary>
        private static string Apocopar(string s)
        {
            if (s.EndsWith("veintiuno")) return s.Substring(0, s.Length - "veintiuno".Length) + "veintiún";
            if (s.EndsWith("uno")) return s.Substring(0, s.Length - 3) + "un";
            return s;
        }

        private static string EnteroEnLetras(long n)
        {
            if (n == 0) return "cero";
            var partes = new List<string>();
            long millones = n / 1_000_000;
            int miles = (int)(n / 1000 % 1000);
            int resto = (int)(n % 1000);
            if (millones == 1) partes.Add("un millón");
            else if (millones > 1) partes.Add(Apocopar(EnteroEnLetras(millones)) + " millones");
            if (miles == 1) partes.Add("mil");
            else if (miles > 1) partes.Add(Apocopar(MenorDeMil(miles)) + " mil");
            if (resto > 0) partes.Add(MenorDeMil(resto));
            return string.Join(" ", partes);
        }

        /// <summary>"Son pesos ciento veintiún mil setecientos once con 20/100".</summary>
        public static string MontoEnLetras(decimal monto)
        {
            decimal abs = Math.Abs(monto);
            long entero = (long)Math.Floor(abs);
            int centavos = (int)Math.Round((abs - entero) * 100m, MidpointRounding.AwayFromZero);
            if (centavos == 100) { entero++; centavos = 0; }
            return $"Son pesos {EnteroEnLetras(entero)} con {centavos:00}/100";
        }

        /// <summary>
        /// Genera un PDF de historia del paciente: sus presupuestos, anotaciones y pagos.
        /// Reutiliza el mismo PdfBuilder (encabezado/pie y paginación automática).
        /// </summary>
        public static void GenerarPdfHistoriaPaciente(
            string filePath,
            string clienteNombre,
            string clienteContacto,
            IEnumerable<PresupuestoDetalleDto> presupuestos,
            IEnumerable<AnotacionDto> anotaciones,
            IEnumerable<PagoDto> pagos,
            string? clienteDni = null)
        {
            var culture = CultureInfo.CreateSpecificCulture("es-AR");

            using (var document = new PdfDocument())
            {
                document.Info.Title = "Historia del paciente";
                document.Info.Author = "Gestor de Presupuestos";

                var builder = new PdfBuilder(document, culture, "HISTORIA DEL PACIENTE", "Presupuestos, pagos y anotaciones");
                double ancho = builder.ContentWidth;

                var presus = (presupuestos ?? Array.Empty<PresupuestoDetalleDto>())
                    .OrderByDescending(p => p.FechaCreacion).ThenByDescending(p => p.Id).ToList();
                var notas = (anotaciones ?? Array.Empty<AnotacionDto>()).ToList();
                var ps = (pagos ?? Array.Empty<PagoDto>())
                    .OrderByDescending(p => p.FechaPago).ThenByDescending(p => p.Id).ToList();

                // ---- Datos del paciente ----
                builder.DrawSectionTitle("Datos del paciente");
                var datos = new List<(string, string)> { ("Paciente", clienteNombre) };
                if (!string.IsNullOrWhiteSpace(clienteDni)) datos.Add(("DNI", clienteDni!));
                datos.Add(("Contacto", string.IsNullOrWhiteSpace(clienteContacto) ? "—" : clienteContacto));
                builder.DrawFieldTable(datos);

                // ---- Resumen de cuenta ----
                var resumen = ResumenCuenta(presus);
                builder.DrawSectionTitle("Resumen de cuenta");
                var cajas = new List<(string, string, bool)>
                {
                    ("Total presupuestado", resumen.total.ToString("C2", culture), false),
                    ("Total abonado", resumen.pagado.ToString("C2", culture), false),
                    ("Saldo pendiente", resumen.pendiente.ToString("C2", culture), resumen.pendiente > 0),
                };
                if (resumen.aFavor > 0)
                    cajas.Add(("Saldo a favor", resumen.aFavor.ToString("C2", culture), false));
                builder.DrawResumenCajas(cajas);

                // ---- Presupuestos ----
                builder.DrawSectionTitle("Presupuestos");
                double[] colWPresu = { 34, 62, ancho - 34 - 62 - 3 * 80, 80, 80, 80 };
                builder.DrawGenericTable(
                    new[] { "N°", "Fecha", "Descripción", "Total", "Pagado", "Saldo" },
                    colWPresu,
                    presus.Select(p => FilaPresupuesto(p, culture)).ToList(),
                    new[] { false, false, false, true, true, true },
                    "El paciente no tiene presupuestos activos.");

                // ---- Pagos ----
                builder.DrawSectionTitle("Pagos registrados");
                var descPorPresupuesto = presus.ToDictionary(p => p.Id, p => p.Descripcion ?? "");
                double[] colWPagos = { 70, ancho - 70 - 95 - 95, 95, 95 };
                builder.DrawGenericTable(
                    new[] { "Fecha", "Presupuesto", "Modalidad", "Monto" },
                    colWPagos,
                    ps.Select(pg => new[]
                    {
                        pg.FechaPago.ToString("dd/MM/yyyy"),
                        DetallePresupuestoDePago(pg.IdPresupuesto, descPorPresupuesto),
                        string.IsNullOrEmpty(pg.Modalidad) ? "Efectivo" : pg.Modalidad,
                        pg.MontoPagado.ToString("C2", culture)
                    }).ToList(),
                    new[] { false, false, false, true },
                    "No hay pagos registrados.");

                // ---- Anotaciones ----
                builder.DrawSectionTitle("Anotaciones");
                double[] colWNotas = { 70, 90, ancho - 70 - 90 };
                builder.DrawGenericTable(
                    new[] { "Fecha", "Tipo", "Anotación" },
                    colWNotas,
                    notas.Select(a => new[]
                    {
                        a.FechaRegistro.ToString("dd/MM/yyyy"),
                        Models.Entities.TiposAnotacion.Normalizar(a.Tipo),
                        a.Texto.Trim() +
                            (a.FechaModificacion.HasValue ? $" (editada {a.FechaModificacion.Value:dd/MM/yyyy})" : "")
                    }).ToList(),
                    new[] { false, false, false },
                    "No hay anotaciones.");

                builder.FinalizeLastPage();
                document.Save(filePath);
            }
        }

        /// <summary>
        /// Genera un comprobante / recibo en PDF de un pago individual registrado sobre un presupuesto.
        /// </summary>
        public static void GenerarPdfReciboPago(
            string filePath,
            string clienteNombre,
            string clienteContacto,
            int presupuestoId,
            string tratamiento,
            PagoDto pago,
            decimal saldoPendienteRestante,
            string? clienteDni = null,
            string? descripcionPresupuesto = null,
            decimal? totalPresupuesto = null,
            decimal? totalAbonado = null)
        {
            var culture = CultureInfo.CreateSpecificCulture("es-AR");

            using (var document = new PdfDocument())
            {
                document.Info.Title = $"Recibo de Pago N° {pago.Id}";
                document.Info.Author = "DentiPlan";

                var builder = new PdfBuilder(document, culture, "RECIBO DE PAGO", $"Recibo N° {pago.Id:D6}");

                // ---- Lo principal: quién pagó, cuánto y en letras ----
                string paciente = string.IsNullOrWhiteSpace(clienteDni) ? clienteNombre : $"{clienteNombre}  (DNI {clienteDni})";
                builder.DrawRecuadroRecibo(paciente, pago.MontoPagado.ToString("C2", culture), MontoEnLetras(pago.MontoPagado));

                // ---- Detalle del pago ----
                builder.DrawSectionTitle("Detalle del pago");
                var datos = new List<(string, string)>
                {
                    ("Fecha de pago", pago.FechaPago.ToString("dd/MM/yyyy")),
                    ("Concepto", ConceptoDePago(presupuestoId, descripcionPresupuesto, tratamiento)),
                    ("Medio de pago", string.IsNullOrWhiteSpace(pago.Modalidad) ? "Efectivo" : pago.Modalidad)
                };
                if (!string.IsNullOrWhiteSpace(clienteContacto)) datos.Add(("Contacto", clienteContacto));
                builder.DrawFieldTable(datos);

                // ---- Estado de cuenta del presupuesto después de este pago ----
                builder.DrawSectionTitle("Estado de cuenta del presupuesto");
                var cajas = new List<(string, string, bool)>();
                if (totalPresupuesto.HasValue) cajas.Add(("Total del presupuesto", totalPresupuesto.Value.ToString("C2", culture), false));
                if (totalAbonado.HasValue) cajas.Add(("Abonado a la fecha", totalAbonado.Value.ToString("C2", culture), false));
                cajas.Add(("Saldo pendiente", saldoPendienteRestante.ToString("C2", culture), saldoPendienteRestante > 0));
                builder.DrawResumenCajas(cajas);

                // ---- Firma de quien recibe (el paciente no firma un recibo) ----
                builder.DrawFirmaRecibo();
                builder.DrawNotaChica("Documento no válido como factura.");

                builder.FinalizeLastPage();
                document.Save(filePath);
            }
        }

        /// <summary>
        /// Genera un reporte mensual de ingresos en PDF con el listado de pagos, desglose por medio
        /// de pago (Efectivo, Transferencia, Tarjeta) y total general del período.
        /// </summary>
        public static void GenerarPdfReporteIngresos(
            string filePath,
            string mesNombre,
            int anio,
            IEnumerable<ReporteIngresoDto> ingresos)
        {
            var culture = CultureInfo.CreateSpecificCulture("es-AR");
            var lista = (ingresos ?? Array.Empty<ReporteIngresoDto>()).ToList();

            decimal totalGeneral = lista.Sum(i => i.MontoPagado);
            decimal totalEfectivo = lista
                .Where(i => string.IsNullOrWhiteSpace(i.Modalidad) || i.Modalidad.Equals("Efectivo", StringComparison.OrdinalIgnoreCase))
                .Sum(i => i.MontoPagado);
            decimal totalTransferencia = lista
                .Where(i => string.Equals(i.Modalidad, "Transferencia", StringComparison.OrdinalIgnoreCase))
                .Sum(i => i.MontoPagado);
            decimal totalTarjeta = lista
                .Where(i => string.Equals(i.Modalidad, "Tarjeta", StringComparison.OrdinalIgnoreCase))
                .Sum(i => i.MontoPagado);

            using (var document = new PdfDocument())
            {
                document.Info.Title = $"Reporte de Ingresos - {mesNombre} {anio}";
                document.Info.Author = "DentiPlan";

                var builder = new PdfBuilder(document, culture, "REPORTE DE INGRESOS", $"Período: {mesNombre} {anio}");

                builder.DrawSectionTitle("Resumen del período");
                builder.DrawFieldTable(new List<(string, string)>
                {
                    ("Período", $"{mesNombre} {anio}"),
                    ("Cantidad de pagos", lista.Count.ToString()),
                    ("Subtotal Efectivo", totalEfectivo.ToString("C2", culture)),
                    ("Subtotal Transferencia", totalTransferencia.ToString("C2", culture)),
                    ("Subtotal Tarjeta", totalTarjeta.ToString("C2", culture)),
                    ("TOTAL GENERAL", totalGeneral.ToString("C2", culture))
                });

                builder.DrawSectionTitle("Detalle de ingresos");
                double[] colW = { 75, 130, 130, 80, 80 };
                var rows = new List<string[]>();
                foreach (var item in lista)
                {
                    rows.Add(new[]
                    {
                        item.FechaPago.ToString("dd/MM/yyyy"),
                        item.NombreCliente ?? "(sin cliente)",
                        item.Tratamiento ?? "(sin tratamiento)",
                        string.IsNullOrWhiteSpace(item.Modalidad) ? "Efectivo" : item.Modalidad,
                        item.MontoPagado.ToString("C2", culture)
                    });
                }

                builder.DrawGenericTable(
                    new[] { "Fecha", "Paciente", "Tratamiento", "Medio", "Monto" },
                    colW, rows,
                    new[] { false, false, false, false, true });

                builder.FinalizeLastPage();
                document.Save(filePath);
            }
        }

        /// <summary>
        /// Estado de cuentas (Herramientas): resumen, saldo por paciente, cuotas pendientes y
        /// cobranza por mes. Los datos vienen ya calculados por <see cref="Services.EstadoCuentas"/>.
        /// </summary>
        public static void GenerarPdfEstadoCuentas(
            string filePath,
            Services.ResumenEstadoCuentasDto resumen,
            IEnumerable<Services.CuentaPacienteDto> cuentas,
            Services.CalendarioCobranzaDto calendario,
            DateTime hoy)
        {
            var culture = CultureInfo.CreateSpecificCulture("es-AR");
            var lista = (cuentas ?? Array.Empty<Services.CuentaPacienteDto>()).ToList();
            string P(decimal v) => v.ToString("C2", culture);
            // La fuente del PDF no tiene ⚠ ni ✓ (salen como un cuadrado): se sacan del texto.
            static string SinSimbolos(string? t) => (t ?? string.Empty).Replace("⚠ ", "").Replace("✓ ", "").Trim();

            using (var document = new PdfDocument())
            {
                document.Info.Title = $"Estado de cuentas al {hoy:dd/MM/yyyy}";
                document.Info.Author = "DentiPlan";

                var builder = new PdfBuilder(document, culture, "ESTADO DE CUENTAS", $"Saldos al {hoy:dd/MM/yyyy}");
                double ancho = builder.ContentWidth;

                // ---- Resumen ----
                builder.DrawSectionTitle("Resumen");
                builder.DrawResumenCajas(new List<(string, string, bool)>
                {
                    ("Saldo pendiente", P(resumen.SaldoTotal), false),
                    ("Atrasado", P(resumen.Atrasado), resumen.Atrasado > 0),
                    ("A cobrar este mes", P(resumen.ACobrarEsteMes), false),
                    ("Próximos 3 meses", P(resumen.ACobrarProximos3Meses), false),
                });

                // ---- Por paciente ----
                builder.DrawSectionTitle("Saldo por paciente");
                double[] colWPac = { 30, ancho - 30 - 4 * 68 - 95, 68, 68, 68, 68, 95 };
                builder.DrawGenericTable(
                    new[] { "N°", "Paciente", "Total", "Pagado", "Saldo", "Atrasado", "Próxima cuota" },
                    colWPac,
                    lista.Select(c => new[]
                    {
                        c.IdPresupuesto.ToString(), c.Cliente, P(c.MontoTotal), P(c.Pagado),
                        c.SaldoAFavor > 0 ? "A favor " + P(c.SaldoAFavor) : P(c.Saldo),
                        c.Atrasado > 0 ? P(c.Atrasado) : "—", SinSimbolos(c.ProximaCuota)
                    }).ToList(),
                    new[] { false, false, true, true, true, true, false },
                    "No hay presupuestos para mostrar.");

                // ---- Cuotas pendientes ----
                builder.DrawSectionTitle("Cuotas pendientes");
                double[] colWCuotas = { ancho - 95 - 62 - 80 - 95, 95, 62, 80, 95 };
                builder.DrawGenericTable(
                    new[] { "Paciente", "Cuota", "Vence", "Falta", "Estado" },
                    colWCuotas,
                    lista.SelectMany(c => c.Cuotas.Where(q => q.Falta > 0).Select(q => new[]
                    {
                        $"{c.Cliente} (N° {c.IdPresupuesto})", q.Concepto, q.FechaTexto, P(q.Falta), SinSimbolos(q.TextoEstado)
                    })).ToList(),
                    new[] { false, false, false, true, false },
                    "No hay cuotas pendientes.");

                // ---- Por mes ----
                builder.DrawSectionTitle("Cobranza por mes");
                double[] colWMes = { ancho - 4 * 95, 95, 95, 95, 95 };
                builder.DrawGenericTable(
                    new[] { "Mes", "Esperado", "Pagado", "Falta", "Vencido sin pagar" },
                    colWMes,
                    (calendario?.Meses ?? new List<Services.MesCobranzaDto>())
                        .Where(m => m.Esperado > 0)
                        .Select(m => new[]
                        {
                            m.Titulo + (m.EsMesActual ? " (actual)" : ""), P(m.Esperado), P(m.Pagado), P(m.Falta),
                            m.Vencido > 0 ? P(m.Vencido) : "—"
                        }).ToList(),
                    new[] { false, true, true, true, true },
                    "No hay cuotas con fecha en el período.");

                if (resumen.PresupuestosSinPlan > 0)
                    builder.DrawNotaChica($"{resumen.PresupuestosSinPlan} presupuesto(s) con saldo no tienen plan de cuotas con fechas " +
                                          $"({P(resumen.SaldoSinPlan)}): no aparecen en las cuotas ni en la cobranza por mes.");

                builder.FinalizeLastPage();
                document.Save(filePath);
            }
        }

        /// <summary>
        /// ID-023: construye la fila de la tabla de presupuestos para el PDF de historia.
        /// El saldo NUNCA es negativo: usa <see cref="CalculadoraSaldos.CalcularSaldo"/>
        /// (mismo criterio que el editor y el coordinador), que expone el pago de mas como
        /// "Saldo a favor" positivo en lugar de un "-X" implicito.
        /// Devuelve 6 celdas: ID, Descripción, Total, Pagado, Saldo pendiente, Saldo a favor.
        /// </summary>
        /// <summary>
        /// Fila de la tabla de presupuestos de la historia: N°, fecha, descripción (con el estado en
        /// la última línea), total, pagado y saldo ("A favor $ X" si pagó de más).
        /// </summary>
        public static string[] FilaPresupuesto(PresupuestoDetalleDto p, CultureInfo culture)
        {
            var saldo = CalculadoraSaldos.CalcularSaldo(p.MontoTotal, p.TotalPagado);
            string descripcion = string.IsNullOrWhiteSpace(p.Descripcion) ? "(sin descripción)" : p.Descripcion.Trim();
            string saldoTexto = saldo.SaldoAFavor > 0
                ? "A favor " + saldo.SaldoAFavor.ToString("C2", culture)
                : saldo.SaldoPendiente.ToString("C2", culture);
            return new[]
            {
                p.Id.ToString(),
                p.FechaCreacion.ToString("dd/MM/yyyy"),
                descripcion + "\nEstado: " + p.EstadoVisual.Replace("⚠ ", ""),
                p.MontoTotal.ToString("C2", culture),
                p.TotalPagado.ToString("C2", culture),
                saldoTexto
            };
        }

        /// <summary>Totales de la cuenta del paciente a partir de sus presupuestos activos.</summary>
        public static (decimal total, decimal pagado, decimal pendiente, decimal aFavor) ResumenCuenta(
            IEnumerable<PresupuestoDetalleDto> presupuestos)
        {
            decimal total = 0, pagado = 0, pendiente = 0, aFavor = 0;
            foreach (var p in presupuestos ?? Array.Empty<PresupuestoDetalleDto>())
            {
                var s = CalculadoraSaldos.CalcularSaldo(p.MontoTotal, p.TotalPagado);
                total += p.MontoTotal;
                pagado += p.TotalPagado;
                pendiente += s.SaldoPendiente;
                aFavor += s.SaldoAFavor;
            }
            return (total, pagado, pendiente, aFavor);
        }

        /// <summary>
        /// "#4 · Tratamiento multirradicular (dos conductos)": el presupuesto al que corresponde un pago,
        /// con la primera línea de su descripción (sin viñeta ni precio) para que se entienda de qué es.
        /// </summary>
        public static string DetallePresupuestoDePago(int idPresupuesto, IReadOnlyDictionary<int, string> descripciones)
        {
            if (!descripciones.TryGetValue(idPresupuesto, out var desc) || string.IsNullOrWhiteSpace(desc))
                return "#" + idPresupuesto;

            string primera = desc.Replace("\r", "").Split('\n')[0].Trim().TrimStart('•').Trim();
            // "03.02 - Tratamiento multirradicular (dos conductos) (235.084,00)" -> sin el código ni el precio
            int guion = primera.IndexOf(" - ", StringComparison.Ordinal);
            if (guion > 0 && guion <= 8) primera = primera.Substring(guion + 3);
            int precio = primera.LastIndexOf(" (", StringComparison.Ordinal);
            if (precio > 0 && primera.EndsWith(")") && char.IsDigit(primera[precio + 2])) primera = primera.Substring(0, precio);
            if (primera.Length > 60) primera = primera.Substring(0, 60).TrimEnd() + "…";
            return $"#{idPresupuesto} · {primera}";
        }

        // =====================================================================
        // Constructor de layout secuencial con paginación automática
        // =====================================================================
        private sealed class PdfBuilder
        {
            private readonly PdfDocument _doc;
            private readonly CultureInfo _culture;
            private readonly double _margin = 50;
            private readonly XSolidBrush _brushTeal = new XSolidBrush(XColor.FromArgb(13, 148, 136));
            private readonly XSolidBrush _brushTealDark = new XSolidBrush(XColor.FromArgb(15, 118, 110));
            private readonly XSolidBrush _brushLabelBg = new XSolidBrush(XColor.FromArgb(241, 245, 244));
            private readonly XSolidBrush _brushHeaderBg = new XSolidBrush(XColor.FromArgb(224, 242, 240));
            private readonly XSolidBrush _brushFilaAlterna = new XSolidBrush(XColor.FromArgb(248, 250, 252));
            private readonly XPen _penBorder = new XPen(XColor.FromArgb(203, 213, 211), 1);
            private readonly XPen _penDark = new XPen(XColor.FromArgb(15, 118, 110), 1.5);
            private readonly XBrush _brushBlack = XBrushes.Black;

            private readonly string _titulo;
            private readonly string _subtitulo;

            public XFont FontHeaderTitle { get; }
            public XFont FontSection { get; }
            public XFont FontLabel { get; }
            public XFont FontValue { get; }
            public XFont FontTableHeader { get; }
            public XFont FontTableBody { get; }
            public XFont FontTerminos { get; }
            public XFont FontTotal { get; }
            public XFont FontSmall { get; }
            public XFont FontCajaValor { get; }
            public XFont FontVacio { get; }

            /// <summary>Ancho útil de la página (entre márgenes), para repartir columnas.</summary>
            public double ContentWidth => _contentWidth;

            /// <summary>Margen interno de las celdas de tabla.</summary>
            private const double PadCelda = 6;

            private PdfPage _page = null!;
            private XGraphics _gfx = null!;
            private double _contentWidth;
            private double _contentTop;
            private double _pageBottom;
            private double _y;
            private int _pageNumber;

            public PdfBuilder(PdfDocument doc, CultureInfo culture, string titulo = "PRESUPUESTO", string subtitulo = "Presupuesto odontológico")
            {
                _doc = doc;
                _culture = culture;
                _titulo = titulo;
                _subtitulo = subtitulo;

                // Asegurar que las fuentes (Georgia/Arial) resuelvan en cualquier contexto.
                if (PdfSharp.Fonts.GlobalFontSettings.FontResolver == null)
                {
                    try { PdfSharp.Fonts.GlobalFontSettings.FontResolver = new WindowsFontResolver(); }
                    catch { /* entorno sin fuentes del sistema: se usaran las de fallback de PdfSharp */ }
                }
                FontHeaderTitle = new XFont("Georgia", 22, XFontStyleEx.Bold);
                FontSection = new XFont("Georgia", 15, XFontStyleEx.Bold);
                FontLabel = new XFont("Arial", 9.5, XFontStyleEx.Bold);
                FontValue = new XFont("Arial", 10, XFontStyleEx.Regular);
                FontTableHeader = new XFont("Arial", 9.5, XFontStyleEx.Bold);
                FontTableBody = new XFont("Arial", 9.5, XFontStyleEx.Regular);
                FontTerminos = new XFont("Arial", 9.5, XFontStyleEx.Regular);
                FontTotal = new XFont("Arial", 12, XFontStyleEx.Bold);
                FontSmall = new XFont("Arial", 8, XFontStyleEx.Regular);
                FontCajaValor = new XFont("Arial", 13, XFontStyleEx.Bold);
                FontVacio = new XFont("Arial", 9.5, XFontStyleEx.Italic);

                NewPage();
            }

            public void NewPage()
            {
                if (_page != null) FinalizePage();

                _page = _doc.AddPage();
                _gfx = XGraphics.FromPdfPage(_page);
                double w = _page.Width.Point;
                _contentWidth = w - 2 * _margin;
                DrawHeader(w);
                _contentTop = BudgetManager.Models.Catalogos.ConsultorioConfigService.Actual.TieneDatos ? 112 : 100;
                _y = _contentTop;
                _pageBottom = _page.Height.Point - 46;
                _pageNumber++;
            }

            private void DrawHeader(double pageWidth)
            {
                var cfg = BudgetManager.Models.Catalogos.ConsultorioConfigService.Actual;
                double headerH = cfg.TieneDatos ? 90 : 78;

                // Banda de marca
                _gfx.DrawRectangle(_brushTeal, new XRect(0, 0, pageWidth, headerH));

                double textX = _margin;

                // Logo opcional del consultorio (si está configurado y el archivo existe)
                if (!string.IsNullOrWhiteSpace(cfg.LogoPath) && File.Exists(cfg.LogoPath))
                {
                    try
                    {
                        using var img = XImage.FromFile(cfg.LogoPath);
                        double maxH = headerH - 20;
                        double maxW = 54;
                        double ratio = Math.Min(maxW / img.PixelWidth, maxH / img.PixelHeight);
                        double drawW = img.PixelWidth * ratio;
                        double drawH = img.PixelHeight * ratio;
                        _gfx.DrawImage(img, _margin, (headerH - drawH) / 2, drawW, drawH);
                        textX = _margin + drawW + 12;
                    }
                    catch
                    {
                        // Si el archivo de imagen falla o está corrupto, seguimos sin logo.
                    }
                }

                // Título principal del documento
                _gfx.DrawString(_titulo, FontHeaderTitle, XBrushes.White,
                    new XRect(textX, 14, pageWidth - textX - _margin - 110, 28), XStringFormats.TopLeft);

                string sub = !string.IsNullOrWhiteSpace(cfg.NombreConsultorio)
                    ? $"{cfg.NombreConsultorio.Trim()} — {_subtitulo}"
                    : _subtitulo;
                _gfx.DrawString(sub, new XFont("Arial", 9.5, XFontStyleEx.Bold),
                    XBrushes.White, new XPoint(textX, 54));

                if (cfg.TieneDatos)
                {
                    string contacto = cfg.ResumenContacto();
                    if (!string.IsNullOrWhiteSpace(contacto))
                    {
                        _gfx.DrawString(contacto, new XFont("Arial", 8, XFontStyleEx.Regular),
                            XBrushes.White, new XPoint(textX, 70));
                    }
                }

                // Fecha de emisión a la derecha
                _gfx.DrawString("Emitido: " + DateTime.Now.ToString("dd/MM/yyyy"),
                    new XFont("Arial", 9, XFontStyleEx.Regular), XBrushes.White,
                    new XRect(0, 26, pageWidth - _margin, 20), XStringFormats.TopRight);
            }

            private void FinalizePage()
            {
                double h = _page.Height.Point;
                var cfg = BudgetManager.Models.Catalogos.ConsultorioConfigService.Actual;
                string footer = $"Página {_pageNumber}";
                if (!string.IsNullOrWhiteSpace(cfg.NombreConsultorio))
                    footer += $"  ·  {cfg.NombreConsultorio.Trim()}";
                _gfx.DrawString(footer, FontSmall, XBrushes.Gray,
                    new XPoint(_margin, h - 30));
            }

            public void FinalizeLastPage() => FinalizePage();

            private void EnsureSpace(double needed)
            {
                if (_y + needed > _pageBottom) NewPage();
            }

            public void DrawSectionTitle(string title)
            {
                // Reserva el título más una fila de contenido, para no dejar un título huérfano al pie.
                EnsureSpace(70);
                _y += 6;
                _gfx.DrawString(title, FontSection, _brushTealDark,
                    new XRect(_margin, _y, _contentWidth, 20), XStringFormats.TopLeft);
                _y += 22;
                _gfx.DrawLine(_penDark, _margin, _y, _margin + _contentWidth, _y);
                _y += 10;
            }

            /// <summary>
            /// Fila de cajas con totales (etiqueta chica arriba, monto grande abajo). La caja
            /// "destacada" muestra el monto en naranja (por ejemplo, el saldo pendiente).
            /// </summary>
            public void DrawResumenCajas(List<(string etiqueta, string valor, bool destacado)> cajas)
            {
                if (cajas.Count == 0) return;
                const double alto = 48, separacion = 8;
                EnsureSpace(alto);
                double anchoCaja = (_contentWidth - separacion * (cajas.Count - 1)) / cajas.Count;
                double x = _margin;
                var naranja = new XSolidBrush(XColor.FromArgb(194, 65, 12));
                var gris = new XSolidBrush(XColor.FromArgb(71, 85, 105));
                foreach (var c in cajas)
                {
                    var rect = new XRect(x, _y, anchoCaja, alto);
                    _gfx.DrawRectangle(_brushLabelBg, rect);
                    _gfx.DrawRectangle(c.destacado ? new XPen(XColor.FromArgb(234, 88, 12), 1.2) : _penBorder, rect);
                    _gfx.DrawString(c.etiqueta.ToUpper(_culture), FontSmall, gris,
                        new XRect(x + 8, _y + 7, anchoCaja - 16, 12), XStringFormats.TopLeft);
                    _gfx.DrawString(c.valor, FontCajaValor, c.destacado ? naranja : _brushBlack,
                        new XRect(x + 8, _y + 22, anchoCaja - 16, 18), XStringFormats.TopLeft);
                    x += anchoCaja + separacion;
                }
                _y += alto + 12;
            }

            public void DrawFieldTable(List<(string label, string value)> fields)
            {
                double labelW = 110;
                double valueW = _contentWidth - labelW;
                const double rhMin = 22;
                double lineH = FontValue.GetHeight();

                foreach (var f in fields)
                {
                    // El valor puede ocupar varias líneas (p. ej. un concepto largo): la fila crece.
                    var lineas = WrapText(f.value ?? "", FontValue, valueW - 12);
                    if (lineas.Count == 0) lineas.Add("");
                    double rh = Math.Max(rhMin, lineas.Count * lineH + 10);

                    EnsureSpace(rh);
                    var rectLabel = new XRect(_margin, _y, labelW, rh);
                    _gfx.DrawRectangle(_brushLabelBg, rectLabel);
                    _gfx.DrawRectangle(_penBorder, rectLabel);
                    _gfx.DrawString(f.label, FontLabel, _brushBlack,
                        new XRect(_margin + 6, _y, labelW - 10, rh), XStringFormats.CenterLeft);

                    var rectValue = new XRect(_margin + labelW, _y, valueW, rh);
                    _gfx.DrawRectangle(_penBorder, rectValue);
                    double yTexto = _y + (rh - lineas.Count * lineH) / 2;
                    foreach (var l in lineas)
                    {
                        _gfx.DrawString(l, FontValue, _brushBlack,
                            new XRect(_margin + labelW + 6, yTexto, valueW - 12, lineH), XStringFormats.TopLeft);
                        yTexto += lineH;
                    }

                    _y += rh;
                }
                _y += 16;
            }

            public void DrawWrappedText(string text, XFont font)
            {
                double lineHeight = font.GetHeight();
                var lines = WrapText(text, font, _contentWidth);
                foreach (var line in lines)
                {
                    EnsureSpace(lineHeight);
                    _gfx.DrawString(line, font, _brushBlack,
                        new XRect(_margin, _y, _contentWidth, lineHeight), XStringFormats.TopLeft);
                    _y += lineHeight;
                }
                _y += 14;
            }

            /// <summary>Barra de total a todo el ancho: etiqueta a la izquierda y monto a la derecha.</summary>
            public void DrawFilaTotal(string etiqueta, string valor)
            {
                const double h = 28;
                EnsureSpace(h);
                double anchoValor = 170;
                _gfx.DrawRectangle(_brushTealDark, new XRect(_margin, _y, _contentWidth - anchoValor, h));
                _gfx.DrawString(etiqueta, FontTableHeader, XBrushes.White,
                    new XRect(_margin + 10, _y, _contentWidth - anchoValor - 20, h), XStringFormats.CenterLeft);
                _gfx.DrawRectangle(_brushTeal, new XRect(_margin + _contentWidth - anchoValor, _y, anchoValor, h));
                _gfx.DrawString(valor, FontTotal, XBrushes.White,
                    new XRect(_margin + _contentWidth - anchoValor, _y, anchoValor - 10, h), XStringFormats.CenterRight);
                _y += h + 16;
            }

            /// <summary>
            /// Recuadro principal del recibo: "Recibí de …", el monto grande y el monto en letras.
            /// </summary>
            public void DrawRecuadroRecibo(string recibiDe, string monto, string montoEnLetras)
            {
                var fontEtiqueta = new XFont("Arial", 9, XFontStyleEx.Bold);
                var fontPaciente = new XFont("Arial", 12, XFontStyleEx.Bold);
                var fontMonto = new XFont("Arial", 24, XFontStyleEx.Bold);
                var fontLetras = new XFont("Arial", 10, XFontStyleEx.Italic);
                var letras = WrapText(montoEnLetras, fontLetras, _contentWidth - 32);
                double alto = 16 + 12 + 18 + 10 + 12 + 30 + letras.Count * fontLetras.GetHeight() + 16;

                _y += 6;
                EnsureSpace(alto);
                var rect = new XRect(_margin, _y, _contentWidth, alto);
                _gfx.DrawRectangle(new XSolidBrush(XColor.FromArgb(240, 253, 250)), rect);
                _gfx.DrawRectangle(new XPen(XColor.FromArgb(13, 148, 136), 1.4), rect);
                var gris = new XSolidBrush(XColor.FromArgb(71, 85, 105));

                double x = _margin + 16, w = _contentWidth - 32, y = _y + 16;
                _gfx.DrawString("RECIBÍ DE", fontEtiqueta, gris, new XRect(x, y, w, 12), XStringFormats.TopLeft);
                y += 12;
                _gfx.DrawString(recibiDe, fontPaciente, _brushBlack, new XRect(x, y, w, 18), XStringFormats.TopLeft);
                y += 18 + 10;
                _gfx.DrawString("LA SUMA DE", fontEtiqueta, gris, new XRect(x, y, w, 12), XStringFormats.TopLeft);
                y += 12;
                _gfx.DrawString(monto, fontMonto, _brushTealDark, new XRect(x, y, w, 30), XStringFormats.TopLeft);
                y += 30;
                foreach (var l in letras)
                {
                    _gfx.DrawString(l, fontLetras, gris, new XRect(x, y, w, fontLetras.GetHeight()), XStringFormats.TopLeft);
                    y += fontLetras.GetHeight();
                }
                _y += alto + 12;
            }

            /// <summary>Una sola firma, a la derecha: la de quien recibe el pago.</summary>
            public void DrawFirmaRecibo()
            {
                double colW = 230;
                EnsureSpace(90);
                double lineY = _y + 55;
                double x = _margin + _contentWidth - colW;
                _gfx!.DrawLine(_penDark, x, lineY, x + colW, lineY);
                _gfx.DrawString("Firma y aclaración de quien recibe", FontTableBody, _brushBlack,
                    new XRect(x, lineY + 6, colW, 16), XStringFormats.Center);
                _y = lineY + 34;
            }

            /// <summary>Texto chico en gris (aclaraciones al pie del contenido).</summary>
            public void DrawNotaChica(string texto)
            {
                EnsureSpace(16);
                _gfx!.DrawString(texto, FontSmall, XBrushes.Gray, new XRect(_margin, _y, _contentWidth, 12), XStringFormats.TopLeft);
                _y += 16;
            }

            private List<string> WrapText(string text, XFont font, double maxWidth)
            {
                var lines = new List<string>();
                if (string.IsNullOrEmpty(text)) return lines;

                foreach (var paragraph in text.Replace("\r", "").Split('\n'))
                {
                    var words = paragraph.Split(' ');
                    var current = "";
                    foreach (var palabra in words)
                    {
                        var word = palabra;
                        while (current.Length == 0 && word.Length > 1 && _gfx.MeasureString(word, font).Width > maxWidth)
                        {
                            int corte = word.Length - 1;
                            while (corte > 1 && _gfx.MeasureString(word.Substring(0, corte), font).Width > maxWidth) corte--;
                            lines.Add(word.Substring(0, corte));
                            word = word.Substring(corte);
                        }
                        var test = current.Length == 0 ? word : current + " " + word;
                        if (current.Length == 0 || _gfx.MeasureString(test, font).Width <= maxWidth)
                            current = test;
                        else
                        {
                            lines.Add(current);
                            current = word;
                        }
                    }
                    if (current.Length > 0) lines.Add(current);
                }
                return lines;
            }

            public void DrawCuotasTable(IEnumerable<CuotaDto> cuotas, decimal montoTotal)
            {
                var headers = new[] { "Concepto / Cuota", "Fecha límite", "Monto a abonar", "Modalidad" };
                double[] colW = { 165, 120, 130, _contentWidth - 165 - 120 - 130 };
                double headerH = 24;
                double rowH = 22;

                EnsureSpace(headerH + rowH);
                DrawTableHeaderRow(headers, colW, headerH);
                _y += headerH;

                var lista = (cuotas ?? Array.Empty<CuotaDto>()).ToList();
                bool cabeceraPendiente = false;
                for (int r = 0; r < Math.Max(lista.Count, 1); r++)
                {
                    double yAntes = _y;
                    EnsureSpace(rowH);
                    if (_y != yAntes) cabeceraPendiente = true; // hubo salto de página

                    if (cabeceraPendiente)
                    {
                        DrawTableHeaderRow(headers, colW, headerH);
                        _y += headerH;
                        cabeceraPendiente = false;
                    }
                    CuotaDto? c = r < lista.Count ? lista[r] : null;
                    string concepto = c?.Concepto ?? (r == 0 ? "Pago inicial / Seña" : $"Cuota {r}");
                    string fecha = c?.FechaLimite.HasValue == true ? c.FechaLimite.Value.ToString("dd/MM/yyyy") : "—";
                    string monto = c != null && c.Monto > 0 ? c.Monto.ToString("C2", _culture) : "—";
                    string modalidad = c?.Modalidad ?? "—";

                    DrawTableRow(new[] { concepto, fecha, monto, modalidad }, colW, rowH,
                        new[] { XStringFormats.CenterLeft, XStringFormats.Center, XStringFormats.CenterRight, XStringFormats.CenterLeft });
                    _y += rowH;
                }

                // Fila de total
                EnsureSpace(rowH);
                double x = _margin;
                double totalLabelW = colW[0] + colW[1];
                _gfx.DrawRectangle(_brushTealDark, new XRect(x, _y, totalLabelW, rowH));
                _gfx.DrawString("TOTAL", FontTableHeader, XBrushes.White,
                    new XRect(x + 6, _y, totalLabelW - 10, rowH), XStringFormats.CenterLeft);
                x += totalLabelW;
                double totalValW = colW[2] + colW[3];
                _gfx.DrawRectangle(_brushTeal, new XRect(x, _y, totalValW, rowH));
                _gfx.DrawString(montoTotal.ToString("C2", _culture), FontTotal, XBrushes.White,
                    new XRect(x, _y, totalValW - 10, rowH), XStringFormats.CenterRight);
                _y += rowH + 16;
            }

            public void DrawSeguimientoPagos(decimal montoTotal, int filas = 6)
            {
                // Salta de página si no cabe el bloque completo (título + referencia + tabla)
                double rowH = 28;
                double headerH = 24;
                double blockH = 38 + 22 + headerH + (filas * rowH) + 10;
                EnsureSpace(blockH);

                DrawSectionTitle("Cuadro de seguimiento de pagos");

                // Referencia del presupuesto total a descontar
                _gfx.DrawString("Presupuesto total: " + montoTotal.ToString("C2", _culture) +
                    "  (completar a mano cuando el paciente abone)",
                    FontValue, _brushBlack, new XRect(_margin, _y, _contentWidth, 14), XStringFormats.TopLeft);
                _y += 22;

                // Columnas: Fecha | Monto abonado | Saldo restante del presupuesto
                double[] colW = { 95, 130, _contentWidth - 95 - 130 - 110, 110 };
                string[] headers = { "Fecha", "Monto abonado", "Saldo restante del presupuesto", "Firma" };

                // Cabecera
                double currentX = _margin;
                for (int i = 0; i < headers.Length; i++)
                {
                    var rect = new XRect(currentX, _y, colW[i], headerH);
                    _gfx.DrawRectangle(_brushHeaderBg, rect);
                    _gfx.DrawRectangle(_penBorder, rect);
                    _gfx.DrawString(headers[i], FontTableHeader, _brushBlack, rect, XStringFormats.Center);
                    currentX += colW[i];
                }
                _y += headerH;

                // Filas vacías (celdas en blanco para completar a mano)
                for (int r = 0; r < filas; r++)
                {
                    EnsureSpace(rowH);
                    double cx = _margin;
                    for (int i = 0; i < colW.Length; i++)
                    {
                        var rect = new XRect(cx, _y, colW[i], rowH);
                        _gfx.DrawRectangle(_penBorder, rect);
                        cx += colW[i];
                    }
                    _y += rowH;
                }
                _y += 12;
            }

            private void DrawTableHeaderRow(string[] headers, double[] colW, double h)
            {
                double x = _margin;
                for (int i = 0; i < headers.Length; i++)
                {
                    var rect = new XRect(x, _y, colW[i], h);
                    _gfx!.DrawRectangle(_brushHeaderBg, rect);
                    _gfx.DrawRectangle(_penBorder, rect);
                    _gfx.DrawString(headers[i], FontTableHeader, _brushBlack, rect, XStringFormats.Center);
                    x += colW[i];
                }
            }

            private void DrawTableRow(string[] values, double[] colW, double h, XStringFormat[]? aligns = null)
            {
                double x = _margin;
                for (int i = 0; i < values.Length; i++)
                {
                    var rect = new XRect(x, _y, colW[i], h);
                    _gfx!.DrawRectangle(_penBorder, rect);
                    var fmt = (aligns != null && i < aligns.Length && aligns[i] != null)
                        ? aligns[i]!
                        : XStringFormats.Center;
                    var rectTexto = new XRect(rect.X + PadCelda, rect.Y, Math.Max(0, rect.Width - 2 * PadCelda), rect.Height);
                    _gfx.DrawString(values[i] ?? "", FontTableBody, _brushBlack, rectTexto, fmt);
                    x += colW[i];
                }
            }

            /// <summary>
            /// Dibuja una tabla genérica (cabecera + filas) con paginación automática.
            /// alignRight indica qué columnas alinear a la derecha (típico para montos).
            /// </summary>
            public void DrawGenericTable(string[] headers, double[] colW, List<string[]> rows, bool[]? alignRight = null, string? textoSiVacia = null, bool cerrarConEspacio = true)
            {
                const double headerH = 24;
                const double rowHMin = 22;
                const double padV = 5;
                double lineH = FontTableBody.GetHeight();

                // Sin filas: una línea en gris en lugar de una tabla vacía.
                if (rows.Count == 0 && textoSiVacia != null)
                {
                    EnsureSpace(20);
                    _gfx.DrawString(textoSiVacia, FontVacio, XBrushes.Gray,
                        new XRect(_margin, _y, _contentWidth, 16), XStringFormats.TopLeft);
                    _y += 28;
                    return;
                }

                EnsureSpace(headerH + rowHMin);
                DrawTableHeaderRow(headers, colW, headerH);
                _y += headerH;

                for (int r = 0; r < Math.Max(rows.Count, 1); r++)
                {
                    string[] vals = r < rows.Count ? rows[r] : new string[headers.Length];

                    // Cada celda se parte en renglones según su ancho; la fila toma el alto de la más alta.
                    var celdas = new List<List<string>>();
                    int maxLineas = 1;
                    for (int i = 0; i < headers.Length; i++)
                    {
                        var lineas = WrapText(i < vals.Length ? vals[i] ?? "" : "", FontTableBody, colW[i] - 2 * PadCelda);
                        if (lineas.Count == 0) lineas.Add("");
                        celdas.Add(lineas);
                        maxLineas = Math.Max(maxLineas, lineas.Count);
                    }
                    double rowH = Math.Max(rowHMin, maxLineas * lineH + 2 * padV);

                    if (_y + rowH > _pageBottom)
                    {
                        NewPage();
                        DrawTableHeaderRow(headers, colW, headerH);
                        _y += headerH;
                    }

                    if (r % 2 == 1)
                        _gfx.DrawRectangle(_brushFilaAlterna, new XRect(_margin, _y, colW.Sum(), rowH));

                    double x = _margin;
                    for (int i = 0; i < headers.Length; i++)
                    {
                        _gfx.DrawRectangle(_penBorder, new XRect(x, _y, colW[i], rowH));
                        bool derecha = alignRight != null && i < alignRight.Length && alignRight[i];
                        var lineas = celdas[i];
                        // Una sola línea: centrada en vertical. Varias: desde arriba con margen.
                        double yTexto = lineas.Count == 1 ? _y + (rowH - lineH) / 2 : _y + padV;
                        foreach (var linea in lineas)
                        {
                            _gfx.DrawString(linea, FontTableBody, _brushBlack,
                                new XRect(x + PadCelda, yTexto, colW[i] - 2 * PadCelda, lineH),
                                derecha ? XStringFormats.TopRight : XStringFormats.TopLeft);
                            yTexto += lineH;
                        }
                        x += colW[i];
                    }
                    _y += rowH;
                }
                if (cerrarConEspacio) _y += 14;
            }

            public void DrawConformityAndSignatures()
            {
                string texto =
                    "Al firmar este documento, declaro que he sido debidamente informado sobre el plan de " +
                    "tratamiento propuesto y los honorarios detallados en el presente presupuesto. Comprendo y " +
                    "acepto las condiciones descritas, autorizando al profesional a cargo a dar inicio a los " +
                    "procedimientos clínicos indicados.";

                double lineHeight = FontTerminos.GetHeight();
                var lineas = WrapText(texto, FontTerminos, _contentWidth);
                double blockHeight = 38 + (lineas.Count * lineHeight) + 14 + 85;

                // Si el bloque completo (conformidad + firmas) no cabe, pasa entero a la siguiente página.
                EnsureSpace(blockHeight);

                DrawSectionTitle("Conformidad y autorización");
                DrawWrappedText(texto, FontTerminos);
                // Firmas: centradas en el espacio libre de la página cuando hay holgura,
                // para no dejar ni hueco gigante en medio ni amontonar arriba.
                double needed = 80;
                EnsureSpace(needed);
                double lineY = _y + 50;
                double colW = 220;

                _gfx!.DrawLine(_penDark, _margin, lineY, _margin + colW, lineY);
                _gfx.DrawString("Firma y aclaración del paciente", FontTableBody, _brushBlack,
                    new XRect(_margin, lineY + 6, colW, 16), XStringFormats.Center);

                _gfx.DrawLine(_penDark, _margin + _contentWidth - colW, lineY, _margin + _contentWidth, lineY);
                _gfx.DrawString("Firma y sello del profesional", FontTableBody, _brushBlack,
                    new XRect(_margin + _contentWidth - colW, lineY + 6, colW, 16), XStringFormats.Center);

                _y = lineY + 30;
            }
        }
    }
}
