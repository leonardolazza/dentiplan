using System;
using System.Collections.Generic;
using System.IO;
using PdfSharp.Drawing;
using PdfSharp.Drawing.Layout;
using PdfSharp.Pdf;
using BudgetManager.Models.DTOs;

namespace BudgetManager
{
    /// <summary>
    /// Clase encargada de generar el PDF corporativo de dos páginas con el diseño idéntico
    /// al modelo de CEO (Consultorios de Especialidades Odontológicas).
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
            var culture = System.Globalization.CultureInfo.CreateSpecificCulture("es-AR");

            // 1. Inicializar documento PDF
            using (var document = new PdfDocument())
            {
                document.Info.Title = "Presupuesto CEO";

                // ========================================================================
                // PÁGINA 1: CABECERA, RESUMEN CLÍNICO Y DESCRIPCIÓN DEL TRABAJO
                // ========================================================================
                var page1 = document.AddPage();
                double pageWidth = page1.Width.Point;
                double pageHeight = page1.Height.Point;

                using (var gfx = XGraphics.FromPdfPage(page1))
                {
                    // Fuentes y colores para la Página 1
                    var fontSerifTitle = new XFont("Georgia", 38, XFontStyleEx.Regular);
                    var fontSectionHeader = new XFont("Georgia", 20, XFontStyleEx.Bold);
                    var fontLabel = new XFont("Arial", 12, XFontStyleEx.Bold);
                    var fontValue = new XFont("Arial", 11, XFontStyleEx.Regular);

                    var brushBlack = XBrushes.Black;
                    var brushBeigeHeader = new XSolidBrush(XColor.FromArgb(226, 220, 208)); // Fondo banner superior
                    var brushBeigeLabel = new XSolidBrush(XColor.FromArgb(235, 220, 198)); // Fondo etiquetas resumen
                    var penBorder = new XPen(XColor.FromArgb(181, 169, 153), 1); // Borde fino beige/marrón
                    var penDarkBorder = new XPen(XColor.FromArgb(0, 0, 0), 1.5); // Borde negro descripción
                    var penHeaderDivider = new XPen(XColor.FromArgb(0, 0, 0), 2); // Línea negra gruesa bajo cabecera

                    // A. BANNER DE CABECERA (Y: 0 a 115)
                    // Rellenamos el fondo beige desde la esquina (0,0) abarcando todo el ancho.
                    gfx.DrawRectangle(brushBeigeHeader, new XRect(0, 0, pageWidth, 115));

                    // Dibujar título "Presupuesto" a la izquierda (Georgia, elegante)
                    // Coordenadas: X=40, Y=35, Ancho=250, Alto=60.
                    var titleRect = new XRect(40, 35, 250, 60);
                    gfx.DrawString("Presupuesto", fontSerifTitle, brushBlack, titleRect, XStringFormats.TopLeft);

                    // Incrustar logotipo a la derecha en el banner
                    string logoPath = BuscarLogoPath();
                    if (File.Exists(logoPath))
                    {
                        // Coordenadas del Logo: X=pageWidth - 250 (345 aprox), Y=12, Ancho=210, Alto=90.
                        var image = XImage.FromFile(logoPath);
                        gfx.DrawImage(image, pageWidth - 250, 12, 210, 90);
                    }

                    // Línea divisoria negra gruesa debajo de la cabecera
                    // Coordenadas: X1=0, Y1=115 a X2=pageWidth, Y2=115.
                    gfx.DrawLine(penHeaderDivider, 0, 115, pageWidth, 115);


                    // B. SECCIÓN "Resumen del proyecto" (Y: 140 a 290)
                    // Título de la sección: Georgia Bold, Y=140.
                    gfx.DrawString("Resumen del proyecto", fontSectionHeader, brushBlack, new XPoint(40, 140));

                    // Tabla de Resumen Clínico (4 Filas de Alto 28)
                    // Fila 1: Paciente, Fila 2: Tratamiento, Fila 3: Estado, Fila 4: Doctor
                    double tableTop = 160;
                    double rowHeight = 28;
                    double labelWidth = 110;
                    double valueWidth = pageWidth - 80 - labelWidth; // 405 puntos

                    var fields = new List<(string label, string value)>
                    {
                        ("Paciente:", clienteNombre),
                        ("Tratamiento:", tratamiento),
                        ("Estado:", estado),
                        ("Doctor:", doctor)
                    };

                    for (int i = 0; i < fields.Count; i++)
                    {
                        double y = tableTop + (i * rowHeight);

                        // Celda de la etiqueta (Fondo beige y borde)
                        var rectLabel = new XRect(40, y, labelWidth, rowHeight);
                        gfx.DrawRectangle(brushBeigeLabel, rectLabel);
                        gfx.DrawRectangle(penBorder, rectLabel);
                        // Escribir texto de etiqueta (X=48 con padding, Y alineado al centro vertical)
                        gfx.DrawString(fields[i].label, fontLabel, brushBlack, rectLabel, XStringFormats.CenterLeft);

                        // Celda del valor (Fondo blanco implícito y borde)
                        var rectValue = new XRect(40 + labelWidth, y, valueWidth, rowHeight);
                        gfx.DrawRectangle(penBorder, rectValue);
                        // Escribir texto del valor (X=40 + labelWidth + 8 con padding)
                        gfx.DrawString(fields[i].value ?? "", fontValue, brushBlack, 
                            new XRect(40 + labelWidth + 8, y, valueWidth - 16, rowHeight), 
                            XStringFormats.CenterLeft);
                    }


                    // C. SECCIÓN "Descripción del presupuesto" (Y: 310 a 580)
                    // Título de la sección: Georgia Bold, Y=320.
                    gfx.DrawString("Descripción del presupuesto", fontSectionHeader, brushBlack, new XPoint(40, 320));

                    // Recuadro Negro para Descripción
                    // Coordenadas: X=40, Y=340, Ancho=pageWidth-80 (515), Alto=200.
                    var boxRect = new XRect(40, 340, pageWidth - 80, 200);
                    gfx.DrawRectangle(penDarkBorder, boxRect);

                    // Escribir texto largo (con ajuste de línea automático)
                    var formatter = new XTextFormatter(gfx);
                    var textRect = new XRect(50, 350, pageWidth - 100, 180); // Margen interno de 10px
                    formatter.DrawString(descripcion, fontValue, brushBlack, textRect, XStringFormats.TopLeft);


                    // D. TÍTULO SECCIÓN AL PIE DE PÁGINA 1
                    // Título de la sección: Georgia Bold, Y=580.
                    gfx.DrawString("Costo y Dias de pagos", fontSectionHeader, brushBlack, new XPoint(40, 585));

                    // Línea divisoria gris claro
                    // Coordenadas: X1=40, Y1=600 a X2=pageWidth-40, Y2=600.
                    gfx.DrawLine(penBorder, 40, 600, pageWidth - 40, 600);
                }

                // ========================================================================
                // PÁGINA 2: TABLA DE PAGOS, TÉRMINOS Y FIRMAS
                // ========================================================================
                var page2 = document.AddPage();
                using (var gfx2 = XGraphics.FromPdfPage(page2))
                {
                    // Fuentes y pinceles para Página 2
                    var fontTableHeader = new XFont("Arial", 11, XFontStyleEx.Bold);
                    var fontTableBody = new XFont("Arial", 10, XFontStyleEx.Regular);
                    var fontSectionHeader = new XFont("Georgia", 20, XFontStyleEx.Bold);
                    var fontTerminos = new XFont("Arial", 9.5, XFontStyleEx.Regular);
                    var fontValidez = new XFont("Arial", 10, XFontStyleEx.Italic);

                    var brushBlack = XBrushes.Black;
                    var brushHeaderTable = new XSolidBrush(XColor.FromArgb(243, 244, 246)); // Gris muy claro para cabeceras
                    var penBorder = new XPen(XColor.FromArgb(209, 213, 219), 1); // Borde de tabla gris

                    // A. TABLA DE COSTOS Y PLAN DE PAGOS (Y: 40 a 200)
                    double gridTop = 40;
                    double col1Width = 145; // Concepto / Cuota
                    double col2Width = 120; // Fecha Límite
                    double col3Width = 115; // Monto a Abonar
                    double col4Width = 135; // Modalidad
                    double headerHeight = 35;
                    double rowHeight = 30;

                    // Dibujar cabeceras de tabla
                    var headers = new[] { "Concepto / Cuota", "Fecha Límite de Pago", "Monto a Abonar", "Modalidad (Efectivo/Transf)" };
                    double[] colWidths = { col1Width, col2Width, col3Width, col4Width };
                    
                    // Rellenar fondo gris claro y dibujar bordes para la fila de cabecera
                    double currentX = 40;
                    for (int i = 0; i < headers.Length; i++)
                    {
                        var rect = new XRect(currentX, gridTop, colWidths[i], headerHeight);
                        gfx2.DrawRectangle(brushHeaderTable, rect);
                        gfx2.DrawRectangle(penBorder, rect);
                        gfx2.DrawString(headers[i], fontTableHeader, brushBlack, rect, XStringFormats.Center);
                        currentX += colWidths[i];
                    }

                    // Dibujar filas de cuotas
                    for (int r = 0; r < 4; r++)
                    {
                        double y = gridTop + headerHeight + (r * rowHeight);
                        
                        // Obtener los datos correspondientes de la lista
                        string concepto = "";
                        string fechaStr = "___ / ___ / ____";
                        string montoStr = "$ _________";
                        string modalidad = "___________";

                        var cuotasList = System.Linq.Enumerable.ToList(cuotas ?? Array.Empty<CuotaDto>());
                        if (r < cuotasList.Count)
                        {
                            var cuota = cuotasList[r];
                            concepto = cuota.Concepto;
                            if (cuota.FechaLimite.HasValue)
                                fechaStr = cuota.FechaLimite.Value.ToString("dd/MM/yyyy");
                            if (cuota.Monto > 0)
                                montoStr = cuota.Monto.ToString("C2", culture);
                            modalidad = cuota.Modalidad;
                        }
                        else
                        {
                            // Conceptos por defecto
                            if (r == 0) concepto = "Pago Inicial / Seña";
                            else if (r == 1) concepto = "Cuota 1 (Mes 1)";
                            else if (r == 2) concepto = "Cuota 2 (Mes 2)";
                            else if (r == 3) concepto = "Cuota 3 (Mes 3)";
                        }

                        // Columna 1: Concepto
                        var r1 = new XRect(40, y, col1Width, rowHeight);
                        gfx2.DrawRectangle(penBorder, r1);
                        gfx2.DrawString(concepto, fontTableHeader, brushBlack, new XRect(48, y, col1Width - 10, rowHeight), XStringFormats.CenterLeft);

                        // Columna 2: Fecha Límite
                        var r2 = new XRect(40 + col1Width, y, col2Width, rowHeight);
                        gfx2.DrawRectangle(penBorder, r2);
                        gfx2.DrawString(fechaStr, fontTableBody, brushBlack, r2, XStringFormats.Center);

                        // Columna 3: Monto
                        var r3 = new XRect(40 + col1Width + col2Width, y, col3Width, rowHeight);
                        gfx2.DrawRectangle(penBorder, r3);
                        gfx2.DrawString(montoStr, fontTableBody, brushBlack, r3, XStringFormats.Center);

                        // Columna 4: Modalidad
                        var r4 = new XRect(40 + col1Width + col2Width + col3Width, y, col4Width, rowHeight);
                        gfx2.DrawRectangle(penBorder, r4);
                        gfx2.DrawString(modalidad, fontTableBody, brushBlack, r4, XStringFormats.Center);
                    }


                    // B. SECCIÓN "Conformidad y Autorización del Tratamiento" (Y: 220 a 380)
                    double terminosTop = gridTop + headerHeight + (4 * rowHeight) + 30; // aprox Y=200
                    gfx2.DrawString("Conformidad y Autorización del Tratamiento", fontSectionHeader, brushBlack, new XPoint(40, terminosTop));

                    // Texto legal
                    string terminosTexto = "Al firmar este documento, declaro que he sido debidamente informado sobre el plan de tratamiento propuesto y los honorarios detallados en el presente presupuesto. Comprendo y acepto las condiciones descritas, autorizando al profesional a cargo a dar inicio a los procedimientos clínicos indicados.";
                    var tf2 = new XTextFormatter(gfx2);
                    var terminosRect = new XRect(40, terminosTop + 15, pageWidth - 80, 75);
                    tf2.DrawString(terminosTexto, fontTerminos, brushBlack, terminosRect, XStringFormats.TopLeft);

                    // Validez del presupuesto
                    // Coordenada Y: terminosTop + 95.
                    gfx2.DrawString($"Validez del presupuesto: {validezDias} días.", fontValidez, brushBlack, new XPoint(40, terminosTop + 105));


                    // C. FIRMAS AL PIE DE PÁGINA (Y: 480 a 540)
                    double firmaY = terminosTop + 180; // aprox Y=380 + 100 = 480.
                    
                    // Línea de firma Paciente
                    gfx2.DrawLine(new XPen(XColor.FromArgb(0,0,0), 1), 40, firmaY, 240, firmaY);
                    gfx2.DrawString("Firma Paciente:", fontTableBody, brushBlack, new XPoint(40, firmaY + 12));

                    // Línea de firma Profesional
                    gfx2.DrawLine(new XPen(XColor.FromArgb(0,0,0), 1), pageWidth - 240, firmaY, pageWidth - 40, firmaY);
                    gfx2.DrawString("Firma del Profesional:", fontTableBody, brushBlack, new XPoint(pageWidth - 240, firmaY + 12));
                }

                // 6. Guardar el PDF resultante en la ruta del archivo provista
                document.Save(filePath);
            }
        }

        private static string BuscarLogoPath()
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            
            // Buscar en carpeta de desarrollo o salida binaria
            string path1 = Path.Combine(baseDir, "imagenes", "logo_nuevo_sin_fondo.png");
            if (File.Exists(path1)) return path1;

            string path2 = Path.Combine(baseDir, "..", "..", "..", "imagenes", "logo_nuevo_sin_fondo.png");
            if (File.Exists(path2)) return path2;

            // Carpeta del workspace
            string path3 = @"c:\Users\Leo\Desktop\gestor de presupuestos\imagenes\logo_nuevo_sin_fondo.png";
            if (File.Exists(path3)) return path3;

            return "logo_nuevo_sin_fondo.png";
        }
    }
}
