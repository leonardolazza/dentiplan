using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BudgetManager.Controllers.Interfaces;
using BudgetManager.Coordinadores;
using BudgetManager.Models.DTOs;
using FluentAssertions;
using Xunit;

namespace BudgetManager.Tests
{
    /// <summary>
    /// Verifica que el Paso A (coordinadores) orquesta correctamente los Controllers y la Vista,
    /// sin depender de la BD ni de WPF. Usa stubs manuales (sin Moq).
    /// </summary>

    // ---- Stubs de controllers ----
    internal class StubPresupuestoController : IPresupuestoController
    {
        public List<PresupuestoDetalleDto> Listado = new();
        public List<PresupuestoDetalleDto> Alertas = new();
        public OperationResult<int> ResultadoGuardar = OperationResult<int>.Ok(1, "ok");
        public PresupuestoDto? PresupuestoGetById = new PresupuestoDto { Id = 1, IdCliente = 1, MontoTotal = 1000m, Estado = "Pendiente" };
        public List<CuotaDto> Cuotas = new();
        public decimal Saldo = 250m;
        public OperationResult<bool> ResultadoActualizar = OperationResult<bool>.Ok(true, "ok");

        public Task<OperationResult<PagedResult<PresupuestoDetalleDto>>> GetDetallesPagedAsync(int pageNumber, int pageSize)
        {
            var pr = new PagedResult<PresupuestoDetalleDto>(Listado, Listado.Count, pageNumber, pageSize);
            return Task.FromResult(OperationResult<PagedResult<PresupuestoDetalleDto>>.Ok(pr));
        }
        public Task<OperationResult<IEnumerable<PresupuestoDetalleDto>>> GetListadoGeneralAsync()
            => Task.FromResult(OperationResult<IEnumerable<PresupuestoDetalleDto>>.Ok(new List<PresupuestoDetalleDto>(Listado)));
        public Task<OperationResult<IEnumerable<PresupuestoDetalleDto>>> GetAlertasMesActualAsync()
            => Task.FromResult(OperationResult<IEnumerable<PresupuestoDetalleDto>>.Ok(Alertas));
        public Task<OperationResult<int>> GuardarUnificadoAsync(CreatePresupuestoUnificadoDto dto)
            => Task.FromResult(ResultadoGuardar);
        public Task<OperationResult<PresupuestoDto?>> GetByIdAsync(int id)
            => Task.FromResult(OperationResult<PresupuestoDto?>.Ok(PresupuestoGetById));
        public Task<OperationResult<IEnumerable<CuotaDto>>> ObtenerCuotasPorPresupuestoIdAsync(int presupuestoId)
            => Task.FromResult(OperationResult<IEnumerable<CuotaDto>>.Ok(Cuotas));
        public Task<OperationResult<SaldoPresupuestoDto>> ObtenerSaldoRestanteAsync(int idPresupuesto)
            => Task.FromResult(OperationResult<SaldoPresupuestoDto>.Ok(new SaldoPresupuestoDto { SaldoPendiente = Saldo, SaldoAFavor = 0m }));
        public Task<OperationResult<bool>> ActualizarUnificadoAsync(UpdatePresupuestoDto dto)
            => Task.FromResult(ResultadoActualizar);
        public Task<OperationResult<IEnumerable<PresupuestoDetalleDto>>> GetByClienteIdAsync(int clienteId)
            => Task.FromResult(OperationResult<IEnumerable<PresupuestoDetalleDto>>.Ok(new List<PresupuestoDetalleDto>()));
    }

    internal class StubClienteController : IClienteController
    {
        public ClienteDto? Cliente = new ClienteDto { Id = 1, Nombre = "Ana", Dni = "123" };
        public bool EliminarLlamado = false;
        public Task<OperationResult<ClienteDto?>> GetByIdAsync(int id)
            => Task.FromResult(OperationResult<ClienteDto?>.Ok(Cliente));
        public Task<OperationResult<bool>> EliminarClienteCascadaAsync(int idCliente)
        { EliminarLlamado = true; return Task.FromResult(OperationResult<bool>.Ok(true, "eliminado")); }
    }

