using System.Collections.Generic;
using System.Linq;
using System.Windows;
using BudgetManager.Models.Catalogos;

namespace BudgetManager
{
    /// <summary>
    /// Editor de precios de aranceles. Carga todas las prestaciones del nomenclador con su
    /// precio vigente (base u override) y permite editarlas; al guardar, persiste los overrides
    /// que difieren del arancel base en aranceles.json.
    /// </summary>
    public partial class EditorArancelesWindow : Window
    {
        // Fila editable del DataGrid.
        public sealed class FilaArancel
        {
            public string Codigo { get; set; } = string.Empty;
            public string Descripcion { get; set; } = string.Empty;
            public string Capitulo { get; set; } = string.Empty;
            public decimal Precio { get; set; }
            public decimal PrecioBase { get; set; }
        }

        private readonly List<FilaArancel> _filas = new();

        /// <summary>
        /// Hook de test para MessageBox (evita STA en los tests). En runtime queda null y se
        /// usa MessageBox.Show directo. Devuelve el MessageBoxResult simulado.
        /// </summary>
        internal Func<string, string, MessageBoxButton, MessageBoxImage, MessageBoxResult>? MostrarMensaje { get; set; }

        private MessageBoxResult ConfirmarCerrar()
        {
            if (MostrarMensaje != null)
                return MostrarMensaje(
                    "Hay cambios de precios sin guardar. ¿Desea guardarlos antes de salir?",
                    "Confirmar salida", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
            return MessageBox.Show(
                "Hay cambios de precios sin guardar. ¿Desea guardarlos antes de salir?",
                "Confirmar salida", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
        }

        public EditorArancelesWindow()
        {
            InitializeComponent();
            Buscador.TratamientoElegido += (_, t) =>
            {
                if (t != null) IrAFila(t.Codigo);
            };
            CargarCombosMasivos();
            CargarFilas();
        }

        private void CargarCombosMasivos()
        {
            if (CmbCapituloMasivo == null) return;
            CmbCapituloMasivo.Items.Clear();
            CmbCapituloMasivo.Items.Add("Todos");
            foreach (var cap in CatalogoTratamientos.Capitulos)
                CmbCapituloMasivo.Items.Add(cap);
            CmbCapituloMasivo.SelectedIndex = 0;
        }

        private void BtnAplicarPorcentaje_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string raw = TxtPorcentajeMasivo?.Text?.Trim() ?? string.Empty;
                decimal pct = Helpers.DecimalExtensions.ParseMonto(raw);
                if (pct == 0m && !decimal.TryParse(raw.Replace(",", "."), System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out pct))
                {
                    MostrarAviso("Ingrese un porcentaje válido distinto de cero (ej. 15 o -10).", "Porcentaje inválido", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                if (pct == 0m)
                {
                    MostrarAviso("El porcentaje debe ser distinto de cero.", "Porcentaje inválido", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                if (pct <= -100m)
                {
                    MostrarAviso("El descuento porcentual no puede ser igual o menor a -100%.", "Porcentaje inválido", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                string capitulo = CmbCapituloMasivo?.SelectedItem?.ToString() ?? "Todos";
                decimal multiplo = 0m;
                if (CmbRedondeoMasivo?.SelectedItem is System.Windows.Controls.ComboBoxItem item &&
                    item.Tag != null &&
                    decimal.TryParse(item.Tag.ToString(), out decimal m))
                {
                    multiplo = m;
                }

                int cant = AplicarPorcentaje(pct, capitulo, multiplo);
                MostrarAviso(
                    $"Se aplicó un ajuste de {pct:+0.##;-0.##}% sobre {cant} prestación(es) ({capitulo}).\n\nPulse 'Guardar cambios' para confirmar en aranceles.json.",
                    "Ajuste aplicado en vista", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MostrarAviso($"No se pudo aplicar el porcentaje: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnRestaurarBase_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string capitulo = CmbCapituloMasivo?.SelectedItem?.ToString() ?? "Todos";
                int cant = RestaurarPreciosBase(capitulo);
                MostrarAviso(
                    $"Se restauraron {cant} prestación(es) ({capitulo}) a sus precios base del nomenclador.\n\nPulse 'Guardar cambios' para confirmar en aranceles.json.",
                    "Precios base restaurados en vista", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MostrarAviso($"No se pudieron restaurar los precios base: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void IrAFila(string codigo)
        {
            var fila = _filas.FirstOrDefault(f => f.Codigo == codigo);
            if (fila == null) return;

            GridAranceles.SelectedItem = fila;
            GridAranceles.ScrollIntoView(fila);
            GridAranceles.Focus();
        }

        private void CargarFilas()
        {
            _filas.Clear();
            foreach (var t in CatalogoTratamientos.Todos)
            {
                _filas.Add(new FilaArancel
                {
                    Codigo = t.Codigo,
                    Descripcion = t.Descripcion,
                    Capitulo = t.Capitulo,
                    Precio = t.ArancelVigente,
                    PrecioBase = t.Arancel
                });
            }
            GridAranceles.ItemsSource = _filas;
        }

        private void BtnGuardar_Click(object sender, RoutedEventArgs e)
        {
            // Handler blindado: CUALQUIER excepción (incluido el volcado al global o un
            // MessageBox en entorno degradado) se captura aquí y se informa al usuario SIN
            // propagar al GlobalExceptionHandler, que de otro modo ofrece "reiniciar" y cierra
            // la app (el bug reportado: "guardar cierra el gestor automáticamente").
            try
            {
                // a) Validar precios no negativos antes de aceptar.
                if (TienePreciosNegativos())
                {
                    MostrarAviso(
                        "Hay precios negativos. Corríjalos antes de guardar.",
                        "No se puede guardar", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                // b) Construir los overrides en una variable local (NO mutar el diccionario global
                // compartido hasta confirmar que la escritura fue exitosa).
                var nuevos = CalcularOverrides();

                // c) Persistir. Si la escritura falla (IO/permisos en Program Files), GuardarOverrides
                // hace fallback a %LocalAppData% (siempre escribible). Si aun así fallara, se lanza
                // y lo capturamos abajo sin cerrar la app.
                CatalogoTratamientos.GuardarOverrides(nuevos);

                // Escritura OK: volcar al diccionario global compartido.
                CatalogoTratamientos.Overrides.Clear();
                foreach (var kv in nuevos)
                    CatalogoTratamientos.Overrides[kv.Key] = kv.Value;

                MostrarAviso(
                    $"Se guardaron {CatalogoTratamientos.Overrides.Count} precio(s) editado(s) en aranceles.json.",
                    "Cambios guardados", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                // Nunca relanzar: informar y seguir. El GlobalExceptionHandler no debe intervenir.
                try
                {
                    MostrarAviso(
                        $"No se pudieron guardar los aranceles: {ex.Message}",
                        "Error al guardar", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                catch
                {
                    // Si hasta el MessageBox falla (entorno sin STA), al menos no crasheamos.
                }
            }
        }

        /// <summary>
        /// Devuelve true si alguna fila tiene un precio negativo (ID-018: debe rechazarse).
        /// </summary>
        internal bool TienePreciosNegativos() => _filas.Any(f => f.Precio < 0);

        /// <summary>
        /// Calcula el diccionario de overrides a persistir: solo los códigos cuyo precio
        /// editado difiere del arancel base. Se construye en memoria local; no muta el global.
        /// </summary>
        internal Dictionary<string, decimal> CalcularOverrides()
        {
            var nuevos = new Dictionary<string, decimal>();
            foreach (var f in _filas)
                if (f.Precio != f.PrecioBase)
                    nuevos[f.Codigo] = f.Precio;
            return nuevos;
        }

        /// <summary>
        /// Indica si hay filas con precio distinto al vigente guardado (cambios sin guardar), para
        /// preguntar al cerrar la ventana (ID-018). Compara contra el override vigente (si existe)
        /// o contra el precio base cuando no hay override guardado.
        /// </summary>
        internal bool HayCambiosSinGuardar() => _filas.Any(f => f.Precio != ObtenerPrecioGuardado(f));

        private static decimal ObtenerPrecioGuardado(FilaArancel fila) =>
            CatalogoTratamientos.Overrides.TryGetValue(fila.Codigo, out var overrideGuardado)
                ? overrideGuardado
                : fila.PrecioBase;

        /// <summary>
        /// Aplica un ajuste porcentual (p.ej. +15% o -10%) a todas las filas o solo al capítulo
        /// indicado ("Todos" o vacío/null aplica a todas). Permite redondear el resultado al
        /// múltiplo indicado (p.ej. 100 o 500; si redondeoMultiplo &lt;= 1 redondea a 2 decimales).
        /// Devuelve la cantidad de filas modificadas. No persiste en disco hasta pulsar Guardar.
        /// </summary>
        public int AplicarPorcentaje(decimal porcentaje, string? capitulo = null, decimal redondeoMultiplo = 0m)
        {
            bool filtrarCapitulo = !string.IsNullOrWhiteSpace(capitulo) &&
                                   !capitulo.Equals("Todos", StringComparison.OrdinalIgnoreCase);
            decimal factor = 1m + (porcentaje / 100m);
            int modificadas = 0;

            foreach (var fila in _filas)
            {
                if (filtrarCapitulo && !string.Equals(fila.Capitulo, capitulo, StringComparison.OrdinalIgnoreCase))
                    continue;

                decimal nuevo = fila.Precio * factor;
                if (redondeoMultiplo > 1m)
                {
                    nuevo = Math.Round(nuevo / redondeoMultiplo, 0, MidpointRounding.AwayFromZero) * redondeoMultiplo;
                }
                else
                {
                    nuevo = Math.Round(nuevo, 2, MidpointRounding.AwayFromZero);
                }

                if (nuevo < 0m) nuevo = 0m;
                fila.Precio = nuevo;
                modificadas++;
            }

            GridAranceles?.Items.Refresh();
            return modificadas;
        }

        /// <summary>
        /// Restaura el precio de todas las filas (o del capítulo indicado) a su PrecioBase del nomenclador.
        /// No persiste en disco hasta pulsar Guardar.
        /// </summary>
        public int RestaurarPreciosBase(string? capitulo = null)
        {
            bool filtrarCapitulo = !string.IsNullOrWhiteSpace(capitulo) &&
                                   !capitulo.Equals("Todos", StringComparison.OrdinalIgnoreCase);
            int restauradas = 0;

            foreach (var fila in _filas)
            {
                if (filtrarCapitulo && !string.Equals(fila.Capitulo, capitulo, StringComparison.OrdinalIgnoreCase))
                    continue;

                if (fila.Precio != fila.PrecioBase)
                {
                    fila.Precio = fila.PrecioBase;
                    restauradas++;
                }
            }

            GridAranceles?.Items.Refresh();
            return restauradas;
        }

        private void BtnCerrar_Click(object sender, RoutedEventArgs e)
        {
            // ID-018: si hay cambios sin guardar, preguntar antes de salir.
            if (HayCambiosSinGuardar())
            {
                var resp = ConfirmarCerrar();
                if (resp == MessageBoxResult.Cancel) return;
                if (resp == MessageBoxResult.Yes)
                {
                    BtnGuardar_Click(sender, e);
                    if (HayCambiosSinGuardar()) return; // el guardado falló o fue rechazado
                }
            }
            Close();
        }

        private void MostrarAviso(string mensaje, string titulo, MessageBoxButton botones, MessageBoxImage icono)
        {
            if (MostrarMensaje != null)
            {
                MostrarMensaje(mensaje, titulo, botones, icono);
                return;
            }
            MessageBox.Show(mensaje, titulo, botones, icono);
        }
    }
}
