using System;
using System.Collections.Generic;

namespace BudgetManager.Exceptions
{
    /// <summary>
    /// Excepción lanzada cuando fallan las validaciones de entrada o DTOs.
    /// </summary>
    public class ValidationException : AppException
    {
        public List<string> Errors { get; } = new List<string>();

        public ValidationException() : base("Ocurrieron errores de validación.") { }

        public ValidationException(string message) : base(message) { }

        public ValidationException(string message, List<string> errors) : base(message)
        {
            Errors = errors ?? new List<string>();
        }

        public ValidationException(string message, Exception innerException) : base(message, innerException) { }
    }
}
