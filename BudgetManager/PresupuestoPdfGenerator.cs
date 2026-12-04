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
            IEnumerable<CuotaDto> cuotas)
        {
            var culture = CultureInfo.CreateSpecificCulture("es-AR");

            using (var document = new PdfDocument())
            {
                document.Info.Title = "Presupuesto odontológico";
                document.Info.Author = "Gestor de Presupuestos";

                var builder = new PdfBuilder(document, culture);

                // ---- Resumen del proyecto ----
                builder.DrawSectionTitle("Resumen del proyecto");
                builder.DrawFieldTable(new List<(string, string)>
                {
                    ("Paciente", clienteNombre),
                    ("Contacto", clienteContacto),
                    ("Tratamiento", tratamiento),
                    ("Profesional", doctor),
                    ("Estado", estado),
                    ("Validez", $"{validezDias} días")
                });

                // ---- Descripción del trabajo ----
                builder.DrawSectionTitle("Descripción del trabajo");
                builder.DrawWrappedText(
                    string.IsNullOrWhiteSpace(descripcion) ? "(sin descripción)" : descripcion,
                    builder.FontValue);

                // ---- Plan de pagos ----
                builder.DrawSectionTitle("Plan de pagos");
                builder.DrawCuotasTable(cuotas, montoTotal);

                // ---- Cuadro de seguimiento de pagos (se completa a mano) ----
                builder.DrawSeguimientoPagos(montoTotal, 9);

                // ---- Conformidad, autorización y firmas ----
                builder.DrawConformityAndSignatures();

                builder.FinalizeLastPage();
                document.Save(filePath);
            }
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
            IEnumerable<PagoDto> pagos)
        {
            var culture = CultureInfo.CreateSpecificCulture("es-AR");

            using (var document = new PdfDocument())
            {
                document.Info.Title = "Historia del paciente";
                document.Info.Author = "Gestor de Presupuestos";

                var builder = new PdfBuilder(document, culture, "HISTORIA CLÍNICA", "Historia del paciente");

                // ---- Datos del paciente ----
                builder.DrawSectionTitle("Datos del paciente");
                builder.DrawFieldTable(new List<(string, string)>
                {
                    ("Paciente", clienteNombre),
                    ("Contacto", clienteContacto),
                    ("Generado", DateTime.Now.ToString("dd/MM/yyyy HH:mm"))
                });

                // ---- Presupuestos ----
                builder.DrawSectionTitle("Presupuestos");
                var presus = (presupuestos ?? Array.Empty<PresupuestoDetalleDto>()).ToList();
                double[] colWPresu = { 45, 150, 88, 84, 84, 95 };
                var rowsPresu = new List<string[]>();
                foreach (var p in presus)
                {
                    rowsPresu.Add(FilaPresupuesto(p, culture));
                }
                builder.DrawGenericTable(
                    new[] { "ID", "Descripción", "Total", "Pagado", "Saldo pend.", "Saldo a favor" },
                    colWPresu, rowsPresu,
                    new[] { false, false, true, true, true, true });

                // ---- Anotaciones ----
                builder.DrawSectionTitle("Anotaciones / Historial");
                var notas = (anotaciones ?? Array.Empty<AnotacionDto>()).ToList();
                double[] colWNotas = { 110, 495 - 110 };
                var rowsNotas = new List<string[]>();
                foreach (var a in notas)
                {
                    rowsNotas.Add(new[]
                    {
                        a.FechaRegistro.ToString("dd/MM/yyyy"),
                        a.Texto ?? ""
                    });
                }
                builder.DrawGenericTable(
                    new[] { "Fecha", "Anotación" },
                    colWNotas, rowsNotas,
                    new[] { false, false });

                // ---- Pagos ----
                builder.DrawSectionTitle("Pagos registrados");
                var ps = (pagos ?? Array.Empty<PagoDto>()).ToList();
                double[] colWPagos = { 100, 140, 495 - 100 - 140 - 130, 130 };
                var rowsPagos = new List<string[]>();
                decimal totalPagos = 0m;
                foreach (var pg in ps)
                {
                    totalPagos += pg.MontoPagado;
                    rowsPagos.Add(new[]
                    {
                        pg.FechaPago.ToString("dd/MM/yyyy"),
                        "Pago #" + pg.Id,
                        string.IsNullOrEmpty(pg.Modalidad) ? "Efectivo" : pg.Modalidad,
                        pg.MontoPagado.ToString("C2", culture)
                    });
                }
                builder.DrawGenericTable(
                    new[] { "Fecha", "Detalle", "Modalidad", "Monto" },
                    colWPagos, rowsPagos,
                    new[] { false, false, false, true });

                // Total de pagos
                if (ps.Count > 0)
                {
                    builder.DrawSectionTitle("Resumen de pagos");
                    builder.DrawFieldTable(new List<(string, string)>
                    {
                        ("Cantidad de pagos", ps.Count.ToString()),
                        ("Total abonado", totalPagos.ToString("C2", culture))
                    });
                }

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
            decimal saldoPendienteRestante)
        {
            var culture = CultureInfo.CreateSpecificCulture("es-AR");

            using (var document = new PdfDocument())
            {
                document.Info.Title = $"Recibo de Pago #{pago.Id}";
                document.Info.Author = "DentiPlan";

                var builder = new PdfBuilder(document, culture, "RECIBO DE PAGO", $"Comprobante de Pago #{pago.Id}");

                builder.DrawSectionTitle("Datos del comprobante");
                builder.DrawFieldTable(new List<(string, string)>
                {
                    ("N.º de Recibo", $"#{pago.Id}"),
                    ("Fecha de Pago", pago.FechaPago.ToString("dd/MM/yyyy HH:mm")),
                    ("Paciente", clienteNombre),
                    ("Contacto", clienteContacto),
                    ("Presupuesto", $"#{presupuestoId} - {(string.IsNullOrWhiteSpace(tratamiento) ? "(sin tratamiento)" : tratamiento)}"),
                    ("Medio de Pago", string.IsNullOrWhiteSpace(pago.Modalidad) ? "Efectivo" : pago.Modalidad),
                    ("Monto Abonado", pago.MontoPagado.ToString("C2", culture)),
                    ("Saldo Pendiente", saldoPendienteRestante.ToString("C2", culture))
                });

                builder.DrawConformityAndSignatures();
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
        /// ID-023: construye la fila de la tabla de presupuestos para el PDF de historia.
        /// El saldo NUNCA es negativo: usa <see cref="CalculadoraSaldos.CalcularSaldo"/>
        /// (mismo criterio que el editor y el coordinador), que expone el pago de mas como
        /// "Saldo a favor" positivo en lugar de un "-X" implicito.
        /// Devuelve 6 celdas: ID, Descripción, Total, Pagado, Saldo pendiente, Saldo a favor.
        /// </summary>
        public static string[] FilaPresupuesto(PresupuestoDetalleDto p, CultureInfo culture)
        {
            var saldo = CalculadoraSaldos.CalcularSaldo(p.MontoTotal, p.TotalPagado);
            return new[]
            {
                "#" + p.Id,
                p.Descripcion ?? "(sin descripción)",
                p.MontoTotal.ToString("C2", culture),
                p.TotalPagado.ToString("C2", culture),
                saldo.SaldoPendiente.ToString("C2", culture),
                saldo.SaldoAFavor.ToString("C2", culture)
            };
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
                    new XPoint(textX, 20));

                string sub = !string.IsNullOrWhiteSpace(cfg.NombreConsultorio)
                    ? $"{cfg.NombreConsultorio.Trim()} — {_subtitulo}"
                    : _subtitulo;
                _gfx.DrawString(sub, new XFont("Arial", 9.5, XFontStyleEx.Bold),
                    XBrushes.White, new XPoint(textX, 49));

                if (cfg.TieneDatos)
                {
                    string contacto = cfg.ResumenContacto();
                    if (!string.IsNullOrWhiteSpace(contacto))
                    {
                        _gfx.DrawString(contacto, new XFont("Arial", 8, XFontStyleEx.Regular),
                            XBrushes.White, new XPoint(textX, 66));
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
                EnsureSpace(42);
                _gfx.DrawString(title, FontSection, _brushBlack, new XPoint(_margin, _y));
                _y += 22;
                _gfx.DrawLine(_penDark, _margin, _y, _margin + _contentWidth, _y);
                _y += 16;
            }

            public void DrawFieldTable(List<(string label, string value)> fields)
            {
                double labelW = 110;
                double valueW = _contentWidth - labelW;
                double rh = 26;

                foreach (var f in fields)
                {
                    EnsureSpace(rh);
                    var rectLabel = new XRect(_margin, _y, labelW, rh);
                    _gfx.DrawRectangle(_brushLabelBg, rectLabel);
                    _gfx.DrawRectangle(_penBorder, rectLabel);
                    _gfx.DrawString(f.label, FontLabel, _brushBlack,
                        new XRect(_margin + 6, _y, labelW - 10, rh), XStringFormats.CenterLeft);

                    var rectValue = new XRect(_margin + labelW, _y, valueW, rh);
                    _gfx.DrawRectangle(_penBorder, rectValue);
                    _gfx.DrawString(f.value ?? "", FontValue, _brushBlack,
                        new XRect(_margin + labelW + 6, _y, valueW - 12, rh), XStringFormats.CenterLeft);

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
                    _gfx.DrawString(line, font, _brushBlack, new XPoint(_margin, _y));
                    _y += lineHeight;
                }
                _y += 14;
            }

            private List<string> WrapText(string text, XFont font, double maxWidth)
            {
                var lines = new List<string>();
                if (string.IsNullOrEmpty(text)) return lines;

                foreach (var paragraph in text.Replace("\r", "").Split('\n'))
                {
                    var words = paragraph.Split(' ');
                    var current = "";
                    foreach (var word in words)
                    {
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
                double headerH = 28;
                double rowH = 26;

                EnsureSpace(headerH);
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
                    new XRect(x, _y, totalValW, rowH), XStringFormats.CenterRight);
                _y += rowH + 16;
            }

            public void DrawSeguimientoPagos(decimal montoTotal, int filas = 6)
            {
                // Salta de página si no cabe el bloque completo (título + referencia + tabla)
                double rowH = 30;
                double headerH = 26;
                double blockH = 22 + 16 + 16 + headerH + (filas * rowH) + 10;
                EnsureSpace(blockH);

                DrawSectionTitle("Cuadro de seguimiento de pagos");

                // Referencia del presupuesto total a descontar
                _gfx.DrawString("Presupuesto total: " + montoTotal.ToString("C2", _culture) +
                    "  (completar a mano cuando el paciente abone)",
                    FontValue, _brushBlack, new XPoint(_margin, _y));
                _y += 18;

                // Columnas: Fecha | Monto abonado | Saldo restante del presupuesto
                double[] colW = { 110, 150, _contentWidth - 110 - 150 };
                string[] headers = { "Fecha", "Monto abonado", "Saldo restante del presupuesto" };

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
                    _gfx.DrawString(values[i] ?? "", FontTableBody, _brushBlack, rect, fmt);
                    x += colW[i];
                }
            }

            /// <summary>
            /// Dibuja una tabla genérica (cabecera + filas) con paginación automática.
            /// alignRight indica qué columnas alinear a la derecha (típico para montos).
            /// </summary>
            public void DrawGenericTable(string[] headers, double[] colW, List<string[]> rows, bool[]? alignRight = null)
            {
                double headerH = 26;
                double rowH = 24;

                EnsureSpace(headerH);
                DrawTableHeaderRow(headers, colW, headerH);
                _y += headerH;

                bool cabeceraPendiente = false;
                for (int r = 0; r < Math.Max(rows.Count, 1); r++)
                {
                    double yAntes = _y;
                    EnsureSpace(rowH);
                    if (_y != yAntes) cabeceraPendiente = true;
                    if (cabeceraPendiente)
                    {
                        DrawTableHeaderRow(headers, colW, headerH);
                        _y += headerH;
                        cabeceraPendiente = false;
                    }

                    string[] vals = r < rows.Count ? rows[r] : new string[headers.Length];
                    var aligns = new XStringFormat[headers.Length];
                    for (int i = 0; i < headers.Length; i++)
                        aligns[i] = (alignRight != null && i < alignRight.Length && alignRight[i]) ? XStringFormats.CenterRight : XStringFormats.CenterLeft;
                    DrawTableRow(vals, colW, rowH, aligns);
                    _y += rowH;
                }
                _y += 14;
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
                double blockHeight = 22 + 12 + (lineas.Count * lineHeight) + 6 + 50;

                // Si el bloque completo (conformidad + firmas) no cabe, pasa entero a la siguiente página.
                EnsureSpace(blockHeight);

                DrawSectionTitle("Conformidad y autorización");
                DrawWrappedText(texto, FontTerminos);
                // Firmas: centradas en el espacio libre de la página cuando hay holgura,
                // para no dejar ni hueco gigante en medio ni amontonar arriba.
                double needed = 50;
                EnsureSpace(needed);
                double centro = (_y + _pageBottom) / 2;
                double lineY = Math.Max(_y + 24, centro);
                double colW = 220;

                _gfx!.DrawLine(_penDark, _margin, lineY, _margin + colW, lineY);
                _gfx.DrawString("Firma del Paciente", FontTableBody, _brushBlack,
                    new XRect(_margin, lineY + 6, colW, 16), XStringFormats.Center);

                _gfx.DrawLine(_penDark, _margin + _contentWidth - colW, lineY, _margin + _contentWidth, lineY);
                _gfx.DrawString("Firma del Profesional", FontTableBody, _brushBlack,
                    new XRect(_margin + _contentWidth - colW, lineY + 6, colW, 16), XStringFormats.Center);

                _y = lineY + 30;
            }
        }
    }
}
