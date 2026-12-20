using Elegibilidad;
using Xunit;

/// <summary>Una convocatoria abierta de Sercotec cuyo enlace de «Postular» se descarta sigue abierta, sin enlace (issue #12).</summary>
public class SercotecAbiertaSinEnlaceTests
{
    private static string Abierta(string titulo, string instrumento, string postular) => $$"""
        <li><p class="inicio-btn">Inicio 24-08-2026 15:00</p><a href="x">{{titulo}}</a>{{postular}}
        <p class="instrumento">{{instrumento}}</p><p class="region">Región de Los Lagos</p></li>
        """;

    private static string Boton(string url) => $$"""<p onclick="window.open('{{url}}')" class="postular">Postular</p>""";

    private static string Calendario(params string[] abiertas) =>
        """<div id="c1"><p><b>CONVOCATORIAS EN POSTULACI&#211;N</b></p><ul>""" + string.Concat(abiertas) + "</ul></div>";

    private const string Abeja = """
        <li><p class="inicio-btn">Inicio 24-08-2026</p><a href="x">ABEJA EMPRENDE</a><p onclick="window.open('https://www.sercotec.cl/convocatoria/abeja')" class="postular">Postular</p>
        <p class="instrumento">Abeja Emprende</p><p class="region">Maule</p></li>
        """;

    private static readonly MotorElegibilidad Motor = CatalogoFondos.Cargar();
    private static Ventana V(string id) => Motor.Catalogo.First(p => p.Id == id).Ventana!;

    public static TheoryData<string> EnlacesDescartados => new()
    {
        Boton("http://www.sercotec.cl/convocatoria/crece-x"),
        Boton("https://postulaciones.sercotec.gob.cl/crece-x"),
        "",   // sin botón de «Postular»: la dirección queda vacía
    };

    [Theory]
    [MemberData(nameof(EnlacesDescartados))]
    public void Conserva_la_convocatoria_abierta_sin_enlace(string postular)
    {
        var c = CalendarioSercotec.Parsear(Calendario(Abierta("CRECE X", "Crece", postular), Abeja));
        var crece = Assert.Single(c, x => x.Titulo == "CRECE X");
        Assert.True(crece.Abierta);
        Assert.Equal("", crece.UrlPostular);
        Assert.Equal(2, c.Count);
    }

    [Theory]
    [MemberData(nameof(EnlacesDescartados))]
    public void Resolver_dice_abierta_y_manda_a_confirmar_en_Sercotec(string postular)
    {
        var r = CalendarioSercotec.Resolver(V("sercotec-crece"), CalendarioSercotec.Parsear(Calendario(Abierta("CRECE X", "Crece", postular), Abeja)));
        Assert.Equal(EstadoPostulacion.Abierta, r.Estado);
        Assert.DoesNotContain("Fuera de plazo", r.Texto);
        Assert.Contains("Confirma en el sitio de Sercotec", r.Texto);
        Assert.Empty(r.Enlaces);
    }

    [Fact]
    public void El_enlace_descartado_nunca_se_muestra()
    {
        var r = CalendarioSercotec.Resolver(V("sercotec-crece"), CalendarioSercotec.Parsear(Calendario(Abierta("CRECE X", "Crece", Boton("http://www.sercotec.cl/convocatoria/crece-x")), Abeja)));
        Assert.DoesNotContain("http://", r.Texto);
        Assert.DoesNotContain(r.Enlaces, e => e.Url.Contains("crece-x"));
    }

    [Fact]
    public void Con_enlace_valido_todo_sigue_igual()
    {
        var c = CalendarioSercotec.Parsear(Calendario(Abierta("CRECE X", "Crece", Boton("https://www.sercotec.cl/convocatoria/crece-x")), Abeja));
        Assert.Equal("https://www.sercotec.cl/convocatoria/crece-x", Assert.Single(c, x => x.Titulo == "CRECE X").UrlPostular);
        var r = CalendarioSercotec.Resolver(V("sercotec-crece"), c);
        Assert.Equal(EstadoPostulacion.Abierta, r.Estado);
        Assert.Equal("Hay 1 convocatoria(s) abierta(s) en el calendario oficial de Sercotec.", r.Texto);
        Assert.Equal("https://www.sercotec.cl/convocatoria/crece-x", Assert.Single(r.Enlaces).Url);
    }

    [Fact]
    public void Si_una_tiene_enlace_y_otra_no_se_muestra_solo_la_valida_y_se_avisa_de_la_otra()
    {
        var c = CalendarioSercotec.Parsear(Calendario(
            Abierta("CRECE X", "Crece", Boton("https://www.sercotec.cl/convocatoria/crece-x")),
            Abierta("CRECE Y", "Crece", Boton("http://www.sercotec.cl/convocatoria/crece-y")), Abeja));
        var r = CalendarioSercotec.Resolver(V("sercotec-crece"), c);
        Assert.Equal(EstadoPostulacion.Abierta, r.Estado);
        Assert.StartsWith("Hay 2 convocatoria(s) abierta(s)", r.Texto);
        Assert.Contains("Confirma en el sitio de Sercotec", r.Texto);
        Assert.Equal("https://www.sercotec.cl/convocatoria/crece-x", Assert.Single(r.Enlaces).Url);
    }
}
