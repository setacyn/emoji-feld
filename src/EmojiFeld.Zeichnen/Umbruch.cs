using System.Globalization;
using System.Text;

namespace EmojiFeld.Zeichnen;

/// <summary>Bricht Text für die Vorschau in Zeilen fester Spaltenzahl (dicktengleiche Schrift).</summary>
internal static class Umbruch
{
    private const int Tabweite = 4;

    public static IReadOnlyList<string> In(string text, int spalten)
    {
        var zeilen = new List<string>();

        foreach (var zeile in text.Split('\n'))
        {
            Teile(zeile, Math.Max(2, spalten), zeilen);
        }

        return zeilen;
    }

    // Umbrochen wird am letzten Leerzeichen der hinteren Hälfte, sonst hart an der Spalte.
    private static void Teile(string zeile, int spalten, List<string> zeilen)
    {
        var stueck = new StringBuilder();
        var breite = 0;
        var leerzeichen = -1;
        var zeichen = StringInfo.GetTextElementEnumerator(zeile);

        while (zeichen.MoveNext())
        {
            var element = zeichen.GetTextElement();

            if (element == "\t")
            {
                element = new string(' ', Tabweite - (breite % Tabweite));
            }

            var weit = Breite(element);

            if (breite + weit > spalten && stueck.Length > 0)
            {
                var schnitt = leerzeichen > spalten / 2 ? leerzeichen + 1 : stueck.Length;
                var rest = stueck.ToString(schnitt, stueck.Length - schnitt);
                zeilen.Add(stueck.ToString(0, schnitt));
                stueck.Clear().Append(rest);
                breite = Breiten(rest);
                leerzeichen = -1;
            }

            if (element == " ")
            {
                leerzeichen = stueck.Length;
            }

            stueck.Append(element);
            breite += weit;
        }

        zeilen.Add(stueck.ToString());
    }

    private static int Breiten(string text)
    {
        var summe = 0;
        var zeichen = StringInfo.GetTextElementEnumerator(text);

        while (zeichen.MoveNext())
        {
            summe += Breite(zeichen.GetTextElement());
        }

        return summe;
    }

    // Ostasiatische Zeichen und Emojis belegen zwei Spalten; Leerzeichenfolgen (Tabulator) ihre Länge.
    internal static int Breite(string element)
    {
        if (element[0] == ' ')
        {
            return element.Length;
        }

        var wert = Rune.TryGetRuneAt(element, 0, out var rune) ? rune.Value : 0;
        return wert is (>= 0x1100 and <= 0x115F) or (>= 0x2E80 and <= 0xA4CF) or (>= 0xAC00 and <= 0xD7A3)
            or (>= 0xF900 and <= 0xFAFF) or (>= 0xFE30 and <= 0xFE4F) or (>= 0xFF00 and <= 0xFF60)
            or (>= 0x1F300 and <= 0x1FAFF) or >= 0x20000
            ? 2
            : 1;
    }
}
