using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using BudgetManager.Controllers;
using BudgetManager.Exceptions;
using BudgetManager.Helpers;
using BudgetManager.Models.Data;
using BudgetManager.Models.DTOs;
using BudgetManager.Models.Entities;
using BudgetManager.Models.Validators;
using BudgetManager.Repositories.Implementations;
using BudgetManager.Services.Implementations;
using BudgetManager.Services.Interfaces;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BudgetManager.Tests
{
    /// <summary>
    /// Anotaciones con tipo, alerta fijada, edición (con fecha de modificación) y borrado lógico:
    /// modelo, migración, repositorio, servicio, controller y textos de la UI.
    /// </summary>
    public class AnotacionesTipoAlertaEdicionTests
    {
        // ---------- Tipos ----------

        [Fact]
        public void Tipos_validos_y_normalizacion()
        {
            TiposAnotacion.Todos.Should().Equal("General", "Clínica", "Pago", "Turno", "Administrativa");
            TiposAnotacion.EsValido("clínica").Should().BeTrue();
            TiposAnotacion.EsValido("Otro").Should().BeFalse();
            TiposAnotacion.EsValido(null).Should().BeFalse();
            TiposAnotacion.Normalizar(" turno ").Should().Be("Turno");
            TiposAnotacion.Normalizar("cualquiera").Should().Be("General");
            TiposAnotacion.Icono("Clínica").Should().Be("⚕");
        }

        // ---------- Validadores ----------

        [Fact]
        public void Crear_con_tipo_invalido_falla()
        {
            var r = new CreateAnotacionDtoValidator().Validate(
                new CreateAnotacionDto { IdCliente = 1, Texto = "x", Tipo = "Inventado" });
            r.IsValid.Should().BeFalse();
            r.Errors.Should().Contain(e => e.ErrorMessage == CreateAnotacionDtoValidator.MensajeTipoInvalido);
        }

        [Theory]
        [InlineData(0, "texto", "General", false)]    // id inválido
        [InlineData(1, "", "General", false)]         // texto vacío
        [InlineData(1, "texto", "Inventado", false)]  // tipo inválido
        [InlineData(1, "texto", "Clínica", true)]
        public void Editar_valida_id_texto_y_tipo(int id, string texto, string tipo, bool valido)
        {
            new UpdateAnotacionDtoValidator()
                .Validate(new UpdateAnotacionDto { Id = id, Texto = texto, Tipo = tipo })
                .IsValid.Should().Be(valido);
        }

        // ---------- Repositorio (SQLite real) ----------

        [Fact]
        public async Task Repo_guarda_tipo_edita_y_borra()
        {
            using var db = new SqliteTestDatabase();
            var ctx = db.CreateContext();
            var clienteId = await new ClienteRepository().InsertAsync(
                new Cliente { Nombre = "Ana", Dni = "30111222", Activo = true }, ctx);
            var repo = new AnotacionRepository();

            var id = await repo.InsertAsync(new Anotacion
            {
                IdCliente = clienteId, Texto = "Alérgica a la penicilina", Tipo = TiposAnotacion.Clinica
            }, ctx);

            var leida = (await repo.GetByClienteIdAsync(clienteId, ctx)).Single();
            leida.Tipo.Should().Be("Clínica");
            leida.FechaModificacion.Should().BeNull("una nota nueva no está editada");

            var cuando = new DateTime(2026, 12, 8, 4, 0, 0);
            (await repo.UpdateAsync(new Anotacion
            {
                Id = id, Texto = "Alérgica a penicilina y amoxicilina", Tipo = TiposAnotacion.Clinica,
                FechaModificacion = cuando
            }, ctx)).Should().Be(1);

            ctx.ChangeTracker.Clear();
            var editada = (await repo.GetByClienteIdAsync(clienteId, ctx)).Single();
            editada.Texto.Should().Be("Alérgica a penicilina y amoxicilina");
            editada.FechaModificacion.Should().Be(cuando);

            (await repo.SoftDeleteAsync(id, ctx)).Should().Be(1);
            ctx.ChangeTracker.Clear();
            (await repo.GetByClienteIdAsync(clienteId, ctx)).Should().BeEmpty("la nota borrada deja de mostrarse");

            (await repo.UpdateAsync(new Anotacion { Id = id, Texto = "x", Tipo = "General" }, ctx))
                .Should().Be(0, "una nota borrada no se puede editar");
            (await repo.SoftDeleteAsync(id, ctx)).Should().Be(0, "ya estaba borrada");

            (await ctx.Anotaciones.IgnoreQueryFilters().CountAsync()).Should().Be(1,
                "el borrado es lógico: la fila sigue en la base");
            await ctx.DisposeAsync();
        }

        // ---------- Migración ----------

        [Fact]
        public void Migraciones_dejan_la_base_igual_al_modelo_y_notas_viejas_como_General()
        {
            var dbPath = Path.Combine(Path.GetTempPath(), $"bm_mig_notas_{Guid.NewGuid():N}.db");
            try
            {
                var options = new DbContextOptionsBuilder<BudgetDbContext>()
                    .UseSqlite($"Data Source={dbPath}").Options;

                using (var ctx = new BudgetDbContext(options))
                {
                    ctx.Database.HasPendingModelChanges().Should().BeFalse(
                        "el snapshot de migraciones tiene que coincidir con el modelo; si no, Migrate() falla al abrir la app");
                    ctx.Database.Migrate();
                }

                using (var conn = new SqliteConnection($"Data Source={dbPath}"))
                {
                    conn.Open();
                    using var cmd = conn.CreateCommand();
                    cmd.CommandText = @"
                        INSERT INTO Clientes (nombre, contacto, dni, activo) VALUES ('Ana', '11', '30111222', 1);
                        INSERT INTO Anotaciones (id_cliente, anotacion, fecha_registro, activo) VALUES (1, 'Nota vieja', '2026-10-01', 1);";
                    cmd.ExecuteNonQuery();
                }

                using (var ctx = new BudgetDbContext(options))
                {
                    var nota = ctx.Anotaciones.Single();
                    nota.Tipo.Should().Be("General");
                    nota.FechaModificacion.Should().BeNull();
                }
            }
            finally
            {
                SqliteConnection.ClearAllPools();
                try { if (File.Exists(dbPath)) File.Delete(dbPath); } catch { /* ignore */ }
            }
        }

        // ---------- Servicio ----------

        private static (AnotacionService svc, AnotacionRepoStub repo) ServicioConNota()
        {
            var repo = new AnotacionRepoStub();
            repo.Seed(new Anotacion { Id = 7, IdCliente = 2, Texto = "original", Activo = true });
            var cRepo = new ClienteRepoStub();
            cRepo.Seed(new Cliente { Id = 2, Nombre = "A", Contacto = "c", Dni = "30111222" });
            return (new AnotacionService(repo, cRepo), repo);
        }

        [Fact]
        public async Task Servicio_agrega_con_tipo_normalizado()
        {
            var (svc, repo) = ServicioConNota();
            await svc.AgregarAnotacionAsync(new CreateAnotacionDto { IdCliente = 2, Texto = "Anticoagulado", Tipo = "clínica" });

            var nueva = (await svc.GetByClienteIdAsync(2)).Single(n => n.Texto == "Anticoagulado");
            nueva.Tipo.Should().Be("Clínica");
        }

        [Fact]
        public async Task Servicio_edita_y_marca_la_fecha_de_modificacion()
        {
            var (svc, _) = ServicioConNota();
            await svc.EditarAnotacionAsync(new UpdateAnotacionDto { Id = 7, Texto = "corregida", Tipo = "Turno" });

            var nota = (await svc.GetByClienteIdAsync(2)).Single();
            nota.Texto.Should().Be("corregida");
            nota.Tipo.Should().Be("Turno");
            nota.FechaModificacion.Should().NotBeNull();
            nota.TextoVisual.Should().StartWith("corregida").And.Contain("(editada ");
        }

        [Fact]
        public async Task Servicio_editar_o_borrar_una_nota_inexistente_avisa()
        {
            var (svc, _) = ServicioConNota();
            await svc.Invoking(s => s.EditarAnotacionAsync(new UpdateAnotacionDto { Id = 99, Texto = "x" }))
                .Should().ThrowAsync<NotFoundException>();
            await svc.Invoking(s => s.EliminarAnotacionAsync(99))
                .Should().ThrowAsync<NotFoundException>();
        }

        [Fact]
        public async Task Servicio_borra_de_forma_logica()
        {
            var (svc, _) = ServicioConNota();
            await svc.EliminarAnotacionAsync(7);
            (await svc.GetByClienteIdAsync(2)).Should().BeEmpty();
        }

        // ---------- Controller ----------

        private sealed class ServicioQueNoDebeLlamarse : IAnotacionService
        {
            public bool Llamado;
            public Task<IEnumerable<AnotacionDto>> GetByClienteIdAsync(int clienteId) => Task.FromResult(Enumerable.Empty<AnotacionDto>());
            public Task<int> AgregarAnotacionAsync(CreateAnotacionDto dto) { Llamado = true; return Task.FromResult(1); }
            public Task EditarAnotacionAsync(UpdateAnotacionDto dto) { Llamado = true; return Task.CompletedTask; }
            public Task EliminarAnotacionAsync(int id) { Llamado = true; return Task.CompletedTask; }
        }

        [Fact]
        public async Task Controller_no_edita_ni_borra_con_datos_invalidos()
        {
            var svc = new ServicioQueNoDebeLlamarse();
            var ctl = new AnotacionController(svc, new CreateAnotacionDtoValidator());

            (await ctl.EditarAnotacionAsync(new UpdateAnotacionDto { Id = 1, Texto = "" })).Success.Should().BeFalse();
            (await ctl.EliminarAnotacionAsync(0)).Success.Should().BeFalse();
            svc.Llamado.Should().BeFalse();
        }

        [Fact]
        public async Task Controller_devuelve_Fail_si_la_nota_no_existe()
        {
            var (svcReal, _) = ServicioConNota();
            var ctl = new AnotacionController(svcReal, new CreateAnotacionDtoValidator());

            var r = await ctl.EliminarAnotacionAsync(99);
            r.Success.Should().BeFalse();
            r.Message.Should().Contain("no existe");
        }

        // ---------- Textos de la UI ----------

        [Fact]
        public void Textos_de_lista_y_pdf()
        {
            var nota = new AnotacionDto
            {
                Texto = "Alérgica a la penicilina", Tipo = "Clínica",
                FechaRegistro = new DateTime(2026, 12, 8, 3, 41, 0)
            };

            AnotacionesHelper.LineaListado(nota).Should().Be("[08/12/2026 03:41] ⚕ Alérgica a la penicilina");
            AnotacionesHelper.TextoParaPdf(nota).Should().Be("[Clínica] Alérgica a la penicilina");
            AnotacionesHelper.TextoParaPdf(new AnotacionDto { Texto = "Simple" }).Should().Be("Simple");
            AnotacionesHelper.Resumen(new string('a', 200), 10).Should().Be("aaaaaaaaaa…");
        }

        [Fact]
        public void Ventana_tiene_tipo_editar_y_borrar_y_ya_no_tiene_alertas()
        {
            var raiz = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
            var xaml = File.ReadAllText(Path.Combine(raiz, "BudgetManager", "AnotacionesDetalleWindow.xaml"));

            xaml.Should().Contain("x:Name=\"cmbTipoNota\"");
            xaml.Should().NotContain("chkAlerta", "las alertas fijadas se quitaron");
            xaml.Should().NotContain("bdrAlertas");
            xaml.Should().Contain("Click=\"BtnEditarNota_Click\"");
            xaml.Should().Contain("Click=\"BtnBorrarNota_Click\"");
        }

        [Fact]
        public void Mensaje_de_error_de_edicion_lista_los_errores()
        {
            var res = OperationResult<bool>.Fail("Validación fallida", new List<string> { "Texto vacío" });
            AnotacionesDetalleWindow.ArmarMensajeError(res, "x").Should().Be("Validación fallida\n• Texto vacío");
            AnotacionesDetalleWindow.ArmarMensajeError((OperationResult<bool>?)null, "Por defecto").Should().Be("Por defecto");
        }
    }
}
