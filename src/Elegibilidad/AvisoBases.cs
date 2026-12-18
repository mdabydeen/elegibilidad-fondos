using System.Globalization;

namespace Elegibilidad;

/// <summary>
/// Una convocatoria de un programa con fecha de inicio conocida, leída de la fuente oficial (calendario de Sercotec o API de FIA) o guardada por quien usa la biblioteca.
/// <paramref name="Region"/> es null si la convocatoria es nacional o la fuente no lo dice.
/// </summary>
public record ConvocatoriaFechada(string ProgramaId, string Nombre, string? Region, DateOnly Inicio);

/// <summary>
/// Una convocatoria que empieza (o empezó) después de la fecha en que se revisaron las reglas del programa: sus bases pueden ser otras.
/// No cambia el veredicto, porque no dice nada de la empresa: avisa que hay que volver a comparar el programa con las bases nuevas.
/// </summary>
public record AvisoBases(string Convocatoria, string? Region, DateOnly Inicio, DateOnly Revisado);

/// <summary>
/// Convierte las convocatorias que entregan las fuentes en <see cref="ConvocatoriaFechada"/> y calcula los <see cref="AvisoBases"/> de un programa.
/// No hace llamadas de red: las convocatorias entran como dato, igual que en <see cref="CalendarioSercotec"/> y <see cref="ConvocatoriasFia"/>.
/// </summary>
public static class AvisosBases
{
    private static readonly string[] FormatosSercotec = ["dd-MM-yyyy", "dd-MM-yyyy HH:mm"];

    /// <summary>El inicio de una convocatoria de Sercotec («24-08-2026 15:00» o «24-08-2026»). null si el texto no tiene ese formato: no se adivina.</summary>
    public static DateOnly? InicioSercotec(string texto) =>
        DateTime.TryParseExact(texto.Trim(), FormatosSercotec, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? DateOnly.FromDateTime(d) : null;

    /// <summary>Las convocatorias del calendario de Sercotec que son de este programa y traen un inicio legible.</summary>
    public static IEnumerable<ConvocatoriaFechada> DesdeSercotec(Programa p, IEnumerable<ConvocatoriaSercotec> calendario) =>
        p.Ventana is { Tipo: "externo" } v
            ? calendario.Where(c => CalendarioSercotec.Coincide(c, v))
                .Select(c => (c, Inicio: InicioSercotec(c.Inicio))).Where(x => x.Inicio is not null)
                .Select(x => new ConvocatoriaFechada(p.Id, x.c.Titulo, x.c.Region, x.Inicio!.Value))
            : [];

    /// <summary>Las convocatorias de FIA que son de este programa y traen fecha de inicio. Sin inicio no hay aviso: el cierre no dice cuándo cambiaron las bases.</summary>
    public static IEnumerable<ConvocatoriaFechada> DesdeFia(Programa p, IEnumerable<ConvocatoriaFia> convocatorias) =>
        p.Ventana is { Tipo: "fia" } v
            ? convocatorias.Where(c => c.Inicio is not null && ConvocatoriasFia.Coincide(c, v))
                .Select(c => new ConvocatoriaFechada(p.Id, c.Titulo, null, c.Inicio!.Value))
            : [];

    /// <summary>
    /// Las convocatorias de <paramref name="p"/> que empiezan después de su fecha <c>revisado</c>, de la más antigua a la más reciente.
    /// Una que empieza el mismo día de la revisión no avisa. Una próxima (aún sin abrir) sí avisa: da tiempo para revisar las bases antes de que se postule.
    /// </summary>
    public static IReadOnlyList<AvisoBases> Calcular(Programa p, IEnumerable<ConvocatoriaFechada> convocatorias)
    {
        var revisado = DateOnly.Parse(p.Revisado, CultureInfo.InvariantCulture);
        return convocatorias.Where(c => c.ProgramaId == p.Id && c.Inicio > revisado)
            .Select(c => new AvisoBases(c.Nombre, c.Region, c.Inicio, revisado)).OrderBy(a => a.Inicio).ThenBy(a => a.Region).ToList();
    }
}
