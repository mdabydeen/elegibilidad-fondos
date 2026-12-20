using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Elegibilidad;

/// <summary>Resultado de una regla o de un programa completo. «PorConfirmar» es lo que distingue este motor de un simple sí/no: falta un dato, no es un descarte.</summary>
public enum Veredicto { Cumple, NoCumple, PorConfirmar }

/// <summary>
/// Una condición de un programa, escrita como datos (fondos.json) y no como código, para que la revise y la cambie quien conoce las bases.
/// <paramref name="Campo"/> es una clave del perfil (ver <see cref="Perfil"/>). <paramref name="Op"/>: eq, gte, lte, gt, lt.
/// <paramref name="Cuando"/> hace que la regla solo aplique si se cumple esa otra condición (por ejemplo, las ventas mínimas de Crece dependen de la antigüedad).
/// <paramref name="Texto"/> es lo que ve la empresa cuando la regla se cumple o hace falta; <paramref name="SiFalla"/> explica qué hacer.
/// </summary>
public record Regla(
    string Id, string Campo, string Op, double Valor, string Texto, string SiFalla, string Fuente,
    Regla.Condicion? Cuando = null)
{
    public record Condicion(string Campo, string Op, double Valor);
}

/// <summary>
/// La ficha de un programa para mostrarla completa dentro de la plataforma, sin mandar a la persona a otro sitio. Todo es texto resumido de las bases oficiales;
/// un apartado que las fuentes no permiten confirmar se deja vacío (null) y la ficha no lo muestra: no se rellena con suposiciones.
/// <c>TextoOficialUrl</c> es la página pública del programa de la que la aplicación puede leer, al abrir la ficha, el texto oficial actualizado (ver <see cref="PaginaOficial"/>).
/// </summary>
public record Ficha(
    string? Resumen = null,
    List<string>? Proceso = null,
    List<string>? Plazos = null,
    List<string>? CriteriosEvaluacion = null,
    List<string>? Documentos = null,
    List<string>? Gastos = null,
    List<string>? Notas = null,
    string? Fuente = null,
    Postulacion? Postulacion = null,
    string? TextoOficialUrl = null);

/// <summary>Un enlace oficial para postular. El primero de la lista es el principal («Ir a postular»); los demás son de apoyo.</summary>
public record Enlace(string Texto, string Url);

/// <summary>Un apartado del texto oficial de una convocatoria (por ejemplo «OBJETIVO» o «CALENDARIZACIÓN»), ya sin formato, para mostrarlo dentro de la aplicación.</summary>
public record SeccionOficial(string Titulo, string Texto);

/// <summary>Dónde se postula de verdad. Las convocatorias regionales (Sercotec, Súmate a Innovar) cambian de dirección en cada llamado: se enlaza la página oficial que las lista.</summary>
public record Postulacion(List<Enlace> Enlaces, string? Nota = null);

/// <summary>Un programa del catálogo. <paramref name="Revisado"/> es la fecha en que alguien comparó estas reglas con las bases oficiales: pasado un año hay que volver a revisarlas.</summary>
public record Programa(
    string Id, string Nombre, string Entidad, string Descripcion, string Url, string MontoAprox, string ComoPostular, string Vigencia,
    string Revisado, List<Regla> Reglas, Ficha? Ficha = null, Ventana? Ventana = null);

public record ResultadoRegla(Regla Regla, Veredicto Veredicto);

public record ResultadoPrograma(Programa Programa, Veredicto Veredicto, int Afinidad, IReadOnlyList<ResultadoRegla> Reglas)
{
    /// <summary>
    /// Convocatorias que empiezan después de la revisión del programa (ver <see cref="AvisoBases"/>). No cambian el veredicto: avisan que las reglas pueden estar desactualizadas.
    /// Vacía si se evaluó sin convocatorias. Cada aviso dice qué convocatoria y qué región lo activan; quien lo muestre decide cómo tratar una convocatoria de otra región.
    /// </summary>
    public IReadOnlyList<AvisoBases> BasesPosteriores { get; init; } = [];

