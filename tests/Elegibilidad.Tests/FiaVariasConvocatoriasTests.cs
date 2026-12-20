using Elegibilidad;
using Xunit;

/// <summary>Qué convocatoria informa Resolver cuando FIA publica más de una del mismo programa (issue #14).</summary>
public class FiaVariasConvocatoriasTests
{
    private static readonly Ventana V = new("fia", Claves: ["linea-3"]);

    private static ConvocatoriaFia C(string slug, DateOnly inicio, DateOnly cierre) =>
        new(slug, slug, $"https://www.fia.cl/{slug}", inicio, cierre, $"https://postula.fia.cl/{slug}");

    private static string Postular(EstadoPlazo e) => e.Enlaces.First().Url;

    [Fact]
    public void Con_una_abierta_y_otra_futura_informa_la_abierta()
    {
        var lista = new[] { C("linea-3-2027a", new(2027, 1, 1), new(2027, 2, 28)), C("linea-3-2027b", new(2027, 6, 1), new(2027, 7, 30)) };
        var r = ConvocatoriasFia.Resolver(V, lista, new(2027, 2, 1));
        Assert.Equal(EstadoPostulacion.Abierta, r.Estado);
        Assert.Contains("28-02-2027", r.Texto);
        Assert.Equal("https://postula.fia.cl/linea-3-2027a", Postular(r));
    }

    [Fact]
    public void Con_varias_abiertas_informa_la_que_cierra_antes()
    {
        var lista = new[] { C("linea-3-tarde", new(2027, 1, 1), new(2027, 5, 31)), C("linea-3-pronto", new(2027, 1, 15), new(2027, 3, 15)) };
        var r = ConvocatoriasFia.Resolver(V, lista, new(2027, 2, 1));
        Assert.Equal(EstadoPostulacion.Abierta, r.Estado);
        Assert.Equal("https://postula.fia.cl/linea-3-pronto", Postular(r));
    }

    [Fact]
    public void Sin_abiertas_informa_la_proxima_que_abre_antes()
    {
        var lista = new[] { C("linea-3-lejos", new(2027, 9, 1), new(2027, 10, 30)), C("linea-3-cerca", new(2027, 4, 1), new(2027, 4, 30)) };
        var r = ConvocatoriasFia.Resolver(V, lista, new(2027, 2, 1));
        Assert.Equal(EstadoPostulacion.Proxima, r.Estado);
        Assert.Contains("01-04-2027", r.Texto);
        Assert.Equal("https://postula.fia.cl/linea-3-cerca", Postular(r));
    }

    [Fact]
    public void Una_proxima_se_prefiere_a_una_que_ya_cerro()
    {
        var lista = new[] { C("linea-3-vieja", new(2026, 1, 1), new(2026, 2, 28)), C("linea-3-nueva", new(2027, 6, 1), new(2027, 7, 30)) };
        var r = ConvocatoriasFia.Resolver(V, lista, new(2027, 2, 1));
        Assert.Equal(EstadoPostulacion.Proxima, r.Estado);
        Assert.Equal("https://postula.fia.cl/linea-3-nueva", Postular(r));
    }

    [Fact]
    public void Si_todas_cerraron_informa_la_que_cerro_mas_recientemente()
    {
        var lista = new[] { C("linea-3-2025", new(2025, 1, 1), new(2025, 2, 28)), C("linea-3-2026", new(2026, 1, 1), new(2026, 3, 31)) };
        var r = ConvocatoriasFia.Resolver(V, lista, new(2027, 2, 1));
        Assert.Equal(EstadoPostulacion.Cerrada, r.Estado);
        Assert.Contains("31-03-2026", r.Texto);
        Assert.Equal("https://postula.fia.cl/linea-3-2026", Postular(r));
    }

    [Fact]
    public void Una_abierta_se_prefiere_a_una_cerrada_de_otro_ano()
    {
        var lista = new[] { C("linea-3-vieja", new(2026, 1, 1), new(2026, 12, 31)), C("linea-3-actual", new(2027, 1, 1), new(2027, 2, 28)) };
        var r = ConvocatoriasFia.Resolver(V, lista, new(2027, 2, 1));
        Assert.Equal(EstadoPostulacion.Abierta, r.Estado);
        Assert.Equal("https://postula.fia.cl/linea-3-actual", Postular(r));
    }
}
