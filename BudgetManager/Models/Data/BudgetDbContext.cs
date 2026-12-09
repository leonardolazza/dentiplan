using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using BudgetManager.Models.Entities;

namespace BudgetManager.Models.Data
{
    public class BudgetDbContext : DbContext
    {
        public BudgetDbContext()
        {
        }

        public BudgetDbContext(DbContextOptions<BudgetDbContext> options)
            : base(options)
        {
        }

        public DbSet<Cliente> Clientes { get; set; } = null!;
        public DbSet<Presupuesto> Presupuestos { get; set; } = null!;
        public DbSet<Cuota> Cuotas { get; set; } = null!;
        public DbSet<Pago> Pagos { get; set; } = null!;
        public DbSet<Anotacion> Anotaciones { get; set; } = null!;

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            if (!optionsBuilder.IsConfigured)
            {
                // SQLite embebida: la BD vive en el perfil del usuario (AppPaths.DatabasePath).
                // Asegurar que el directorio exista (SQLite no lo crea automáticamente).
                AppPaths.EnsureDirectories();
                // ID-027: habilita foreign_keys en cada conexion (SQLite las desactiva por defecto).
                optionsBuilder
                    .UseSqlite(DatabaseConfig.ConnectionString)
                    .AddInterceptors(new SqliteForeignKeysInterceptor());
            }
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Filtros globales de borrado lógico
            modelBuilder.Entity<Cliente>().HasQueryFilter(e => e.Activo);
            modelBuilder.Entity<Presupuesto>().HasQueryFilter(e => e.Activo);
            modelBuilder.Entity<Cuota>().HasQueryFilter(e => e.Activo);
            modelBuilder.Entity<Pago>().HasQueryFilter(e => e.Activo);
            modelBuilder.Entity<Anotacion>().HasQueryFilter(e => e.Activo);

            // Mapeo Tabla Clientes
            modelBuilder.Entity<Cliente>(entity =>
            {
                entity.ToTable("Clientes");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Id).HasColumnName("id");
                entity.Property(e => e.Nombre).HasColumnName("nombre").HasMaxLength(150).IsRequired();
                entity.Property(e => e.Contacto).HasColumnName("contacto").HasMaxLength(100).IsRequired();
                entity.Property(e => e.Dni).HasColumnName("dni").HasMaxLength(20);
                entity.Property(e => e.Activo).HasColumnName("activo").HasDefaultValue(true);
            });

