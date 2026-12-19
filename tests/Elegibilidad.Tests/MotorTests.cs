using Elegibilidad;
using Xunit;

public class MotorTests
{
    private static readonly MotorElegibilidad Motor = CatalogoFondos.Cargar();
    private static Programa P(string id) => Motor.Catalogo.First(p => p.Id == id);

    private static Perfil Base() => new Perfil()
        .Con("iniciado_actividades", true).Con("capital_riesgo", false).Con("al_dia", true)
        .Con("antiguedad_meses", 30).Con("ventas_uf", 500).Con("cursos_sercotec", true).Con("edad", 40).Con("es_mujer", false);

    [Fact]
    public void Catalogo_es_valido_y_trazable()
    {
        Assert.Equal(Motor.Catalogo.Count, Motor.Catalogo.Select(p => p.Id).Distinct().Count());
        foreach (var p in Motor.Catalogo)
        {
            Assert.StartsWith("https://", p.Url);
            Assert.True(DateOnly.TryParse(p.Revisado, out _), $"{p.Id}: fecha de revisión inválida");
            Assert.Equal(p.Reglas.Count, p.Reglas.Select(r => r.Id).Distinct().Count());
            foreach (var r in p.Reglas) Assert.StartsWith("https://", r.Fuente);
            Assert.NotNull(p.Ventana);
            Assert.NotNull(p.Ficha);
            Assert.False(string.IsNullOrWhiteSpace(p.Ficha!.Resumen), $"{p.Id}: la ficha no tiene resumen");
            Assert.False(string.IsNullOrWhiteSpace(p.Ficha.Fuente), $"{p.Id}: la ficha no indica su fuente");
            Assert.NotNull(p.Ficha.Postulacion);
            Assert.NotEmpty(p.Ficha.Postulacion!.Enlaces);
            Assert.All(p.Ficha.Postulacion.Enlaces, e => Assert.StartsWith("https://", e.Url));
        }
    }

    [Fact]
    public void Perfil_completo_que_cumple()
    {
        var r = Motor.Evaluar(P("sercotec-crece"), Base());
        Assert.Equal(Veredicto.Cumple, r.Veredicto);
        Assert.Equal(100, r.Afinidad);
        Assert.Empty(r.Faltantes);
    }

    [Fact]
    public void Dato_ausente_queda_por_confirmar_no_descartado()
    {
        var perfil = Base().Con("ventas_uf", (double?)null);
        Assert.Equal(Veredicto.PorConfirmar, Motor.Evaluar(P("corfo-credito-mipyme"), perfil).Veredicto);
    }

    [Fact]
    public void Un_incumplimiento_descarta_aunque_falten_otros_datos()
    {
        var perfil = Base().Con("ventas_uf", (double?)null).Con("al_dia", false);
        Assert.Equal(Veredicto.NoCumple, Motor.Evaluar(P("sercotec-crece"), perfil).Veredicto);
    }

    [Theory]
    [InlineData(199, Veredicto.NoCumple)]
    [InlineData(200, Veredicto.Cumple)]
    [InlineData(25000, Veredicto.Cumple)]
    [InlineData(25001, Veredicto.NoCumple)]
    public void Crece_ventas_entre_200_y_25000_uf(int ventas, Veredicto esperado) =>
        Assert.Equal(esperado, Motor.Evaluar(P("sercotec-crece"), Base().Con("ventas_uf", ventas)).Veredicto);

    [Fact]
    public void Semilla_es_para_quien_no_ha_iniciado_actividades()
    {
        var nuevo = Base().Con("iniciado_actividades", false);
        Assert.Equal(Veredicto.Cumple, Motor.Evaluar(P("sercotec-semilla-emprende"), nuevo).Veredicto);
        Assert.Equal(Veredicto.NoCumple, Motor.Evaluar(P("sercotec-semilla-emprende"), Base()).Veredicto);
    }

