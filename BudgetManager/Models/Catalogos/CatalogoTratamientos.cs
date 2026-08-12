using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using BudgetManager.GlobalExceptionHandler;

namespace BudgetManager.Models.Catalogos
{
    /// <summary>
    /// Una prestación del nomenclador de Aranceles Odontológicos Mínimos.
    /// </summary>
    public sealed record Tratamiento(
        string Codigo,
        string Descripcion,
        string Capitulo,
        string? Subcategoria,
        decimal Arancel)
    {
        /// <summary>Texto que se muestra en el desplegable y queda en el TextBox.</summary>
        public string TextoBusqueda => $"{Codigo} - {Descripcion}";

        /// <summary>Arancel formateado en pesos argentinos.</summary>
        public string ArancelFormateado =>
            Arancel.ToString("C0", CultureInfo.GetCultureInfo("es-AR"));

        /// <summary>
        /// Precio efectivo: el override editado si existe, sino el arancel base del nomenclador.
        /// Permite editar precios sin tocar el record inmutable.
        /// </summary>
        public decimal ArancelVigente =>
            CatalogoTratamientos.Overrides.TryGetValue(Codigo, out var precio) ? precio : Arancel;

        public override string ToString() => TextoBusqueda;
    }

    /// <summary>
    /// Nomenclador de tratamientos odontológicos.
    /// Fuente: Colegio de Odontólogos de la Provincia de Buenos Aires,
    /// "Aranceles Odontológicos Mínimos" vigentes desde el 01/07/2026.
    /// Generado desde glosario_tratamientos.pdf.
    /// </summary>
    public static class CatalogoTratamientos
    {
        /// <summary>Fecha de vigencia del nomenclador cargado.</summary>
        public static readonly DateTime Vigencia = new(2026, 7, 1);

        /// <summary>Valor hora odontológica (honorarios + costos directos e indirectos).</summary>
        public const decimal ValorHoraCompleto = 71074m;

        /// <summary>Valor hora odontológica (solo honorarios).</summary>
        public const decimal ValorHoraHonorarios = 35538m;

