using Elegibilidad;
using Xunit;

/// <summary>Aviso de convocatorias posteriores a la revisión del programa (issue #4).</summary>
public class AvisoBasesTests
{
    private static readonly MotorElegibilidad Motor = CatalogoFondos.Cargar();

    // La fecha de revisión queda fija para que estas pruebas no cambien cuando se vuelva a revisar el catálogo.
    private static Programa P(string id) => Motor.Catalogo.First(p => p.Id == id) with { Revisado = "2026-10-19" };

    private static readonly Perfil Cumple = new Perfil()
        .Con("iniciado_actividades", true).Con("capital_riesgo", false).Con("al_dia", true)
        .Con("antiguedad_meses", 30).Con("ventas_uf", 500).Con("cursos_sercotec", true).Con("edad", 40).Con("es_mujer", false);

    private record Conv(string Titulo, string Instrumento, string Region, string Inicio, bool Abierta = true);

    // El mismo formato que el recorte real de CalendarioSercotecTests.
    private static IReadOnlyList<ConvocatoriaSercotec> Calendario(params Conv[] cs)
    {
        string Li(Conv c) =>
            $"<li><p class=\"inicio-btn\">Inicio {c.Inicio}</p><a href=\"https://www.sercotec.cl/x\">{c.Titulo}</a>" +
            (c.Abierta ? "<p onclick=\"window.open('https://www.sercotec.cl/postular')\" class=\"postular\">Postular</p>" : "") +
            $"<p class=\"instrumento\">{c.Instrumento}</p><p class=\"region\">{c.Region}</p></li>";
        return CalendarioSercotec.Parsear("<b>CONVOCATORIAS EN POSTULACI&#211;N</b><ul>" + string.Concat(cs.Where(c => c.Abierta).Select(Li)) +
            "</ul><b>PR&#211;XIMAS CONVOCATORIAS</b><ul>" + string.Concat(cs.Where(c => !c.Abierta).Select(Li)) + "</ul>");
    }

    private static readonly Conv CreceMarzo = new("CRECE ÑUBLE 2027", "Crece", "Región de Ñuble", "15-03-2027 12:00");

    [Fact]
    public void Sin_convocatorias_el_resultado_no_cambia()
    {
        var r = Motor.Evaluar(P("sercotec-crece"), Cumple);
        Assert.Equal(Veredicto.Cumple, r.Veredicto);
        Assert.Empty(r.BasesPosteriores);
    }

    [Fact]
    public void Una_convocatoria_posterior_a_la_revision_avisa_sin_cambiar_el_veredicto()
    {
        var crece = P("sercotec-crece");
        var r = Motor.Evaluar(crece, Cumple, AvisosBases.DesdeSercotec(crece, Calendario(CreceMarzo)));
        Assert.Equal(Veredicto.Cumple, r.Veredicto);
        Assert.Equal(100, r.Afinidad);
        var aviso = Assert.Single(r.BasesPosteriores);
        Assert.Equal(new AvisoBases("CRECE ÑUBLE 2027", "Región de Ñuble", new DateOnly(2027, 3, 15), new DateOnly(2026, 10, 19)), aviso);
    }

    [Fact]
    public void Tambien_avisa_cuando_el_programa_no_cumple()
    {
        var crece = P("sercotec-crece");
        var r = Motor.Evaluar(crece, new Perfil().Con("ventas_uf", 10), AvisosBases.DesdeSercotec(crece, Calendario(CreceMarzo)));
        Assert.Equal(Veredicto.NoCumple, r.Veredicto);
        Assert.Single(r.BasesPosteriores);
    }

    [Fact]
    public void Una_proxima_convocatoria_avisa_antes_de_abrir()
    {
        var crece = P("sercotec-crece");
        Assert.Single(AvisosBases.Calcular(crece, AvisosBases.DesdeSercotec(crece, Calendario(new Conv("CRECE BIOBÍO", "Crece", "Región del Biobío", "02-04-2027", Abierta: false)))));
    }

    [Fact]
    public void Una_convocatoria_del_mismo_dia_de_la_revision_o_anterior_no_avisa()
    {
        var crece = P("sercotec-crece");
        var cal = Calendario(new Conv("CRECE LOS LAGOS", "Crece", "Región de Los Lagos", "19-10-2026"), new Conv("CRECE MAULE", "Crece", "Región del Maule", "01-09-2026"));
        Assert.Empty(AvisosBases.Calcular(crece, AvisosBases.DesdeSercotec(crece, cal)));
    }

