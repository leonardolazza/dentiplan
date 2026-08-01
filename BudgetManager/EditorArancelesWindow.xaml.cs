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
            // Solo persistir los que difieren del arancel base (mantiene el JSON compacto).
            CatalogoTratamientos.Overrides.Clear();
            foreach (var f in _filas)
            {
                if (f.Precio != f.PrecioBase)
                    CatalogoTratamientos.Overrides[f.Codigo] = f.Precio;
            }

            CatalogoTratamientos.GuardarOverrides();

            MessageBox.Show(
                $"Se guardaron {CatalogoTratamientos.Overrides.Count} precio(s) editado(s) en aranceles.json.",
                "Cambios guardados", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void BtnCerrar_Click(object sender, RoutedEventArgs e) => Close();
    }
}