    [Theory]
    [InlineData(25, false, true)]    // joven de 18 a 29
    [InlineData(40, true, true)]     // mujer de 30 a 54 (el cálculo lo hace quien arma el perfil)
    public void Segmento_modo_empleo_se_usa_como_dato_calculado(int edad, bool mujer, bool segmento)
    {
        var perfil = Base().Con("iniciado_actividades", false).Con("sin_cotizaciones_6m", true).Con("segmento_modo_empleo", segmento).Con("edad", edad).Con("es_mujer", mujer);
        Assert.Equal(Veredicto.Cumple, Motor.Evaluar(P("sercotec-semilla-modo-empleo"), perfil).Veredicto);
    }

    [Fact]
    public void Regla_condicionada_aplica_solo_cuando_se_da_la_condicion()
    {
        const string json = """[{"id":"x","nombre":"x","entidad":"x","descripcion":"x","url":"https://x","montoAprox":"x","comoPostular":"x","vigencia":"x","revisado":"2026-01-01","reglas":[{"id":"r","campo":"ventas_uf","op":"gte","valor":200,"texto":"t","siFalla":"s","fuente":"https://x","cuando":{"campo":"antiguedad_meses","op":"gte","valor":12}}]}]""";
        var m = MotorElegibilidad.DesdeJson(json);
        var p = m.Catalogo[0];
        Assert.Equal(Veredicto.Cumple, m.Evaluar(p, new Perfil().Con("antiguedad_meses", 6).Con("ventas_uf", 10)).Veredicto);      // no aplica
        Assert.Equal(Veredicto.NoCumple, m.Evaluar(p, new Perfil().Con("antiguedad_meses", 12).Con("ventas_uf", 10)).Veredicto);  // aplica y falla
        Assert.Equal(Veredicto.PorConfirmar, m.Evaluar(p, new Perfil().Con("ventas_uf", 10)).Veredicto);               // no se sabe si aplica
    }

    [Theory]
    [InlineData("corfo-credito-mipyme")]
    [InlineData("corfo-garantia-pro-inversion")]
    [InlineData("sercotec-crece")]
    [InlineData("google-cloud-start")]
    public void Sin_inicio_de_actividades_no_califican_los_programas_para_negocios_formalizados(string id) =>
        Assert.Equal(Veredicto.NoCumple, Motor.Evaluar(P(id), Base().Con("iniciado_actividades", false)).Veredicto);

    [Fact]
    public void Radar_ordena_cumple_antes_que_por_confirmar_antes_que_descartado()
    {
        var orden = Motor.Radar(Base()).Select(r => r.Veredicto).ToList();
        Assert.Equal(orden.OrderBy(v => v).ToList(), orden);
    }

    [Fact]
    public void QueDesbloquea_cuenta_solo_programas_con_una_unica_falla()
    {
        var perfil = Base().Con("al_dia", false);
        var d = Motor.QueDesbloquea(perfil);
        Assert.Contains(d, x => x.SiFalla.Contains("al día") && x.Programas == 1);
    }

    [Fact]
    public void Catalogo_con_operador_desconocido_se_rechaza()
    {
        const string json = """[{"id":"x","nombre":"x","entidad":"x","descripcion":"x","url":"https://x","montoAprox":"x","comoPostular":"x","vigencia":"x","revisado":"2026-01-01","reglas":[{"id":"r","campo":"c","op":"cerca","valor":1,"texto":"t","siFalla":"s","fuente":"https://x"}]}]""";
        Assert.Throws<InvalidDataException>(() => MotorElegibilidad.DesdeJson(json));
    }

    [Theory]
    [InlineData("2026-08-04", EstadoPostulacion.Abierta)]   // el día del cierre aún se puede postular
    [InlineData("2026-08-05", EstadoPostulacion.Cerrada)]
    [InlineData("2026-05-01", EstadoPostulacion.Proxima)]
    public void Ventana_por_fechas_decide_si_esta_abierta(string hoy, EstadoPostulacion esperado) =>
        Assert.Equal(esperado, P("corfo-crea-y-valida").Ventana!.Estado(DateOnly.Parse(hoy)));

    [Fact]
    public void Programas_permanentes_siempre_estan_abiertos_y_los_externos_se_consultan_afuera()
    {
        Assert.Equal(EstadoPostulacion.Permanente, P("corfo-credito-mipyme").Ventana!.Estado(DateOnly.Parse("2030-01-01")));
        Assert.Equal(EstadoPostulacion.Desconocida, P("sercotec-crece").Ventana!.Estado(DateOnly.Parse("2026-10-19")));
    }
}

