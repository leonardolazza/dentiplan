using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BudgetManager.Exceptions;
using BudgetManager.Models.Data;
using BudgetManager.Models.DTOs;
using BudgetManager.Models.Entities;
using BudgetManager.Repositories.Interfaces;
using BudgetManager.Services.Implementations;
using FluentAssertions;
using Xunit;

namespace BudgetManager.Tests
{
    /// <summary>
    /// Cubre ClienteService / PagoService / AnotacionService con stubs en memoria de los repos
    /// (igual patron que PresupuestoServiceSplitTests: las lecturas no reciben contexto, asi que
    /// un stub deterministico reemplaza a SQL Server Express). Hacian falta: solo PresupuestoService
    /// estaba testeado.
    /// </summary>

    // ---------- Stubs de repositorios ----------
    internal class ClienteRepoStub : IClienteRepository
    {
        private readonly Dictionary<int, Cliente> _data = new();
        private int _seq = 1;
        public int SoftDeleteAffectedRows { get; set; } = 1; // simula encontrado

        public void Seed(params Cliente[] cs) { foreach (var c in cs) _data[c.Id] = c; }
        public Task<Cliente?> GetByIdAsync(int id, BudgetDbContext? context = null)
            => Task.FromResult(_data.TryGetValue(id, out var c) ? c : null);
        public Task<Cliente?> GetByDniAsync(string dni, BudgetDbContext? context = null)
            => Task.FromResult(_data.Values.FirstOrDefault(c => c.Activo && c.Dni == dni));
        public Task<IEnumerable<Cliente>> GetAllActiveAsync(BudgetDbContext? context = null)
            => Task.FromResult(_data.Values.Where(c => c.Activo).AsEnumerable());
        public Task<PagedResult<Cliente>> GetPagedAsync(int p, int s, BudgetDbContext? context = null)
            => Task.FromResult(new PagedResult<Cliente>(_data.Values.ToList(), _data.Count, p, s));
        public Task<int> InsertAsync(Cliente cliente, BudgetDbContext? context = null)
            => Task.FromResult(cliente.Id = _seq++);
        public Task<int> UpdateAsync(Cliente cliente, BudgetDbContext? context = null)
            => Task.FromResult(_data.TryGetValue(cliente.Id, out _) ? 1 : 0);
        public Task<int> SoftDeleteAsync(int id, BudgetDbContext? context = null)
            => Task.FromResult(SoftDeleteAffectedRows);
    }

    internal class PresupuestoRepoStub : IPresupuestoRepository
    {
        private readonly Dictionary<int, Presupuesto> _data = new();
        public void Seed(params Presupuesto[] ps) { foreach (var p in ps) _data[p.Id] = p; }
        public Task<Presupuesto?> GetByIdAsync(int id, BudgetDbContext? context = null)
            => Task.FromResult(_data.TryGetValue(id, out var p) ? p : null);
        public Task<IEnumerable<Presupuesto>> GetAllActiveAsync(BudgetDbContext? context = null)
            => Task.FromResult(_data.Values.Where(p => p.Activo).AsEnumerable());
        public Task<IEnumerable<PresupuestoDetalleDto>> GetDetallesActiveAsync(BudgetDbContext? context = null)
            => Task.FromResult(Enumerable.Empty<PresupuestoDetalleDto>());
        public Task<PagedResult<PresupuestoDetalleDto>> GetDetallesPagedAsync(int p, int s, BudgetDbContext? context = null)
            => Task.FromResult(new PagedResult<PresupuestoDetalleDto>(new List<PresupuestoDetalleDto>(), 0, p, s));
        public Task<IEnumerable<PresupuestoDetalleDto>> GetAlertasMesActualAsync(int mes, BudgetDbContext? context = null)
            => Task.FromResult(Enumerable.Empty<PresupuestoDetalleDto>());
        public Task<int> InsertAsync(Presupuesto p, BudgetDbContext? context = null) => Task.FromResult(p.Id = 1);
        public Task<int> UpdateAsync(Presupuesto p, BudgetDbContext? context = null) => Task.FromResult(1);
        public Task<int> SoftDeleteAsync(int id, BudgetDbContext? context = null) => Task.FromResult(1);
        public Task<int> SoftDeleteByClienteIdAsync(int id, BudgetDbContext? context = null) => Task.FromResult(1);
        public Task<IEnumerable<PresupuestoDetalleDto>> GetByClienteIdAsync(int id, BudgetDbContext? c = null) => Task.FromResult(Enumerable.Empty<PresupuestoDetalleDto>());
    }

