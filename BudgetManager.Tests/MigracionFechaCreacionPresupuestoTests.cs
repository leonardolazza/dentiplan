using System;
using System.IO;
using System.Linq;
using BudgetManager.Models.Data;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Xunit;

namespace BudgetManager.Tests
{
    /// <summary>
    /// Regresión y blindaje permanente del error en SQLite al actualizar otra PC con datos:
    /// "SQLite Error 1: 'Cannot add a column with non-constant default'".
    /// En SQLite, ALTER TABLE ADD COLUMN con DEFAULT CURRENT_TIMESTAMP pasa cuando la tabla está
    /// vacía (por eso los tests sobre BD vacía no lo detectaban), pero EXPLOTA cuando la tabla
    /// ya tiene filas (como en la PC del consultorio al actualizar de versión).
    /// </summary>
    public class MigracionFechaCreacionPresupuestoTests
    {
        [Fact]
        public void Migrate_sobre_bd_existente_con_presupuestos_no_falla_con_non_constant_default()
        {
            var dbPath = Path.Combine(Path.GetTempPath(), $"bm_mig_fc_{Guid.NewGuid():N}.db");
            try
            {
                var options = new DbContextOptionsBuilder<BudgetDbContext>()
                    .UseSqlite($"Data Source={dbPath}")
                    .Options;

                // 1) Simular BD existente en la versión previa a AddFechaCreacionPresupuesto.
                using (var ctx = new BudgetDbContext(options))
                {
                    var migrator = ctx.GetService<IMigrator>();
                    migrator.Migrate("20261120055000_AddModalidadPago");
                }

                // 2) Insertar un cliente y un presupuesto existente usando SQL directo
                //    (el esquema actual todavía no tiene la columna fecha_creacion).
                using (var conn = new SqliteConnection($"Data Source={dbPath}"))
                {
                    conn.Open();
                    using var cmd = conn.CreateCommand();
                    cmd.CommandText = @"
                        INSERT INTO Clientes (nombre, contacto, dni, activo)
                        VALUES ('Juan Perez', '11223344', '30111222', 1);
                        INSERT INTO Presupuestos (id_cliente, descripcion, monto_total, mes_aviso, tratamiento, estado, doctor, validez_dias, activo)
                        VALUES (last_insert_rowid(), 'Implante', '150000', 11, 'Implante', 'Presupuestado', 'Dr. Test', 15, 1);
                    ";
                    cmd.ExecuteNonQuery();
                }

                // 3) Actualizar la BD ejecutando Migrate() como hace Program.cs al arrancar el instalador.
                using (var ctx = new BudgetDbContext(options))
                {
                    Action act = () => ctx.Database.Migrate();
                    act.Should().NotThrow("SQLite no permite ALTER TABLE ADD COLUMN con default no constante como CURRENT_TIMESTAMP");
                }

                // 4) Verificar que el presupuesto preexistente se lee bien y tiene fecha_creacion válida.
                using (var ctx = new BudgetDbContext(options))
                {
                    var presupuesto = ctx.Presupuestos.Single();
                    presupuesto.Descripcion.Should().Be("Implante");
                    presupuesto.FechaCreacion.Year.Should().BeGreaterThanOrEqualTo(2020);
                }
            }
            finally
            {
                SqliteConnection.ClearAllPools();
                try { if (File.Exists(dbPath)) File.Delete(dbPath); } catch { /* ignore */ }
            }
        }