public class CalendarioSercotecTests
{
    // Recorte de la respuesta real del calendario de Sercotec (19-oct-2026).
    private const string Html = """
        <div id="contenedor1"><div id="nombre"><p><b>CONVOCATORIAS EN POSTULACI&#211;N</b></p></div><ul>
        <li><p class="inicio-btn" style="display: inline;">Inicio 24-08-2026 15:00</p><br>
        <a href="https://www.sercotec.cl/convocatoria/crece-region-x" target="_blank">CRECE REGI&#211;N X</a><br>
        <p onclick="window.open('https://www.sercotec.cl/convocatoria/crece-region-x')" class="postular">Postular</p><br>
        <p class="instrumento">Crece</p><p class="region">Regi&#243;n de Los Lagos</p></li>
        <li><p class="inicio-btn">Inicio 25-08-2026</p><a href="x">CRECE SOSTENIBLE MALO</a>
        <p onclick="window.open('http://evil.example.com/')" class="postular">Postular</p><p class="instrumento">Crece Sostenible</p><p class="region">Maule</p></li>
        </ul></div>
        <div id="contenedor2"><div id="nombre"><p><b>PR&#211;XIMAS CONVOCATORIAS</b></p></div><ul>
        <li><p class="inicio-btn">Inicio 23-10-2026 12:00</p><a href="www.sercotec.cl">CAPITAL SEMILLA EMPRENDE MAULE</a>
        <p class="instrumento">Emprende</p><p class="region">Regi&#243;n del Maule</p></li></ul></div>
        <div id="contenedor3"><div id="nombre"><p><b>ACTIVIDADES CENTROS DE NEGOCIOS</b></p></div><ul>
        <li><p class="inicio-btn">Inicio 19-10-2026</p><a href="x">Taller de Crece</a><p class="instrumento">Regi&#243;n Metropolitana</p><p class="region">Maip&#250;</p></li></ul></div>
        """;

    private static readonly MotorElegibilidad Motor = CatalogoFondos.Cargar();
    private static Ventana V(string id) => Motor.Catalogo.First(p => p.Id == id).Ventana!;

    [Fact]
    public void Lee_convocatorias_abiertas_y_proximas_y_descarta_actividades_y_enlaces_ajenos()
    {
        var c = CalendarioSercotec.Parsear(Html);
        Assert.Equal(3, c.Count);   // la abierta con enlace inválido se conserva, sin enlace
        Assert.Contains(c, x => x.Abierta && x.Region == "Región de Los Lagos" && x.UrlPostular == "https://www.sercotec.cl/convocatoria/crece-region-x");
        Assert.DoesNotContain(c, x => x.UrlPostular.Contains("evil"));
        Assert.DoesNotContain(c, x => x.Titulo.StartsWith("Taller"));
    }

    [Fact]
    public void Abierta_entrega_el_enlace_exacto_de_postular()
    {
        var r = CalendarioSercotec.Resolver(V("sercotec-crece"), CalendarioSercotec.Parsear(Html));
        Assert.Equal(EstadoPostulacion.Abierta, r.Estado);
        Assert.Equal("https://www.sercotec.cl/convocatoria/crece-region-x", r.Enlaces[0].Url);
    }

    [Fact]
    public void Crece_no_se_confunde_con_Crece_Sostenible()
    {
        var sostenible = CalendarioSercotec.Resolver(V("sercotec-crece-sostenible"), CalendarioSercotec.Parsear(Html));
        Assert.Equal(EstadoPostulacion.Abierta, sostenible.Estado);   // su aviso tenía un enlace inválido: abierta, sin enlace
        Assert.Empty(sostenible.Enlaces);
        Assert.Equal("https://www.sercotec.cl/convocatoria/crece-region-x", Assert.Single(CalendarioSercotec.Resolver(V("sercotec-crece"), CalendarioSercotec.Parsear(Html)).Enlaces).Url);
    }

