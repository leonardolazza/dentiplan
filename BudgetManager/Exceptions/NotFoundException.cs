using System;

namespace BudgetManager.Exceptions
{
    /// <summary>
    /// Excepción lanzada cuando una entidad o recurso no existe.
    /// </summary>
    public class NotFoundException : AppException
    {
        public NotFoundException() : base("El recurso solicitado no fue encontrado.") { }

        public NotFoundException(string message) : base(message) { }

        public NotFoundException(string message, Exception innerException) : base(message, innerException) { }
    }
}
