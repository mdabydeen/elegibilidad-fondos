using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Elegibilidad;

/// <summary>Una convocatoria publicada por FIA (Fundación para la Innovación Agraria) en su API pública de WordPress.</summary>
public record ConvocatoriaFia(string Titulo, string Slug, string Link, DateOnly? Inicio, DateOnly? Cierre, string? UrlPostulacion, IReadOnlyList<SeccionOficial>? Secciones = null)
{
    /// <summary>Hora de <see cref="Cierre"/> («15:00», hora de Chile) tal como la publica FIA; null si el texto no la dice.</summary>
    public string? HoraCierre { get; init; }
}

/// <summary>
/// Lee las convocatorias de FIA desde su API pública (<c>https://www.fia.cl/wp-json/wp/v2/convocatorias</c>), que trae el texto oficial con las fechas de INICIO y CIERRE
/// (si hubo ampliación de plazo, hay más de un CIERRE y vale el último) y el enlace de «FORMA DE POSTULACIÓN». No hace llamadas de red: quien usa la biblioteca descarga el JSON y se lo entrega.
/// </summary>
public static partial class ConvocatoriasFia
{
    private static readonly string[] Meses = ["enero", "febrero", "marzo", "abril", "mayo", "junio", "julio", "agosto", "septiembre", "octubre", "noviembre", "diciembre"];

    [GeneratedRegex(@"INICIO\s*:\s*(\d{1,2})\s*de\s+([A-Za-zñÑáéíóú]+)\s+de\s+(\d{4})", RegexOptions.IgnoreCase)] private static partial Regex InicioRx();
    [GeneratedRegex(@"CIERRE\s*:\s*(\d{1,2})\s*de\s+([A-Za-zñÑáéíóú]+)\s+de\s+(\d{4})(?:\s*,?\s*(?:a|hasta)\s+las\s+(\d{1,2}[:.]\d{2}))?", RegexOptions.IgnoreCase)] private static partial Regex CierreRx();
    [GeneratedRegex(@"FORMA DE POSTULACI[ÓO]N.*?(https?://[^\s<>""']+)", RegexOptions.IgnoreCase | RegexOptions.Singleline)] private static partial Regex UrlRx();
    [GeneratedRegex(@"<(script|style)[^>]*>.*?</\1>", RegexOptions.Singleline | RegexOptions.IgnoreCase)] private static partial Regex ScriptRx();
    [GeneratedRegex(@"<[^>]+>")] private static partial Regex TagRx();
    [GeneratedRegex(@"(?<=\d)(?:</?(?:strong|b|em|i|span)(?:\s[^>]*)?>)+(?=\d)", RegexOptions.IgnoreCase)]
    private static partial Regex FormatoEntreCifrasRx();
    [GeneratedRegex(@"\s+")] private static partial Regex EspaciosRx();
    [GeneratedRegex(@"<h[1-6][^>]*>(.*?)</h[1-6]>", RegexOptions.Singleline | RegexOptions.IgnoreCase)] private static partial Regex EncabezadoRx();

    private static string Limpio(string html) => EspaciosRx().Replace(WebUtility.HtmlDecode(TagRx().Replace(html, " ")), " ").Trim();

    /// <summary>Divide el texto de la convocatoria por sus encabezados. Cada apartado se recorta a 1.500 caracteres y se devuelven como máximo 10, para mostrarlos tal cual dentro de la aplicación.</summary>
    private static IReadOnlyList<SeccionOficial> Secciones(string html)
    {
        var res = new List<SeccionOficial>();
        var marcas = EncabezadoRx().Matches(html);
        for (int i = 0; i < marcas.Count && res.Count < 10; i++)
        {
            var ini = marcas[i].Index + marcas[i].Length;
            var fin = i + 1 < marcas.Count ? marcas[i + 1].Index : html.Length;
            var titulo = Limpio(marcas[i].Groups[1].Value);
            var texto = Limpio(html[ini..fin]);
            if (titulo.Length == 0 || texto.Length == 0) continue;
            res.Add(new SeccionOficial(titulo, texto.Length > 1500 ? texto[..1500] + "…" : texto));
        }
        return res;
    }

    private static DateOnly? Fecha(Match m)
    {
        if (!m.Success) return null;
        var nombre = m.Groups[2].Value.ToLowerInvariant();
        var mes = Array.IndexOf(Meses, nombre == "setiembre" ? "septiembre" : nombre); // «setiembre» también es válido y se usa en Chile
        // Un día que el mes no tiene («31 de junio», «0 de junio») es una fecha ilegible: no debe lanzar y perder toda la lista.
        return mes >= 0 && int.TryParse(m.Groups[1].Value, out var d) && int.TryParse(m.Groups[3].Value, out var y) && y is >= 1 and <= 9999 && d >= 1 && d <= DateTime.DaysInMonth(y, mes + 1)
            ? new DateOnly(y, mes + 1, d) : null;
    }