    internal class PagoRepoStub : IPagoRepository
    {
        private readonly List<Pago> _data = new();
        private decimal _totalPagado = 0m;
        public void SeedTotalPagado(decimal total) => _totalPagado = total;
        public Task<Pago?> GetByIdAsync(int id, BudgetDbContext? context = null) => Task.FromResult<Pago?>(null);
        public Task<IEnumerable<Pago>> GetAllActiveAsync(BudgetDbContext? context = null) => Task.FromResult(_data.AsEnumerable());
        public Task<PagedResult<Pago>> GetPagedAsync(int p, int s, BudgetDbContext? context = null) => Task.FromResult(new PagedResult<Pago>(_data, _data.Count, p, s));
        public Task<decimal> GetTotalPagadoByPresupuestoIdAsync(int id, BudgetDbContext? context = null) => Task.FromResult(_totalPagado);
        public Task<IEnumerable<Pago>> GetByMesAnioAsync(int mes, int anio, BudgetDbContext? context = null) => Task.FromResult(_data.AsEnumerable());
        public Task<int> InsertAsync(Pago p, BudgetDbContext? context = null) { _data.Add(p); return Task.FromResult(1); }
        public Task<int> SoftDeleteAsync(int id, BudgetDbContext? context = null) => Task.FromResult(1);
        public Task<int> SoftDeleteByPresupuestoIdAsync(int id, BudgetDbContext? context = null) => Task.FromResult(1);
        public Task<int> SoftDeleteByClienteIdAsync(int id, BudgetDbContext? context = null) => Task.FromResult(1);
        public Task<IEnumerable<IngresoMensualDto>> GetIngresosPorMesAsync(DateTime d, DateTime h, BudgetDbContext? c = null) => Task.FromResult(Enumerable.Empty<IngresoMensualDto>());
        public Task<IEnumerable<PagoDto>> GetByClienteIdAsync(int id, BudgetDbContext? c = null) => Task.FromResult(Enumerable.Empty<PagoDto>());
        public Task<IEnumerable<PagoDto>> GetByPresupuestoIdAsync(int id, BudgetDbContext? c = null) => Task.FromResult(Enumerable.Empty<PagoDto>());
    }

    internal class AnotacionRepoStub : IAnotacionRepository
    {
        private readonly List<Anotacion> _data = new();
        public void Seed(params Anotacion[] a) => _data.AddRange(a);
        public Task<IEnumerable<Anotacion>> GetByClienteIdAsync(int id, BudgetDbContext? context = null)
            => Task.FromResult(_data.Where(a => a.IdCliente == id && a.Activo).AsEnumerable());
        public Task<PagedResult<Anotacion>> GetPagedByClienteIdAsync(int id, int p, int s, BudgetDbContext? context = null) => Task.FromResult(new PagedResult<Anotacion>(_data, _data.Count, p, s));
        public Task<int> InsertAsync(Anotacion a, BudgetDbContext? context = null) { _data.Add(a); return Task.FromResult(1); }
        public Task<int> SoftDeleteByClienteIdAsync(int id, BudgetDbContext? context = null) => Task.FromResult(1);
        public Task<int> UpdateAsync(Anotacion a, BudgetDbContext? context = null)
        {
            var existente = _data.FirstOrDefault(x => x.Id == a.Id && x.Activo);
            if (existente == null) return Task.FromResult(0);
            existente.Texto = a.Texto; existente.Tipo = a.Tipo;
            existente.FechaModificacion = a.FechaModificacion;
            return Task.FromResult(1);
        }
        public Task<int> SoftDeleteAsync(int id, BudgetDbContext? context = null)
        {
            var existente = _data.FirstOrDefault(x => x.Id == id && x.Activo);
            if (existente == null) return Task.FromResult(0);
            existente.Activo = false;
            return Task.FromResult(1);
        }
    }

