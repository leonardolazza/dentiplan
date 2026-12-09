using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BudgetManager;
using BudgetManager.Controllers.Interfaces;
using BudgetManager.Models.DTOs;

namespace BudgetManager.Coordinadores
{
    /// <summary>
    /// Orquestación del grupo "Editor de presupuesto": carga en el editor, guardado unificado,
    /// eliminación en cascada, registro de pagos, anotaciones y exportación a PDF.
    /// Opera sobre IEditorView y delega el refresco del listado al PresupuestoCoordinator.
    /// </summary>
    public class EditorCoordinator
    {
        private readonly IPresupuestoController _presupuestoController;
        private readonly IClienteController _clienteController;
        private readonly IPagoController _pagoController;
        private readonly IAnotacionController _anotacionController;
        private readonly IEditorView _view;
        private readonly PresupuestoCoordinator _presupuestoCoordinator;

        public EditorCoordinator(
            IPresupuestoController presupuestoController,
            IClienteController clienteController,
            IPagoController pagoController,
            IAnotacionController anotacionController,
            IEditorView view,
            PresupuestoCoordinator presupuestoCoordinator)
        {
            _presupuestoController = presupuestoController;
            _clienteController = clienteController;
            _pagoController = pagoController;
            _anotacionController = anotacionController;
            _view = view;
            _presupuestoCoordinator = presupuestoCoordinator;
        }

        public async Task CargarPresupuestoAsync(int id)
        {
            if (id <= 0) return;

            var pRes = await _presupuestoController.GetByIdAsync(id);
            if (pRes == null || !pRes.Success || pRes.Data == null)
            {
                if (pRes != null && !string.IsNullOrEmpty(pRes.Message))
                    _view.MostrarError($"Error al cargar presupuesto: {pRes.Message}", "Error");
                return;
            }

            var p = pRes.Data;
            var cliRes = await _clienteController.GetByIdAsync(p.IdCliente);
            var cliente = cliRes?.Data;

            var cuotasRes = await _presupuestoController.ObtenerCuotasPorPresupuestoIdAsync(id);
            var cuotas = (cuotasRes != null && cuotasRes.Success && cuotasRes.Data != null)
                ? cuotasRes.Data
                : new List<CuotaDto>();

            var saldoRes = await _presupuestoController.ObtenerSaldoRestanteAsync(id);
            // Positivo = lo que debe; negativo = saldo a favor (pagó de más). La vista decide el texto.
            decimal saldo = (saldoRes != null && saldoRes.Success && saldoRes.Data != null)
                ? saldoRes.Data.SaldoPendiente - saldoRes.Data.SaldoAFavor
                : 0;

            _view.CargarPresupuesto(p, cliente, cuotas, saldo);
            await RecargarPagosAsync();
            await RecargarAnotacionesAsync();
            _view.MostrarTab(1);
        }

        public async Task RecargarPagosAsync()
        {
            if (_view.EdicionPresupuestoId <= 0) return;

            var res = await _pagoController.GetByPresupuestoIdAsync(_view.EdicionPresupuestoId);
            if (res != null && res.Success && res.Data != null)
                _view.RecargarPagos(res.Data);
        }

        public async Task RecargarAnotacionesAsync()
        {
            if (_view.EdicionClienteId <= 0) return;

            var res = await _anotacionController.GetByClienteIdAsync(_view.EdicionClienteId);
            if (res != null && res.Success && res.Data != null)
                _view.RecargarAnotaciones(res.Data);
        }

        public async Task GuardarEdicionAsync()
        {
            if (_view.EdicionPresupuestoId <= 0) return;

            var dto = _view.LeerDatosEdicion();
            if (dto == null) return;

            if (dto.NuevoDni != null)
            {
                bool acepta = _view.Confirmar(
                    $"Está a punto de modificar el DNI de este cliente de '{_view.EdicionDniOriginal}' a '{dto.NuevoDni}'.\n¿Está seguro de proceder?",
                    "Aviso de Cambio de DNI", false);
                if (!acepta) return;
            }

            var result = await _presupuestoController.ActualizarUnificadoAsync(dto);
            if (result == null || !result.Success)
            {
                string mensaje = (result != null && result.Errors.Count > 0)
                    ? string.Join("\n• ", result.Errors.Prepend(result.Message))
                    : (result?.Message ?? "Error al actualizar presupuesto.");
                _view.MostrarAdvertencia(mensaje, "Validación");
                return;
            }

            _view.LimpiarEditor();
            await _presupuestoCoordinator.RefrescarTodoAsync();
            _view.MostrarTab(0);
            _view.MostrarInfo(result.Message, "Éxito");
        }

        public void CancelarEdicion()
        {
            _view.LimpiarEditor();
            _view.MostrarTab(0);
        }

