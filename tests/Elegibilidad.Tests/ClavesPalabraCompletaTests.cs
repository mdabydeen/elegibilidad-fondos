using Elegibilidad;
using Xunit;

/// <summary>Las claves y exclusiones del catálogo se comparan por palabra completa, no como parte de otra palabra (issue #16).</summary>
public class ClavesPalabraCompletaTests
{
    private static readonly MotorElegibilidad Motor = CatalogoFondos.Cargar();

    private static Ventana V(string id) => Motor.Catalogo.First(p => p.Id == id).Ventana!;

    private static ConvocatoriaSercotec Sercotec(string titulo, string instrumento = "") =>
        new(titulo, instrumento, "Región de Ñuble", "15-03-2027", "https://www.sercotec.cl/postular", true);

    private static ConvocatoriaFia Fia(string slug, string titulo = "Convocatoria") =>
        new(titulo, slug, $"https://www.fia.cl/{slug}", new(2027, 5, 3), new(2027, 6, 30), null);

    [Theory]
    [InlineData("convocatoria-linea-30-otra")]
    [InlineData("convocatoria-linea-31")]
    [InlineData("convocatoria-sublinea-3")]
    public void Fia_no_reconoce_una_linea_que_solo_empieza_o_termina_igual(string slug)
    {
        Assert.False(ConvocatoriasFia.Coincide(Fia(slug), V("fia-proyectos-innovacion")));
        var r = ConvocatoriasFia.Resolver(V("fia-proyectos-innovacion"), [Fia(slug)], new(2027, 6, 1));
        Assert.Equal(EstadoPostulacion.Desconocida, r.Estado);
        Assert.Empty(r.Enlaces);
    }

    [Theory]
    [InlineData("convocatoria-linea-3-2027", "Convocatoria 2027")]
    [InlineData("convocatoria-linea-3", "Convocatoria 2027")]
    [InlineData("convocatoria-2027", "Proyectos de innovación (Línea 3)")]
    public void Fia_reconoce_la_linea_en_la_direccion_o_en_el_titulo(string slug, string titulo) =>
        Assert.True(ConvocatoriasFia.Coincide(Fia(slug, titulo), V("fia-proyectos-innovacion")));

    // Direcciones y títulos reales de la API de FIA (diciembre de 2026). La línea 1 trae el número pegado a «trl3».
    private const string Fia2026 = "convocatoria-nacional-de-proyectos-de-innovacion-de-interes-privado-2026-", Titulo2026 = "Convocatoria Nacional de Proyectos de Innovación de Interés Privado 2026. ";

    [Theory]
    [InlineData("linea-3-trl7-a-trl8", "Línea 3 (TRL7 a TRL8)", true)]
    [InlineData("linea-2-trl5-a-trl7", "Línea 2 (TRL5 a TRL7)", false)]
    [InlineData("linea-1trl3-a-trl5", "Línea 1(TRL3 a TRL5)", false)]
    [InlineData("linea-3trl7-a-trl8", "Línea 3(TRL7 a TRL8)", true)] // si la línea 3 se publicara así, la reconoce el título
    public void Fia_distingue_las_lineas_de_las_convocatorias_reales(string slug, string titulo, bool esperado) =>
        Assert.Equal(esperado, ConvocatoriasFia.Coincide(Fia(Fia2026 + slug, Titulo2026 + titulo), V("fia-proyectos-innovacion")));

    [Theory]
    [InlineData("Taller para crecer en línea")]
    [InlineData("Creces con tu negocio")]
    public void Sercotec_no_reconoce_una_palabra_que_contiene_la_clave(string titulo)
    {
        Assert.False(CalendarioSercotec.Coincide(Sercotec(titulo), V("sercotec-crece")));
        var r = CalendarioSercotec.Resolver(V("sercotec-crece"), [Sercotec(titulo)]);
        Assert.Equal(EstadoPostulacion.Cerrada, r.Estado);
        Assert.Empty(r.Enlaces);
    }

    // «CAPITAL SEMILLA EMPRENDE MAULE» viene del recorte real del calendario que usa MotorTests.
    [Theory]
    [InlineData("crece", "Crece Ñuble 2027")]
    [InlineData("crece", "CRECE: LOS LAGOS")]
    [InlineData("semilla emprende", "CAPITAL SEMILLA EMPRENDE MAULE")]
    [InlineData("promoción y canales", "Promoción y Canales de Comercialización")]
    [InlineData("promocion y canales", "PROMOCIÓN  Y  CANALES DE COMERCIALIZACIÓN")]
    public void Sercotec_reconoce_las_palabras_de_la_clave_seguidas_sin_mirar_tildes_ni_mayusculas(string clave, string titulo) =>
        Assert.True(CalendarioSercotec.Coincide(Sercotec(titulo), new Ventana("externo", Claves: [clave])));

    [Fact]
    public void Las_palabras_de_la_clave_tienen_que_ir_seguidas() =>
        Assert.False(CalendarioSercotec.Coincide(Sercotec("Semilla para quien emprende"), new Ventana("externo", Claves: ["semilla emprende"])));

    [Fact]
    public void Las_exclusiones_usan_la_misma_regla()
    {
        Assert.False(CalendarioSercotec.Coincide(Sercotec("CRECE SOSTENIBLE RESTAURANTES ÑUBLE", "Crece Sostenible"), V("sercotec-crece")));
        var v = new Ventana("externo", Claves: ["crece"], Excluir: ["pesca"]);
        Assert.False(CalendarioSercotec.Coincide(Sercotec("CRECE PESCA ARTESANAL"), v));
        Assert.True(CalendarioSercotec.Coincide(Sercotec("CRECE PESCADORES DE LOS LAGOS"), v));
    }

    [Fact]
    public void Cada_clave_del_catalogo_reconoce_un_titulo_que_la_trae_entera()
    {
        var conClaves = Motor.Catalogo.Where(p => p.Ventana?.Claves is { Count: > 0 }).ToList();
        Assert.Equal(13, conClaves.Count);
        Assert.All(conClaves, p => Assert.All(p.Ventana!.Claves!, k => Assert.True(p.Ventana.Tipo == "fia"
            ? ConvocatoriasFia.Coincide(Fia($"convocatoria-{k}-2027"), p.Ventana)
            : CalendarioSercotec.Coincide(Sercotec($"{k.ToUpperInvariant()} ÑUBLE 2027"), p.Ventana), $"{p.Id}: «{k}»")));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" - ")]
    public void Una_clave_sin_letras_ni_numeros_no_reconoce_nada(string clave)
    {
        Assert.False(CalendarioSercotec.Coincide(Sercotec("CRECE ÑUBLE"), new Ventana("externo", Claves: [clave])));
        Assert.False(ConvocatoriasFia.Coincide(Fia("linea-3"), new Ventana("fia", Claves: [clave])));
    }
}
