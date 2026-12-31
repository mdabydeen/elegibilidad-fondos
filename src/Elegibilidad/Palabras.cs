using System.Globalization;
using System.Text;

namespace Elegibilidad;

/// <summary>Compara las claves del catálogo con el texto de una convocatoria por palabra completa.</summary>
internal static class Palabras
{
    /// <summary>
    /// true si las palabras de <paramref name="clave"/> aparecen seguidas en <paramref name="texto"/>, sin mirar tildes ni mayúsculas.
    /// Separa las palabras cualquier carácter que no sea letra ni número: «linea-3» está en «convocatoria-linea-3-2027», pero no en «linea-30».
    /// </summary>
    public static bool Contiene(string texto, string clave)
    {
        var buscadas = Separar(clave);
        return buscadas.Length > 0 && $" {Separar(texto)} ".Contains($" {buscadas} ", StringComparison.Ordinal);
    }

    /// <summary>Las palabras en minúsculas y sin tildes, separadas por un solo espacio.</summary>
    private static string Separar(string s)
    {
        var sb = new StringBuilder();
        foreach (var ch in s.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsLetterOrDigit(ch)) sb.Append(char.ToLowerInvariant(ch));
            else if (sb.Length > 0 && sb[^1] != ' ') sb.Append(' ');
        }
        return sb.ToString().TrimEnd();
    }
}