    internal class CuotaRepoStub : ICuotaRepository
    {
        public Task<IEnumerable<Cuota>> GetByPresupuestoIdAsync(int id, BudgetDbContext? context = null) => Task.FromResult(Enumerable.Empty<Cuota>());
        public Task<int> InsertAsync(Cuota c, BudgetDbContext? context = null) => Task.FromResult(1);
        public Task<int> SoftDeleteByPresupuestoIdAsync(int id, BudgetDbContext? context = null) => Task.FromResult(1);
        public Task<int> SoftDeleteByClienteIdAsync(int id, BudgetDbContext? context = null) => Task.FromResult(1);
    }

    // Stub de UnitOfWork: commit exitoso (SoftDelete devuelve >0 en el repo stub).
    internal class UnitOfWorkStub : IUnitOfWork
    {
        public BudgetDbContext Context => null!;
        public Task BeginTransactionAsync() => Task.CompletedTask;
        public Task CommitAsync() => Task.CompletedTask;
        public Task RollbackAsync() => Task.CompletedTask;
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    internal class UnitOfWorkFactoryStub : IUnitOfWorkFactory
    {
        public IUnitOfWork Create() => new UnitOfWorkStub();
    }

    // ---------- ClienteService ----------
    public class ClienteServiceTests
    {
        [Fact]
        public async Task GetByIdAsync_id_cero_lanza_ValidationException()
        {
            var svc = new ClienteService(new ClienteRepoStub(), new PresupuestoRepoStub(), new PagoRepoStub(), new AnotacionRepoStub(), new CuotaRepoStub(), new UnitOfWorkFactoryStub());
            await svc.Invoking(async x => await x.GetByIdAsync(0))
                .Should().ThrowAsync<ValidationException>();
        }

        [Fact]
        public async Task GetByIdAsync_id_inexistente_devuelve_null()
        {
            var svc = new ClienteService(new ClienteRepoStub(), new PresupuestoRepoStub(), new PagoRepoStub(), new AnotacionRepoStub(), new CuotaRepoStub(), new UnitOfWorkFactoryStub());
            var r = await svc.GetByIdAsync(99);
            r.Should().BeNull();
        }

        [Fact]
        public async Task GetByIdAsync_mapea_a_dto()
        {
            var repo = new ClienteRepoStub();
            repo.Seed(new Cliente { Id = 5, Nombre = "Ana", Contacto = "11", Dni = "123", Activo = true });
            var svc = new ClienteService(repo, new PresupuestoRepoStub(), new PagoRepoStub(), new AnotacionRepoStub(), new CuotaRepoStub(), new UnitOfWorkFactoryStub());

            var dto = await svc.GetByIdAsync(5);

            dto.Should().NotBeNull();
            dto!.Id.Should().Be(5);
            dto.Nombre.Should().Be("Ana");
            dto.Dni.Should().Be("123");
        }

        [Fact]
        public async Task GetAllActiveAsync_mapea_lista()
        {
            var repo = new ClienteRepoStub();
            repo.Seed(
                new Cliente { Id = 1, Nombre = "A", Contacto = "c", Dni = "1", Activo = true },
                new Cliente { Id = 2, Nombre = "B", Contacto = "c", Dni = "2", Activo = false });
            var svc = new ClienteService(repo, new PresupuestoRepoStub(), new PagoRepoStub(), new AnotacionRepoStub(), new CuotaRepoStub(), new UnitOfWorkFactoryStub());

            var lista = (await svc.GetAllActiveAsync()).ToList();

            lista.Should().HaveCount(1);
            lista[0].Id.Should().Be(1);
        }

        [Fact]
        public async Task GuardarClienteAsync_inserta_y_devuelve_id()
        {
            var repo = new ClienteRepoStub();
            var svc = new ClienteService(repo, new PresupuestoRepoStub(), new PagoRepoStub(), new AnotacionRepoStub(), new CuotaRepoStub(), new UnitOfWorkFactoryStub());

            var id = await svc.GuardarClienteAsync(new CreateClienteDto { Nombre = "N", Contacto = "C", Dni = "D" });

            id.Should().BeGreaterThan(0);
        }

        [Fact]
        public async Task ModificarDniClienteAsync_id_cero_lanza()
        {
            var svc = new ClienteService(new ClienteRepoStub(), new PresupuestoRepoStub(), new PagoRepoStub(), new AnotacionRepoStub(), new CuotaRepoStub(), new UnitOfWorkFactoryStub());
            await svc.Invoking(async x => await x.ModificarDniClienteAsync(0, "999"))
                .Should().ThrowAsync<ValidationException>();
        }