    [Fact]
    public void Proxima_y_cerrada()
    {
        Assert.Equal(EstadoPostulacion.Proxima, CalendarioSercotec.Resolver(V("sercotec-semilla-emprende"), CalendarioSercotec.Parsear(Html)).Estado);
        Assert.Equal(EstadoPostulacion.Cerrada, CalendarioSercotec.Resolver(V("sercotec-pymes-globales"), CalendarioSercotec.Parsear(Html)).Estado);
    }

    [Fact]
    public void Sin_calendario_el_estado_es_desconocido_y_no_cerrado() =>
        Assert.Equal(EstadoPostulacion.Desconocida, CalendarioSercotec.Resolver(V("sercotec-crece"), null).Estado);

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Una_respuesta_vacia_no_lanza_una_excepcion(string respuesta) => Assert.Empty(CalendarioSercotec.Parsear(respuesta));

    [Fact]
    public void Lee_el_JSON_tal_como_lo_responde_la_direccion_del_calendario()
    {
        var json = System.Text.Json.JsonSerializer.Serialize(new { Codigo = 1, Mensaje = "", data = Html });
        var leidas = CalendarioSercotec.Parsear(json);
        Assert.Equal(3, leidas.Count);
        Assert.Equal(CalendarioSercotec.Parsear(Html), leidas);
    }

    [Theory]
    [InlineData("""{"Codigo":0,"Mensaje":"error"}""")]
    [InlineData("""{"data":null}""")]
    [InlineData("""{"data":""}""")]
    [InlineData("{cortado")]
    public void Un_JSON_sin_calendario_no_lanza_una_excepcion(string respuesta) => Assert.Empty(CalendarioSercotec.Parsear(respuesta));

    [Theory]
    [InlineData("<html><body>Sitio en mantención</body></html>")]
    [InlineData("""{"Codigo":0,"Mensaje":"error"}""")]
    [InlineData("")]
    public void Un_calendario_que_no_se_pudo_leer_da_estado_desconocido_y_no_cerrado(string respuesta) =>
        Assert.Equal(EstadoPostulacion.Desconocida, CalendarioSercotec.Resolver(V("sercotec-crece"), CalendarioSercotec.Parsear(respuesta)).Estado);

    [Theory]
    [InlineData("https://sercotec.cl/convocatoria/x", true)]
    [InlineData("https://www.sercotec.cl/convocatoria/x", true)]
    [InlineData("https://WWW.SERCOTEC.CL/convocatoria/x", true)]
    [InlineData("https://evilsercotec.cl/x", false)]
    [InlineData("https://sercotec.cl.example.com/x", false)]
    [InlineData("https://www.sercotec.cl@example.com/x", false)]
    [InlineData("http://www.sercotec.cl/x", false)]
    public void Solo_se_acepta_un_enlace_de_postulacion_del_dominio_de_Sercotec(string url, bool aceptado)
    {
        var html = $"<b>CONVOCATORIAS EN POSTULACI&#211;N</b><ul><li><a href=\"x\">CRECE</a><p onclick=\"window.open('{url}')\" class=\"postular\">Postular</p></li></ul>";
        Assert.Equal(aceptado ? url : "", Assert.Single(CalendarioSercotec.Parsear(html)).UrlPostular);   // un enlace que no pasa el filtro no se muestra
    }
}


public class ConvocatoriasFiaTests
{
    // Recorte de la respuesta real de https://www.fia.cl/wp-json/wp/v2/convocatorias (19-oct-2026).
    private const string Json = """
        [{"slug":"convocatoria-nacional-de-proyectos-de-innovacion-de-interes-privado-2026-linea-3-trl7-a-trl8",
          "link":"https://www.fia.cl/convocatorias/linea-3/",
          "title":{"rendered":"Convocatoria Nacional de Proyectos de Innovaci&#243;n de Inter&#233;s Privado 2026."},
          "content":{"rendered":"<h3>OBJETIVO</h3><p>Apoyar la implementaci&oacute;n.</p><h3>CALENDARIZACI&Oacute;N</h3><p>INICIO: <strong>28</strong> de julio de 2026</p><p>CIERRE: <strong>27</strong> de agosto de 2026 a las <strong>15:00</strong> horas</p><p>CIERRE: <strong>08</strong> de septiembre de 2026 a las 15:00 horas</p><h3>FORMA DE POSTULACI&Oacute;N</h3><p>A trav&eacute;s del siguiente link: <a href=\"https://convocatoria.fia.cl/\">https://convocatoria.fia.cl/</a></p>"}},
         {"slug":"licitacion-gira","link":"https://www.fia.cl/convocatorias/gira/","title":{"rendered":"Licitaci&oacute;n gira"},"content":{"rendered":"<p>Sin fechas</p>"}}]
        """;

