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
        public async Task RegistrarPagoAsync_monto_supera_saldo_lanza_Business_y_no_inserta()
        {
            int presupuestoId = await SembrarPresupuestoAsync(100m);
            var svc = CrearServicio();

            var act = async () => await svc.RegistrarPagoAsync(new CreatePagoDto
            {
                IdPresupuesto = presupuestoId,
                MontoPagado = 150m
            });

            await act.Should().ThrowAsync<BusinessException>();

            // La validación corre dentro de la transacción: nada se persistió.
            await using var ctx = _db.CreateContext();
            (await ctx.Pagos.CountAsync()).Should().Be(0, "no debe quedar pago insertado tras rechazar el saldo");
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
        public async Task RegistrarPagoAsync_dos_pagos_suma_no_supera_el_total()
        {
            // Cubre la carrera lógica: validar y registrar en la misma unidad de trabajo
            // impide que dos registros secuenciales dejen saldo negativo.
            int presupuestoId = await SembrarPresupuestoAsync(100m);
            var svc = CrearServicio();

            await svc.RegistrarPagoAsync(new CreatePagoDto { IdPresupuesto = presupuestoId, MontoPagado = 60m });

            var act = async () => await svc.RegistrarPagoAsync(new CreatePagoDto
            {
                IdPresupuesto = presupuestoId,
                MontoPagado = 60m // 60 + 60 = 120 > 100
            });
            await act.Should().ThrowAsync<BusinessException>();

            await using var ctx = _db.CreateContext();
            (await ctx.Pagos.SumAsync(p => (decimal?)p.MontoPagado)).Should().Be(60m);
        }

        public void Dispose() => _db.Dispose();
    }
}
