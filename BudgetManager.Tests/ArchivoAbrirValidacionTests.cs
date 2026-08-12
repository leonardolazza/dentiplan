using System.IO;
using BudgetManager;
using FluentAssertions;
using Xunit;

namespace BudgetManager.Tests
{
    /// <summary>
    /// ID-015: antes de Process.Start sobre un PDF, validar que el archivo existe y tiene contenido.
    /// </summary>
    public class ArchivoAbrirValidacionTests
    {
        [Fact]
        public void EsArchivoValidoParaAbrir_archivo_existente_y_con_contenido()
        {
            var path = Path.Combine(Path.GetTempPath(), $"bm_open_{System.Guid.NewGuid():N}.txt");
            try
            {
                File.WriteAllText(path, "contenido");
                MainWindow.EsArchivoValidoParaAbrir(path).Should().BeTrue();
            }
            finally { try { File.Delete(path); } catch { } }
        }

        [Fact]
        public void EsArchivoValidoParaAbrir_archivo_inexistente_o_vacio_o_nulo()
        {
            MainWindow.EsArchivoValidoParaAbrir(default!).Should().BeFalse();
            MainWindow.EsArchivoValidoParaAbrir("").Should().BeFalse();
            MainWindow.EsArchivoValidoParaAbrir("ruta_inexistente_xyz.pdf").Should().BeFalse();

            var path = Path.Combine(Path.GetTempPath(), $"bm_empty_{System.Guid.NewGuid():N}.txt");
            try
            {
                File.WriteAllText(path, "");
                MainWindow.EsArchivoValidoParaAbrir(path).Should().BeFalse("un archivo vacío no debe abrirse");
            }
            finally { try { File.Delete(path); } catch { } }
        }
    }
}
