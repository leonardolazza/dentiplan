using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BudgetManager.Controllers.Interfaces;
using BudgetManager.Coordinadores;
using BudgetManager.Models.DTOs;
using BudgetManager.Services;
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
        public int VecesGetListadoGeneral = 0;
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
        {
            VecesGetListadoGeneral++;
            return Task.FromResult(OperationResult<IEnumerable<PresupuestoDetalleDto>>.Ok(new List<PresupuestoDetalleDto>(Listado)));
        }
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
        public ClienteDto? Cliente = new ClienteDto { Id = 1, Nombre = "Ana", Dni = "123", Contacto = "11-2233" };
        public bool EliminarLlamado = false;
        public Task<OperationResult<ClienteDto?>> GetByIdAsync(int id)
            => Task.FromResult(OperationResult<ClienteDto?>.Ok(Cliente));
        public Task<OperationResult<ClienteDto?>> GetByDniAsync(string dni)
        {
            if (Cliente != null && Cliente.Dni == dni)
                return Task.FromResult(OperationResult<ClienteDto?>.Ok(Cliente));
            return Task.FromResult(OperationResult<ClienteDto?>.Fail("no encontrado"));
        }
        public Task<OperationResult<bool>> EliminarClienteCascadaAsync(int idCliente)
        { EliminarLlamado = true; return Task.FromResult(OperationResult<bool>.Ok(true, "eliminado")); }
    }

    internal class StubPagoController : IPagoController
    {
        public bool RegistrarLlamado = false;
        public bool AnularLlamado = false;
        public int UltimoPagoAnuladoId = -1;
        public string? UltimaModalidadRegistrada;
        public int VecesGetIngresos = 0;
        public List<PagoDto> PagosPorPresupuesto = new();
        public Task<OperationResult<bool>> RegistrarPagoAsync(CreatePagoDto dto)
        {
            RegistrarLlamado = true;
            UltimaModalidadRegistrada = dto.Modalidad;
            return Task.FromResult(OperationResult<bool>.Ok(true, "pago ok"));
        }

        public Task<OperationResult<bool>> AnularPagoAsync(int idPago)
        {
            AnularLlamado = true;
            UltimoPagoAnuladoId = idPago;
            return Task.FromResult(OperationResult<bool>.Ok(true, "pago anulado"));
        }

        public Task<OperationResult<IEnumerable<ReporteIngresoDto>>> GetReporteIngresosAsync(int mes, int anio)
            => Task.FromResult(OperationResult<IEnumerable<ReporteIngresoDto>>.Ok(new List<ReporteIngresoDto>()));
        public Task<OperationResult<IEnumerable<IngresoMensualDto>>> GetIngresosPorMesAsync(DateTime desde, DateTime hasta)
        {
            VecesGetIngresos++;
            return Task.FromResult(OperationResult<IEnumerable<IngresoMensualDto>>.Ok(new List<IngresoMensualDto>()));
        }
        public Task<OperationResult<IEnumerable<PagoDto>>> GetByClienteIdAsync(int clienteId)
            => Task.FromResult(OperationResult<IEnumerable<PagoDto>>.Ok(new List<PagoDto>()));
        public Task<OperationResult<IEnumerable<PagoDto>>> GetByPresupuestoIdAsync(int presupuestoId)
            => Task.FromResult(OperationResult<IEnumerable<PagoDto>>.Ok(PagosPorPresupuesto));
    }

    internal class StubAnotacionController : IAnotacionController
    {
        public List<AnotacionDto> Notas = new() { new AnotacionDto { Id = 1, Texto = "nota", FechaRegistro = DateTime.Now } };
        public bool AgregarLlamado = false;
        public Task<OperationResult<IEnumerable<AnotacionDto>>> GetByClienteIdAsync(int clienteId)
            => Task.FromResult(OperationResult<IEnumerable<AnotacionDto>>.Ok(Notas));
        public Task<OperationResult<int>> AgregarAnotacionAsync(CreateAnotacionDto dto)
        { AgregarLlamado = true; return Task.FromResult(OperationResult<int>.Ok(1, "nota ok")); }
        public Task<OperationResult<bool>> EditarAnotacionAsync(UpdateAnotacionDto dto)
            => Task.FromResult(OperationResult<bool>.Ok(true, "nota editada"));
        public Task<OperationResult<bool>> EliminarAnotacionAsync(int id)
            => Task.FromResult(OperationResult<bool>.Ok(true, "nota borrada"));
    }

    // ---- Stub de vista (registra llamadas) ----
    internal class StubPresupuestoView : IPresupuestoView
    {
        public PagedResult<PresupuestoDetalleDto>? UltimoListado;
        public ResumenDashboardDto? UltimoResumenDashboard;
        public int AlertasMostradas = 0;
        public List<GrupoDeudorMes>? UltimosGruposMostrados;
        public int VecesLimpiarAlta = 0;
        public int VecesMostrarInfo = 0;
        public int VecesMostrarAdvertencia = 0;
        public int UltimaPestana = -1;
        public ClienteDto? UltimoClienteAutocompletado;
        public int VecesAutocompletarCliente = 0;
        public CreatePresupuestoUnificadoDto DatoAltaDevuelto = new CreatePresupuestoUnificadoDto();

        public void MostrarListado(PagedResult<PresupuestoDetalleDto> paged) => UltimoListado = paged;
        public bool AlertasDescartadasUltima;
        public void MostrarAlertas(IEnumerable<GrupoDeudorMes> grupos, bool a)
        {
            AlertasMostradas++;
            AlertasDescartadasUltima = a;
            UltimosGruposMostrados = grupos?.ToList();
        }
        public void MostrarResumenDashboard(ResumenDashboardDto resumen) => UltimoResumenDashboard = resumen;
        public void LimpiarAlta() => VecesLimpiarAlta++;
        public void InicializarFechasAlta() { }
        public void CargarMesesAlta() { }
        public void ConectarAutocompletadoTratamientos() { }
        public CreatePresupuestoUnificadoDto LeerDatosAlta() => DatoAltaDevuelto;
        public FiltroRapido UltimoFiltroRapido = FiltroRapido.Ninguno;
        public void MostrarFiltroRapido(FiltroRapido filtro) => UltimoFiltroRapido = filtro;

        public void AutocompletarClienteExistente(ClienteDto? cliente)
        {
            VecesAutocompletarCliente++;
            UltimoClienteAutocompletado = cliente;
        }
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
        public int VecesRecargarPagos = 0;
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
        public string EdicionModalidadPagoDevuelta = "Transferencia";
        public string EdicionNuevaAnotacionDevuelta = "nueva";
        public UpdatePresupuestoDto DatoEdicionDevuelto = new UpdatePresupuestoDto { Id = 1, IdCliente = 1 };

        // Puntos de extensión para tests específicos (si son null, usa el default).
        public Func<string, string, bool, bool>? ConfirmarImpl;
        public Func<string, string?>? SaveDialogImpl;
        public EditorPdfInput? PdfInputForzado;

        public void CargarPresupuesto(PresupuestoDto p, ClienteDto? c, IEnumerable<CuotaDto> cuotas, decimal saldo) => VecesCargarPresupuesto++;
        public void LimpiarCamposCuotas() { }
        public void RecargarAnotaciones(IEnumerable<AnotacionDto> notas) => VecesRecargarAnotaciones++;
        public void RecargarPagos(IEnumerable<PagoDto> pagos) => VecesRecargarPagos++;
        public void SetDniWarningVisible(bool v) { }
        public void LimpiarEditor() => VecesLimpiarEditor++;
        public void LimpiarMontoPago() { }
        public UpdatePresupuestoDto LeerDatosEdicion() => DatoEdicionDevuelto;
        public int EdicionPresupuestoId => EdicionPresupuestoIdDevuelto;
        public int EdicionClienteId => EdicionClienteIdDevuelto;
        public string EdicionDniOriginal => EdicionDniOriginalDevuelto;
        public string EdicionNuevoDni => EdicionNuevoDniDevuelto;
        public decimal EdicionMontoPago => EdicionMontoPagoDevuelto;
        public string EdicionModalidadPago => EdicionModalidadPagoDevuelta;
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

        // ===================== Búsqueda global sobre todas las páginas =====================

        [Fact]
        public async Task Filtrar_busca_sobre_todos_los_pacientes_de_todas_las_paginas_y_pagina_el_resultado()
        {
            var items = new List<PresupuestoDetalleDto>();
            for (int i = 1; i <= 25; i++)
            {
                items.Add(new PresupuestoDetalleDto
                {
                    Id = i,
                    Cliente = i == 22 ? "Roberto PaginaTres" : $"Paciente {i}",
                    Descripcion = i == 18 ? "Implante Especial" : "Control",
                    Dni = (30000000 + i).ToString()
                });
            }

            var controller = new StubPresupuestoController { Listado = items };
            var view = new StubPresupuestoView();
            var coord = new PresupuestoCoordinator(controller, view);

            await coord.CargarInicialAsync();

            // Sin filtro: página 1 de 3 (10 items de 25). Roberto (Id=22) está en la página 3.
            view.UltimoListado!.Items.Should().HaveCount(10);
            view.UltimoListado.TotalCount.Should().Be(25);
            view.UltimoListado.TotalPages.Should().Be(3);
            view.UltimoListado.Items.Should().NotContain(p => p.Id == 22);

            // Al buscar "Roberto", debe encontrarse aunque estuviera en la página 3.
            coord.AplicarFiltro("Roberto", "");
            view.UltimoListado.Items.Should().ContainSingle(p => p.Id == 22 && p.Cliente == "Roberto PaginaTres");
            view.UltimoListado.TotalCount.Should().Be(1);
            view.UltimoListado.PageNumber.Should().Be(1);

            // Al buscar por DNI de la página 2 (Id=15 -> DNI 30000015), también lo encuentra.
            coord.AplicarFiltro("", "30000015");
            view.UltimoListado.Items.Should().ContainSingle(p => p.Id == 15);

            // Al limpiar el filtro, vuelve a mostrar la página 1 completa (10 de 25).
            coord.AplicarFiltro("", "");
            view.UltimoListado.Items.Should().HaveCount(10);
            view.UltimoListado.TotalCount.Should().Be(25);
        }

        // ===================== Ordenamiento alfabético de clientes =====================

        [Fact]
        public async Task CambiarOrden_ordena_alfabeticamente_AZ_y_ZA_sobre_todas_las_paginas_y_vuelve_al_orden_original()
        {
            var items = new List<PresupuestoDetalleDto>
            {
                new PresupuestoDetalleDto { Id = 3, Cliente = "Carlos Gómez" },
                new PresupuestoDetalleDto { Id = 2, Cliente = "Ana Torres" },
                new PresupuestoDetalleDto { Id = 1, Cliente = "Beatriz López" }
            };

            var controller = new StubPresupuestoController { Listado = items };
            var view = new StubPresupuestoView();
            var coord = new PresupuestoCoordinator(controller, view);

            await coord.CargarInicialAsync();

            // Orden por defecto (Recientes / original del repositorio): Id 3, 2, 1
            view.UltimoListado!.Items.Select(x => x.Cliente).Should().ContainInOrder("Carlos Gómez", "Ana Torres", "Beatriz López");

            // Orden A -> Z
            coord.CambiarOrden(OrdenClientes.AlfabeticoAsc);
            view.UltimoListado.Items.Select(x => x.Cliente).Should().ContainInOrder("Ana Torres", "Beatriz López", "Carlos Gómez");

            // Orden Z -> A
            coord.CambiarOrden(OrdenClientes.AlfabeticoDesc);
            view.UltimoListado.Items.Select(x => x.Cliente).Should().ContainInOrder("Carlos Gómez", "Beatriz López", "Ana Torres");

            // Volver a Más recientes (Id descendente)
            coord.CambiarOrden(OrdenClientes.Recientes);
            view.UltimoListado.Items.Select(x => x.Id).Should().ContainInOrder(3, 2, 1);
        }

        [Fact]
        public async Task RefrescarTodoAsync_consulta_GetListadoGeneralAsync_una_sola_vez_y_actualiza_listado_y_alertas()
        {
            var controller = new StubPresupuestoController
            {
                Listado = new List<PresupuestoDetalleDto>
                {
                    new PresupuestoDetalleDto { Id = 1, Cliente = "Ana", MontoTotal = 1000m, TotalPagado = 400m, MesAviso = 5 }
                }
            };
            var view = new StubPresupuestoView();
            var coord = new PresupuestoCoordinator(controller, view);

            await coord.RefrescarTodoAsync();

            controller.VecesGetListadoGeneral.Should().Be(1,
                "RefrescarTodoAsync debe reutilizar el listado general para calcular alertas sin consultar SQLite dos veces");
            view.UltimoListado.Should().NotBeNull();
            view.UltimoListado!.Items.Should().HaveCount(1);
            view.AlertasMostradas.Should().Be(1);
            view.UltimosGruposMostrados.Should().HaveCount(1);
        }

        [Fact]
        public async Task BuscarClienteExistentePorDniAsync_autocompleta_cuando_existe_y_limpia_cuando_no_existe()
        {
            var pCtl = new StubPresupuestoController();
            var cCtl = new StubClienteController
            {
                Cliente = new ClienteDto { Id = 10, Nombre = "Laura Méndez", Dni = "35111222", Contacto = "11-5555-6666" }
            };
            var view = new StubPresupuestoView();
            var coord = new PresupuestoCoordinator(pCtl, view, cCtl);

            // DNI existente -> autocompleta cliente en la vista
            await coord.BuscarClienteExistentePorDniAsync("35111222");
            view.UltimoClienteAutocompletado.Should().NotBeNull();
            view.UltimoClienteAutocompletado!.Nombre.Should().Be("Laura Méndez");
            view.UltimoClienteAutocompletado.Contacto.Should().Be("11-5555-6666");

            // DNI nuevo/inexistente -> pasa null para ocultar aviso de paciente existente
            await coord.BuscarClienteExistentePorDniAsync("99999999");
            view.UltimoClienteAutocompletado.Should().BeNull();
        }
    }
}