        private static readonly IReadOnlyList<Tratamiento> _todos = new List<Tratamiento>
        {
            new("01.01", "Examen-Diagnóstico-Fichado y Plan de Tratamiento", "CONSULTAS", null, 45941m),
            new("01.02", "Consulta nocturna. Domingos y Feriados", "CONSULTAS", null, 49893m),
            new("01.03", "Vista a Domicilio", "CONSULTAS", null, 67673m),
            new("01.04", "Consultas de Urgencias. Prestación que no constituye paso intermedio y/o final de tratamiento", "CONSULTAS", null, 49893m),
            new("02.05", "Composite Simple", "OPERATORIA DENTAL", null, 90112m),
            new("02.06", "Composite Compuesto", "OPERATORIA DENTAL", null, 149152m),
            new("02.07", "Composite globalizado por cavidad", "OPERATORIA DENTAL", null, 149152m),
            new("02.08", "Reconstrucción de ángulo dientes anteriores", "OPERATORIA DENTAL", null, 159691m),
            new("03.01", "Tratamiento unirradicular", "ENDODONCIA", null, 166346m),
            new("03.02", "Tratamiento multirradicular (dos conductos)", "ENDODONCIA", null, 235084m),
            new("03.03", "Tratamiento multirradicular (tres conductos)", "ENDODONCIA", null, 283162m),
            new("03.04", "Tratamiento multirradicular (cuatro conductos)", "ENDODONCIA", null, 329900m),
            new("03.05", "Biopulpectomía parcial", "ENDODONCIA", null, 112862m),
            new("03.06", "Necropulpectomía parcial (momificación)", "ENDODONCIA", null, 118447m),
            new("03.07", "Desobturación", "ENDODONCIA", null, 132627m),
            new("04.01.01", "Incrustaciones metálicas cavidad simples", "PROTESIS", "PROTESIS FIJA", 379415m),
            new("04.01.02", "Incrustaciones metálicas cavidad compuesta", "PROTESIS", "PROTESIS FIJA", 479087m),
            new("04.01.03", "Incrustaciones de porcelana", "PROTESIS", "PROTESIS FIJA", 520852m),
            new("04.01.04", "Colada entera", "PROTESIS", "PROTESIS FIJA", 720826m),
            new("04.01.05", "Corona Colada con frente. VEENER", "PROTESIS", "PROTESIS FIJA", 708144m),
            new("04.01.06", "Corona revestido en acrílico", "PROTESIS", "PROTESIS FIJA", 708144m),
            new("04.01.07", "Corona espiga", "PROTESIS", "PROTESIS FIJA", 470114m),
            new("04.01.08", "Perno muñón simple", "PROTESIS", "PROTESIS FIJA", 312635m),
            new("04.01.09", "Perno muñón seccionado o pasante", "PROTESIS", "PROTESIS FIJA", 488127m),
            new("04.01.10", "Tramo de puente colado", "PROTESIS", "PROTESIS FIJA", 196953m),
            new("04.01.11", "Corona de acrílico", "PROTESIS", "PROTESIS FIJA", 463955m),
            new("04.01.12", "Elemento provisorio por unidad", "PROTESIS", "PROTESIS FIJA", 125521m),
            new("04.01.13", "Corona porcelana sobre metal", "PROTESIS", "PROTESIS FIJA", 967878m),
            new("04.01.14", "Tramo de puente porcelana sobre metal", "PROTESIS", "PROTESIS FIJA", 753914m),
            new("04.01.15", "Extracción corona y/o perno", "PROTESIS", "PROTESIS FIJA", 129272m),
            new("04.02.01", "De acrílico: Hasta cuatro dientes", "PROTESIS", "PRÓTESIS REMOVIBLE", 671526m),
            new("04.02.02", "De acrílico: de cinco o más dientes", "PROTESIS", "PRÓTESIS REMOVIBLE", 736022m),
            new("04.02.03", "Colados de12+ Cromo Cobalto: Hasta cuatro dientes", "PROTESIS", "PRÓTESIS REMOVIBLE", 1057139m),
            new("04.02.04", "Colados de Cromo Cobalto: De cinco o más dientes", "PROTESIS", "PRÓTESIS REMOVIBLE", 1233252m),
            new("04.02.05", "Prótesis Parcial Inmediata", "PROTESIS", "PRÓTESIS REMOVIBLE", 697526m),
            new("04.03.01", "Prótesis Completa Superior", "PROTESIS", "PRÓTESIS COMPLETA", 973703m),
            new("04.03.02", "Prótesis Completa Inferior", "PROTESIS", "PRÓTESIS COMPLETA", 973703m),
            new("04.03.03", "Prótesis Completa Inmediata", "PROTESIS", "PRÓTESIS COMPLETA", 973703m),
            new("04.03.04", "Base colada para prótesis completa", "PROTESIS", "PRÓTESIS COMPLETA", 423936m),
            new("04.04.01", "Compostura Simple", "PROTESIS", "VARIOS", 142983m),
            new("04.04.02", "Compostura con agregado de un diente", "PROTESIS", "VARIOS", 151182m),
            new("04.04.03", "Compostura con agregado de un retenedor", "PROTESIS", "VARIOS", 121528m),
            new("04.04.04", "Compostura con agregado de un diente y un retenedor", "PROTESIS", "VARIOS", 200917m),
            new("04.04.05", "Dientes subsiguientes cada uno", "PROTESIS", "VARIOS", 90112m),
            new("04.04.06", "Retenedor subsiguientes cada uno", "PROTESIS", "VARIOS", 60733m),
            new("04.04.07", "Soldado de retención en ap. de Cromo Cobalto c/agregado de un diente", "PROTESIS", "VARIOS", 281732m),
            new("04.04.08", "Retención subsiguiente", "PROTESIS", "VARIOS", 97260m),
            new("04.04.09", "Carilla de acrílico", "PROTESIS", "VARIOS", 136030m),
            new("04.04.10", "Rebasado de prótesis cada uno", "PROTESIS", "VARIOS", 199007m),
            new("04.04.11", "Cubeta individual", "PROTESIS", "VARIOS", 83973m),
            new("04.04.12", "Levante de articulación, en acrílico traslucido y retenedores forjados en acero", "PROTESIS", "VARIOS", 543259m),
            new("05.00", "Ficha de prevención", "ODONTOLOGÍA PREVENTIVA", null, 45941m),
            new("05.01", "Tartrectomía y cepillado mecánico", "ODONTOLOGÍA PREVENTIVA", null, 67673m),
            new("05.02", "Consulta preventiva periódica. Cepillado previo y aplicación de flúor", "ODONTOLOGÍA PREVENTIVA", null, 69194m),
            new("05.03", "Aplicación cariostáticos por hemiarcada", "ODONTOLOGÍA PREVENTIVA", null, 65739m),
            new("05.04", "Enseñanza de Técnicas de higiene bucal. Detección y control de placas bacteriana", "ODONTOLOGÍA PREVENTIVA", null, 67855m),
            new("05.05", "Sellantes de puntos y fisuras. Por pieza dental", "ODONTOLOGÍA PREVENTIVA", null, 61362m),
            new("06.01", "Consulta estudio", "ORTODONCIA Y ORTOPEDIA FUNCIONAL", null, 162666m),
            new("06.02", "Tratamiento de la dentición primaria o mixta", "ORTODONCIA Y ORTOPEDIA FUNCIONAL", null, 2827546m),
            new("06.03", "Tratamiento de la dentición permanente", "ORTODONCIA Y ORTOPEDIA FUNCIONAL", null, 4712171m),
            new("06.04", "Corrección de malposiciones simples con espacio", "ORTODONCIA Y ORTOPEDIA FUNCIONAL", null, 1344686m),
            new("06.05", "Consulta periódica de contención", "ORTODONCIA Y ORTOPEDIA FUNCIONAL", null, 112862m),
            new("06.06", "Consulta periódica de control", "ORTODONCIA Y ORTOPEDIA FUNCIONAL", null, 112862m),
            new("07.01", "Motivación", "ODONTOPEDIATRIA", null, 99100m),
            new("07.02", "Mantenedor de espacio fijo", "ODONTOPEDIATRIA", null, 283162m),
            new("07.03", "Mantenedor de espacio removible", "ODONTOPEDIATRIA", null, 226188m),
            new("07.04", "Tratamiento de dientes primarios con formocresol", "ODONTOPEDIATRIA", null, 112862m),
            new("07.05", "Corona metálica de acero y similares", "ODONTOPEDIATRIA", null, 211550m),
            new("07.06.01", "Reducción de luxación con inmovilización dentaria", "ODONTOPEDIATRIA", null, 283162m),
            new("07.06.02", "Luxación total. Reimplante e inmovilización dentaria", "ODONTOPEDIATRIA", null, 347116m),
            new("07.06.03", "Fractura amelodentaria. Protección pulpar con coronas provisorias", "ODONTOPEDIATRIA", null, 212045m),
            new("08.01", "Consulta estudio- Diagnóstico- Pronóstico", "PERIODONCIA", null, 99100m),
            new("08.02", "Tratamiento de gingivitis marginal crónica", "PERIODONCIA", null, 136797m),
            new("08.03", "Tratamiento de Periodontitis destructiva leve o moderada. Bolsas de hasta 5 mm. Por sector. (Seis sectores)", "PERIODONCIA", null, 103352m),
            new("08.04", "Tratamiento de Periodontitis severa. Bolsas de 6 mm o más. Por sector (Seis sectores)", "PERIODONCIA", null, 136030m),
            new("08.05", "Desgaste Selectivo o armonización oclusal", "PERIODONCIA", null, 210446m),
            new("08.06", "Placas oclusales de acrílico miorrelajantes", "PERIODONCIA", null, 550710m),
            new("08.07", "Aparato de estabilización oclusal en R. C", "PERIODONCIA", null, 550710m),
            new("08.08", "A.T.M. y Bruxismo, Terapia Farmacológica y Fisioterapia", "PERIODONCIA", null, 99100m),
            new("08.09", "Ferulización temporaria", "PERIODONCIA", null, 90112m),
            new("09.01.01", "Periapical. Técnicas de cono corto o cono largo", "RADIOLOGIA", "INTRAORALES", 26216m),
            new("09.01.02", "Bite- wing", "RADIOLOGIA", "INTRAORALES", 26216m),
            new("09.01.03", "Oclusal 6 x 8 cm", "RADIOLOGIA", "INTRAORALES", 35803m),
            new("09.01.04", "Media seriada de 7 películas", "RADIOLOGIA", "INTRAORALES", 99058m),
            new("09.01.05", "Seriada de 14 películas", "RADIOLOGIA", "INTRAORALES", 151182m),
            new("09.02.01", "Extrabucales. Primera exposición", "RADIOLOGIA", "EXTRAORALES", 53948m),
            new("09.02.02", "Extrabucales. Por exposición subsiguiente", "RADIOLOGIA", "EXTRAORALES", 45424m),
            new("09.02.03", "Articulación témporo- mandibular. (6 tomas)", "RADIOLOGIA", "EXTRAORALES", 105258m),
            new("09.02.04", "Pantomografía", "RADIOLOGIA", "EXTRAORALES", 105258m),
            new("09.02.05", "Telerradiografía cefalométrica", "RADIOLOGIA", "EXTRAORALES", 105258m),
            new("09.02.06", "Sialografía", "RADIOLOGIA", "EXTRAORALES", 161042m),
            new("10.01", "Extracción simple", "CIRUGÍA", null, 90368m),
            new("10.02", "Plástica de comunicación buco- sinusal", "CIRUGÍA", null, 114743m),
            new("10.03", "Biopsia por punción o aspiración", "CIRUGÍA", null, 102441m),
            new("10.04", "Alveolectomía estabilizadora y/o correctiva. 6 zonas. Por zona", "CIRUGÍA", null, 60733m),
            new("10.05", "Reimplante dentario inmediato al traumatismo", "CIRUGÍA", null, 128707m),
            new("10.06", "Incisión y drenaje de abscesos por vía intrabucal", "CIRUGÍA", null, 56192m),
            new("10.07", "Biopsia por escisión", "CIRUGÍA", null, 141603m),
            new("10.08", "Alargamiento quirúrgico de la corona clínica", "CIRUGÍA", null, 75421m),
            new("10.09", "Extracción de dientes o restos radiculares con retención mucosa", "CIRUGÍA", null, 181062m),
            new("10.10", "Germectomía", "CIRUGÍA", null, 376756m),
            new("10.11", "Liberación de dientes retenidos", "CIRUGÍA", null, 166346m),
            new("10.12", "Apicectomía", "CIRUGÍA", null, 192105m),
            new("10.13", "Tratamiento de osteomielitis", "CIRUGÍA", null, 229858m),
            new("10.14", "Extracción de cuerpo extraño", "CIRUGÍA", null, 184320m),
            new("10.15", "Eliminación de hiperplasias paraprotéticas con o sin profundización de surcos", "CIRUGÍA", null, 197532m),
            new("10.16", "Frenectomía", "CIRUGÍA", null, 197532m),
            new("10.17", "Radectomía", "CIRUGÍA", null, 197532m),
            new("10.18", "Extracción por alveolectomía externa (complicación de extracción)", "CIRUGÍA", null, 133214m),
            new("10.19", "Extracción de dientes en retención ósea", "CIRUGÍA", null, 345153m),
            new("10.20", "Sutura de encías como tratamiento de lesión traumática", "CIRUGÍA", null, 75421m),
        }.AsReadOnly();

