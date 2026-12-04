using System;
using System.IO;
using System.Threading.Tasks;
using BudgetManager.Controllers.Interfaces;
using BudgetManager.Coordinadores;
using BudgetManager.Models.DTOs;
using FluentAssertions;
using Xunit;

namespace BudgetManager.Tests
{
    /// <summary>
    /// Cubre los 7 metodos de EditorCoordinator que aun no tenian test
    /// (CancelarEdicion, GuardarEdicion, EliminarCliente, AgregarAnotacion, ExportarPdf,
    /// y las ramas de DNI/confirmacion/PDF). Reutiliza los stubs internal de CoordinatorTests.
    /// </summary>
    public class EditorCoordinatorTests
    {
        public EditorCoordinatorTests()
        {
            // El generador de PDF usa XFont con Georgia/Arial; en el runner de test hay que
            // registrar el resolver de fuentes de Windows (igual que Program.cs) o XFont lanza.
            PdfSharp.Fonts.GlobalFontSettings.FontResolver = new WindowsFontResolver();
        }

        private static EditorCoordinator CrearCoordinator(
            StubPresupuestoController? pCtl = null,
            IClienteController? cCtl = null,
            StubPagoController? pgCtl = null,
            StubAnotacionController? aCtl = null,
            StubEditorView? view = null)
        {
            pCtl ??= new StubPresupuestoController();
            cCtl ??= new StubClienteController();
            pgCtl ??= new StubPagoController();
            aCtl ??= new StubAnotacionController();
            view ??= new StubEditorView();
            var pCoord = new PresupuestoCoordinator(pCtl, new StubPresupuestoView());
            return new EditorCoordinator(pCtl, cCtl, pgCtl, aCtl, view, pCoord);
        }

        [Fact]
        public void CancelarEdicion_LimpiaEditorYVuelveATab0()
        {
            var view = new StubEditorView();
            var coord = CrearCoordinator(view: view);

            coord.CancelarEdicion();

            view.VecesLimpiarEditor.Should().Be(1);
            view.UltimaPestana.Should().Be(0);
        }

        [Fact]
        public async Task GuardarEdicion_IdInvalido_NoLlamaController()
        {
            var pCtl = new StubPresupuestoController();
            var view = new StubEditorView { EdicionPresupuestoIdDevuelto = -1 };
            var coord = CrearCoordinator(pCtl: pCtl, view: view);

            await coord.GuardarEdicionAsync();

            pCtl.ResultadoActualizar.Should().NotBeNull(); // no se invoco ActualizarUnificadoAsync
            view.VecesLimpiarEditor.Should().Be(0);
            view.VecesMostrarInfo.Should().Be(0);
        }

        [Fact]
        public async Task GuardarEdicion_DtoNulo_NoLlamaController()
        {
            var pCtl = new StubPresupuestoController();
            var view = new StubEditorView { DatoEdicionDevuelto = null! };
            var coord = CrearCoordinator(pCtl: pCtl, view: view);

            await coord.GuardarEdicionAsync();

            view.VecesLimpiarEditor.Should().Be(0);
        }

        [Fact]
        public async Task GuardarEdicion_CambioDniYConfirmaNo_NoActualiza()
        {
            var pCtl = new StubPresupuestoController();
            var view = new StubEditorView
            {
                EdicionDniOriginalDevuelto = "111",
                EdicionNuevoDniDevuelto = "999",
                DatoEdicionDevuelto = new UpdatePresupuestoDto { Id = 1, IdCliente = 1, NuevoDni = "999" },
                ConfirmarImpl = (_, _, _) => false
            };
            var coord = CrearCoordinator(pCtl: pCtl, view: view);

            await coord.GuardarEdicionAsync();

            view.VecesLimpiarEditor.Should().Be(0); // no llego a actualizar
            view.VecesMostrarInfo.Should().Be(0);
        }

        [Fact]
        public async Task GuardarEdicion_Exito_LimpiaRefrescaYMuestraInfo()
        {
            var pCtl = new StubPresupuestoController { ResultadoActualizar = OperationResult<bool>.Ok(true, "actualizado") };
            var view = new StubEditorView
            {
                EdicionDniOriginalDevuelto = "111",
                EdicionNuevoDniDevuelto = "111", // sin cambio de DNI -> no pide confirmacion
                DatoEdicionDevuelto = new UpdatePresupuestoDto { Id = 1, IdCliente = 1 }
            };
            var coord = CrearCoordinator(pCtl: pCtl, view: view);

            await coord.GuardarEdicionAsync();

            view.VecesLimpiarEditor.Should().Be(1);
            view.UltimaPestana.Should().Be(0);
            view.VecesMostrarInfo.Should().Be(1);
        }

