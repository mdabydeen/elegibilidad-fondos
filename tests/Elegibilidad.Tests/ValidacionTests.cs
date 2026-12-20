using Elegibilidad;
using Xunit;

/// <summary>Validación del catálogo al cargarlo, lógica de tres valores de las reglas condicionadas, versión del catálogo y vigencia de las revisiones.</summary>
public class ValidacionTests
{
    // Un catálogo mínimo válido, con una regla ajustable, para probar cada validación por separado.
    private static string Prog(string id = "p1", string reglas = "", string revisado = "2026-10-20") =>
        $$$"""
        {"id":"{{{id}}}","nombre":"Programa","entidad":"Entidad","descripcion":"d","url":"https://x.cl","montoAprox":"m","comoPostular":"c","vigencia":"v","revisado":"{{{revisado}}}","reglas":[{{{reglas}}}]}
        """;

    private static string Json(string reglas = "", string id = "p1", string revisado = "2026-10-20") => "[" + Prog(id, reglas, revisado) + "]";

    private static string Regla(string id = "r1", string campo = "es_mujer", string op = "eq", string valor = "1", string cuando = "") =>
        $$$"""{"id":"{{{id}}}","campo":"{{{campo}}}","op":"{{{op}}}","valor":{{{valor}}},"texto":"t","siFalla":"s","fuente":"https://x.cl"{{{cuando}}}}""";

    [Fact]
    public void Un_campo_de_perfil_mal_escrito_se_rechaza_al_cargar()
    {
        var ex = Assert.Throws<InvalidDataException>(() => MotorElegibilidad.DesdeJson(Json(Regla(campo: "es_mujr"))));
        Assert.Contains("es_mujr", ex.Message);
        Assert.Contains("p1/r1", ex.Message);
    }

    [Fact]
    public void Un_campo_mal_escrito_en_cuando_tambien_se_rechaza()
    {
        var cuando = ""","cuando":{"campo":"edadd","op":"gte","valor":18}""";
        var ex = Assert.Throws<InvalidDataException>(() => MotorElegibilidad.DesdeJson(Json(Regla(cuando: cuando))));
        Assert.Contains("edadd", ex.Message);
    }

    [Fact]
    public void Se_rechazan_programas_y_reglas_repetidos_y_fechas_invalidas()
    {
        Assert.Throws<InvalidDataException>(() => MotorElegibilidad.DesdeJson("[" + Prog("p1") + "," + Prog("p1") + "]"));
        Assert.Throws<InvalidDataException>(() => MotorElegibilidad.DesdeJson(Json(Regla("r1") + "," + Regla("r1"))));
        Assert.Throws<InvalidDataException>(() => MotorElegibilidad.DesdeJson(Json(Regla(), revisado: "mañana")));
    }

    [Fact]
    public void Se_rechaza_una_apertura_del_catalogo_posterior_a_su_revision()
    {
        string ConVentana(string abre) =>
            "[" + Prog().Replace("\"reglas\":[]", "\"reglas\":[],\"ventana\":{\"tipo\":\"fechas\",\"abre\":\"" + abre + "\",\"cierra\":\"2027-04-30\"}") + "]";
        var ex = Assert.Throws<InvalidDataException>(() => MotorElegibilidad.DesdeJson(ConVentana("2027-03-15")));
        Assert.Contains("p1", ex.Message);
        Assert.Contains("2027-03-15", ex.Message);
        MotorElegibilidad.DesdeJson(ConVentana("2026-10-20")); // el mismo día de la revisión se acepta
    }

    // Un programa con la ventana dada (JSON del objeto «ventana»), para las validaciones de la ventana (issue #15).
    private static string ConVentanaJson(string ventana) =>
        "[" + Prog().Replace("\"reglas\":[]", "\"reglas\":[],\"ventana\":" + ventana) + "]";

    [Fact]
    public void Una_ventana_con_apertura_ilegible_se_rechaza_en_vez_de_dar_Abierta()
    {
        var ex = Assert.Throws<InvalidDataException>(() => MotorElegibilidad.DesdeJson(
            ConVentanaJson("""{"tipo":"fechas","abre":"2027-13-40","cierra":"2026-12-01"}""")));
        Assert.Contains("p1", ex.Message);
        Assert.Contains("2027-13-40", ex.Message);
    }

    [Fact]
    public void Un_cierre_ilegible_se_rechaza()
    {
        var ex = Assert.Throws<InvalidDataException>(() => MotorElegibilidad.DesdeJson(
            ConVentanaJson("""{"tipo":"fechas","abre":"2026-09-01","cierra":"31/12/2026"}""")));
        Assert.Contains("p1", ex.Message);
        Assert.Contains("31/12/2026", ex.Message);
    }

