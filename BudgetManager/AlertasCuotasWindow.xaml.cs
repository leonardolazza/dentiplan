using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using BudgetManager.Models.DTOs;

namespace BudgetManager
{
    /// <summary>
    /// Ventana de recordatorio de cuotas: muestra las cuotas vencidas y próximas a vencer.
    /// Al hacer doble clic en una fila, invoca el callback para cargar el presupuesto en la
    /// edición principal y cierra.
    /// </summary>
    public partial class AlertasCuotasWindow : Window
    {
        private readonly Func<int, Task>? _alSeleccionar;

        public AlertasCuotasWindow(IEnumerable<CuotaPorVencerDto> cuotas, Func<int, Task>? alSeleccionar = null)
        {
            _alSeleccionar = alSeleccionar;
            InitializeComponent();

            var hoy = DateTime.Today;
            var lista = (cuotas ?? new List<CuotaPorVencerDto>()).ToList();
            foreach (var c in lista)
            {
                c.Estado = c.FechaLimite.HasValue
                    ? (c.FechaLimite.Value.Date < hoy ? "Vencida" : "Por vencer")
                    : "Sin fecha";
            }

            // Orden: vencidas primero, luego por fecha.
            dgvCuotas.ItemsSource = lista
                .OrderBy(c => c.FechaLimite.HasValue ? 0 : 1)
                .ThenBy(c => c.FechaLimite ?? DateTime.MaxValue)
                .ToList();
        }

        private async void DgvCuotas_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (dgvCuotas.SelectedItem is CuotaPorVencerDto cuota && cuota.IdPresupuesto > 0)
            {
                if (_alSeleccionar != null)
                    await _alSeleccionar(cuota.IdPresupuesto);
                Close();
            }
        }

        private void BtnCerrar_Click(object sender, RoutedEventArgs e) => Close();
    }
}