        [Fact]
        public async Task ModificarDniClienteAsync_inexistente_lanza_NotFound()
        {
            var svc = new ClienteService(new ClienteRepoStub(), new PresupuestoRepoStub(), new PagoRepoStub(), new AnotacionRepoStub(), new CuotaRepoStub(), new UnitOfWorkFactoryStub());
            await svc.Invoking(async x => await x.ModificarDniClienteAsync(42, "999"))
                .Should().ThrowAsync<NotFoundException>();
        }

        [Fact]
        public async Task ModificarDniClienteAsync_actualiza_dni()
        {
            var repo = new ClienteRepoStub();
            repo.Seed(new Cliente { Id = 3, Nombre = "A", Contacto = "c", Dni = "111" });
            var svc = new ClienteService(repo, new PresupuestoRepoStub(), new PagoRepoStub(), new AnotacionRepoStub(), new CuotaRepoStub(), new UnitOfWorkFactoryStub());

            await svc.ModificarDniClienteAsync(3, "999");

            (await repo.GetByIdAsync(3))!.Dni.Should().Be("999");
        }

        [Fact]
        public async Task EliminarClienteCascadaAsync_id_valido_confirma_y_devuelve_true()
        {
            var repo = new ClienteRepoStub();
            repo.Seed(new Cliente { Id = 7, Nombre = "A", Contacto = "c", Dni = "1" });
            var svc = new ClienteService(repo, new PresupuestoRepoStub(), new PagoRepoStub(), new AnotacionRepoStub(), new CuotaRepoStub(), new UnitOfWorkFactoryStub());

            var ok = await svc.EliminarClienteCascadaAsync(7);

            ok.Should().BeTrue();
        }

        [Fact]
        public async Task EliminarClienteCascadaAsync_id_cero_lanza_Validation()
        {
            var svc = new ClienteService(new ClienteRepoStub(), new PresupuestoRepoStub(), new PagoRepoStub(), new AnotacionRepoStub(), new CuotaRepoStub(), new UnitOfWorkFactoryStub());
            await svc.Invoking(async x => await x.EliminarClienteCascadaAsync(0))
                .Should().ThrowAsync<ValidationException>();
        }

        [Fact]
        public async Task EliminarClienteCascadaAsync_sin_filas_lanza_NotFound()
        {
            var repo = new ClienteRepoStub { SoftDeleteAffectedRows = 0 };
            var svc = new ClienteService(repo, new PresupuestoRepoStub(), new PagoRepoStub(), new AnotacionRepoStub(), new CuotaRepoStub(), new UnitOfWorkFactoryStub());
            await svc.Invoking(async x => await x.EliminarClienteCascadaAsync(7))
                .Should().ThrowAsync<NotFoundException>();
        }
    }

    // ---------- PagoService ----------
    public class PagoServiceTests
    {
        private static PagoService Build(PresupuestoRepoStub pRepo, PagoRepoStub pgRepo)
            => new PagoService(pgRepo, pRepo, new UnitOfWorkFactoryStub());

        [Fact]
        public async Task GetAllActiveAsync_mapea()
        {
            var pgRepo = new PagoRepoStub();
            pgRepo.SeedTotalPagado(0);
            var svc = Build(new PresupuestoRepoStub(), pgRepo);
            // Insertamos manualmente para que GetAllActive devuelva algo
            await pgRepo.InsertAsync(new Pago { Id = 1, IdPresupuesto = 1, MontoPagado = 100m, Activo = true });

            var lista = (await svc.GetAllActiveAsync()).ToList();

            lista.Should().HaveCount(1);
            lista[0].MontoPagado.Should().Be(100m);
        }

        [Fact]
        public async Task RegistrarPagoAsync_nulo_lanza_Validation()
        {
            var svc = Build(new PresupuestoRepoStub(), new PagoRepoStub());
            await svc.Invoking(async x => await x.RegistrarPagoAsync(null!))
                .Should().ThrowAsync<ValidationException>();
        }

