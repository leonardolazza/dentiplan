using System;

namespace BudgetManager.Exceptions
{
    /// <summary>
    /// Excepción lanzada cuando se violan reglas de negocio.
    /// </summary>
    public class BusinessException : AppException
    {
        public BusinessException() : base("Se violó una regla de negocio de la aplicación.") { }

        public BusinessException(string message) : base(message) { }

        public BusinessException(string message, Exception innerException) : base(message, innerException) { }
    }
}