    [Fact]
    public void Un_tipo_de_ventana_mal_escrito_se_rechaza()
    {
        var ex = Assert.Throws<InvalidDataException>(() => MotorElegibilidad.DesdeJson(
            ConVentanaJson("""{"tipo":"fecha","abre":"2026-09-01","cierra":"2026-12-01"}""")));
        Assert.Contains("p1", ex.Message);
        Assert.Contains("fecha", ex.Message);
    }

    [Theory]
    [InlineData("fechas")]
    [InlineData("fia")]
    [InlineData("externo")]
    [InlineData("permanente")]
    public void Los_cuatro_tipos_de_ventana_se_aceptan(string tipo) =>
        MotorElegibilidad.DesdeJson(ConVentanaJson($$$"""{"tipo":"{{{tipo}}}"}"""));

    [Fact]
    public void Una_ventana_que_cierra_antes_de_abrir_se_rechaza()
    {
        var ex = Assert.Throws<InvalidDataException>(() => MotorElegibilidad.DesdeJson(
            ConVentanaJson("""{"tipo":"fechas","abre":"2026-09-01","cierra":"2026-08-01"}""")));
        Assert.Contains("p1", ex.Message);
        MotorElegibilidad.DesdeJson(ConVentanaJson("""{"tipo":"fechas","abre":"2026-08-01","cierra":"2026-08-01"}""")); // abre == cierra se acepta
    }

    [Fact]
    public void Un_programa_sin_reglas_da_InvalidDataException_y_la_lista_vacia_sigue_valiendo()
    {
        var sinReglas = """[{"id":"p1","nombre":"P","revisado":"2026-10-20"}]""";
        var ex = Assert.Throws<InvalidDataException>(() => MotorElegibilidad.DesdeJson(sinReglas));
        Assert.Contains("p1", ex.Message);
        Assert.Empty(MotorElegibilidad.DesdeJson(Json()).Catalogo[0].Reglas);
    }

    [Fact]
    public void Un_programa_sin_id_o_con_id_vacio_se_rechaza_con_un_mensaje_que_lo_dice()
    {
        var nulo = """[{"id":null,"nombre":"Sin id","revisado":"2026-10-20","reglas":[]}]""";
        var ex = Assert.Throws<InvalidDataException>(() => MotorElegibilidad.DesdeJson(nulo));
        Assert.Contains("Sin id", ex.Message);
        Assert.Throws<InvalidDataException>(() => MotorElegibilidad.DesdeJson(Json(id: "  ")));
    }

    [Theory]
    [InlineData("id")]
    [InlineData("fuente")]
    [InlineData("texto")]
    [InlineData("siFalla")]
    public void Una_regla_sin_un_campo_obligatorio_se_rechaza_nombrando_programa_y_campo(string campo)
    {
        var sin = Regla().Replace($"\"{campo}\":", $"\"x{campo}\":"); // el campo no viene
        var ex = Assert.Throws<InvalidDataException>(() => MotorElegibilidad.DesdeJson(Json(sin)));
        Assert.Contains("p1", ex.Message);
        Assert.Contains(campo, ex.Message);

        var valor = new Dictionary<string, string> { ["id"] = "r1", ["fuente"] = "https://x.cl", ["texto"] = "t", ["siFalla"] = "s" }[campo];
        var vacio = Regla().Replace($"\"{campo}\":\"{valor}\"", $"\"{campo}\":\" \""); // el campo viene en blanco
        Assert.Throws<InvalidDataException>(() => MotorElegibilidad.DesdeJson(Json(vacio)));
    }

    [Fact]
    public void Un_catalogo_sin_ficha_ni_ventana_sigue_cargando()
    {
        var p = MotorElegibilidad.DesdeJson(Json(Regla())).Catalogo.Single();
        Assert.Null(p.Ficha);
        Assert.Null(p.Ventana);
    }

    [Fact]
    public void Las_29_fichas_actuales_pasan_las_validaciones()
    {
        var motor = CatalogoFondos.Cargar();
        Assert.Equal(29, motor.Catalogo.Count);
        Assert.All(motor.Catalogo, p =>
        {
            Assert.False(string.IsNullOrWhiteSpace(p.Id));
            Assert.All(p.Reglas, r => Assert.All(new[] { r.Id, r.Fuente, r.Texto, r.SiFalla }, c => Assert.False(string.IsNullOrWhiteSpace(c))));
        });
    }

    [Fact]
    public void Todos_los_campos_del_catalogo_real_son_conocidos()
    {
        var motor = CatalogoFondos.Cargar(); // si hubiera un campo desconocido, Cargar() ya habría fallado
        var usados = motor.Catalogo.SelectMany(p => p.Reglas).SelectMany(r => new[] { r.Campo }.Concat(r.Cuando is { } c ? [c.Campo] : [])).Distinct();
        Assert.All(usados, c => Assert.Contains(c, Perfil.CamposConocidos));
    }

    // «Si (edad >= 30) entonces ventas_uf >= 100»: la condición es la edad.
    private static Regla Condicionada() => new("r", "ventas_uf", "gte", 100, "t", "s", "f", new Regla.Condicion("edad", "gte", 30));

