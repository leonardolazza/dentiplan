using System;

namespace BudgetManager.Exceptions
{
    /// <summary>
    /// Excepción base de la aplicación.
    /// </summary>
    public class AppException : Exception
    {
        public AppException() : base() { }

        public AppException(string message) : base(message) { }

        public AppException(string message, Exception innerException) : base(message, innerException) { }
    }
}
