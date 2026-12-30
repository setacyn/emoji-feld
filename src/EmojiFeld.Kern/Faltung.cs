using System.Text;

namespace EmojiFeld.Kern;

/// <summary>Vergleichsform für die Suche: klein, Umlaute als ae, oe, ue.</summary>
public static class Faltung
{
    public static string Von(string text)
    {
        var ergebnis = new StringBuilder(text.Length);

        foreach (var zeichen in text.ToLowerInvariant())
        {
            _ = zeichen switch
            {
                'ä' => ergebnis.Append("ae"),
                'ö' => ergebnis.Append("oe"),
                'ü' => ergebnis.Append("ue"),
                'ß' => ergebnis.Append("ss"),
                'é' or 'è' or 'ê' => ergebnis.Append('e'),
                'á' or 'à' or 'â' => ergebnis.Append('a'),
                _ => ergebnis.Append(zeichen),
            };
        }

        return ergebnis.ToString();
    }

    /// <summary>Trennzeichen zwischen den Wörtern eines Namens.</summary>
    public static readonly char[] Trenner = [' ', '-', ':', ',', '(', ')', '/', '.', '„', '“'];
}
