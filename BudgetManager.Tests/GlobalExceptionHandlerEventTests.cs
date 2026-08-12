using System;
using System.Reflection;
using BudgetManager.Exceptions;
using BudgetManager.GlobalExceptionHandler;
using FluentAssertions;
using Xunit;

namespace BudgetManager.Tests
{
    /// <summary>
    /// ID-002: el GlobalExceptionHandler debe diferenciar una AppException (dominio, ya informada
    /// con mensaje amigable) de un bug inesperado. Para estos últimos debe disparar el evento
    /// UnexpectedError para que la capa de presentación revierta el estado "a medias"; para las
    /// AppException NO debe dispararlo (ya fueron manejadas por el controlador).
    /// </summary>
    public class GlobalExceptionHandlerEventTests
    {
        private static void Manejar(Exception ex, string origen)
        {
            var method = typeof(GlobalExceptionHandler.GlobalExceptionHandler)
                .GetMethod("ManejarExcepcionGlobal", BindingFlags.NonPublic | BindingFlags.Static);
            method!.Invoke(null, new object[] { ex, origen });
        }

        [Fact]
        public void Bug_inesperado_dispara_UnexpectedError()
        {
            Exception? capturada = null;
            void Handler(Exception ex) => capturada = ex;
            GlobalExceptionHandler.GlobalExceptionHandler.UnexpectedError += Handler;
            try
            {
                Manejar(new InvalidOperationException("bug de verdad"), "TestOrigen");
                capturada.Should().NotBeNull("un bug inesperado debe disparar UnexpectedError");
                capturada!.Message.Should().Be("bug de verdad");
            }
            finally
            {
                GlobalExceptionHandler.GlobalExceptionHandler.UnexpectedError -= Handler;
            }
        }

        [Fact]
        public void AppException_no_dispara_UnexpectedError()
        {
            Exception? capturada = null;
            void Handler(Exception ex) => capturada = ex;
            GlobalExceptionHandler.GlobalExceptionHandler.UnexpectedError += Handler;
            try
            {
                // BusinessException es AppException: dominio, ya informada. No debe disparar rollback.
                Manejar(new BusinessException("saldo insuficiente"), "TestOrigen");
                capturada.Should().BeNull("una AppException no debe disparar UnexpectedError");
            }
            finally
            {
                GlobalExceptionHandler.GlobalExceptionHandler.UnexpectedError -= Handler;
            }
        }
    }
}
