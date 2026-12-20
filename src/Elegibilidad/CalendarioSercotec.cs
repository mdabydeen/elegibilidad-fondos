using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Elegibilidad;

/// <summary>Una convocatoria del calendario oficial de Sercotec («Disponibles en tu región»).</summary>
public record ConvocatoriaSercotec(string Titulo, string Instrumento, string Region, string Inicio, string UrlPostular, bool Abierta);

/// <summary>Resultado de comprobar el plazo de postulación de un programa.</summary>
public record EstadoPlazo(EstadoPostulacion Estado, string Texto, IReadOnlyList<Enlace> Enlaces, IReadOnlyList<SeccionOficial>? Detalle = null);

/// <summary>
/// Lee el calendario público de Sercotec (la respuesta de <c>widgetsercotec.sercotec.cl/Calendario/TraerInformacion/?region=0&amp;tipoInstrumento=0</c>:
/// un JSON con el HTML en <c>data</c>; también se acepta ese HTML ya extraído) y decide si un programa tiene convocatorias abiertas.
/// No hace llamadas de red: quien usa la biblioteca descarga la respuesta y se la entrega.
/// Cada convocatoria abierta trae el enlace exacto de «Postular».
/// </summary>
public static partial class CalendarioSercotec
{
    [GeneratedRegex(@"<li>(.*?)</li>", RegexOptions.Singleline)] private static partial Regex ItemRx();
    [GeneratedRegex(@"class=""inicio-btn""[^>]*>\s*Inicio\s+([^<]+?)\s*<")] private static partial Regex InicioRx();
    [GeneratedRegex(@"<a href=""[^""]*""[^>]*>([^<]+)</a>")] private static partial Regex TituloRx();
    [GeneratedRegex(@"class=""postular""")] private static partial Regex PostularRx();
    [GeneratedRegex(@"window\.open\('([^']+)'\)")] private static partial Regex UrlPostularRx();
    [GeneratedRegex(@"class=""instrumento"">([^<]*)<")] private static partial Regex InstrumentoRx();
    [GeneratedRegex(@"class=""region"">([^<]*)<")] private static partial Regex RegionRx();

    /// <summary>Solo se leen los bloques «en postulación» y «próximas»; los de actividades (charlas, talleres) no son convocatorias. Un enlace de postulación que no sea https de sercotec.cl se descarta, pero la convocatoria se conserva como abierta con <c>UrlPostular</c> vacío.</summary>
    public static IReadOnlyList<ConvocatoriaSercotec> Parsear(string html)
    {
        var res = new List<ConvocatoriaSercotec>();
        if (html.TrimStart().StartsWith('{')) html = HtmlDelJson(html);
        if (string.IsNullOrWhiteSpace(html)) return res;
        int iAbiertas = html.IndexOf("CONVOCATORIAS EN POSTULACI", StringComparison.Ordinal);
        int iProximas = html.IndexOf("CONVOCATORIAS</b>", Math.Max(iAbiertas, 0) + 1, StringComparison.Ordinal);
        int iActividades = html.IndexOf("ACTIVIDADES CENTROS", StringComparison.Ordinal);

        void Leer(string tramo, bool abierta)
        {
            foreach (Match m in ItemRx().Matches(tramo))
            {
                var li = m.Groups[1].Value;
                var titulo = TituloRx().Match(li);
                if (!titulo.Success) continue;
                var url = abierta && PostularRx().IsMatch(li) ? UrlPostularRx().Match(li).Groups[1].Value : "";
                if (abierta && !EnlaceOficial.Es(url, "sercotec.cl")) url = "";   // la convocatoria sigue abierta, sin enlace
                var inicio = InicioRx().Match(li);
                res.Add(new ConvocatoriaSercotec(WebUtility.HtmlDecode(titulo.Groups[1].Value).Trim(), WebUtility.HtmlDecode(InstrumentoRx().Match(li).Groups[1].Value).Trim(),
                    WebUtility.HtmlDecode(RegionRx().Match(li).Groups[1].Value).Trim(), inicio.Success ? inicio.Groups[1].Value.Trim() : "", url, abierta));
            }
        }

        if (iAbiertas >= 0)
        {
            var topes = new[] { iProximas, iActividades }.Where(i => i > iAbiertas).DefaultIfEmpty(html.Length);
            Leer(html[iAbiertas..topes.Min()], true);
        }
        if (iProximas >= 0) Leer(html[iProximas..(iActividades > iProximas ? iActividades : html.Length)], false);
        return res;
    }