    /// <summary>Lo que le falta a la empresa para calificar (reglas que no cumple o que no se pudieron comprobar).</summary>
    public IEnumerable<ResultadoRegla> Faltantes => Reglas.Where(r => r.Veredicto != Veredicto.Cumple);

    /// <summary>
    /// true si el programa no tiene ninguna regla que se pueda medir con el perfil (por ejemplo, un servicio de acompañamiento sin dinero): su veredicto es «Cumple»
    /// y su afinidad 100 solo porque no hay nada que comprobar, no porque la empresa haya demostrado algo. Quien muestre el resultado debe decirlo así.
    /// </summary>
    public bool SinRequisitosMedibles => Reglas.Count == 0;
}

/// <summary>Datos de la empresa contra los que se evalúa. Un valor ausente (null) significa «no se sabe»: la regla queda «por confirmar», nunca se supone.</summary>
public class Perfil
{
    /// <summary>
    /// Claves de perfil que el catálogo puede usar en sus reglas. El catálogo se valida contra esta lista al cargarse: una regla con un campo mal escrito
    /// (por ejemplo «es_mujr») quedaría siempre «por confirmar» sin avisar. Un campo nuevo se agrega aquí y en el README.
    /// </summary>
    public static readonly IReadOnlySet<string> CamposConocidos = new HashSet<string>(StringComparer.Ordinal)
    {
        "iniciado_actividades", "capital_riesgo", "al_dia", "antiguedad_meses", "ventas_uf", "edad", "es_mujer", "persona_juridica", "proyecto_innovacion",
        "sector_agroalimentario", "cursos_sercotec", "cursos_ruta_digital", "es_almacen", "curso_almacenes", "cliente_cdn_12m", "sin_cotizaciones_6m",
        "rubro_masculinizado", "ventas_24m", "segmento_modo_empleo",
    };

    private readonly Dictionary<string, double?> _valores = new(StringComparer.Ordinal);
    public Perfil Con(string campo, double? valor) { _valores[campo] = valor; return this; }
    public Perfil Con(string campo, bool? valor) { _valores[campo] = valor is null ? null : valor.Value ? 1 : 0; return this; }
    public double? Valor(string campo) => _valores.TryGetValue(campo, out var v) ? v : null;
}

/// <summary>
/// Motor determinista: sin IA ni llamadas externas. Evalúa cada programa del catálogo contra un <see cref="Perfil"/> y entrega, por programa,
/// un veredicto de tres estados, un puntaje de afinidad (porcentaje de reglas cumplidas) y la lista de lo que falta.
/// </summary>
public class MotorElegibilidad(IReadOnlyList<Programa> catalogo)
{
    public IReadOnlyList<Programa> Catalogo { get; } = catalogo;

    /// <summary>
    /// Identificador corto (12 caracteres) del contenido exacto del catálogo con que se evaluó. Cambia con cualquier edición de fondos.json: sirve para saber, después,
    /// con qué reglas se calculó un resultado guardado o impreso. Vacío si el motor no se creó desde un JSON.
    /// </summary>
    public string VersionCatalogo { get; init; } = "";

    /// <summary>Días que dura una revisión contra las bases oficiales antes de que haya que repetirla.</summary>
    public const int DiasVigenciaRevision = 365;

