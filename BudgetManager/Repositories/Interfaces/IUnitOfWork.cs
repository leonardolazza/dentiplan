using System;
using System.Threading.Tasks;
using BudgetManager.Models.Data;

namespace BudgetManager.Repositories.Interfaces
{
    /// <summary>
    /// Unidad de trabajo: posee UN único <see cref="BudgetDbContext"/> sobre el cual varias
    /// escrituras pueden participar de la misma transacción, sin que la capa de servicios
    /// necesite instanciar el contexto.
    /// </summary>
    public interface IUnitOfWork : IAsyncDisposable
    {
        /// <summary>Contexto compartido. Pasar a los métodos de repositorio que lo aceptan.</summary>
        BudgetDbContext Context { get; }

        /// <summary>Abre una transacción sobre el contexto compartido.</summary>
        Task BeginTransactionAsync();

        /// <summary>Confirma la transacción activa.</summary>
        Task CommitAsync();

        /// <summary>Revierte la transacción activa. Seguro de llamar aunque no haya transacción.</summary>
        Task RollbackAsync();
    }

    /// <summary>
    /// Fábrica de unidades de trabajo. Se inyecta en los servicios para que cada operación
    /// de negocio cree su propia unidad de vida corta.
    /// </summary>
    public interface IUnitOfWorkFactory
    {
        IUnitOfWork Create();
    }
}