        [Fact]
        public async Task RegistrarPagoAsync_presupuesto_inexistente_lanza_NotFound()
        {
            var svc = Build(new PresupuestoRepoStub(), new PagoRepoStub());
            await svc.Invoking(async x => await x.RegistrarPagoAsync(new CreatePagoDto { IdPresupuesto = 5, MontoPagado = 10m }))
                .Should().ThrowAsync<NotFoundException>();
        }

        [Fact]
        public async Task RegistrarPagoAsync_monto_supera_saldo_se_acepta_como_saldo_a_favor()
        {
            // ID-012: un pago mayor al saldo pendiente ya NO se rechaza; se registra y queda
            // saldo a favor del cliente (modelado explicitamente en SaldoPresupuestoDto).
            var pRepo = new PresupuestoRepoStub();
            pRepo.Seed(new Presupuesto { Id = 1, MontoTotal = 100m, Activo = true });
            var pgRepo = new PagoRepoStub();
            pgRepo.SeedTotalPagado(0); // saldo = 100
            var svc = Build(pRepo, pgRepo);

            var ok = await svc.RegistrarPagoAsync(new CreatePagoDto { IdPresupuesto = 1, MontoPagado = 150m });

            ok.Should().BeTrue("el pago de mas se acepta (queda a favor del cliente)");
            (await pgRepo.GetAllActiveAsync()).Should().HaveCount(1);
        }

        [Fact]
        public async Task RegistrarPagoAsync_pago_valido_inserta_y_devuelve_true()
        {
            var pRepo = new PresupuestoRepoStub();
            pRepo.Seed(new Presupuesto { Id = 1, MontoTotal = 1000m, Activo = true });
            var pgRepo = new PagoRepoStub();
            pgRepo.SeedTotalPagado(0);
            var svc = Build(pRepo, pgRepo);

            var ok = await svc.RegistrarPagoAsync(new CreatePagoDto { IdPresupuesto = 1, MontoPagado = 100m });

            ok.Should().BeTrue();
            (await pgRepo.GetAllActiveAsync()).Should().HaveCount(1);
        }
    }

    // ---------- AnotacionService ----------
    public class AnotacionServiceTests
    {
        [Fact]
        public async Task GetByClienteIdAsync_id_cero_devuelve_vacio()
        {
            var svc = new AnotacionService(new AnotacionRepoStub(), new ClienteRepoStub());
            var r = await svc.GetByClienteIdAsync(0);
            r.Should().BeEmpty();
        }

        [Fact]
        public async Task GetByClienteIdAsync_mapea_notas()
        {
            var repo = new AnotacionRepoStub();
            repo.Seed(new Anotacion { Id = 1, IdCliente = 4, Texto = "x", Activo = true });
            var svc = new AnotacionService(repo, new ClienteRepoStub());

            var notas = (await svc.GetByClienteIdAsync(4)).ToList();

            notas.Should().HaveCount(1);
            notas[0].Texto.Should().Be("x");
        }

        [Fact]
        public async Task AgregarAnotacionAsync_nulo_lanza_Validation()
        {
            var svc = new AnotacionService(new AnotacionRepoStub(), new ClienteRepoStub());
            await svc.Invoking(async x => await x.AgregarAnotacionAsync(null!))
                .Should().ThrowAsync<ValidationException>();
        }

        [Fact]
        public async Task AgregarAnotacionAsync_cliente_inexistente_lanza_NotFound()
        {
            var svc = new AnotacionService(new AnotacionRepoStub(), new ClienteRepoStub());
            await svc.Invoking(async x => await x.AgregarAnotacionAsync(new CreateAnotacionDto { IdCliente = 9, Texto = "t" }))
                .Should().ThrowAsync<NotFoundException>();
        }

        [Fact]
        public async Task AgregarAnotacionAsync_cliente_existente_inserta()
        {
            var repo = new AnotacionRepoStub();
            var cRepo = new ClienteRepoStub();
            cRepo.Seed(new Cliente { Id = 2, Nombre = "A", Contacto = "c", Dni = "1" });
            var svc = new AnotacionService(repo, cRepo);

            var id = await svc.AgregarAnotacionAsync(new CreateAnotacionDto { IdCliente = 2, Texto = "nota" });

            id.Should().BeGreaterThan(0);
            (await repo.GetByClienteIdAsync(2)).Should().HaveCount(1);
        }
    }
}