    private static readonly MotorElegibilidad Motor = CatalogoFondos.Cargar();
    private static Ventana V => Motor.Catalogo.First(p => p.Id == "fia-proyectos-innovacion").Ventana!;

    [Fact]
    public void Lee_inicio_y_el_ultimo_cierre_y_el_enlace_de_postulacion()
    {
        var c = ConvocatoriasFia.Parsear(Json).First();
        Assert.Equal(new DateOnly(2026, 7, 28), c.Inicio);
        Assert.Equal(new DateOnly(2026, 9, 8), c.Cierre);          // vale el cierre ampliado
        Assert.Equal("https://convocatoria.fia.cl/", c.UrlPostulacion);
    }

    [Theory]
    [InlineData("https://fia.cl/postular", true)]
    [InlineData("https://convocatoria.fia.cl/", true)]
    [InlineData("https://sofia.cl/postular", false)]
    [InlineData("https://evilfia.cl/postular", false)]
    [InlineData("https://fia.cl.example.com/postular", false)]
    [InlineData("http://convocatoria.fia.cl/", false)]
    public void Solo_se_acepta_un_enlace_de_postulacion_del_dominio_de_FIA(string url, bool aceptado)
    {
        var json = $$$"""[{"slug":"x","link":"https://www.fia.cl/x","title":{"rendered":"x"},"content":{"rendered":"<p>FORMA DE POSTULACI&Oacute;N {{{url}}} </p>"}}]""";
        Assert.Equal(aceptado ? url : null, ConvocatoriasFia.Parsear(json).Single().UrlPostulacion);
    }

    private static IReadOnlyList<ConvocatoriaFia> ConContenido(string contenido) =>
        ConvocatoriasFia.Parsear($$$"""[{"slug":"x-linea-3","link":"https://www.fia.cl/x","title":{"rendered":"x"},"content":{"rendered":"{{{contenido}}}"}}]""");

    [Theory]
    [InlineData("30 de abril de 2027 a las 12:00 horas", "Postulación abierta hasta el 30-04-2027 a las 12:00 (hora de Chile).")]
    [InlineData("30 de abril de 2027, hasta las 17:30 horas", "Postulación abierta hasta el 30-04-2027 a las 17:30 (hora de Chile).")]
    [InlineData("30 de abril de 2027 a las <strong>13.00</strong> horas", "Postulación abierta hasta el 30-04-2027 a las 13:00 (hora de Chile).")]
    [InlineData("30 de abril de 2027", "Postulación abierta hasta el 30-04-2027.")]
    public void Muestra_la_hora_de_cierre_que_dicen_las_bases(string cierre, string esperado) =>
        Assert.Equal(esperado, ConvocatoriasFia.Resolver(V, ConContenido($"<p>CIERRE: {cierre}</p>"), new DateOnly(2027, 4, 30)).Texto);

    [Fact]
    public void No_muestra_abierta_la_convocatoria_si_el_dia_de_inicio_esta_partido_por_una_etiqueta()
    {
        var lista = ConContenido("<p><strong>INICIO</strong>: <strong>1</strong>3 de mayo de 2026</p>" +
            "<p><strong>CIERRE:</strong> <strong>28</strong> de julio de 2026, a las 15:00 horas</p>");
        Assert.Equal("La postulación abre el 13-05-2026.", ConvocatoriasFia.Resolver(V, lista, new DateOnly(2026, 5, 10)).Texto);
    }

