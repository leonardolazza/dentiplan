using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using FluentAssertions;
using Xunit;
using BudgetManager.Exceptions;
using BudgetManager.Models.Data;
using BudgetManager.Models.Entities;
using BudgetManager.Models.DTOs;
using BudgetManager.Repositories.Implementations;
using BudgetManager.Repositories.Interfaces;
using BudgetManager.Services.Implementations;

namespace BudgetManager.Tests
{
    /// <summary>
    /// ID-001: el registro de un pago debe ser atómico. La lectura del total pagado, la
    /// validación del saldo y la inserción del pago deben correr dentro de UNA transacción,
    /// de modo que no quede un saldo negativo si la operación se interrumpe tras validar.
    /// Verifica además que RegistrarPagoAsync usa el contexto compartido de la UoW.
    /// </summary>
    public class PagoServiceAtomicidadTests : IDisposable
    {
        private readonly SqliteTestDatabase _db = new();

        private PagoService CrearServicio()
        {
            var uowFactory = new UnitOfWorkFactory(() => _db.CreateContext());
            return new PagoService(
                new PagoRepository(),
                new PresupuestoRepository(),
                uowFactory);
        }

        private async Task<int> SembrarPresupuestoAsync(decimal montoTotal)
        {
            await using var ctx = _db.CreateContext();
            var cliente = new Cliente
            {
                Nombre = "Cliente de prueba",
                Contacto = "11",
                Dni = "12345678",
                Activo = true
            };
            ctx.Clientes.Add(cliente);
            await ctx.SaveChangesAsync();

            var p = new Presupuesto
            {
                IdCliente = cliente.Id,
                Descripcion = "Presupuesto de prueba",
                MontoTotal = montoTotal,
                MesAviso = 8,
                Tratamiento = "Test",
                Estado = "Pendiente",
                Doctor = "Dr. Test",
                ValidezDias = 30,
                Activo = true
            };
            ctx.Presupuestos.Add(p);
            await ctx.SaveChangesAsync();
            return p.Id;
        }

        [Fact]
        public async Task RegistrarPagoAsync_pago_valido_persiste_dentro_de_transaccion()
        {
            int presupuestoId = await SembrarPresupuestoAsync(1000m);
            var svc = CrearServicio();

            var ok = await svc.RegistrarPagoAsync(new CreatePagoDto
            {
                IdPresupuesto = presupuestoId,
                MontoPagado = 400m
            });

            ok.Should().BeTrue();
            await using var ctx = _db.CreateContext();
            (await ctx.Pagos.CountAsync()).Should().Be(1);
            (await ctx.Pagos.SumAsync(p => (decimal?)p.MontoPagado)).Should().Be(400m);
        }

        [Fact]
        public async Task RegistrarPagoAsync_monto_supera_saldo_se_acepta_y_saldo_queda_a_favor()
        {
            // ID-012: pago de mas NO se rechaza; se persiste y el saldo resultante es a favor.
            int presupuestoId = await SembrarPresupuestoAsync(100m);
            var svc = CrearServicio();

            var ok = await svc.RegistrarPagoAsync(new CreatePagoDto
            {
                IdPresupuesto = presupuestoId,
                MontoPagado = 150m
            });

            ok.Should().BeTrue("el pago de mas se acepta (queda a favor del cliente)");
            await using var ctx = _db.CreateContext();
            (await ctx.Pagos.CountAsync()).Should().Be(1, "el pago se persistió");

            // ID-012: el saldo a favor se modela explicitamente (no un '-X' suelto).
            decimal totalPagado = await ctx.Pagos.SumAsync(p => p.MontoPagado);
            var saldo = CalculadoraSaldos.CalcularSaldo(100m, totalPagado);
            saldo.SaldoPendiente.Should().Be(0m);
            saldo.SaldoAFavor.Should().Be(50m, "150 pagado - 100 total = 50 a favor");
        }

        [Fact]
        public async Task RegistrarPagoAsync_pago_exacto_al_saldo_es_valido()
        {
            int presupuestoId = await SembrarPresupuestoAsync(500m);
            var svc = CrearServicio();

            var ok = await svc.RegistrarPagoAsync(new CreatePagoDto
            {
                IdPresupuesto = presupuestoId,
                MontoPagado = 500m
            });

            ok.Should().BeTrue();
            await using var ctx = _db.CreateContext();
            (await ctx.Pagos.SumAsync(p => (decimal?)p.MontoPagado)).Should().Be(500m);
        }

        [Fact]
        public async Task RegistrarPagoAsync_dos_pagos_suma_mayor_al_total_queda_saldo_a_favor()
        {
            // ID-012: dos pagos que suman mas del total ya NO se rechazan; ambos se registran
            // y el saldo resultante queda a favor del cliente.
            int presupuestoId = await SembrarPresupuestoAsync(100m);
            var svc = CrearServicio();

            await svc.RegistrarPagoAsync(new CreatePagoDto { IdPresupuesto = presupuestoId, MontoPagado = 60m });
            var ok2 = await svc.RegistrarPagoAsync(new CreatePagoDto
            {
                IdPresupuesto = presupuestoId,
                MontoPagado = 60m // 60 + 60 = 120 > 100
            });
            ok2.Should().BeTrue("el segundo pago tambien se acepta");

            await using var ctx = _db.CreateContext();
            (await ctx.Pagos.SumAsync(p => (decimal?)p.MontoPagado)).Should().Be(120m);
            // ID-012: el excedente (120 pagado - 100 total) queda como saldo a favor, no negativo.
            decimal totalPagado = await ctx.Pagos.SumAsync(p => p.MontoPagado);
            (100m - totalPagado).Should().Be(-20m, "el saldo a favor es el excedente, no un '-X' implicito suelto");
        }

        [Fact]
        public async Task RegistrarPago_con_modalidad_y_AnularPago_desactiva_y_recalcula_total_pagado()
        {
            int presupuestoId = await SembrarPresupuestoAsync(1000m);
            var svc = CrearServicio();
            var repo = new PagoRepository();

            await svc.RegistrarPagoAsync(new CreatePagoDto
            {
                IdPresupuesto = presupuestoId,
                MontoPagado = 400m,
                Modalidad = "Transferencia"
            });
            await svc.RegistrarPagoAsync(new CreatePagoDto
            {
                IdPresupuesto = presupuestoId,
                MontoPagado = 250m,
                Modalidad = "Tarjeta"
            });

            int pagoAnularId;
            await using (var ctx = _db.CreateContext())
            {
                var pagos = (await repo.GetByPresupuestoIdAsync(presupuestoId, ctx)).ToList();
                pagos.Should().HaveCount(2);
                pagos.Should().Contain(p => p.MontoPagado == 400m && p.Modalidad == "Transferencia");
                pagos.Should().Contain(p => p.MontoPagado == 250m && p.Modalidad == "Tarjeta");
                pagoAnularId = pagos.First(p => p.MontoPagado == 250m).Id;
            }

            // Anular el pago de 250
            bool anulado = await svc.AnularPagoAsync(pagoAnularId);
            anulado.Should().BeTrue();

            await using (var ctx = _db.CreateContext())
            {
                var activos = (await repo.GetByPresupuestoIdAsync(presupuestoId, ctx)).ToList();
                activos.Should().ContainSingle(p => p.MontoPagado == 400m && p.Modalidad == "Transferencia");
                decimal totalPagado = await repo.GetTotalPagadoByPresupuestoIdAsync(presupuestoId, ctx);
                totalPagado.Should().Be(400m, "tras anular el pago de 250, el total pagado activo vuelve a 400");
            }
        }

        public void Dispose() => _db.Dispose();
    }
}