    public static MotorElegibilidad DesdeJson(string json)
    {
        var opciones = new JsonSerializerOptions { PropertyNameCaseInsensitive = true, Converters = { new JsonStringEnumConverter() } };
        var lista = JsonSerializer.Deserialize<List<Programa>>(json, opciones) ?? throw new InvalidDataException("El catálogo de fondos está vacío.");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var p in lista)
        {
            if (string.IsNullOrWhiteSpace(p.Id)) throw new InvalidDataException($"Hay un programa sin «id» en el catálogo (nombre: «{p.Nombre}»).");
            if (!ids.Add(p.Id)) throw new InvalidDataException($"Programa repetido en el catálogo: {p.Id}.");
            if (!Fechas.TryLeer(p.Revisado, out var revisado)) throw new InvalidDataException($"Fecha de revisión inválida en {p.Id}: «{p.Revisado}».");
            if (p.Reglas is null) throw new InvalidDataException($"Falta «reglas» en {p.Id} (puede ser una lista vacía).");
            if (p.Ventana is { } v) ValidarVentana(p.Id, v);
            // Una apertura escrita en el catálogo después de su revisión es una convocatoria cuyas bases nadie comparó con las reglas.
            if (Fechas.TryLeer(p.Ventana?.Abre, out var abre) && abre > revisado)
                throw new InvalidDataException($"En {p.Id} la convocatoria abre el {abre:yyyy-MM-dd}, después de la revisión ({p.Revisado}): revisa las reglas contra sus bases y actualiza «revisado».");
            // Un programa sin requisitos que se puedan medir con el perfil (por ejemplo, uno de acompañamiento municipal sin dinero) puede tener la lista vacía: su ficha explica lo que se exige.
            var reglas = new HashSet<string>(StringComparer.Ordinal);
            foreach (var r in p.Reglas)
            {
                if (string.IsNullOrWhiteSpace(r.Id)) throw new InvalidDataException($"Hay una regla sin «id» en {p.Id}.");
                foreach (var (campo, valor) in new[] { ("fuente", r.Fuente), ("texto", r.Texto), ("siFalla", r.SiFalla) })
                    if (string.IsNullOrWhiteSpace(valor)) throw new InvalidDataException($"Falta «{campo}» en la regla {p.Id}/{r.Id}.");
                if (!reglas.Add(r.Id)) throw new InvalidDataException($"Regla repetida en {p.Id}: {r.Id}.");
                if (!Operadores.Contains(r.Op) || (r.Cuando is { } c && !Operadores.Contains(c.Op)))
                    throw new InvalidDataException($"Operador desconocido en {p.Id}/{r.Id}.");
                if (!Perfil.CamposConocidos.Contains(r.Campo) || (r.Cuando is { } c2 && !Perfil.CamposConocidos.Contains(c2.Campo)))
                    throw new InvalidDataException($"Campo de perfil desconocido en {p.Id}/{r.Id}: «{(Perfil.CamposConocidos.Contains(r.Campo) ? r.Cuando!.Campo : r.Campo)}».");
            }
        }
        // Los saltos de línea no cuentan: el mismo catálogo da la misma versión en Windows y en Linux.
        var huella = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(json.Replace("\r", ""))))[..12].ToLowerInvariant();
        return new MotorElegibilidad(lista) { VersionCatalogo = huella };
    }

    private static readonly HashSet<string> TiposVentana = ["fechas", "fia", "externo", "permanente"];

    private static void ValidarVentana(string programa, Ventana v)
    {
        if (v.Tipo is null || !TiposVentana.Contains(v.Tipo))
            throw new InvalidDataException($"Tipo de ventana desconocido en {programa}: «{v.Tipo}» (se esperaba {string.Join(", ", TiposVentana)}).");
        // Una fecha escrita pero ilegible no se salta: haría pasar la ventana por abierta o cerrada sin que nadie lo note.
        if (v.Abre is not null && !Fechas.TryLeer(v.Abre, out _)) throw new InvalidDataException($"Fecha de apertura inválida en {programa}: «{v.Abre}» (se espera yyyy-MM-dd).");
        if (v.Cierra is not null && !Fechas.TryLeer(v.Cierra, out _)) throw new InvalidDataException($"Fecha de cierre inválida en {programa}: «{v.Cierra}» (se espera yyyy-MM-dd).");
        if (Fechas.TryLeer(v.Abre, out var abre) && Fechas.TryLeer(v.Cierra, out var cierra) && abre > cierra)
            throw new InvalidDataException($"En {programa} la ventana abre el {v.Abre}, después de su cierre ({v.Cierra}).");
    }

    /// <summary>Un programa cuya revisión contra las bases oficiales vence (o venció) y hay que repetir.</summary>
    public record RevisionPendiente(Programa Programa, DateOnly Vence, int DiasRestantes);

    /// <summary>
    /// Programas cuya revisión vence en <paramref name="avisarDiasAntes"/> días o menos (negativo en <c>DiasRestantes</c> = ya venció), de la más urgente a la menos.
    /// Con <paramref name="avisarDiasAntes"/> = 0 solo salen los ya vencidos.
    /// </summary>
    public IReadOnlyList<RevisionPendiente> RevisionesPendientes(DateOnly hoy, int avisarDiasAntes = 0) =>
        Catalogo.Select(p => { var vence = Fechas.Leer(p.Revisado).AddDays(DiasVigenciaRevision); return new RevisionPendiente(p, vence, vence.DayNumber - hoy.DayNumber); })
            .Where(x => x.DiasRestantes <= avisarDiasAntes).OrderBy(x => x.DiasRestantes).ThenBy(x => x.Programa.Nombre).ToList();

    private static readonly HashSet<string> Operadores = ["eq", "gte", "lte", "gt", "lt"];

    private static bool Compara(double a, string op, double b) => op switch
    {
        "eq" => a == b, "gte" => a >= b, "lte" => a <= b, "gt" => a > b, "lt" => a < b, _ => false,
    };

    public static Veredicto EvaluarRegla(Regla r, Perfil perfil)
    {
        var v = perfil.Valor(r.Campo);
        var propia = v is null ? Veredicto.PorConfirmar : Compara(v.Value, r.Op, r.Valor) ? Veredicto.Cumple : Veredicto.NoCumple;
        if (r.Cuando is { } c)
        {
            var dato = perfil.Valor(c.Campo);
            // Lógica de tres valores de Kleene: «si (condición) entonces regla». Con la condición sin saber, si la regla ya se cumple por sí sola el resultado es
            // «cumple» sea cual sea la condición; solo si no se cumple o no se sabe queda «por confirmar». Así un dato que falta no esconde un resultado que ya es seguro.
            if (dato is null) return propia == Veredicto.Cumple ? Veredicto.Cumple : Veredicto.PorConfirmar;
            if (!Compara(dato.Value, c.Op, c.Valor)) return Veredicto.Cumple; // la regla no aplica a este caso
        }
        return propia;
    }

    /// <summary>Igual que <see cref="Evaluar(Programa, Perfil)"/>, y además marca en <see cref="ResultadoPrograma.BasesPosteriores"/> las convocatorias posteriores a la revisión.</summary>
    public ResultadoPrograma Evaluar(Programa p, Perfil perfil, IEnumerable<ConvocatoriaFechada> convocatorias) =>
        Evaluar(p, perfil) with { BasesPosteriores = AvisosBases.Calcular(p, convocatorias) };

    public ResultadoPrograma Evaluar(Programa p, Perfil perfil)
    {
        var rs = p.Reglas.Select(r => new ResultadoRegla(r, EvaluarRegla(r, perfil))).ToList();
        var veredicto = rs.Any(x => x.Veredicto == Veredicto.NoCumple) ? Veredicto.NoCumple
            : rs.Any(x => x.Veredicto == Veredicto.PorConfirmar) ? Veredicto.PorConfirmar : Veredicto.Cumple;
        var afinidad = rs.Count == 0 ? 100 : (int)Math.Round(100.0 * rs.Count(x => x.Veredicto == Veredicto.Cumple) / rs.Count);
        return new ResultadoPrograma(p, veredicto, afinidad, rs);
    }

    /// <summary>Todos los programas, de mejor a peor: primero los que califican, luego los que faltan por confirmar, luego los descartados; dentro de cada grupo, por afinidad.</summary>
    public IReadOnlyList<ResultadoPrograma> Radar(Perfil perfil) =>
        Catalogo.Select(p => Evaluar(p, perfil)).OrderBy(r => r.Veredicto).ThenByDescending(r => r.Afinidad).ThenBy(r => r.Programa.Nombre).ToList();

    /// <summary>
    /// «¿Qué arreglo desbloquea más fondos?»: para cada regla que hoy falla, cuántos programas pasarían a no estar descartados si solo esa regla fuera el problema.
    /// Sirve para decirle a la empresa por dónde empezar.
    /// </summary>
    public IReadOnlyList<(string SiFalla, int Programas)> QueDesbloquea(Perfil perfil)
    {
        var cuenta = new Dictionary<string, (string SiFalla, int N)>();
        foreach (var res in Catalogo.Select(p => Evaluar(p, perfil)).Where(r => r.Veredicto == Veredicto.NoCumple))
        {
            var fallas = res.Reglas.Where(x => x.Veredicto == Veredicto.NoCumple).ToList();
            if (fallas.Count != 1) continue;
            var f = fallas[0].Regla;
            cuenta[f.SiFalla] = (f.SiFalla, cuenta.GetValueOrDefault(f.SiFalla).N + 1);
        }
        return cuenta.Values.OrderByDescending(x => x.N).Select(x => (x.SiFalla, x.N)).ToList();
    }
}