    [Fact]
    public void Lee_el_dia_de_cierre_partido_entre_etiquetas_de_formato()
    {
        var c = ConContenido("<p>CIERRE: <b>2</b><span class='dia'><em>8</em></span> de julio de 2026 a las 15:00 horas</p>").Single();
        Assert.Equal(new DateOnly(2026, 7, 28), c.Cierre);
        Assert.Equal("15:00", c.HoraCierre);
    }

    [Theory]
    [InlineData("<br>")]
    [InlineData("</p><p>")]
    [InlineData(" ")]
    public void No_une_cifras_separadas_por_un_salto_o_un_espacio(string separador) =>
        Assert.Null(ConContenido($"<p>INICIO: 1{separador}3 de mayo de 2026</p>").Single().Inicio);

    [Fact]
    public void Lee_la_fecha_y_la_hora_con_espacio_antes_de_los_dos_puntos_de_cierre()
    {
        var c = ConContenido("<p>CIERRE : 27 de agosto de 2026 a las 15:00 horas</p>").Single();
        Assert.Equal(new DateOnly(2026, 8, 27), c.Cierre);
        Assert.Equal("15:00", c.HoraCierre);
    }

    [Fact]
    public void Con_espacio_antes_de_los_dos_puntos_de_inicio_no_aparece_abierta_antes_de_tiempo() =>
        Assert.Equal("La postulación abre el 13-05-2026.", ConvocatoriasFia.Resolver(V, ConContenido("<p><strong>INICIO</strong>: <strong>13</strong> de mayo de 2026</p><p><strong>CIERRE</strong>: <strong>28</strong> de julio de 2026, hasta las 15:00 horas</p>"), new DateOnly(2026, 5, 10)).Texto);

    [Fact]
    public void Con_ampliacion_de_plazo_vale_la_hora_del_ultimo_cierre()
    {
        var c = ConContenido("<p>CIERRE: 1 de abril de 2027 a las 15:00 horas</p><p>CIERRE: 8 de abril de 2027 a las 13:00 horas</p>").Single();
        Assert.Equal(new DateOnly(2027, 4, 8), c.Cierre);
        Assert.Equal("13:00", c.HoraCierre);
    }

    [Fact]
    public void Entrega_el_texto_oficial_por_apartados_para_mostrarlo_dentro_de_la_aplicacion()
    {
        var s = ConvocatoriasFia.Parsear(Json).First().Secciones!;
        Assert.Contains(s, x => x.Titulo == "OBJETIVO" && x.Texto.StartsWith("Apoyar la implementación"));
        Assert.Contains(s, x => x.Titulo.StartsWith("CALENDARIZACI") && x.Texto.Contains("28 de julio de 2026"));
        Assert.All(s, x => Assert.DoesNotContain("<", x.Texto));
    }

    [Fact]
    public void Lee_el_texto_oficial_de_una_pagina_de_programa_sin_duplicados()
    {
        const string html = """
            <header><h2>Quiero emprender</h2></header>
            <h1>Crece</h1><h2>&#191;Qu&#233; es?</h2><p>Subsidio para <b>crecer</b>.</p>
            <h2>&#191;Qui&#233;nes pueden acceder?</h2><p>Con inicio de actividades.</p><h2>Revisa las convocatorias</h2><p>otra cosa</p>
            <h1>Crece</h1><h2>&#191;Qu&#233; es?</h2><p>Subsidio duplicado para celular.</p>
            """;
        var s = PaginaOficial.Parsear(html);
        Assert.Equal(2, s.Count);
        Assert.Equal("Subsidio para crecer .", s[0].Texto);
        Assert.DoesNotContain(s, x => x.Texto.Contains("duplicado"));
    }

    [Fact]
    public void Los_programas_de_Sercotec_y_los_creditos_de_Corfo_indican_de_donde_leer_su_texto_oficial()
    {
        var m = CatalogoFondos.Cargar();
        Assert.All(m.Catalogo.Where(p => p.Entidad == "Sercotec"), p => Assert.StartsWith("https://www.sercotec.cl/", p.Ficha!.TextoOficialUrl));
        Assert.StartsWith("https://www.corfo.gob.cl/", m.Catalogo.First(p => p.Id == "corfo-credito-mipyme").Ficha!.TextoOficialUrl);
    }