        public async Task EliminarClienteAsync()
        {
            if (_view.EdicionClienteId <= 0) return;

            var r1 = _view.Confirmar(
                "¿Está absolutamente seguro de que desea eliminar a este cliente?\n\nAl hacerlo se desactivarán todos sus presupuestos y pagos.",
                "Confirmar Eliminación (Paso 1 de 2)", true);
            if (!r1) return;

            var r2 = _view.Confirmar(
                "Esta acción desactivará permanentemente al cliente de las pantallas.\n¿Desea continuar?",
                "CONFIRMACIÓN FINAL (Paso 2 de 2)", true);
            if (!r2) return;

            var res = await _clienteController.EliminarClienteCascadaAsync(_view.EdicionClienteId);
            if (res != null && res.Success)
            {
                _view.LimpiarEditor();
                await _presupuestoCoordinator.RefrescarTodoAsync();
                _view.MostrarTab(0);
                _view.MostrarInfo(res.Message, "Eliminado");
            }
            else
            {
                _view.MostrarError($"Error al eliminar cliente: {res?.Message}", "Error");
            }
        }

        public async Task RegistrarPagoAsync()
        {
            if (_view.EdicionPresupuestoId <= 0) return;

            var dto = new CreatePagoDto
            {
                IdPresupuesto = _view.EdicionPresupuestoId,
                MontoPagado = _view.EdicionMontoPago,
                Modalidad = string.IsNullOrWhiteSpace(_view.EdicionModalidadPago) ? "Efectivo" : _view.EdicionModalidadPago
            };

            // ID-012 permite pagar de más (queda saldo a favor), pero nunca sin que el usuario lo
            // confirme: un cero de más al tipear no puede pasar inadvertido.
            if (dto.MontoPagado > 0)
            {
                var saldoRes = await _presupuestoController.ObtenerSaldoRestanteAsync(dto.IdPresupuesto);
                if (saldoRes != null && saldoRes.Success && saldoRes.Data != null)
                {
                    string? aviso = ArmarAvisoPagoMayorAlSaldo(dto.MontoPagado, saldoRes.Data.SaldoPendiente);
                    if (aviso != null && !_view.Confirmar(aviso, "Pago mayor al saldo", true))
                        return;
                }
            }

            var res = await _pagoController.RegistrarPagoAsync(dto);
            if (res == null || !res.Success)
            {
                string mensaje = (res != null && res.Errors.Count > 0)
                    ? string.Join("\n• ", res.Errors.Prepend(res.Message))
                    : (res?.Message ?? "Error al registrar el pago.");
                _view.MostrarAdvertencia(mensaje, "Validación / Error");
                return;
            }

            _view.LimpiarMontoPago();
            await _presupuestoCoordinator.RefrescarTodoAsync();
            await CargarPresupuestoAsync(_view.EdicionPresupuestoId);
            _view.MostrarInfo(res.Message, "Éxito");
        }

        /// <summary>
        /// Devuelve el texto de confirmación si el pago supera lo que se debe, o null si no hace
        /// falta confirmar. Público y estático para poder testearlo sin vista.
        /// </summary>
        public static string? ArmarAvisoPagoMayorAlSaldo(decimal montoPago, decimal saldoPendiente)
        {
            if (montoPago <= saldoPendiente) return null;
            decimal excedente = montoPago - saldoPendiente;
            string F(decimal v) => "$ " + Helpers.DecimalExtensions.FormatMonto(v);
            return $"El pago de {F(montoPago)} supera el saldo pendiente de {F(saldoPendiente)}.\n\n" +
                   $"La diferencia de {F(excedente)} quedará como saldo a favor del paciente.\n\n" +
                   "¿Registrar el pago igual?";
        }

        public async Task AnularPagoAsync(int idPago)
        {
            if (idPago <= 0 || _view.EdicionPresupuestoId <= 0) return;

            bool confirma = _view.Confirmar(
                $"¿Está seguro de que desea anular el pago #{idPago}?\n\nEl saldo pendiente del presupuesto se recalculará automáticamente.",
                "Confirmar Anulación de Pago", true);
            if (!confirma) return;

            var res = await _pagoController.AnularPagoAsync(idPago);
            if (res == null || !res.Success)
            {
                _view.MostrarError(res?.Message ?? "Error al anular el pago.", "Error");
                return;
            }

            await _presupuestoCoordinator.RefrescarTodoAsync();
            await CargarPresupuestoAsync(_view.EdicionPresupuestoId);
            _view.MostrarInfo(res.Message, "Pago Anulado");
        }