        [Fact]
        public void Todas_las_migraciones_pasan_secuencialmente_sobre_bd_con_datos_en_todas_las_tablas()
        {
            var dbPath = Path.Combine(Path.GetTempPath(), $"bm_mig_all_{Guid.NewGuid():N}.db");
            try
            {
                var options = new DbContextOptionsBuilder<BudgetDbContext>()
                    .UseSqlite($"Data Source={dbPath}")
                    .Options;

                using var ctx = new BudgetDbContext(options);
                var migraciones = ctx.Database.GetMigrations().ToList();
                migraciones.Should().NotBeEmpty();

                var migrator = ctx.GetService<IMigrator>();

                // 1) Aplicar la primera migración (InitialCreate)
                migrator.Migrate(migraciones[0]);

                // 2) Sembrar filas reales en las 5 tablas con el esquema inicial
                using (var conn = new SqliteConnection($"Data Source={dbPath}"))
                {
                    conn.Open();
                    using var cmd = conn.CreateCommand();
                    cmd.CommandText = @"
                        INSERT INTO Clientes (nombre, contacto, dni, activo)
                        VALUES ('Maria Gomez', '11445566', '28999888', 1);

                        INSERT INTO Presupuestos (id_cliente, descripcion, monto_total, mes_aviso, tratamiento, estado, doctor, validez_dias, activo)
                        VALUES (1, 'Corona porcelana', '200000', 10, 'Corona', 'Presupuestado', 'Dra. Lopez', 15, 1);

                        INSERT INTO Cuotas (id_presupuesto, concepto, fecha_limite, monto, modalidad, activo)
                        VALUES (1, 'Seña', '2026-10-01', '80000', 'Efectivo', 1);

                        INSERT INTO Pagos (id_presupuesto, monto_pagado, fecha_pago, activo)
                        VALUES (1, '80000', '2026-10-01', 1);

                        INSERT INTO Anotaciones (id_cliente, anotacion, fecha_registro, activo)
                        VALUES (1, 'Paciente derivada', '2026-10-01', 1);
                    ";
                    cmd.ExecuteNonQuery();
                }

                // 3) Aplicar una por una TODAS las migraciones siguientes sobre la BD con datos
                foreach (var mig in migraciones.Skip(1))
                {
                    Action act = () => migrator.Migrate(mig);
                    act.Should().NotThrow($"la migración '{mig}' debe poder aplicarse sobre una BD de cliente con datos existentes");
                }

                // 4) Verificar que todas las entidades se pueden materializar sin error
                ctx.Clientes.Count().Should().Be(1);
                ctx.Presupuestos.Count().Should().Be(1);
                ctx.Cuotas.Count().Should().Be(1);
                ctx.Pagos.Count().Should().Be(1);
                ctx.Anotaciones.Count().Should().Be(1);
            }
            finally
            {
                SqliteConnection.ClearAllPools();
                try { if (File.Exists(dbPath)) File.Delete(dbPath); } catch { /* ignore */ }
            }
        }

        [Fact]
        public void Ninguna_migracion_usa_AddColumn_con_DefaultValueSql_no_constante_prohibido_por_SQLite()
        {
            var tiposMigracion = typeof(BudgetDbContext).Assembly.GetTypes()
                .Where(t => typeof(Migration).IsAssignableFrom(t) && !t.IsAbstract)
                .ToList();

            tiposMigracion.Should().NotBeEmpty();

            var patronesProhibidos = new[]
            {
                "CURRENT_TIMESTAMP",
                "CURRENT_DATE",
                "CURRENT_TIME",
                "DATETIME(",
                "DATE(",
                "TIME(",
                "STRFTIME(",
                "RANDOM("
            };

            foreach (var tipo in tiposMigracion)
            {
                var instancia = (Migration)Activator.CreateInstance(tipo)!;
                var addColumns = instancia.UpOperations.OfType<AddColumnOperation>();

                foreach (var op in addColumns)
                {
                    if (!string.IsNullOrWhiteSpace(op.DefaultValueSql))
                    {
                        var upper = op.DefaultValueSql.ToUpperInvariant();
                        foreach (var patron in patronesProhibidos)
                        {
                            upper.Should().NotContain(patron,
                                $"la migración '{tipo.Name}' agrega la columna '{op.Name}' en '{op.Table}' con DefaultValueSql='{op.DefaultValueSql}', " +
                                "lo cual falla en SQLite ('Cannot add a column with non-constant default') cuando la tabla ya tiene filas en otra PC");
                        }
                    }
                }
            }
        }
    }
}
