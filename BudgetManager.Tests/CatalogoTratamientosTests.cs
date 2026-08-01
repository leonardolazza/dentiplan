using System;
using System.Linq;
using FluentAssertions;
using Xunit;
using BudgetManager.Models.Catalogos;

namespace BudgetManager.Tests
{
    /// <summary>
    /// Verifica la extracción del nomenclador desde glosario_tratamientos.pdf
    /// y el comportamiento de la búsqueda predictiva.
    /// </summary>
    public class CatalogoTratamientosTests
    {
        [Fact]
        public void Catalogo_tiene_las_111_prestaciones_del_pdf()
        {
            CatalogoTratamientos.Todos.Should().HaveCount(111);
        }

        [Fact]
        public void Catalogo_cubre_los_diez_capitulos()
        {
            CatalogoTratamientos.Capitulos.Should().HaveCount(10);
            CatalogoTratamientos.Capitulos.Should().Contain(new[]
            {
                "CONSULTAS", "OPERATORIA DENTAL", "ENDODONCIA", "PROTESIS",
                "ODONTOLOGÍA PREVENTIVA", "ORTODONCIA Y ORTOPEDIA FUNCIONAL",
                "ODONTOPEDIATRIA", "PERIODONCIA", "RADIOLOGIA", "CIRUGÍA"
            });
        }

        [Theory]
        // Valores tomados directamente del PDF, incluido 04.03.01 que trae
        // un typo de formato en el original ("973.703.,00").
        [InlineData("01.01", 45941)]
        [InlineData("03.03", 283162)]
        [InlineData("04.01.13", 967878)]
        [InlineData("04.03.01", 973703)]
        [InlineData("06.03", 4712171)]
        [InlineData("09.01.01", 26216)]
        [InlineData("10.20", 75421)]
        public void Aranceles_coinciden_con_el_pdf(string codigo, int arancelEsperado)
        {
            var t = CatalogoTratamientos.PorCodigo(codigo);

            t.Should().NotBeNull();
            t!.Arancel.Should().Be(arancelEsperado);
        }

        [Fact]
        public void Ninguna_prestacion_queda_sin_precio_ni_descripcion()
        {
            CatalogoTratamientos.Todos.Should().OnlyContain(
                t => t.Arancel > 0 && t.Descripcion.Length > 3 && t.Codigo.Length >= 5);
        }

        [Fact]
        public void Los_codigos_no_se_repiten()
        {
            CatalogoTratamientos.Todos
                .Select(t => t.Codigo)
                .Should().OnlyHaveUniqueItems();
        }

        [Fact]
        public void Buscar_encuentra_por_prefijo_de_palabra()
        {
            var r = CatalogoTratamientos.Buscar("compos").ToList();

            r.Should().NotBeEmpty();
            r.Should().Contain(t => t.Descripcion.Contains("Composite"));
        }

        [Fact]
        public void Buscar_ignora_acentos()
        {
            var conAcento = CatalogoTratamientos.Buscar("extracción").ToList();
            var sinAcento = CatalogoTratamientos.Buscar("extraccion").ToList();

            sinAcento.Should().NotBeEmpty();
            sinAcento.Select(t => t.Codigo).Should().BeEquivalentTo(conAcento.Select(t => t.Codigo));
        }

        [Fact]
        public void Buscar_acepta_palabras_en_cualquier_orden()
        {
            var r = CatalogoTratamientos.Buscar("porcelana corona").ToList();

            r.Should().Contain(t => t.Codigo == "04.01.13"); // Corona porcelana sobre metal
        }

        [Fact]
        public void Buscar_encuentra_por_codigo()
        {
            var r = CatalogoTratamientos.Buscar("04.01").ToList();

            r.Should().NotBeEmpty();
            r.Should().OnlyContain(t => t.Codigo.StartsWith("04.01"));
        }

        [Fact]
        public void Buscar_exige_que_todas_las_palabras_coincidan()
        {
            var r = CatalogoTratamientos.Buscar("corona jirafa").ToList();

            r.Should().BeEmpty("'jirafa' no aparece en ninguna prestación");
        }

        [Fact]
        public void Buscar_respeta_el_maximo_pedido()
        {
            CatalogoTratamientos.Buscar("a", maximo: 5).Should().HaveCountLessThanOrEqualTo(5);
        }

        [Fact]
        public void Buscar_sin_termino_devuelve_las_primeras_prestaciones()
        {
            CatalogoTratamientos.Buscar("", maximo: 10).Should().HaveCount(10);
            CatalogoTratamientos.Buscar(null, maximo: 10).Should().HaveCount(10);
        }

        [Fact]
        public void Interpretar_reconoce_el_formato_del_textbox()
        {
            var t = CatalogoTratamientos.Interpretar("04.01.13 - Corona porcelana sobre metal");

            t.Should().NotBeNull();
            t!.Codigo.Should().Be("04.01.13");
        }

        [Fact]
        public void Interpretar_reconoce_la_descripcion_sola()
        {
            var t = CatalogoTratamientos.Interpretar("Composite Simple");

            t.Should().NotBeNull();
            t!.Codigo.Should().Be("02.05");
        }

        [Fact]
        public void Interpretar_devuelve_null_para_tratamiento_libre()
        {
            CatalogoTratamientos.Interpretar("Blanqueamiento con láser").Should().BeNull();
            CatalogoTratamientos.Interpretar("").Should().BeNull();
            CatalogoTratamientos.Interpretar(null).Should().BeNull();
        }

        [Fact]
        public void TextoBusqueda_tiene_el_formato_codigo_guion_descripcion()
        {
            var t = CatalogoTratamientos.PorCodigo("02.05");

            t!.TextoBusqueda.Should().Be("02.05 - Composite Simple");
        }

        [Fact]
        public void Valores_hora_y_vigencia_coinciden_con_el_pdf()
        {
            CatalogoTratamientos.ValorHoraCompleto.Should().Be(71074m);
            CatalogoTratamientos.ValorHoraHonorarios.Should().Be(35538m);
            CatalogoTratamientos.Vigencia.Should().Be(new DateTime(2026, 7, 1));
        }
    }
}
