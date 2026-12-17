using System.Globalization;
using System.Text;

namespace Quire.Web.Services;

public static class SlugGenerator
{
    /// <summary>Turns "Café Notebook, A5" into "cafe-notebook-a5".</summary>
    public static string Create(string text)
    {
        var slug = new StringBuilder();

        // FormD splits "é" into "e" plus an accent; the accent is then skipped.
        foreach (var character in text.Normalize(NormalizationForm.FormD).ToLowerInvariant())
        {
            if (char.IsAsciiLetterOrDigit(character))
            {
                slug.Append(character);
            }
            else if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark
                     && slug.Length > 0 && slug[^1] != '-')
            {
                slug.Append('-');
            }
        }

        var result = slug.ToString().Trim('-');
        return result.Length == 0 ? "item" : result;
    }
}