        /// <summary>Todas las prestaciones del nomenclador.</summary>
        public static IReadOnlyList<Tratamiento> Todos => _todos;

        /// <summary>Capítulos del nomenclador, en el orden del documento.</summary>
        public static IReadOnlyList<string> Capitulos { get; } =
            _todos.Select(t => t.Capitulo).Distinct().ToList().AsReadOnly();

        /// <summary>
        /// Búsqueda predictiva insensible a mayúsculas y acentos. Los términos pueden ir
        /// en cualquier orden: "corona porcelana" encuentra "Corona porcelana sobre metal".
        /// Prioriza coincidencias por código y por prefijo de palabra.
        /// </summary>
        public static IEnumerable<Tratamiento> Buscar(string? termino, int maximo = 25)
        {
            if (string.IsNullOrWhiteSpace(termino))
                return _todos.Take(maximo);

            var palabras = Normalizar(termino)
                .Split(' ', StringSplitOptions.RemoveEmptyEntries);

            if (palabras.Length == 0)
                return _todos.Take(maximo);

            return _todos
                .Select(t => new { Item = t, Puntaje = Puntuar(t, palabras) })
                .Where(x => x.Puntaje > 0)
                .OrderByDescending(x => x.Puntaje)
                .ThenBy(x => x.Item.Codigo, StringComparer.Ordinal)
                .Take(maximo)
                .Select(x => x.Item);
        }