    internal class StubPagoController : IPagoController
    {
        public bool RegistrarLlamado = false;
        public int VecesGetIngresos = 0;
        public Task<OperationResult<bool>> RegistrarPagoAsync(CreatePagoDto dto)
        { RegistrarLlamado = true; return Task.FromResult(OperationResult<bool>.Ok(true, "pago ok")); }

        public Task<OperationResult<IEnumerable<ReporteIngresoDto>>> GetReporteIngresosAsync(int mes, int anio)
            => Task.FromResult(OperationResult<IEnumerable<ReporteIngresoDto>>.Ok(new List<ReporteIngresoDto>()));
        public Task<OperationResult<IEnumerable<IngresoMensualDto>>> GetIngresosPorMesAsync(DateTime desde, DateTime hasta)
        {
            VecesGetIngresos++;
            return Task.FromResult(OperationResult<IEnumerable<IngresoMensualDto>>.Ok(new List<IngresoMensualDto>()));
        }
        public Task<OperationResult<IEnumerable<PagoDto>>> GetByClienteIdAsync(int clienteId)
            => Task.FromResult(OperationResult<IEnumerable<PagoDto>>.Ok(new List<PagoDto>()));
    }

    internal class StubAnotacionController : IAnotacionController
    {
        public List<AnotacionDto> Notas = new() { new AnotacionDto { Id = 1, Texto = "nota", FechaRegistro = DateTime.Now } };
        public bool AgregarLlamado = false;
        public Task<OperationResult<IEnumerable<AnotacionDto>>> GetByClienteIdAsync(int clienteId)
            => Task.FromResult(OperationResult<IEnumerable<AnotacionDto>>.Ok(Notas));
        public Task<OperationResult<int>> AgregarAnotacionAsync(CreateAnotacionDto dto)
        { AgregarLlamado = true; return Task.FromResult(OperationResult<int>.Ok(1, "nota ok")); }
    }

    // ---- Stub de vista (registra llamadas) ----
    internal class StubPresupuestoView : IPresupuestoView
    {
        public PagedResult<PresupuestoDetalleDto>? UltimoListado;
        public int AlertasMostradas = 0;
        public List<GrupoDeudorMes>? UltimosGruposMostrados;
        public int VecesLimpiarAlta = 0;
        public int VecesMostrarInfo = 0;
        public int VecesMostrarAdvertencia = 0;
        public int UltimaPestana = -1;
        public CreatePresupuestoUnificadoDto DatoAltaDevuelto = new CreatePresupuestoUnificadoDto();

        public void MostrarListado(PagedResult<PresupuestoDetalleDto> paged) => UltimoListado = paged;
        public void MostrarAlertas(IEnumerable<GrupoDeudorMes> grupos, bool a)
        {
            AlertasMostradas++;
            UltimosGruposMostrados = grupos?.ToList();
        }
        public void LimpiarAlta() => VecesLimpiarAlta++;
        public void InicializarFechasAlta() { }
        public void CargarMesesAlta() { }
        public void ConectarAutocompletadoTratamientos() { }
        public void MostrarLogo() { }
        public CreatePresupuestoUnificadoDto LeerDatosAlta() => DatoAltaDevuelto;
        public void MostrarError(string m, string t) { }
        public void MostrarAdvertencia(string m, string t) => VecesMostrarAdvertencia++;
        public void MostrarInfo(string m, string t) => VecesMostrarInfo++;
        public void MostrarTab(int i) => UltimaPestana = i;
    }