/// <summary>Estado de la postulación de un programa en una fecha dada.</summary>
public enum EstadoPostulacion { Abierta, Proxima, Cerrada, Permanente, Desconocida }

/// <summary>
/// Cuándo se puede postular. <paramref name="Tipo"/>: «permanente» (todo el año), «fechas» (una convocatoria con apertura y cierre conocidos, o la última cerrada)
/// o «externo» (la convocatoria cambia por región y se consulta a la fuente oficial, por ejemplo el calendario de Sercotec) o «fia» (se consulta la API de FIA y, si no responde, se usan las fechas del catálogo).
/// <paramref name="Claves"/> y <paramref name="Excluir"/> sirven para reconocer el programa en ese calendario. <paramref name="Verificado"/> es la fecha en que se comprobó.
/// </summary>
public record Ventana(string Tipo, string? Abre = null, string? Cierra = null, string? Verificado = null, string? Nota = null, List<string>? Claves = null, List<string>? Excluir = null)
{
    /// <summary>Estado según las fechas del catálogo. Para el tipo «externo» devuelve <see cref="EstadoPostulacion.Desconocida"/>: lo resuelve quien consulta la fuente.</summary>
    public EstadoPostulacion Estado(DateOnly hoy)
    {
        if (Tipo == "permanente") return EstadoPostulacion.Permanente;
        // «fia» usa estas mismas fechas solo como respaldo cuando no se puede consultar la API de FIA.
        if (Tipo != "fechas" && Tipo != "fia") return EstadoPostulacion.Desconocida;
        if (Fechas.TryLeer(Abre, out var a) && hoy < a) return EstadoPostulacion.Proxima;
        if (Fechas.TryLeer(Cierra, out var c)) return hoy <= c ? EstadoPostulacion.Abierta : EstadoPostulacion.Cerrada;
        return EstadoPostulacion.Desconocida;
    }
}

/// <summary>
/// Única lectura de las fechas del catálogo: <c>yyyy-MM-dd</c> con cultura invariante, para que el mismo <c>fondos.json</c>
/// dé el mismo resultado con cualquier cultura del proceso (por ejemplo <c>th-TH</c> o <c>ar-SA</c>, cuyos calendarios no son el gregoriano).
/// </summary>
internal static class Fechas
{
    public const string Formato = "yyyy-MM-dd";

    public static bool TryLeer(string? texto, out DateOnly fecha) =>
        DateOnly.TryParseExact(texto, Formato, CultureInfo.InvariantCulture, DateTimeStyles.None, out fecha);

    public static DateOnly Leer(string? texto) =>
        TryLeer(texto, out var fecha) ? fecha : throw new FormatException($"Fecha inválida «{texto}»: se espera {Formato}.");
}