    [Fact]
    public void Cada_aviso_dice_su_region_y_una_convocatoria_de_otro_programa_no_cuenta()
    {
        var cal = Calendario(CreceMarzo, new Conv("CRECE SOSTENIBLE RESTAURANTES ÑUBLE", "Crece Sostenible", "Región de Ñuble", "10-03-2027"),
            new Conv("CRECE ATACAMA", "Crece", "Región de Atacama", "20-03-2027"));
        var crece = P("sercotec-crece");
        Assert.Equal(["Región de Ñuble", "Región de Atacama"], AvisosBases.Calcular(crece, AvisosBases.DesdeSercotec(crece, cal)).Select(a => a.Region));
        var sostenible = P("sercotec-crece-sostenible");
        Assert.Equal("CRECE SOSTENIBLE RESTAURANTES ÑUBLE", Assert.Single(AvisosBases.Calcular(sostenible, AvisosBases.DesdeSercotec(sostenible, cal))).Convocatoria);
    }

    [Theory]
    [InlineData("24-08-2026 15:00", 2026, 8, 24)]
    [InlineData("24-08-2026", 2026, 8, 24)]
    [InlineData(" 01-03-2027 ", 2027, 3, 1)]
    public void Lee_el_inicio_de_Sercotec(string texto, int y, int m, int d) => Assert.Equal(new DateOnly(y, m, d), AvisosBases.InicioSercotec(texto));

    [Theory]
    [InlineData("08-24-2026")]
    [InlineData("24 de agosto de 2026")]
    [InlineData("")]
    public void Un_inicio_ilegible_no_se_adivina_y_no_avisa(string texto)
    {
        Assert.Null(AvisosBases.InicioSercotec(texto));
        var crece = P("sercotec-crece");
        Assert.Empty(AvisosBases.DesdeSercotec(crece, [new ConvocatoriaSercotec("CRECE X", "Crece", "Región X", texto, "https://www.sercotec.cl/x", true)]));
    }

    [Fact]
    public void Lee_el_inicio_de_FIA_y_sin_inicio_no_avisa()
    {
        var fia = P("fia-proyectos-innovacion");
        IReadOnlyList<ConvocatoriaFia> lista =
        [
            new("Convocatoria 2027", "convocatoria-linea-3-2027", "https://www.fia.cl/x", new DateOnly(2027, 5, 3), new DateOnly(2027, 6, 30), null),
            new("Sin inicio", "convocatoria-linea-3-sin-inicio", "https://www.fia.cl/y", null, new DateOnly(2027, 6, 30), null),
            new("Otra línea", "convocatoria-linea-1-2027", "https://www.fia.cl/z", new DateOnly(2027, 5, 3), new DateOnly(2027, 6, 30), null),
        ];
        var aviso = Assert.Single(AvisosBases.Calcular(fia, AvisosBases.DesdeFia(fia, lista)));
        Assert.Equal(("Convocatoria 2027", (string?)null, new DateOnly(2027, 5, 3)), (aviso.Convocatoria, aviso.Region, aviso.Inicio));
    }

    [Fact]
    public void Los_programas_que_no_leen_fechas_de_la_fuente_no_toman_convocatorias_ajenas()
    {
        var cal = Calendario(CreceMarzo);
        Assert.Empty(AvisosBases.DesdeSercotec(P("corfo-credito-mipyme"), cal));   // permanente
        Assert.Empty(AvisosBases.DesdeSercotec(P("corfo-crea-y-valida"), cal));    // fechas del catálogo
        Assert.Empty(AvisosBases.DesdeSercotec(P("fia-proyectos-innovacion"), cal));
        // Una convocatoria entregada a mano solo cuenta para su propio programa.
        Assert.Empty(AvisosBases.Calcular(P("corfo-crea-y-valida"), [new ConvocatoriaFechada("sercotec-crece", "x", null, new DateOnly(2027, 3, 15))]));
    }

    [Fact]
    public void Una_convocatoria_guardada_por_quien_usa_la_biblioteca_sigue_avisando_aunque_ya_no_salga_en_el_calendario()
    {
        // Sercotec solo publica convocatorias abiertas y próximas. Para que el aviso no desaparezca al cerrar, quien llama guarda la convocatoria y la vuelve a entregar.
        var crece = P("sercotec-crece");
        var guardada = AvisosBases.DesdeSercotec(crece, Calendario(CreceMarzo)).ToList();
        Assert.Empty(AvisosBases.DesdeSercotec(crece, Calendario()));
        Assert.Single(Motor.Evaluar(crece, Cumple, guardada).BasesPosteriores);
        // Y se apaga cuando alguien revisa el programa contra las bases nuevas.
        Assert.Empty(Motor.Evaluar(crece with { Revisado = "2027-03-20" }, Cumple, guardada).BasesPosteriores);
    }
}
