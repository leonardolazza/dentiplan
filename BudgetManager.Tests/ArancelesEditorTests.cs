using System;
using System.IO;
using System.Linq;
using BudgetManager.Models.Catalogos;
using FluentAssertions;
using Xunit;

namespace BudgetManager.Tests
{
    /// <summary>
    /// ID-020: el editor de precios de aranceles: overrides persistidos en aranceles.json
    /// y resolucion via ArancelVigente. Usa un path temporal para no tocar el archivo de produccion.
    /// </summary>
    [Collection("ErrorLogCompartido")]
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
            CatalogoTratamientos.GuardarOverrides(CatalogoTratamientos.Overrides, _tempPath);

            CatalogoTratamientos.Overrides.Clear();
            CatalogoTratamientos.CargarOverrides(_tempPath);

            CatalogoTratamientos.Overrides.Should().ContainKey("02.05")
                .WhoseValue.Should().Be(555m);
        }

        [Fact]
        public void Guardar_fallback_a_LocalAppData_cuando_ruta_no_escribible()
        {
            // BUG DEL CLIENTE: en Program Files el aranceles.json junto al .exe no es escribible
            // por el usuario comun -> UnauthorizedAccessException. Debe caer al perfil del
            // usuario (%LocalAppData%/DentiPlan) que SIEMPRE es escribible, sin lanzar.
            // Usamos un archivo read-only en temp (determinista) para simular la ruta sin permiso.
            var rutaProtegida = Path.Combine(Path.GetTempPath(), $"aranceles_protegido_{Guid.NewGuid():N}.json");
            File.WriteAllText(rutaProtegida, "{}");
            File.SetAttributes(rutaProtegida, FileAttributes.ReadOnly);

            // Aislar: limpiar estado global y cualquier aranceles.json de perfil previo.
            CatalogoTratamientos.Overrides.Clear();
            if (File.Exists(AppPaths.ArancelesJson)) File.Delete(AppPaths.ArancelesJson);
            var rutaPerfil = AppPaths.ArancelesJsonUsuario;
            if (File.Exists(rutaPerfil)) File.Delete(rutaPerfil);

            var excepcion = Record.Exception(() =>
                CatalogoTratamientos.GuardarOverrides(
                    new System.Collections.Generic.Dictionary<string, decimal> { ["01.01"] = 999m },
                    rutaProtegida));

            // No debe lanzar: hace fallback al perfil.
            excepcion.Should().BeNull("el fallback a LocalAppData debe absorber el error de permisos");

            // El dato queda en el perfil del usuario, no en la ruta protegida.
            File.Exists(rutaProtegida).Should().BeTrue("el archivo read-only sigue intacto (no se pudo sobrescribir)");
            File.Exists(rutaPerfil).Should().BeTrue("el fallback escribio en %LocalAppData%/DentiPlan");

            // Y el contenido del perfil tiene el dato editado.
            var leido = System.Text.Json.JsonSerializer.Deserialize<System.Collections.Generic.Dictionary<string, decimal>>(
                File.ReadAllText(rutaPerfil));
            leido.Should().ContainKey("01.01").WhoseValue.Should().Be(999m);

            File.SetAttributes(rutaProtegida, FileAttributes.Normal);
            File.Delete(rutaProtegida);
            File.Delete(rutaPerfil);
        }

        // ===================== ID-024: single source of truth =====================

        [Fact]
        public void CargarOverrides_perfil_prevalece_sobre_exe()
        {
            // En Program Files el usuario edita precios -> viven en el perfil. Al recargar,
            // el perfil debe prevalecer y NUNCA ser sepultado por el aranceles.json del exe.
            var exeJson = AppPaths.ArancelesJson;
            var perfilJson = AppPaths.ArancelesJsonUsuario;

            // Plantilla en el exe con un precio distinto al del perfil.
            File.WriteAllText(exeJson, System.Text.Json.JsonSerializer.Serialize(
                new System.Collections.Generic.Dictionary<string, decimal> { ["01.01"] = 100m }));
            File.WriteAllText(perfilJson, System.Text.Json.JsonSerializer.Serialize(
                new System.Collections.Generic.Dictionary<string, decimal> { ["01.01"] = 777m }));

            CatalogoTratamientos.Overrides.Clear();
            CatalogoTratamientos.CargarOverrides();

            // Gana el del perfil (777), no el del exe (100).
            CatalogoTratamientos.Overrides.Should().ContainKey("01.01").WhoseValue.Should().Be(777m,
                "el perfil es la fuente de verdad y no debe ser sepultado por el exe");

            File.Delete(exeJson);
            File.Delete(perfilJson);
        }

        [Fact]
        public void Guardar_y_recargar_en_exe_readonly_persiste_edits_en_perfil()
        {
            // Caso del otro cliente: app en Program Files (exe read-only). El usuario edita ->
            // se guarda en el perfil. Al reiniciar, los edits del perfil prevalecen.
            var exeJson = AppPaths.ArancelesJson;
            var perfilJson = AppPaths.ArancelesJsonUsuario;

            File.WriteAllText(exeJson, "{}");
            File.SetAttributes(exeJson, FileAttributes.ReadOnly);
            if (File.Exists(perfilJson)) File.Delete(perfilJson);
            CatalogoTratamientos.Overrides.Clear();

            // Guardar (el exe es read-only -> fallback al perfil).
            CatalogoTratamientos.GuardarOverrides(
                new System.Collections.Generic.Dictionary<string, decimal> { ["02.03"] = 555m });

            // Simular reinicio: recargar desde la misma ubicacion.
            CatalogoTratamientos.Overrides.Clear();
            CatalogoTratamientos.CargarOverrides();

            CatalogoTratamientos.Overrides.Should().ContainKey("02.03").WhoseValue.Should().Be(555m,
                "el edit del perfil sobrevive a la recarga (no se pierde por el exe)");

            File.SetAttributes(exeJson, FileAttributes.Normal);
            File.Delete(exeJson);
            File.Delete(perfilJson);
        }

        [Fact]
        public void CargarOverrides_json_corrupto_deja_vacio_y_registra_log()
        {
            // ID-020: un aranceles.json corrupto no debe tragarse en silencio; debe dejar
            // Overrides vacío (fallback a base) PERO dejar traza en logs/error.log.
            var ruta = Path.Combine(Path.GetTempPath(), $"aranceles_corrupto_{Guid.NewGuid():N}.json");
            File.WriteAllText(ruta, "{esto no es json válido,,,}");

            // Asegurar que el log arranque limpio para este test aislado.
            if (File.Exists(AppPaths.ErrorLogPath)) File.Delete(AppPaths.ErrorLogPath);

            CatalogoTratamientos.CargarOverrides(ruta);

            CatalogoTratamientos.Overrides.Should().BeEmpty();
            File.Exists(AppPaths.ErrorLogPath).Should().BeTrue();
            var log = File.ReadAllText(AppPaths.ErrorLogPath);
            log.Should().Contain("CatalogoTratamientos");
            log.Should().Contain(ruta);

            File.Delete(ruta);
            if (File.Exists(AppPaths.ErrorLogPath)) File.Delete(AppPaths.ErrorLogPath);
        }

        [Fact]
        public void CargarOverrides_json_valido_carga_normal()
        {
            var ruta = Path.Combine(Path.GetTempPath(), $"aranceles_ok_{Guid.NewGuid():N}.json");
            File.WriteAllText(ruta, "{\"01.01\":123,\"04.03.01\":456}");

            CatalogoTratamientos.CargarOverrides(ruta);

            CatalogoTratamientos.Overrides.Should().ContainKey("01.01").WhoseValue.Should().Be(123m);
            CatalogoTratamientos.Overrides.Should().ContainKey("04.03.01").WhoseValue.Should().Be(456m);

            File.Delete(ruta);
        }
    }
}
