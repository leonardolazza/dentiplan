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
            CargarFilas();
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
        /// Indica si hay filas con precio distinto al base (cambios sin guardar), para
        /// preguntar al cerrar la ventana (ID-018).
        /// </summary>
        internal bool HayCambiosSinGuardar() => _filas.Any(f => f.Precio != f.PrecioBase);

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
