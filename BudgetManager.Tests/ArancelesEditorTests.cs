using System;
using System.IO;
using System.Linq;
using BudgetManager.Models.Catalogos;
using FluentAssertions;
using Xunit;

namespace BudgetManager.Tests
{
    /// <summary>
    /// Cubre la edicion de precios de aranceles: overrides persistidos en aranceles.json
    /// y resolucion via ArancelVigente. Usa un path temporal para no tocar el archivo de produccion.
    /// </summary>
    public class ArancelesEditorTests : IDisposable
    {
        private readonly string _tempPath;

        public ArancelesEditorTests()
        {
            _tempPath = Path.Combine(Path.GetTempPath(), $"aranceles_test_{Guid.NewGuid():N}.json");
            // arranca limpio para aislar del estado global de Overrides
            CatalogoTratamientos.CargarOverrides(_tempPath);
        }

        public void Dispose()
        {
            if (File.Exists(_tempPath)) File.Delete(_tempPath);
            CatalogoTratamientos.Overrides.Clear();
        }

        [Fact]
        public void ArancelVigente_sin_override_usa_base()
        {
            var t = CatalogoTratamientos.PorCodigo("01.01");
            t.Should().NotBeNull();
            t!.ArancelVigente.Should().Be(t.Arancel);
        }

        [Fact]
        public void ArancelVigente_con_override_devuelve_precio_editado()
        {
            CatalogoTratamientos.Overrides["01.01"] = 12345m;
            var t = CatalogoTratamientos.PorCodigo("01.01");
            t!.ArancelVigente.Should().Be(12345m);
        }

        [Fact]
        public void CargarOverrides_lee_json_temporal()
        {
            File.WriteAllText(_tempPath, "{\"01.01\":999,\"04.03.01\":111}");

            CatalogoTratamientos.CargarOverrides(_tempPath);

            CatalogoTratamientos.Overrides.Should().ContainKey("01.01")
                .WhoseValue.Should().Be(999m);
            CatalogoTratamientos.Overrides.Should().ContainKey("04.03.01")
                .WhoseValue.Should().Be(111m);
        }

        [Fact]
        public void CargarOverrides_archivo_inexistente_deja_vacio()
        {
            var inexistente = Path.Combine(Path.GetTempPath(), $"no_existe_{Guid.NewGuid():N}.json");
            CatalogoTratamientos.CargarOverrides(inexistente);
            CatalogoTratamientos.Overrides.Should().BeEmpty();
        }

        [Fact]
        public void GuardarYCargar_roundtrip_persiste_overrides()
        {
            CatalogoTratamientos.Overrides.Clear();
            CatalogoTratamientos.Overrides["02.05"] = 555m;
            CatalogoTratamientos.GuardarOverrides(_tempPath);

            CatalogoTratamientos.Overrides.Clear();
            CatalogoTratamientos.CargarOverrides(_tempPath);

            CatalogoTratamientos.Overrides.Should().ContainKey("02.05")
                .WhoseValue.Should().Be(555m);
        }

        [Fact]
        public void Tras_override_el_autocompletado_sugiere_precio_editado()
        {
            // La sugerencia de monto en MainWindow usa ArancelVigente; aqui verificamos
            // que el catalogo lo expone coherentemente para el autocompletado.
            CatalogoTratamientos.Overrides["03.01"] = 1m;
            var t = CatalogoTratamientos.Buscar("endodoncia unirradicular").FirstOrDefault();
            t.Should().NotBeNull();
            t!.ArancelVigente.Should().Be(1m);
        }
    }
}
