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
                optionsBuilder.UseSqlite(DatabaseConfig.ConnectionString);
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

            var presupuestos = Presupuestos.Where(p => p.IdCliente == clienteId).ToList();
            foreach (var pres in presupuestos)
            {
                pres.Activo = false;
                SoftDeletePresupuestoChildren(pres.Id);
            }

            var anotaciones = Anotaciones.Where(a => a.IdCliente == clienteId).ToList();
            foreach (var note in anotaciones)
            {
                note.Activo = false;
            }
        }

        private void SoftDeletePresupuestoChildren(int presupuestoId)
        {
            if (presupuestoId <= 0) return;

            var cuotas = Cuotas.Where(c => c.IdPresupuesto == presupuestoId).ToList();
            foreach (var cuota in cuotas)
            {
                cuota.Activo = false;
            }

            var pagos = Pagos.Where(p => p.IdPresupuesto == presupuestoId).ToList();
            foreach (var pago in pagos)
            {
                pago.Activo = false;
            }
        }
    }
}