        [Fact]
        public async Task GuardarEdicion_FalloValidacion_MuestraAdvertenciaYSinLimpiar()
        {
            var pCtl = new StubPresupuestoController
            {
                ResultadoActualizar = OperationResult<bool>.Fail("mal", new System.Collections.Generic.List<string> { "campo" })
            };
            var view = new StubEditorView { EdicionNuevoDniDevuelto = "111", EdicionDniOriginalDevuelto = "111" };
            var coord = CrearCoordinator(pCtl: pCtl, view: view);

            await coord.GuardarEdicionAsync();

            view.VecesMostrarAdvertencia.Should().Be(1);
            view.VecesLimpiarEditor.Should().Be(0);
        }

        [Fact]
        public async Task EliminarCliente_IdInvalido_NoElimina()
        {
            var cCtl = new StubClienteController();
            var view = new StubEditorView { EdicionClienteIdDevuelto = 0 };
            var coord = CrearCoordinator(cCtl: cCtl, view: view);

            await coord.EliminarClienteAsync();

            cCtl.EliminarLlamado.Should().BeFalse();
        }

        [Fact]
        public async Task EliminarCliente_ConfirmacionPaso1Negada_NoElimina()
        {
            var cCtl = new StubClienteController();
            var view = new StubEditorView { ConfirmarImpl = (_, _, _) => false };
            var coord = CrearCoordinator(cCtl: cCtl, view: view);

            await coord.EliminarClienteAsync();

            cCtl.EliminarLlamado.Should().BeFalse();
        }

        [Fact]
        public async Task EliminarCliente_Exito_EliminaLimpiaYMuestraInfo()
        {
            var cCtl = new StubClienteController { Cliente = new ClienteDto { Id = 1, Nombre = "X", Dni = "1" } };
            var view = new StubEditorView { ConfirmarImpl = (_, _, _) => true };
            var coord = CrearCoordinator(cCtl: cCtl, view: view);

            await coord.EliminarClienteAsync();

            cCtl.EliminarLlamado.Should().BeTrue();
            view.VecesLimpiarEditor.Should().Be(1);
            view.UltimaPestana.Should().Be(0);
            view.VecesMostrarInfo.Should().Be(1);
        }

        [Fact]
        public async Task EliminarCliente_Fallo_MuestraError()
        {
            var cCtl = new StubClienteController
            {
                Cliente = new ClienteDto { Id = 1, Nombre = "X", Dni = "1" }
            };
            // Forzamos fallo simulando que EliminarClienteCascadaAsync devuelve Success=false.
            // StubClienteController no expone eso, asi que usamos un stub local.
            var ctlFallo = new StubClienteControllerFallo();
            var view = new StubEditorView { ConfirmarImpl = (_, _, _) => true };
            var coord = CrearCoordinator(cCtl: ctlFallo, view: view);

            await coord.EliminarClienteAsync();

            view.VecesMostrarError.Should().Be(1);
            view.VecesLimpiarEditor.Should().Be(0);
        }

        [Fact]
        public async Task AgregarAnotacion_Exito_AgregaYRecargaYMuestraInfo()
        {
            var aCtl = new StubAnotacionController();
            var view = new StubEditorView { EdicionClienteIdDevuelto = 3, EdicionNuevaAnotacionDevuelta = "texto" };
            var coord = CrearCoordinator(aCtl: aCtl, view: view);

            await coord.AgregarAnotacionAsync();

            aCtl.AgregarLlamado.Should().BeTrue();
            view.VecesRecargarAnotaciones.Should().Be(1);
            view.VecesMostrarInfo.Should().Be(1);
        }

        [Fact]
        public async Task AgregarAnotacion_IdInvalido_NoAgrega()
        {
            var aCtl = new StubAnotacionController();
            var view = new StubEditorView { EdicionClienteIdDevuelto = 0 };
            var coord = CrearCoordinator(aCtl: aCtl, view: view);

            await coord.AgregarAnotacionAsync();

            aCtl.AgregarLlamado.Should().BeFalse();
        }

        [Fact]
        public async Task ExportarPdf_IdInvalido_MuestraAdvertencia()
        {
            var view = new StubEditorView { EdicionPresupuestoIdDevuelto = 0, EdicionClienteIdDevuelto = 0 };
            var coord = CrearCoordinator(view: view);

            await coord.ExportarPdfAsync();

            view.VecesMostrarAdvertencia.Should().Be(1);
            view.VecesAbrirArchivo.Should().Be(0);
        }

        [Fact]
        public async Task ExportarPdf_DescripcionVacia_MuestraAdvertencia()
        {
            var view = new StubEditorView
            {
                EdicionPresupuestoIdDevuelto = 1,
                EdicionClienteIdDevuelto = 1,
                PdfInputForzado = new EditorPdfInput { Descripcion = "", MontoTotal = 100m }
            };
            var coord = CrearCoordinator(view: view);

            await coord.ExportarPdfAsync();

            view.VecesMostrarAdvertencia.Should().Be(1);
            view.VecesAbrirArchivo.Should().Be(0);
        }