    /// <summary>Interpreta la respuesta JSON (una lista de convocatorias con <c>title.rendered</c>, <c>slug</c>, <c>link</c> y <c>content.rendered</c>).</summary>
    public static IReadOnlyList<ConvocatoriaFia> Parsear(string json)
    {
        var res = new List<ConvocatoriaFia>();
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Array) return res;
        foreach (var e in doc.RootElement.EnumerateArray())
        {
            string Texto(string a, string b) => e.TryGetProperty(a, out var x) && x.TryGetProperty(b, out var y) ? y.GetString() ?? "" : "";
            var titulo = WebUtility.HtmlDecode(TagRx().Replace(Texto("title", "rendered"), "")).Trim();
            var html = ScriptRx().Replace(Texto("content", "rendered"), " ");
            // En «<strong>1</strong>3» el formato no separa las cifras. Los saltos y los espacios sí.
            var fechas = Limpio(FormatoEntreCifrasRx().Replace(html, ""));
            // Con ampliación de plazo hay más de un cierre: vale la fecha más tardía (si se repite, la última publicada), con su hora.
            var cierre = CierreRx().Matches(fechas).Select(x => (Fecha: Fecha(x), Hora: x.Groups[4].Success ? x.Groups[4].Value.Replace('.', ':') : null))
                .Where(x => x.Fecha is not null).OrderBy(x => x.Fecha).LastOrDefault();
            var url = UrlRx().Match(Limpio(html)) is { Success: true } m ? m.Groups[1].Value.TrimEnd('.', ',', ')') : null;
            if (url is not null && !EnlaceOficial.Es(url, "fia.cl")) url = null;
            res.Add(new ConvocatoriaFia(titulo, e.TryGetProperty("slug", out var s) ? s.GetString() ?? "" : "", e.TryGetProperty("link", out var l) ? l.GetString() ?? "" : "",
                Fecha(InicioRx().Match(fechas)), cierre.Fecha, url, Secciones(html)) { HoraCierre = cierre.Hora });
        }
        return res;
    }

    /// <summary>¿Esta convocatoria es del programa descrito por la ventana? Se busca alguna de las claves en la dirección (slug) o el título.</summary>
    public static bool Coincide(ConvocatoriaFia c, Ventana v) =>
        (v.Claves ?? []).Any(k => (c.Slug + " " + c.Titulo).ToLowerInvariant().Contains(k.ToLowerInvariant()));

    /// <summary>
    /// Estado de un programa de tipo «fia»: se busca la convocatoria cuyo título o dirección contiene alguna de las claves y se compara con <paramref name="hoy"/> (hora de Chile).
    /// El cierre vale hasta el final de ese día. Sin lista (no se pudo consultar) o sin convocatoria encontrada el estado es «Desconocida»: no se marca como cerrado por no haber podido mirar.
    /// </summary>
    public static EstadoPlazo Resolver(Ventana v, IReadOnlyList<ConvocatoriaFia>? lista, DateOnly hoy)
    {
        if (lista is null) return new(EstadoPostulacion.Desconocida, "No pudimos consultar hoy las convocatorias de FIA. Confirma las fechas en su sitio.", []);
        // Con más de una convocatoria del programa: primero la abierta hoy (la que cierra antes), después la próxima que abre antes y,
        // si no hay ninguna, la que cerró más recientemente.
        var c = lista.Where(x => x.Cierre is not null && Coincide(x, v))
                     .OrderBy(x => x.Inicio is { } i && hoy < i ? 1 : hoy <= x.Cierre!.Value ? 0 : 2)
                     .ThenBy(x => x.Inicio is { } i && hoy < i ? (DateOnly?)i : null)
                     .ThenBy(x => hoy <= x.Cierre!.Value ? x.Cierre : null)
                     .ThenByDescending(x => x.Cierre).FirstOrDefault();
        if (c is null) return new(EstadoPostulacion.Desconocida, "No encontramos esta convocatoria en el sitio de FIA.", []);
        var enlaces = new List<Enlace>();
        if (c.UrlPostulacion is not null) enlaces.Add(new Enlace("Ir a postular en la plataforma de FIA", c.UrlPostulacion));
        if (c.Link.StartsWith("https://", StringComparison.Ordinal)) enlaces.Add(new Enlace("Bases y detalle de la convocatoria (FIA)", c.Link));
        if (c.Inicio is { } i && hoy < i) return new(EstadoPostulacion.Proxima, $"La postulación abre el {i:dd-MM-yyyy}.", enlaces, c.Secciones);
        var hora = c.HoraCierre is null ? "" : $" a las {c.HoraCierre} (hora de Chile)";
        if (hoy <= c.Cierre!.Value) return new(EstadoPostulacion.Abierta, $"Postulación abierta hasta el {c.Cierre:dd-MM-yyyy}{hora}.", enlaces, c.Secciones);
        return new(EstadoPostulacion.Cerrada, $"Fuera de plazo: la postulación cerró el {c.Cierre:dd-MM-yyyy}.", enlaces, c.Secciones);
    }
}
