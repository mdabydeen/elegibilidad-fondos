using System.Globalization;
using Elegibilidad;
using Xunit;

/// <summary>Las fechas del catálogo se leen igual con cualquier cultura del proceso (issue #11).</summary>
public class FechasCulturaTests
{
    private static void ConCultura(string nombre, Action prueba)
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo(nombre);
            prueba();
        }
        finally { CultureInfo.CurrentCulture = original; }
    }

    [Theory]
    [InlineData("th-TH")]
    [InlineData("ar-SA")]
    [InlineData("es-CL")]
    public void El_catalogo_carga_y_vence_igual_con_cualquier_cultura(string cultura) => ConCultura(cultura, () =>
    {
        var motor = CatalogoFondos.Cargar();
        var p = motor.Catalogo.First(x => x.Id == "corfo-credito-mipyme");
        var esperado = DateOnly.ParseExact(p.Revisado, "yyyy-MM-dd", CultureInfo.InvariantCulture).AddDays(MotorElegibilidad.DiasVigenciaRevision);

        var pendientes = motor.RevisionesPendientes(esperado.AddDays(1));
        Assert.Equal(esperado, pendientes.Single(x => x.Programa.Id == p.Id).Vence);
        Assert.Empty(motor.RevisionesPendientes(new DateOnly(2026, 1, 1)));
    });

    [Theory]
    [InlineData("th-TH")]
    [InlineData("ar-SA")]
    public void Una_ventana_de_fechas_da_el_mismo_estado_con_cualquier_cultura(string cultura) => ConCultura(cultura, () =>
    {
        var v = new Ventana("fechas", "2027-03-01", "2027-04-01");
        Assert.Equal(EstadoPostulacion.Proxima, v.Estado(new DateOnly(2027, 2, 15)));
        Assert.Equal(EstadoPostulacion.Abierta, v.Estado(new DateOnly(2027, 3, 15)));
        Assert.Equal(EstadoPostulacion.Cerrada, v.Estado(new DateOnly(2027, 4, 2)));
    });

    [Fact]
    public void Una_fecha_que_no_es_aaaa_mm_dd_se_rechaza_en_vez_de_adivinarse_por_cultura()
    {
        var json = """[{"id":"x","nombre":"X","revisado":"03/04/2026","reglas":[]}]""";
        foreach (var cultura in new[] { "en-US", "es-CL" })
            ConCultura(cultura, () => Assert.Throws<InvalidDataException>(() => MotorElegibilidad.DesdeJson(json)));
    }
}