            // Mapeo Tabla Presupuestos
            modelBuilder.Entity<Presupuesto>(entity =>
            {
                entity.ToTable("Presupuestos");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Id).HasColumnName("id");
                entity.Property(e => e.IdCliente).HasColumnName("id_cliente");
                entity.Property(e => e.Descripcion).HasColumnName("descripcion").IsRequired();
                entity.Property(e => e.MontoTotal).HasColumnName("monto_total").IsRequired();
                entity.Property(e => e.MesAviso).HasColumnName("mes_aviso").IsRequired();
                entity.Property(e => e.Tratamiento).HasColumnName("tratamiento").HasMaxLength(150);
                entity.Property(e => e.Estado).HasColumnName("estado").HasMaxLength(50);
                entity.Property(e => e.Doctor).HasColumnName("doctor").HasMaxLength(100);
                entity.Property(e => e.ValidezDias).HasColumnName("validez_dias").HasDefaultValue(15);
                entity.Property(e => e.FechaCreacion).HasColumnName("fecha_creacion");
                entity.Property(e => e.Activo).HasColumnName("activo").HasDefaultValue(true);

                // ID-008: índice para el reporte de alertas del mes (filtra por mes_aviso).
                entity.HasIndex(e => e.MesAviso).HasDatabaseName("IX_Presupuestos_mes_aviso");

                entity.HasOne(d => d.Cliente)
                      .WithMany(p => p.Presupuestos)
                      .HasForeignKey(d => d.IdCliente)
                      .OnDelete(DeleteBehavior.Restrict);
            });

            // Mapeo Tabla Cuotas
            modelBuilder.Entity<Cuota>(entity =>
            {
                entity.ToTable("Cuotas");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Id).HasColumnName("id");
                entity.Property(e => e.IdPresupuesto).HasColumnName("id_presupuesto");
                entity.Property(e => e.Concepto).HasColumnName("concepto").HasMaxLength(100).IsRequired();
                entity.Property(e => e.FechaLimite).HasColumnName("fecha_limite").HasColumnType("datetime");
                entity.Property(e => e.Monto).HasColumnName("monto").IsRequired();
                entity.Property(e => e.Modalidad).HasColumnName("modalidad").HasMaxLength(50).IsRequired();
                entity.Property(e => e.Activo).HasColumnName("activo").HasDefaultValue(true);

                entity.HasOne(d => d.Presupuesto)
                      .WithMany(p => p.Cuotas)
                      .HasForeignKey(d => d.IdPresupuesto)
                      .OnDelete(DeleteBehavior.Restrict);
            });

            // Mapeo Tabla Pagos
            modelBuilder.Entity<Pago>(entity =>
            {
                entity.ToTable("Pagos");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Id).HasColumnName("id");
                entity.Property(e => e.IdPresupuesto).HasColumnName("id_presupuesto");
                entity.Property(e => e.MontoPagado).HasColumnName("monto_pagado").IsRequired();
                entity.Property(e => e.FechaPago).HasColumnName("fecha_pago").IsRequired();
                entity.Property(e => e.Modalidad).HasColumnName("modalidad").HasMaxLength(50).HasDefaultValue("Efectivo").IsRequired();
                entity.Property(e => e.Activo).HasColumnName("activo").HasDefaultValue(true);

                // ID-008: índice para el reporte mensual de ingresos (filtra por rango de fecha_pago).
                entity.HasIndex(e => e.FechaPago).HasDatabaseName("IX_Pagos_fecha_pago");

                entity.HasOne(d => d.Presupuesto)
                      .WithMany(p => p.Pagos)
                      .HasForeignKey(d => d.IdPresupuesto)
                      .OnDelete(DeleteBehavior.Restrict);
            });

            // Mapeo Tabla Anotaciones
            modelBuilder.Entity<Anotacion>(entity =>
            {
                entity.ToTable("Anotaciones");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Id).HasColumnName("id");
                entity.Property(e => e.IdCliente).HasColumnName("id_cliente");
                entity.Property(e => e.Texto).HasColumnName("anotacion").IsRequired();
                entity.Property(e => e.FechaRegistro).HasColumnName("fecha_registro").IsRequired();
                entity.Property(e => e.Activo).HasColumnName("activo").HasDefaultValue(true);
                entity.Property(e => e.Tipo).HasColumnName("tipo").HasMaxLength(30).IsRequired();
                entity.Property(e => e.EsAlerta).HasColumnName("es_alerta");
                entity.Property(e => e.FechaModificacion).HasColumnName("fecha_modificacion");

                entity.HasOne(d => d.Cliente)
                      .WithMany(p => p.Anotaciones)
                      .HasForeignKey(d => d.IdCliente)
                      .OnDelete(DeleteBehavior.Restrict);
            });
        }

        public override int SaveChanges()
        {
            ApplySoftDeleteCascade();
            return base.SaveChanges();
        }

        public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            ApplySoftDeleteCascade();
            return base.SaveChangesAsync(cancellationToken);
        }

        private void ApplySoftDeleteCascade()
        {
            var deletedEntries = ChangeTracker.Entries()
                .Where(e => e.State == EntityState.Deleted)
                .ToList();

            foreach (var entry in deletedEntries)
            {
                entry.State = EntityState.Modified;
                entry.CurrentValues["Activo"] = false;

                if (entry.Entity is Cliente cliente)
                {
                    SoftDeleteClienteChildren(cliente.Id);
                }
                else if (entry.Entity is Presupuesto presupuesto)
                {
                    SoftDeletePresupuestoChildren(presupuesto.Id);
                }
            }

            var modifiedEntries = ChangeTracker.Entries()
                .Where(e => e.State == EntityState.Modified && e.Properties.Any(p => p.Metadata.Name == "Activo" && p.IsModified && !(bool)p.CurrentValue!))
                .ToList();

            foreach (var entry in modifiedEntries)
            {
                if (entry.Entity is Cliente cliente)
                {
                    SoftDeleteClienteChildren(cliente.Id);
                }
                else if (entry.Entity is Presupuesto presupuesto)
                {
                    SoftDeletePresupuestoChildren(presupuesto.Id);
                }
            }
        }

        private void SoftDeleteClienteChildren(int clienteId)
        {
            if (clienteId <= 0) return;

            // ID-009: sin materializar entidades. ExecuteUpdate aplica el UPDATE directo en la BD
            // solo a las filas Activas (las ya inactivas quedan intactas).
            // 1) Presupuestos activos del cliente -> inactivos.
            var presupuestosActivosIds = Presupuestos
                .Where(p => p.IdCliente == clienteId && p.Activo)
                .Select(p => p.Id)
                .ToList();

            Presupuestos.Where(p => p.IdCliente == clienteId && p.Activo)
                .ExecuteUpdate(p => p.SetProperty(x => x.Activo, false));

            // 2) Cuotas y Pagos de esos presupuestos activos -> inactivos.
            if (presupuestosActivosIds.Count > 0)
            {
                Cuotas.Where(c => presupuestosActivosIds.Contains(c.IdPresupuesto) && c.Activo)
                    .ExecuteUpdate(c => c.SetProperty(x => x.Activo, false));
                Pagos.Where(p => presupuestosActivosIds.Contains(p.IdPresupuesto) && p.Activo)
                    .ExecuteUpdate(p => p.SetProperty(x => x.Activo, false));
            }

            // 3) Anotaciones activas del cliente -> inactivas.
            Anotaciones.Where(a => a.IdCliente == clienteId && a.Activo)
                .ExecuteUpdate(a => a.SetProperty(x => x.Activo, false));
        }

        private void SoftDeletePresupuestoChildren(int presupuestoId)
        {
            if (presupuestoId <= 0) return;

            Cuotas.Where(c => c.IdPresupuesto == presupuestoId && c.Activo)
                .ExecuteUpdate(c => c.SetProperty(x => x.Activo, false));
            Pagos.Where(p => p.IdPresupuesto == presupuestoId && p.Activo)
                .ExecuteUpdate(p => p.SetProperty(x => x.Activo, false));
        }
    }
}