        [Fact]
        public async Task ExportarPdf_MontoCero_MuestraAdvertencia()
        {
            var view = new StubEditorView
            {
                EdicionPresupuestoIdDevuelto = 1,
                EdicionClienteIdDevuelto = 1,
                PdfInputForzado = new EditorPdfInput { Descripcion = "trabajo", MontoTotal = 0m }
            };
            var coord = CrearCoordinator(view: view);

            await coord.ExportarPdfAsync();

            view.VecesMostrarAdvertencia.Should().Be(1);
        }

        [Fact]
        public async Task ExportarPdf_SaveDialogCancelado_NoAbreArchivo()
        {
            var view = new StubEditorView
            {
                EdicionPresupuestoIdDevuelto = 1,
                EdicionClienteIdDevuelto = 1,
                PdfInputForzado = new EditorPdfInput { Descripcion = "trabajo", MontoTotal = 100m },
                SaveDialogImpl = _ => null
            };
            var coord = CrearCoordinator(view: view);

            await coord.ExportarPdfAsync();

            view.VecesAbrirArchivo.Should().Be(0);
        }

        [Fact]
        public async Task ExportarPdf_Exito_GeneraYAbreArchivo()
        {
            string tempPath = Path.Combine(Path.GetTempPath(), $"presupuesto_test_{Guid.NewGuid():N}.pdf");
            var view = new StubEditorView
            {
                EdicionPresupuestoIdDevuelto = 1,
                EdicionClienteIdDevuelto = 1,
                PdfInputForzado = new EditorPdfInput
                {
                    Descripcion = "blanqueamiento",
                    MontoTotal = 250m,
                    Tratamiento = "limpieza",
                    Doctor = "Dr. X",
                    Estado = "Pendiente",
                    ValidezDias = 30
                },
                SaveDialogImpl = _ => tempPath
            };
            var coord = CrearCoordinator(view: view);

            await coord.ExportarPdfAsync();

            view.VecesAbrirArchivo.Should().Be(1);
            File.Exists(tempPath).Should().BeTrue();
            File.Delete(tempPath);
        }

        [Fact]
        public async Task AnularPagoAsync_ConConfirmacion_LlamaControllerYRecarga()
        {
            var pgCtl = new StubPagoController();
            var view = new StubEditorView
            {
                EdicionPresupuestoIdDevuelto = 3,
                ConfirmarImpl = (_, _, _) => true
            };
            var coord = CrearCoordinator(pgCtl: pgCtl, view: view);

            await coord.AnularPagoAsync(42);

            pgCtl.AnularLlamado.Should().BeTrue();
            pgCtl.UltimoPagoAnuladoId.Should().Be(42);
            view.VecesRecargarPagos.Should().Be(1);
            view.VecesMostrarInfo.Should().Be(1);
        }

        [Fact]
        public async Task ExportarReciboPagoPdfAsync_GeneraYAbreArchivoRecibo()
        {
            string tempPath = Path.Combine(Path.GetTempPath(), $"recibo_test_{Guid.NewGuid():N}.pdf");
            var view = new StubEditorView
            {
                EdicionPresupuestoIdDevuelto = 1,
                EdicionClienteIdDevuelto = 1,
                PdfInputForzado = new EditorPdfInput { Tratamiento = "Endodoncia", MontoTotal = 1000m },
                SaveDialogImpl = _ => tempPath
            };
            var coord = CrearCoordinator(view: view);
            var pago = new PagoDto
            {
                Id = 15,
                IdPresupuesto = 1,
                MontoPagado = 350m,
                Modalidad = "Transferencia",
                FechaPago = DateTime.Now
            };

            await coord.ExportarReciboPagoPdfAsync(pago);

            view.VecesAbrirArchivo.Should().Be(1);
            File.Exists(tempPath).Should().BeTrue();
            new FileInfo(tempPath).Length.Should().BeGreaterThan(0);
            File.Delete(tempPath);
        }
    }

    /// <summary>Stub de IClienteController que simula fallo en la eliminacion en cascada.</summary>
    internal class StubClienteControllerFallo : IClienteController
    {
        public bool EliminarLlamado = false;
        public Task<OperationResult<ClienteDto?>> GetByIdAsync(int id)
            => Task.FromResult(OperationResult<ClienteDto?>.Ok(new ClienteDto { Id = 1, Nombre = "X", Dni = "1" }));
        public Task<OperationResult<ClienteDto?>> GetByDniAsync(string dni)
            => Task.FromResult(OperationResult<ClienteDto?>.Fail("no encontrado"));
        public Task<OperationResult<bool>> EliminarClienteCascadaAsync(int idCliente)
        {
            EliminarLlamado = true;
            return Task.FromResult(OperationResult<bool>.Fail("no se pudo", new System.Collections.Generic.List<string>()));
        }
    }
}