        /// <summary>
        /// Puntúa una prestación contra los términos buscados.
        /// Devuelve 0 si alguna palabra no coincide (todas deben estar presentes).
        /// </summary>
        private static int Puntuar(Tratamiento t, string[] palabras)
        {
            string desc = Normalizar(t.Descripcion);
            string cap = Normalizar(t.Capitulo);
            int total = 0;

            foreach (var p in palabras)
            {
                if (t.Codigo.StartsWith(p, StringComparison.Ordinal)) { total += 100; continue; }
                if (desc.StartsWith(p, StringComparison.Ordinal)) { total += 50; continue; }
                if (AlgunaPalabraEmpiezaCon(desc, p)) { total += 25; continue; }
                if (desc.Contains(p, StringComparison.Ordinal)) { total += 10; continue; }
                if (cap.Contains(p, StringComparison.Ordinal)) { total += 5; continue; }

                return 0; // esta palabra no aparece: descartar la prestación
            }

            return total;
        }

        private static bool AlgunaPalabraEmpiezaCon(string texto, string prefijo)
        {
            foreach (var palabra in texto.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                if (palabra.StartsWith(prefijo, StringComparison.Ordinal))
                    return true;

            return false;
        }

        /// <summary>Busca una prestación por su código exacto (ej. "04.01.13").</summary>
        public static Tratamiento? PorCodigo(string? codigo) =>
            string.IsNullOrWhiteSpace(codigo)
                ? null
                : _todos.FirstOrDefault(t =>
                    t.Codigo.Equals(codigo.Trim(), StringComparison.OrdinalIgnoreCase));

        /// <summary>
        /// Interpreta el texto de un TextBox: acepta "04.01.13 - Corona..." o la
        /// descripción sola, y devuelve la prestación si hay coincidencia exacta.
        /// Devuelve null si el usuario escribió un tratamiento libre.
        /// </summary>
        public static Tratamiento? Interpretar(string? texto)
        {
            if (string.IsNullOrWhiteSpace(texto)) return null;
            texto = texto.Trim();

            int guion = texto.IndexOf(" - ", StringComparison.Ordinal);
            if (guion > 0)
            {
                var porCodigo = PorCodigo(texto[..guion]);
                if (porCodigo != null) return porCodigo;
            }

            string norm = Normalizar(texto);

            return _todos.FirstOrDefault(t => Normalizar(t.Descripcion) == norm)
                ?? _todos.FirstOrDefault(t => Normalizar(t.TextoBusqueda) == norm);
        }

        /// <summary>Pasa a minúsculas y quita acentos, para comparar sin diacríticos.</summary>
        public static string Normalizar(string texto)
        {
            if (string.IsNullOrEmpty(texto)) return string.Empty;

            var sb = new StringBuilder(texto.Length);

            foreach (char c in texto.ToLowerInvariant().Normalize(NormalizationForm.FormD))
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                    sb.Append(c);

            return sb.ToString().Normalize(NormalizationForm.FormC);
        }

        // ===== Edición de precios (persistidos en aranceles.json) =====
        // El nomenclador base es inmutable (record). Los precios editados viven en este
        // diccionario de overrides codigo -> precio, y se materializan vía ArancelVigente.

        /// <summary>
        /// Precios editados por el usuario: codigo de prestación -> monto. Vacío = todos usan
        /// el arancel base del nomenclador. Se carga desde aranceles.json al arrancar.
        /// </summary>
        public static Dictionary<string, decimal> Overrides { get; } = new();

        /// <summary>
        /// Hook de test: si no es null, reemplaza la escritura real a disco en
        /// <see cref="GuardarOverrides"/>. Permite simular fallos de IO sin tocar el archivo
        /// de producción (usado por los tests de EditorAranceles, ID-018). En runtime queda null.
        /// </summary>
        internal static Action<string>? GuardarOverridesHook { get; set; }

        /// <summary>Ruta por defecto del archivo de overrides (junto al ejecutable).</summary>
        public static string RutaOverrides =>
            AppPaths.ArancelesJson;

        /// <summary>
        /// Carga los overrides desde aranceles.json. Si el archivo no existe o falla el parseo,
        /// se deja Overrides vacío (todos usan el arancel base) y se registra la causa en
        /// logs/error.log (ID-020) para no tragar la excepción en silencio. No lanza excepciones.
        /// <summary>
        /// Carga los overrides desde aranceles.json. Orden de resolución (ID-021 + fix cliente):
        /// primero el archivo junto al ejecutable (portable, source of truth); si no existe o no
        /// se puede leer, el respaldo en el perfil del usuario (%LocalAppData%\DentiPlan, siempre
        /// escribible). Si ambos fallan, Overrides queda vacío (precios base) y se registra el
        /// motivo en logs/error.log (ID-020) en lugar de tragar la excepción. No lanza.
        /// </summary>
        public static void CargarOverrides(string? ruta = null)
        {
            Overrides.Clear();
            var candidatos = new List<string>();
            if (ruta != null) candidatos.Add(ruta);
            else
            {
                candidatos.Add(RutaOverrides);                       // junto al exe (portable)
                candidatos.Add(AppPaths.ArancelesJsonUsuario);       // perfil del usuario (fallback)
            }

            foreach (var path in candidatos)
            {
                try
                {
                    if (!File.Exists(path)) continue;

                    var json = File.ReadAllText(path);
                    var leido = JsonSerializer.Deserialize<Dictionary<string, decimal>>(json);
                    if (leido == null) continue;

                    foreach (var kv in leido)
                        if (!string.IsNullOrWhiteSpace(kv.Key))
                            Overrides[kv.Key.Trim()] = kv.Value;
                    return; // éxito: el primero que lee válido gana
                }
                catch (Exception ex)
                {
                    // ID-020: dejar traza (ruta + motivo) en lugar de ignorar en silencio.
                    // Overrides ya quedó vacío -> fallback a precios base, pero con evidencia.
                    GlobalExceptionHandler.GlobalExceptionHandler.RegistrarLogPublico(
                        new InvalidOperationException(
                            $"No se pudieron cargar los overrides de aranceles desde '{path}'. " +
                            $"Se usarán los precios base. Motivo: {ex.Message}", ex),
                        "CatalogoTratamientos");
                }
            }
        }

        /// <summary>
        /// Persiste los overrides indicados en aranceles.json. Si no hay ninguno editado,
        /// escribe un objeto vacío (para que la próxima carga sea determinista).
        /// Orden de escritura (fix cliente): intenta la ruta indicada (junto al exe, portable);
        /// si falla por permisos (p.ej. app en C:\Program Files, solo-lectura para el usuario
        /// común), hace fallback a %LocalAppData%\DentiPlan\aranceles.json, que SIEMPRE es
        /// escribible. Así el cliente nunca pierde sus aranceles editados ni la app crashea.
        /// </summary>
        public static void GuardarOverrides(Dictionary<string, decimal> overrides, string? ruta = null)
        {
            var path = ruta ?? RutaOverrides;
            // ID-018: en tests permite simular fallos de IO; en runtime escribe de verdad.
            if (GuardarOverridesHook != null)
            {
                GuardarOverridesHook(path);
                return;
            }
            try
            {
                var json = JsonSerializer.Serialize(overrides,
                    new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(path, json);
            }
            catch (Exception ex)
            {
                // Fallback: la ruta pedida no es escribible (p.ej. app en C:\Program Files,
                // solo-lectura para el usuario común). Usar el perfil del usuario, que SIEMPRE
                // es escribible, para no perder los aranceles editados ni crashear la app.
                try
                {
                    var perfil = AppPaths.ArancelesJsonUsuario;
                    Directory.CreateDirectory(AppPaths.DatabaseDir);
                    var json = JsonSerializer.Serialize(overrides,
                        new JsonSerializerOptions { WriteIndented = true });
                    File.WriteAllText(perfil, json);
                    return;
                }
                catch (Exception exPerfil)
                {
                    // Ni la ruta pedida ni el perfil: registrar para diagnóstico y relanzar para
                    // que el caller (EditorArancelesWindow) informe al usuario sin crashear.
                    GlobalExceptionHandler.GlobalExceptionHandler.RegistrarLogPublico(
                        new InvalidOperationException(
                            $"No se pudo guardar aranceles.json ni en '{path}' ni en el perfil. " +
                            $"Motivo perfil: {exPerfil.Message}. Motivo original: {ex.Message}", ex),
                        "CatalogoTratamientos");
                    throw;
                }
            }
        }
    }
}