    internal class StubEditorView : IEditorView
    {
        public int VecesCargarPresupuesto = 0;
        public int VecesLimpiarEditor = 0;
        public int VecesRecargarAnotaciones = 0;
        public int VecesMostrarInfo = 0;
        public int VecesMostrarAdvertencia = 0;
        public int VecesMostrarError = 0;
        public int VecesAbrirArchivo = 0;
        public int UltimaPestana = -1;
        public int EdicionPresupuestoIdDevuelto = 1;
        public int EdicionClienteIdDevuelto = 1;
        public string EdicionDniOriginalDevuelto = "123";
        public string EdicionNuevoDniDevuelto = "123";
        public decimal EdicionMontoPagoDevuelto = 50m;
        public string EdicionNuevaAnotacionDevuelta = "nueva";
        public UpdatePresupuestoDto DatoEdicionDevuelto = new UpdatePresupuestoDto { Id = 1, IdCliente = 1 };

        // Puntos de extensión para tests específicos (si son null, usa el default).
        public Func<string, string, bool, bool>? ConfirmarImpl;
        public Func<string, string?>? SaveDialogImpl;
        public EditorPdfInput? PdfInputForzado;

        public void CargarPresupuesto(PresupuestoDto p, ClienteDto? c, IEnumerable<CuotaDto> cuotas, decimal saldo) => VecesCargarPresupuesto++;
        public void LimpiarCamposCuotas() { }
        public void RecargarAnotaciones(IEnumerable<AnotacionDto> notas) => VecesRecargarAnotaciones++;
        public void SetDniWarningVisible(bool v) { }
        public void LimpiarEditor() => VecesLimpiarEditor++;
        public void LimpiarMontoPago() { }
        public UpdatePresupuestoDto LeerDatosEdicion() => DatoEdicionDevuelto;
        public int EdicionPresupuestoId => EdicionPresupuestoIdDevuelto;
        public int EdicionClienteId => EdicionClienteIdDevuelto;
        public string EdicionDniOriginal => EdicionDniOriginalDevuelto;
        public string EdicionNuevoDni => EdicionNuevoDniDevuelto;
        public decimal EdicionMontoPago => EdicionMontoPagoDevuelto;
        public string EdicionNuevaAnotacion => EdicionNuevaAnotacionDevuelta;
        public EditorPdfInput LeerDatosPdf() => PdfInputForzado ?? new EditorPdfInput();
        public string? MostrarSaveFileDialog(string n) => SaveDialogImpl?.Invoke(n);
        public void AbrirArchivo(string p) => VecesAbrirArchivo++;
        public void MostrarError(string m, string t) => VecesMostrarError++;
        public void MostrarAdvertencia(string m, string t) => VecesMostrarAdvertencia++;
        public void MostrarInfo(string m, string t) => VecesMostrarInfo++;
        public void MostrarTab(int i) => UltimaPestana = i;
        public bool Confirmar(string m, string t, bool peligroso = false) => ConfirmarImpl?.Invoke(m, t, peligroso) ?? true;
    }

    public class CoordinatorTests
    {
        [Fact]
        public async Task PresupuestoCoordinator_CargarInicial_PoblaListadoYAlertas()
        {
            var stubCtl = new StubPresupuestoController { Listado = { new PresupuestoDetalleDto { Id = 1 } } };
            var view = new StubPresupuestoView();
            var coord = new PresupuestoCoordinator(stubCtl, view);

            await coord.CargarInicialAsync();

            view.UltimoListado.Should().NotBeNull();
            view.UltimoListado!.Items.Should().HaveCount(1);
            view.AlertasMostradas.Should().Be(1);
        }

        [Fact]
        public async Task PresupuestoCoordinator_GuardarUnificado_Exito_LimpiaYRefrescaYMuestraInfo()
        {
            var stubCtl = new StubPresupuestoController { ResultadoGuardar = OperationResult<int>.Ok(7, "registrado") };
            var view = new StubPresupuestoView();
            var coord = new PresupuestoCoordinator(stubCtl, view);

            await coord.GuardarUnificadoAsync();

            view.VecesLimpiarAlta.Should().Be(1);
            view.VecesMostrarInfo.Should().Be(1);
            view.UltimoListado.Should().NotBeNull(); // refresco del listado
        }

