using System;

namespace BudgetManager.Exceptions
{
    /// <summary>
    /// Excepción lanzada cuando ocurre un fallo en el acceso a datos o base de datos.
    /// </summary>
    public class RepositoryException : AppException
    {
        public RepositoryException() : base("Ocurrió un error en la capa de acceso a datos.") { }

        public RepositoryException(string message) : base(message) { }

        public RepositoryException(string message, Exception innerException) : base(message, innerException) { }
    }
}
