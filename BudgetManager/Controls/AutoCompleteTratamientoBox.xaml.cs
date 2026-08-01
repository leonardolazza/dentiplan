using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using BudgetManager.Models.Catalogos;

namespace BudgetManager.Controls
{
    /// <summary>
    /// TextBox con autocompletado predictivo sobre el nomenclador de tratamientos
    /// odontológicos. El usuario puede escribir libremente: si su texto no coincide
    /// con ninguna prestación, se conserva tal cual.
    /// </summary>
    public partial class AutoCompleteTratamientoBox : UserControl
    {
        /// <summary>Evita relanzar la búsqueda cuando el cambio de texto lo hizo el propio control.</summary>
        private bool _actualizandoTexto;

        private readonly DispatcherTimer _debounce;

        public AutoCompleteTratamientoBox()
        {
            InitializeComponent();

            _debounce = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(150)
            };
            _debounce.Tick += (_, _) =>
            {
                _debounce.Stop();
                ActualizarSugerencias();
            };
        }

        #region Propiedades públicas

        public static readonly DependencyProperty TextProperty =
            DependencyProperty.Register(
                nameof(Text),
                typeof(string),
                typeof(AutoCompleteTratamientoBox),
                new FrameworkPropertyMetadata(
                    string.Empty,
                    FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
                    OnTextPropertyChanged));

        /// <summary>Texto actual del campo (lo que se guarda en el presupuesto).</summary>
        public string Text
        {
            get => (string)GetValue(TextProperty);
            set => SetValue(TextProperty, value);
        }

        private static void OnTextPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not AutoCompleteTratamientoBox control) return;

            string nuevo = e.NewValue as string ?? string.Empty;

            if (control.PART_TextBox.Text != nuevo)
            {
                control._actualizandoTexto = true;
                control.PART_TextBox.Text = nuevo;
                control._actualizandoTexto = false;
            }
        }

        /// <summary>
        /// Prestación del nomenclador actualmente seleccionada, o null si el usuario
        /// escribió un tratamiento que no está en el catálogo.
        /// </summary>
        public Tratamiento? TratamientoSeleccionado { get; private set; }

        /// <summary>Se dispara cuando el usuario elige una prestación del listado.</summary>
        public event EventHandler<Tratamiento>? TratamientoElegido;

        #endregion

        #region Manejo del TextBox

        private void PART_TextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_actualizandoTexto) return;

            Text = PART_TextBox.Text;
            TratamientoSeleccionado = CatalogoTratamientos.Interpretar(PART_TextBox.Text);

            // Debounce: evita filtrar 111 items en cada pulsación.
            _debounce.Stop();
            _debounce.Start();
        }

        private void ActualizarSugerencias()
        {
            string termino = PART_TextBox.Text?.Trim() ?? string.Empty;
            var resultados = termino.Length == 0
                ? new List<Tratamiento>()
                : CatalogoTratamientos.Buscar(termino).ToList();

            // Sin resultados, o ya hay coincidencia exacta (el usuario eligió): no sugerir.
            if (resultados.Count == 0 ||
                (resultados.Count == 1 && CatalogoTratamientos.Interpretar(termino) != null))
            {
                CerrarPopup();
                return;
            }

            PART_ListBox.ItemsSource = resultados;
            PART_ListBox.SelectedIndex = -1;
            PART_Popup.IsOpen = true;
        }

        private void PART_TextBox_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            switch (e.Key)
            {
                case Key.Down when PART_Popup.IsOpen:
                    MoverSeleccion(+1);
                    e.Handled = true;
                    break;

                case Key.Down when !PART_Popup.IsOpen:
                    // Flecha abajo con el campo vacío o sin popup: mostrar sugerencias.
                    _debounce.Stop();
                    ActualizarSugerencias();
                    e.Handled = true;
                    break;

                case Key.Up when PART_Popup.IsOpen:
                    MoverSeleccion(-1);
                    e.Handled = true;
                    break;

                case Key.Enter when PART_Popup.IsOpen:
                case Key.Tab when PART_Popup.IsOpen:
                    if (PART_ListBox.SelectedItem is Tratamiento elegido)
                    {
                        Seleccionar(elegido);
                        e.Handled = e.Key == Key.Enter;
                    }
                    else
                    {
                        CerrarPopup();
                    }
                    break;

                case Key.Escape when PART_Popup.IsOpen:
                    CerrarPopup();
                    e.Handled = true;
                    break;
            }
        }

        private void MoverSeleccion(int delta)
        {
            int total = PART_ListBox.Items.Count;
            if (total == 0) return;

            int indice = PART_ListBox.SelectedIndex + delta;

            if (indice < 0) indice = total - 1;
            else if (indice >= total) indice = 0;

            PART_ListBox.SelectedIndex = indice;
            PART_ListBox.ScrollIntoView(PART_ListBox.SelectedItem);
        }

        private void PART_TextBox_GotFocus(object sender, RoutedEventArgs e)
        {
            PART_TextBox.SelectAll();
        }

        private void PART_TextBox_LostFocus(object sender, RoutedEventArgs e)
        {
            // Si el foco se fue al listado, no cerrar todavía.
            if (PART_ListBox.IsKeyboardFocusWithin) return;

            CerrarPopup();
        }

        #endregion

        #region Manejo del listado

        private void PART_ListBox_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (PART_ListBox.SelectedItem is Tratamiento elegido)
                Seleccionar(elegido);
        }

        private void PART_ListBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && PART_ListBox.SelectedItem is Tratamiento elegido)
            {
                Seleccionar(elegido);
                e.Handled = true;
            }
            else if (e.Key == Key.Escape)
            {
                CerrarPopup();
                PART_TextBox.Focus();
                e.Handled = true;
            }
        }

        private void Seleccionar(Tratamiento tratamiento)
        {
            _actualizandoTexto = true;
            PART_TextBox.Text = tratamiento.TextoBusqueda;
            PART_TextBox.CaretIndex = PART_TextBox.Text.Length;
            _actualizandoTexto = false;

            Text = tratamiento.TextoBusqueda;
            TratamientoSeleccionado = tratamiento;

            CerrarPopup();
            PART_TextBox.Focus();

            TratamientoElegido?.Invoke(this, tratamiento);
        }

        private void CerrarPopup()
        {
            _debounce.Stop();
            PART_Popup.IsOpen = false;
        }

        #endregion

        /// <summary>Limpia el campo y la selección.</summary>
        public void Clear()
        {
            _actualizandoTexto = true;
            PART_TextBox.Clear();
            _actualizandoTexto = false;

            Text = string.Empty;
            TratamientoSeleccionado = null;
            CerrarPopup();
        }

        /// <summary>Pone el foco en el campo de texto.</summary>
        public new void Focus() => PART_TextBox.Focus();
    }
}
