using Elegibilidad;
using Xunit;

/// <summary>Qué convocatoria próxima informa Resolver cuando el calendario de Sercotec trae varias (issue #17).</summary>
public class SercotecProximaMasCercanaTests
{
    private static string Proxima(string inicio, string region) => $$"""
        <li><p class="inicio-btn">Inicio {{inicio}}</p><a href="x">CRECE {{region.ToUpperInvariant()}}</a>
        <p class="instrumento">Crece</p><p class="region">{{region}}</p></li>
        """;

    private static string Calendario(params string[] proximas) =>
        """<div id="c2"><p><b>PR&#211;XIMAS CONVOCATORIAS</b></p></div><ul>""" + string.Concat(proximas) + "</ul>";

    private static readonly MotorElegibilidad Motor = CatalogoFondos.Cargar();
    private static readonly Ventana Crece = Motor.Catalogo.First(p => p.Id == "sercotec-crece").Ventana!;

    private static EstadoPlazo Resolver(params string[] proximas) =>
        CalendarioSercotec.Resolver(Crece, CalendarioSercotec.Parsear(Calendario(proximas)));

    [Fact]
    public void Informa_la_que_abre_antes_aunque_no_sea_la_primera_del_html()
    {
        var r = Resolver(Proxima("20-06-2027", "Arica y Parinacota"), Proxima("01-04-2027", "Región Metropolitana"));
        Assert.Equal(EstadoPostulacion.Proxima, r.Estado);
        Assert.StartsWith("Próxima convocatoria: abre el 01-04-2027 (Región Metropolitana).", r.Texto);
    }

    [Fact]
    public void Dice_cuantas_regiones_mas_tienen_fecha()
    {
        var r = Resolver(Proxima("20-06-2027", "Arica y Parinacota"), Proxima("01-04-2027", "Región Metropolitana"), Proxima("15-05-2027", "Maule"));
        Assert.Equal("Próxima convocatoria: abre el 01-04-2027 (Región Metropolitana). 2 regiones más tienen fecha.", r.Texto);
    }

    [Fact]
    public void Con_una_sola_region_mas_lo_dice_en_singular()
    {
        var r = Resolver(Proxima("20-06-2027", "Arica y Parinacota"), Proxima("01-04-2027", "Región Metropolitana"));
        Assert.Equal("Próxima convocatoria: abre el 01-04-2027 (Región Metropolitana). 1 región más tiene fecha.", r.Texto);
    }

    [Fact]
    public void Con_una_sola_proxima_no_menciona_otras_regiones()
    {
        var r = Resolver(Proxima("20-06-2027", "Arica y Parinacota"));
        Assert.Equal("Próxima convocatoria: abre el 20-06-2027 (Arica y Parinacota).", r.Texto);
    }

    [Fact]
    public void Dos_proximas_de_la_misma_region_no_suman_regiones_mas()
    {
        var r = Resolver(Proxima("20-06-2027", "Maule"), Proxima("01-04-2027", "Maule"));
        Assert.Equal("Próxima convocatoria: abre el 01-04-2027 (Maule).", r.Texto);
    }

    [Fact]
    public void Una_fecha_ilegible_queda_al_final_y_no_cuenta_como_region_con_fecha()
    {
        var r = Resolver(Proxima("pronto", "Arica y Parinacota"), Proxima("01-04-2027", "Región Metropolitana"));
        Assert.Equal("Próxima convocatoria: abre el 01-04-2027 (Región Metropolitana).", r.Texto);
    }

    [Fact]
    public void Si_todas_son_ilegibles_informa_la_primera_del_html_sin_contar_regiones()
    {
        var r = Resolver(Proxima("pronto", "Arica y Parinacota"), Proxima("2027-04-01", "Región Metropolitana"));
        Assert.Equal(EstadoPostulacion.Proxima, r.Estado);
        Assert.Equal("Próxima convocatoria: abre el pronto (Arica y Parinacota).", r.Texto);
    }

    [Fact]
    public void Lee_tambien_las_fechas_con_hora()
    {
        var r = Resolver(Proxima("20-06-2027 09:00", "Arica y Parinacota"), Proxima("01-04-2027 15:30", "Región Metropolitana"));
        Assert.Equal("Próxima convocatoria: abre el 01-04-2027 15:30 (Región Metropolitana). 1 región más tiene fecha.", r.Texto);
    }
}