    [Fact]
    public void Condicion_desconocida_pero_regla_ya_cumplida_es_cumple()
    {
        var perfil = new Perfil().Con("ventas_uf", 500.0); // la edad no se sabe
        Assert.Equal(Veredicto.Cumple, MotorElegibilidad.EvaluarRegla(Condicionada(), perfil));
    }

    [Fact]
    public void Condicion_desconocida_y_regla_incumplida_o_desconocida_queda_por_confirmar()
    {
        Assert.Equal(Veredicto.PorConfirmar, MotorElegibilidad.EvaluarRegla(Condicionada(), new Perfil().Con("ventas_uf", 10.0)));
        Assert.Equal(Veredicto.PorConfirmar, MotorElegibilidad.EvaluarRegla(Condicionada(), new Perfil()));
    }

    [Fact]
    public void Condicion_conocida_se_comporta_como_antes()
    {
        Assert.Equal(Veredicto.Cumple, MotorElegibilidad.EvaluarRegla(Condicionada(), new Perfil().Con("edad", 20.0).Con("ventas_uf", 1.0))); // no aplica
        Assert.Equal(Veredicto.NoCumple, MotorElegibilidad.EvaluarRegla(Condicionada(), new Perfil().Con("edad", 40.0).Con("ventas_uf", 1.0)));
        Assert.Equal(Veredicto.Cumple, MotorElegibilidad.EvaluarRegla(Condicionada(), new Perfil().Con("edad", 40.0).Con("ventas_uf", 200.0)));
    }

    [Fact]
    public void La_version_del_catalogo_es_estable_y_cambia_con_el_contenido()
    {
        var a = MotorElegibilidad.DesdeJson(Json(Regla()));
        Assert.Equal(12, a.VersionCatalogo.Length);
        Assert.Equal(a.VersionCatalogo, MotorElegibilidad.DesdeJson(Json(Regla())).VersionCatalogo);
        Assert.Equal(a.VersionCatalogo, MotorElegibilidad.DesdeJson(Json(Regla()).Replace("\n", "\r\n")).VersionCatalogo); // Windows y Linux dan lo mismo
        Assert.NotEqual(a.VersionCatalogo, MotorElegibilidad.DesdeJson(Json(Regla(valor: "0"))).VersionCatalogo);
        Assert.Equal(12, CatalogoFondos.Cargar().VersionCatalogo.Length);
    }

    [Fact]
    public void Las_revisiones_vencen_al_ano_y_se_avisa_con_anticipacion()
    {
        var motor = MotorElegibilidad.DesdeJson(Json(Regla(), revisado: "2026-01-10"));
        var vence = new DateOnly(2027, 1, 10);
        Assert.Empty(motor.RevisionesPendientes(new DateOnly(2026, 12, 1)));
        Assert.Empty(motor.RevisionesPendientes(vence.AddDays(-31), avisarDiasAntes: 30));
        var aviso = Assert.Single(motor.RevisionesPendientes(vence.AddDays(-30), avisarDiasAntes: 30));
        Assert.Equal(30, aviso.DiasRestantes);
        Assert.Equal(vence, aviso.Vence);
        var vencido = Assert.Single(motor.RevisionesPendientes(vence.AddDays(5)));
        Assert.Equal(-5, vencido.DiasRestantes);
    }

    [Fact]
    public void Un_programa_sin_reglas_se_marca_como_sin_requisitos_medibles()
    {
        var sin = MotorElegibilidad.DesdeJson(Json());
        var r = sin.Evaluar(sin.Catalogo[0], new Perfil());
        Assert.True(r.SinRequisitosMedibles);
        Assert.Equal(Veredicto.Cumple, r.Veredicto);
        var con = MotorElegibilidad.DesdeJson(Json(Regla()));
        Assert.False(con.Evaluar(con.Catalogo[0], new Perfil()).SinRequisitosMedibles);
    }

    /// <summary>
    /// Alerta de vigencia: se ejecuta cada semana desde GitHub (workflow «Vigencia»), no en cada cambio, porque depende de la fecha de hoy y no del código.
    /// Falla 30 días antes de que venza la revisión de algún programa, para volver a compararlo con sus bases oficiales.
    /// </summary>
    [Fact]
    [Trait("Category", "Vigencia")]
    public void Ninguna_revision_esta_vencida_ni_vence_en_30_dias()
    {
        var pendientes = CatalogoFondos.Cargar().RevisionesPendientes(DateOnly.FromDateTime(DateTime.UtcNow), avisarDiasAntes: 30);
        Assert.True(pendientes.Count == 0,
            "Revisar contra las bases oficiales: " + string.Join("; ", pendientes.Select(x => $"{x.Programa.Id} (revisado {x.Programa.Revisado}, " + (x.DiasRestantes < 0 ? $"venció hace {-x.DiasRestantes} días" : $"vence en {x.DiasRestantes} días") + ")")));
    }
}
