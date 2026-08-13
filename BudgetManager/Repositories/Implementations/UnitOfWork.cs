using System;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using BudgetManager.Exceptions;
using BudgetManager.Models.Data;
using BudgetManager.Repositories.Interfaces;

namespace BudgetManager.Repositories.Implementations
{
    /// <summary>
    /// Implementación de <see cref="IUnitOfWork"/>. Es dueña del ciclo de vida del
    /// <see cref="BudgetDbContext"/> y de la transacción asociada.
    /// </summary>
    public sealed class UnitOfWork : IUnitOfWork
    {
        private readonly BudgetDbContext _context;
        private IDbContextTransaction? _transaction;
        private bool _disposed;

        /// <summary>Crea una unidad de trabajo con la configuración por defecto (SQLite embebida).</summary>
        public UnitOfWork() : this(new BudgetDbContext())
        {
        }

        /// <summary>Crea una unidad de trabajo sobre un contexto ya construido (usado en tests).</summary>
        public UnitOfWork(BudgetDbContext context)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
        }

        public BudgetDbContext Context
        {
            get
            {
                ObjectDisposedException.ThrowIf(_disposed, nameof(UnitOfWork));
                return _context;
            }
        }

        public async Task BeginTransactionAsync()
        {
            ObjectDisposedException.ThrowIf(_disposed, nameof(UnitOfWork));

            if (_transaction != null)
                throw new BusinessException("Ya existe una transacción activa en esta unidad de trabajo.");

            // Los proveedores en memoria no soportan transacciones reales: se opera sin ellas.
            if (!_context.Database.IsRelational())
                return;

            try
            {
                _transaction = await _context.Database.BeginTransactionAsync();
            }
            catch (Exception ex)
            {
                throw new RepositoryException("No se pudo iniciar la transacción de base de datos.", ex);
            }
        }

        public async Task CommitAsync()
        {
            ObjectDisposedException.ThrowIf(_disposed, nameof(UnitOfWork));

            if (_transaction == null)
                return; // sin transacción activa (proveedor no relacional o ya confirmada)

            try
            {
                await _transaction.CommitAsync();
            }
            catch (Exception ex) when (ex is not AppException)
            {
                throw new RepositoryException("Error al confirmar la transacción.", ex);
            }
            finally
            {
                await DisposeTransactionAsync();
            }
        }

        public async Task RollbackAsync()
        {
            if (_transaction == null)
                return; // idempotente: seguro de llamar desde un catch

            try
            {
                await _transaction.RollbackAsync();
            }
            catch
            {
                // Nunca enmascarar la excepción original que provocó el rollback.
            }
            finally
            {
                await DisposeTransactionAsync();
            }
        }

        private async Task DisposeTransactionAsync()
        {
            if (_transaction != null)
            {
                await _transaction.DisposeAsync();
                _transaction = null;
            }
        }

        public async ValueTask DisposeAsync()
        {
            if (_disposed) return;
            _disposed = true;

            // Si se sale del scope con una transacción abierta, revertir por seguridad.
            await RollbackAsync();
            await _context.DisposeAsync();
        }
    }

    /// <summary>Fábrica por defecto: cada llamada produce una unidad de trabajo de vida corta.</summary>
    public sealed class UnitOfWorkFactory : IUnitOfWorkFactory
    {
        private readonly Func<BudgetDbContext>? _contextFactory;

        /// <summary>Fábrica de producción: usa la configuración por defecto del contexto.</summary>
        public UnitOfWorkFactory()
        {
        }

        /// <summary>Fábrica parametrizable: permite inyectar contextos de prueba.</summary>
        public UnitOfWorkFactory(Func<BudgetDbContext> contextFactory)
        {
            _contextFactory = contextFactory ?? throw new ArgumentNullException(nameof(contextFactory));
        }

        public IUnitOfWork Create() =>
            _contextFactory == null ? new UnitOfWork() : new UnitOfWork(_contextFactory());
    }
}
