using System;
using System.IO;
using BudgetManager;
using FluentAssertions;
using Xunit;

namespace BudgetManager.Tests
{
    /// <summary>
    /// ID-006: regresion de permisos/carpetas de la DB. La ruta que se muestra al usuario en
    /// caso de fallo debe ser real (no vacia) y EnsureDirectories debe crear la carpeta de la
    /// DB cuando el perfil del usuario tiene permiso (caso feliz en la PC del cliente).
    /// </summary>
    public class AppPathsDbTests
    {
        [Fact]
        public void DatabasePath_no_es_vacia_y_apunta_a_BudgetManager_db()
        {
            AppPaths.DatabasePath.Should().NotBeNullOrWhiteSpace("el MensajeBox de fallo muestra esta ruta");
            AppPaths.DatabasePath.Should().EndWith("BudgetManager.db");
            // Debe estar dentro del perfil del usuario (%LocalAppData%/DentiPlan).
            AppPaths.DatabasePath.Should().StartWith(
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DentiPlan"));
        }

        [Fact]
        public void EnsureDirectories_crea_carpeta_de_base_de_datos()
        {
            // Caso feliz: el perfil del usuario es escribible (siempre lo es en el cliente).
            AppPaths.EnsureDirectories();
            Directory.Exists(AppPaths.DatabaseDir).Should().BeTrue("la carpeta de la DB debe existir tras EnsureDirectories");
            Directory.Exists(AppPaths.LogsDir).Should().BeTrue();
        }
    }
}
