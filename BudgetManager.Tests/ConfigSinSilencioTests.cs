using System;
using FluentAssertions;
using BudgetManager.Models.Data;
using Xunit;

namespace BudgetManager.Tests
{
    /// <summary>
    /// ID-006: los bloques catch de IO/config no deben tragar el error en silencio.
    /// Se verifica que la lectura de configuración no lanza y cae al fallback cuando no
    /// hay appsettings.json, y que EnsureDirectories no lanza (el error queda en el log).
    /// </summary>
    [Collection("ErrorLogCompartido")]
    public class ConfigSinSilencioTests
    {
        [Fact]
        public void ConnectionString_sin_appsettings_usa_fallback_y_no_lanza()
        {
            // En el runner de test no existe appsettings.json en el directorio base -> fallback.
            var cs = DatabaseConfig.ConnectionString;
            cs.Should().NotBeNullOrWhiteSpace("debe usar la ruta de respaldo en %LocalAppData%");
            cs.Should().StartWith("Data Source=");
            cs.Should().Contain("BudgetManager.db", "el fallback apunta a la DB en el perfil del usuario");
        }

        [Fact]
        public void EnsureDirectories_no_lanza()
        {
            // No debe propagar excepción aunque alguna carpeta no se pueda crear.
            Action act = () => AppPaths.EnsureDirectories();
            act.Should().NotThrow();
        }
    }
}