    [Fact]
    public void Sin_consulta_o_sin_convocatoria_es_desconocido_no_cerrado()
    {
        Assert.Equal(EstadoPostulacion.Desconocida, ConvocatoriasFia.Resolver(V, null, new DateOnly(2026, 10, 19)).Estado);
        Assert.Equal(EstadoPostulacion.Desconocida, ConvocatoriasFia.Resolver(V, ConvocatoriasFia.Parsear("[]"), new DateOnly(2026, 10, 19)).Estado);
    }
}

public class FuentesNuevasTests
{
    private static readonly MotorElegibilidad Motor = CatalogoFondos.Cargar();
    private static Programa P(string id) => Motor.Catalogo.First(p => p.Id == id);

    [Fact]
    public void Estan_las_fuentes_nombradas_en_el_convenio_con_programas_verificados()
    {
        foreach (var entidad in new[] { "FOSIS", "INDAP", "ProChile", "Municipalidad de Providencia", "GORE RM" })
            Assert.Contains(Motor.Catalogo, p => p.Entidad == entidad);
        Assert.Equal(29, Motor.Catalogo.Count);
    }

    [Fact]
    public void Una_persona_con_negocio_formalizado_cumple_las_reglas_medibles_de_Emprendamos()
    {
        var perfil = new Perfil().Con("iniciado_actividades", true).Con("edad", 35);
        Assert.Equal(Veredicto.Cumple, Motor.Evaluar(P("fosis-emprendamos"), perfil).Veredicto);
        var sinInicio = new Perfil().Con("iniciado_actividades", false).Con("edad", 35);
        Assert.Equal(Veredicto.NoCumple, Motor.Evaluar(P("fosis-emprendamos"), sinInicio).Veredicto);
    }

    [Fact]
    public void El_HUB_Metropolitano_del_GORE_RM_esta_y_no_se_presenta_como_fondo_de_dinero()
    {
        var p = P("gore-hub-metropolitano");
        Assert.Equal("GORE RM", p.Entidad);
        Assert.StartsWith("Sin aporte en dinero", p.MontoAprox);
        Assert.Equal(Veredicto.Cumple, Motor.Evaluar(p, new Perfil()).Veredicto);
    }

    [Fact]
    public void Un_programa_sin_requisitos_medibles_no_se_descarta_y_tiene_afinidad_completa()
    {
        var r = Motor.Evaluar(P("providencia-comunidad-emprendepro"), new Perfil());
        Assert.Equal(Veredicto.Cumple, r.Veredicto);
        Assert.Equal(100, r.Afinidad);
    }

    [Fact]
    public void Las_convocatorias_ya_cerradas_se_informan_como_cerradas_con_su_fecha()
    {
        var hoy = new DateOnly(2026, 10, 20);
        Assert.Equal(EstadoPostulacion.Cerrada, P("fosis-emprendamos").Ventana!.Estado(hoy));
        Assert.Equal(EstadoPostulacion.Cerrada, P("fosis-emprendamos-semilla").Ventana!.Estado(hoy));
        Assert.Equal(EstadoPostulacion.Cerrada, P("prochile-concursos-exportacion").Ventana!.Estado(hoy));
        Assert.Equal(EstadoPostulacion.Cerrada, P("providencia-revive-barrio-mujer-emprende").Ventana!.Estado(hoy));
        Assert.Equal(EstadoPostulacion.Desconocida, P("indap-pdi").Ventana!.Estado(hoy)); // sin fechas oficiales: no se afirma nada
    }

    [Fact]
    public void Los_programas_agricolas_de_INDAP_exigen_actividad_agroalimentaria()
    {
        var sinAgro = new Perfil().Con("sector_agroalimentario", false);
        Assert.Equal(Veredicto.NoCumple, Motor.Evaluar(P("indap-pdi"), sinAgro).Veredicto);
        Assert.Equal(Veredicto.Cumple, Motor.Evaluar(P("indap-pdi"), new Perfil().Con("sector_agroalimentario", true)).Veredicto);
    }
}