        public async Task ExportarReciboPagoPdfAsync(PagoDto? pago)
        {
            if (pago == null || _view.EdicionPresupuestoId <= 0 || _view.EdicionClienteId <= 0)
            {
                _view.MostrarAdvertencia("Seleccione un pago válido para emitir su comprobante.", "Advertencia");
                return;
            }

            try
            {
                var cliRes = await _clienteController.GetByIdAsync(_view.EdicionClienteId);
                var saldoRes = await _presupuestoController.ObtenerSaldoRestanteAsync(_view.EdicionPresupuestoId);
                bool haySaldo = saldoRes != null && saldoRes.Success && saldoRes.Data != null;
                decimal saldoPendiente = haySaldo ? saldoRes!.Data!.SaldoPendiente : 0m;
                decimal saldoAFavor = haySaldo ? saldoRes!.Data!.SaldoAFavor : 0m;

                var input = _view.LeerDatosPdf();
                // Lo abonado a la fecha sale del total y el saldo (incluye este pago).
                decimal? totalAbonado = haySaldo && input.MontoTotal > 0
                    ? input.MontoTotal - saldoPendiente + saldoAFavor
                    : null;
                string nombreCliente = cliRes?.Data?.Nombre ?? "(sin nombre)";
                string contactoCliente = cliRes?.Data?.Contacto ?? string.Empty;

                string? path = _view.MostrarSaveFileDialog($"Recibo_Pago_{pago.Id}_{nombreCliente.Replace(" ", "_")}.pdf");
                if (string.IsNullOrEmpty(path)) return;

                PresupuestoPdfGenerator.GenerarPdfReciboPago(
                    path, nombreCliente, contactoCliente, _view.EdicionPresupuestoId,
                    input.Tratamiento, pago, saldoPendiente,
                    cliRes?.Data?.Dni, input.Descripcion,
                    input.MontoTotal > 0 ? input.MontoTotal : null, totalAbonado);

                _view.AbrirArchivo(path);
            }
            catch (Exception ex)
            {
                _view.MostrarError($"Error al generar el recibo de pago en PDF: {ex.Message}", "Error de Exportación");
            }
        }

        public async Task AgregarAnotacionAsync()
        {
            if (_view.EdicionClienteId <= 0) return;

            var dto = new CreateAnotacionDto
            {
                IdCliente = _view.EdicionClienteId,
                Texto = _view.EdicionNuevaAnotacion,
                FechaRegistro = DateTime.Now
            };

            var res = await _anotacionController.AgregarAnotacionAsync(dto);
            if (res == null || !res.Success)
            {
                string mensaje = (res != null && res.Errors.Count > 0)
                    ? string.Join("\n• ", res.Errors.Prepend(res.Message))
                    : (res?.Message ?? "Error al agregar anotación.");
                _view.MostrarAdvertencia(mensaje, "Validación / Error");
                return;
            }

            await RecargarAnotacionesAsync();
            _view.MostrarInfo(res.Message, "Éxito");
        }

        public async Task ExportarPdfAsync()
        {
            if (_view.EdicionPresupuestoId <= 0 || _view.EdicionClienteId <= 0)
            {
                _view.MostrarAdvertencia("Por favor, seleccione un presupuesto activo para exportar.", "Advertencia");
                return;
            }

            try
            {
                var cliRes = await _clienteController.GetByIdAsync(_view.EdicionClienteId);
                if (cliRes == null || !cliRes.Success || cliRes.Data == null)
                {
                    _view.MostrarError("No se encontró el cliente asociado al presupuesto.", "Error");
                    return;
                }

                var input = _view.LeerDatosPdf();
                input.NombreCliente = cliRes.Data.Nombre;
                input.ContactoCliente = cliRes.Data.Contacto;

                if (string.IsNullOrEmpty(input.Descripcion))
                {
                    _view.MostrarAdvertencia("Por favor, complete la descripción del trabajo antes de exportar.", "Validación");
                    return;
                }
                if (input.MontoTotal <= 0)
                {
                    _view.MostrarAdvertencia("El monto total del presupuesto debe ser mayor a 0.", "Validación");
                    return;
                }

                string? path = _view.MostrarSaveFileDialog($"Presupuesto_{input.NombreCliente.Replace(" ", "_")}.pdf");
                if (string.IsNullOrEmpty(path)) return;

                PresupuestoPdfGenerator.GenerarPdf(
                    path, input.NombreCliente, input.ContactoCliente, input.Tratamiento,
                    input.Doctor, input.Estado, input.ValidezDias, input.Descripcion,
                    input.MontoTotal, input.Cuotas,
                    cliRes.Data.Dni, _view.EdicionPresupuestoId, DateTime.Today);

                _view.AbrirArchivo(path);
            }
            catch (Exception ex)
            {
                _view.MostrarError($"Error al exportar el presupuesto a PDF: {ex.Message}", "Error de Exportación");
            }
        }
    }
}