        [Fact]
        public async Task PresupuestoCoordinator_GuardarUnificado_Fallo_MuestraAdvertenciaYSinLimpiar()
        {
            var stubCtl = new StubPresupuestoController { ResultadoGuardar = OperationResult<int>.Fail("validacion rota", new List<string> { "campo x" }) };
            var view = new StubPresupuestoView();
            var coord = new PresupuestoCoordinator(stubCtl, view);

            await coord.GuardarUnificadoAsync();

            view.VecesMostrarAdvertencia.Should().Be(1);
            view.VecesLimpiarAlta.Should().Be(0);
            view.VecesMostrarInfo.Should().Be(0);
        }

        [Fact]
        public async Task EditorCoordinator_CargarPresupuesto_CargaVistaYAnotacionesYNavegaATab1()
        {
            var pCtl = new StubPresupuestoController();
            var cCtl = new StubClienteController();
            var pgCtl = new StubPagoController();
            var aCtl = new StubAnotacionController();
            var view = new StubEditorView();
            var pCoord = new PresupuestoCoordinator(pCtl, new StubPresupuestoView());
            var coord = new EditorCoordinator(pCtl, cCtl, pgCtl, aCtl, view, pCoord);

            await coord.CargarPresupuestoAsync(1);

            view.VecesCargarPresupuesto.Should().Be(1);
            view.VecesRecargarAnotaciones.Should().Be(1);
            view.UltimaPestana.Should().Be(1);
        }

        [Fact]
        public async Task EditorCoordinator_RegistrarPago_LlamaControllerYRecarga()
        {
            var pCtl = new StubPresupuestoController();
            var cCtl = new StubClienteController();
            var pgCtl = new StubPagoController();
            var aCtl = new StubAnotacionController();
            var view = new StubEditorView { EdicionPresupuestoIdDevuelto = 5, EdicionMontoPagoDevuelto = 80m };
            var pCoord = new PresupuestoCoordinator(pCtl, new StubPresupuestoView());
            var coord = new EditorCoordinator(pCtl, cCtl, pgCtl, aCtl, view, pCoord);

            await coord.RegistrarPagoAsync();

            pgCtl.RegistrarLlamado.Should().BeTrue();
            view.VecesMostrarInfo.Should().BeGreaterThan(0);
        }

        // ===================== ID-025: SaldoRestante puede ser negativo =====================

        [Fact]
        public async Task CargarAlertas_excluye_presupuesto_con_saldo_negativo_pago_de_mas()
        {
            // ID-025: SaldoRestante es un calculo crudo (MontoTotal - TotalPagado) que puede
            // ser negativo cuando hay un pago de mas (saldo a favor). El filtro de alertas de
            // deuda debe excluirlo (no mostrarlo como si debiera plata).
            var controller = new StubPresupuestoController
            {
                Listado = new List<PresupuestoDetalleDto>
                {
                    new PresupuestoDetalleDto { Id = 1, MontoTotal = 1000m, TotalPagado = 600m },  // debe 400 -> alerta
                    new PresupuestoDetalleDto { Id = 2, MontoTotal = 1000m, TotalPagado = 1500m }, // pago de mas -> saldo negativo -> NO alerta
                }
            };
            var view = new StubPresupuestoView();
            var coord = new PresupuestoCoordinator(controller, view);

            await coord.CargarAlertasAsync();

            view.UltimosGruposMostrados.Should().NotBeNull();
            // El de pago de más no es deuda -> no aparece en ningún grupo.
            view.UltimosGruposMostrados.Should().HaveCount(1, "solo el mes del que debe plata tiene grupo");
            view.UltimosGruposMostrados![0].Deudores.Should().HaveCount(1, "un solo deudor en ese mes");
            view.UltimosGruposMostrados![0].Deudores[0].Id.Should().Be(1, "solo el que debe plata queda como alerta");
            // Y el DTO en si refleja la semantica documentada: SaldoRestante negativo.
            new PresupuestoDetalleDto { MontoTotal = 1000m, TotalPagado = 1500m }.SaldoRestante
                .Should().Be(-500m, "SaldoRestante es crudo y puede ser negativo (pago de mas)");
        }
    }
}
