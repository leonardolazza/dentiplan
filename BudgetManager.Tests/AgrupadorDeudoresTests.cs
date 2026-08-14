using System;
using System.Collections.Generic;
using System.Linq;
using BudgetManager.Models.DTOs;
using BudgetManager.Services;
using FluentAssertions;
using Xunit;

namespace BudgetManager.Tests
{
    /// <summary>
    /// Tests de la lógica pura de agrupación de deudores por mes (opción 1 del pedido de Leo).
    /// No depende de BD ni de WPF.
    /// </summary>
    public class AgrupadorDeudoresTests
    {
        private static PresupuestoDetalleDto Deudor(int id, int mes, decimal total, decimal pagado)
            => new PresupuestoDetalleDto
            {
                Id = id,
                Cliente = $"Cliente {id}",
                MesAviso = mes,
                MontoTotal = total,
                TotalPagado = pagado
            };

        [Fact]
        public void AgruparPorMes_lista_vacia_devuelve_cero_grupos()
        {
            var grupos = AgrupadorDeudores.AgruparPorMes(new List<PresupuestoDetalleDto>(), mesActual: 8);
            grupos.Should().BeEmpty();
        }

        [Fact]
        public void AgruparPorMes_null_no_lanza_y_devuelve_vacio()
        {
            var grupos = AgrupadorDeudores.AgruparPorMes(null, mesActual: 8);
            grupos.Should().BeEmpty();
        }

        [Fact]
        public void AgruparPorMes_excluye_sin_saldo_pendiente()
        {
            var lista = new List<PresupuestoDetalleDto>
            {
                Deudor(1, 3, 1000m, 600m),    // debe 400 -> deudor
                Deudor(2, 3, 1000m, 1500m),   // pago de más (saldo negativo) -> NO deudor
                Deudor(3, 3, 500m, 500m),     // saldo 0 -> NO deudor
            };

            var grupos = AgrupadorDeudores.AgruparPorMes(lista, mesActual: 8);

            grupos.Should().HaveCount(1);
            grupos[0].Deudores.Should().HaveCount(1);
            grupos[0].Deudores[0].Id.Should().Be(1);
        }

        [Fact]
        public void AgruparPorMes_agrupa_por_mes_y_ordena_mes_actual_primero()
        {
            var lista = new List<PresupuestoDetalleDto>
            {
                Deudor(1, 1, 1000m, 100m),   // Enero
                Deudor(2, 5, 1000m, 200m),   // Mayo
                Deudor(3, 12, 1000m, 300m),  // Diciembre
            };

            // mes actual = 5 (Mayo) -> debe ir primero
            var grupos = AgrupadorDeudores.AgruparPorMes(lista, mesActual: 5).ToList();

            grupos.Should().HaveCount(3);
            grupos[0].Mes.Should().Be(5, "el mes actual va primero");
            grupos[0].EsMesActual.Should().BeTrue();
            // los demás en orden cronológico
            grupos[1].Mes.Should().Be(1);
            grupos[2].Mes.Should().Be(12);
        }

        [Fact]
        public void AgruparPorMes_calcula_total_pendiente_y_nombre_mes()
        {
            var lista = new List<PresupuestoDetalleDto>
            {
                Deudor(1, 3, 1000m, 600m),   // debe 400
                Deudor(2, 3, 1000m, 300m),   // debe 700
            };

            var grupos = AgrupadorDeudores.AgruparPorMes(lista, mesActual: 8);

            grupos.Should().HaveCount(1);
            var g = grupos[0];
            g.Mes.Should().Be(3);
            g.MesNombre.Should().Be("marzo");
            g.TotalPendiente.Should().Be(1100m);
            g.Resumen.Should().Contain("marzo");
            g.Resumen.Should().Contain("2 deudor(es)");
            g.Resumen.Should().Contain("1.100,00"); // formato es-ES
        }

        [Fact]
        public void AgruparPorMes_mesAviso_fuera_de_rango_se_normaliza_a_mes_actual()
        {
            var lista = new List<PresupuestoDetalleDto>
            {
                Deudor(1, 0, 1000m, 100m),    // MesAviso = 0 (inválido) -> mes actual
                Deudor(2, 99, 1000m, 100m),   // MesAviso = 99 (inválido) -> mes actual
            };

            var grupos = AgrupadorDeudores.AgruparPorMes(lista, mesActual: 8).ToList();

            grupos.Should().HaveCount(1);
            grupos[0].Mes.Should().Be(8, "los meses inválidos se normalizan al mes actual");
            grupos[0].EsMesActual.Should().BeTrue();
        }

        [Fact]
        public void AgruparPorMes_dentro_de_cada_mes_ordena_por_saldo_descendente()
        {
            var lista = new List<PresupuestoDetalleDto>
            {
                Deudor(1, 3, 1000m, 900m),   // debe 100
                Deudor(2, 3, 1000m, 100m),   // debe 900
                Deudor(3, 3, 1000m, 500m),   // debe 500
            };

            var grupos = AgrupadorDeudores.AgruparPorMes(lista, mesActual: 8);
            var ids = grupos[0].Deudores.Select(d => d.Id).ToList();

            ids.Should().ContainInOrder(2, 3, 1); // orden por saldo pendiente descendente
        }
    }
}