    /// <summary>El HTML que viene en <c>data</c>. Un JSON que no se puede leer o que no trae ese texto se trata como una respuesta vacía.</summary>
    private static string HtmlDelJson(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.TryGetProperty("data", out var d) && d.ValueKind == JsonValueKind.String ? d.GetString() ?? "" : "";
        }
        catch (JsonException) { return ""; }
    }

    private static string Normalizar(string s)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var ch in s.Normalize(System.Text.NormalizationForm.FormD))
            if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(ch) != System.Globalization.UnicodeCategory.NonSpacingMark) sb.Append(ch);
        return sb.ToString().ToLowerInvariant();
    }

    /// <summary>¿Esta convocatoria es del programa descrito por la ventana? Se compara el título y el instrumento con las claves (y exclusiones) del catálogo.</summary>
    public static bool Coincide(ConvocatoriaSercotec c, Ventana v)
    {
        var t = Normalizar(c.Titulo + " " + c.Instrumento);
        return (v.Claves ?? []).Any(k => t.Contains(Normalizar(k))) && !(v.Excluir ?? []).Any(k => t.Contains(Normalizar(k)));
    }

    /// <summary>
    /// Estado de un programa de tipo «externo». Con <paramref name="calendario"/> nulo (no se pudo consultar) o sin ninguna convocatoria de ningún programa
    /// (lo más probable es que no se haya podido leer: página de mantención, formato cambiado) el estado es «Desconocida»: nunca se marca como cerrado por no haber podido mirar.
    /// </summary>
    public static EstadoPlazo Resolver(Ventana v, IReadOnlyList<ConvocatoriaSercotec>? calendario)
    {
        if (calendario is null)
            return new(EstadoPostulacion.Desconocida, "No pudimos consultar hoy el calendario de Sercotec. Confirma las fechas en su sitio.", []);
        if (calendario.Count == 0)
            return new(EstadoPostulacion.Desconocida, "No pudimos leer convocatorias en el calendario de Sercotec. Confirma las fechas en su sitio.", []);
        var mias = calendario.Where(c => Coincide(c, v)).ToList();
        var abiertas = mias.Where(c => c.Abierta).ToList();
        if (abiertas.Count > 0)
        {
            var conEnlace = abiertas.Where(c => c.UrlPostular.Length > 0).ToList();
            var aviso = conEnlace.Count < abiertas.Count ? " Confirma en el sitio de Sercotec cómo postular a las que no tienen enlace." : "";
            return new(EstadoPostulacion.Abierta, $"Hay {abiertas.Count} convocatoria(s) abierta(s) en el calendario oficial de Sercotec.{aviso}",
                conEnlace.Select(c => new Enlace($"Postular · {c.Region}" + (c.Titulo.Length > 0 ? $" · {c.Titulo}" : ""), c.UrlPostular)).ToList());
        }
        // La próxima es la que abre antes en todo el país (el perfil no tiene región). Las de fecha ilegible van al final; a igual fecha, gana la primera del HTML.
        var proximas = mias.Where(c => !c.Abierta).Select(c => (C: c, Inicio: AvisosBases.InicioSercotec(c.Inicio)))
            .OrderBy(x => x.Inicio is null).ThenBy(x => x.Inicio).ToList();
        if (proximas.Count > 0)
        {
            var proxima = proximas[0].C;
            var otras = proximas.Skip(1).Where(x => x.Inicio is not null && x.C.Region != proxima.Region).Select(x => x.C.Region).Distinct().Count();
            var mas = otras switch { 0 => "", 1 => " 1 región más tiene fecha.", _ => $" {otras} regiones más tienen fecha." };
            return new(EstadoPostulacion.Proxima, $"Próxima convocatoria: abre el {proxima.Inicio} ({proxima.Region}).{mas}", []);
        }
        return new(EstadoPostulacion.Cerrada, "Fuera de plazo: no hay convocatorias abiertas de este programa en el calendario oficial de Sercotec.", []);
    }
}
