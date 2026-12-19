using Elegibilidad;
using Xunit;

/// <summary>Fechas de FIA que no existen o que usan otra grafía (issue #13).</summary>
public class FiaFechasTests
{
    private static string Convocatoria(string slug, string contenido) =>
        $$$"""{"slug":"{{{slug}}}","link":"https://www.fia.cl/{{{slug}}}","title":{"rendered":"{{{slug}}}"},"content":{"rendered":"{{{contenido}}}"}}""";

    [Theory]
    [InlineData("31 de junio de 2027")]
    [InlineData("0 de junio de 2027")]
    [InlineData("29 de febrero de 2027")]
    public void Una_fecha_que_no_existe_no_tumba_la_lista_y_se_lee_como_ilegible(string fecha)
    {
        var lista = ConvocatoriasFia.Parsear("[" + Convocatoria("a", $"<p>INICIO: 1 de marzo de 2027</p><p>CIERRE: {fecha}</p>") + "," + Convocatoria("b", "<p>CIERRE: 30 de abril de 2027</p>") + "]");
        Assert.Equal(2, lista.Count);
        Assert.Equal(new DateOnly(2027, 3, 1), lista[0].Inicio);
        Assert.Null(lista[0].Cierre);
        Assert.Equal(new DateOnly(2027, 4, 30), lista[1].Cierre);
    }

    [Fact]
    public void Lee_setiembre_como_septiembre()
    {
        var c = ConvocatoriasFia.Parsear("[" + Convocatoria("a", "<p>INICIO: 1 de setiembre de 2027</p><p>CIERRE: 30 de Setiembre de 2027 a las 15:00 horas</p>") + "]").Single();
        Assert.Equal(new DateOnly(2027, 9, 1), c.Inicio);
        Assert.Equal(new DateOnly(2027, 9, 30), c.Cierre);
    }
}
