using System.Globalization;
using System.Text;

namespace EmojiFeld.Zeichnen;

/// <summary>Eine sichtbare Zeile: ihr Stück des Textes und ob mit ihr die logische Zeile endet.</summary>
internal readonly record struct Sichtzeile(int Anfang, int Ende, bool Letzte);

/// <summary>
/// Bricht den Text des Editors nach der gezeichneten Breite um, am letzten Leerzeichen, sonst zwischen zwei
/// sichtbaren Zeichen. Gemerkt wird je logischer Zeile: nach einem Tastendruck wird nur die geänderte neu
/// umbrochen. Es geht nichts verloren; das eine Leerzeichen am Umbruch darf in den Rand ragen.
/// </summary>
/// <param name="weite">Die gezeichnete Breite eines Stücks, Tabulatoren schon ersetzt.</param>
internal sealed class Editorumbruch(Func<string, float> weite)
{
    private const int Tabweite = 4;

    // Mehr steht in keiner Zeile: sonst mäße jede Zeile bei Zeichen ohne Breite den ganzen Rest neu.
    private const int HoechstensJeZeile = 256;

    private readonly Dictionary<string, float> _einzeln = new(StringComparer.Ordinal);
    private Dictionary<string, int[]> _anfaenge = new(StringComparer.Ordinal);
    private float _platz;

    public List<Sichtzeile> Setze(string text, float platz)
    {
        if (platz != _platz)
        {
            _anfaenge.Clear();
            _platz = platz;
        }

        // Behalten wird nur, was der Text jetzt enthält.
        var gebraucht = new Dictionary<string, int[]>(StringComparer.Ordinal);
        var zeilen = new List<Sichtzeile>();
        var anfang = 0;

        foreach (var zeile in text.Split('\n'))
        {
            if (!gebraucht.TryGetValue(zeile, out var stellen))
            {
                stellen = gebraucht[zeile] = _anfaenge.TryGetValue(zeile, out var gemerkt) ? gemerkt : Breche(zeile);
            }

            for (var i = 0; i < stellen.Length; i++)
            {
                var letzte = i == stellen.Length - 1;
                var ende = letzte ? zeile.Length : stellen[i + 1];
                zeilen.Add(new(anfang + stellen[i], anfang + ende, letzte));
            }

            anfang += zeile.Length + 1;
        }

        _anfaenge = gebraucht;
        return zeilen;
    }

    /// <summary>Ein Stück, wie es gezeichnet wird: Tabulatoren rücken an die nächste Spalte.</summary>
    public static string Anzeige(string stueck)
    {
        if (!stueck.Contains('\t'))
        {
            return stueck;
        }

        var anzeige = new StringBuilder();
        var spalte = 0;
        var zeichen = StringInfo.GetTextElementEnumerator(stueck);

        while (zeichen.MoveNext())
        {
            var element = zeichen.GetTextElement();

            if (element == "\t")
            {
                var leer = Tabweite - (spalte % Tabweite);
                anzeige.Append(' ', leer);
                spalte += leer;
            }
            else
            {
                anzeige.Append(element);
                spalte += Umbruch.Breite(element);
            }
        }

        return anzeige.ToString();
    }

    // Wo die sichtbaren Zeilen einer logischen beginnen.
    private int[] Breche(string zeile)
    {
        var grenzen = StringInfo.ParseCombiningCharacters(zeile).Append(zeile.Length).ToArray();
        var stellen = new List<int> { 0 };

        for (var von = 0; von < grenzen.Length - 1;)
        {
            von = Passend(zeile, grenzen, von);

            if (von < grenzen.Length - 1)
            {
                stellen.Add(grenzen[von]);
            }
        }

        return [.. stellen];
    }

    // Die Grenze, an der die Zeile endet, mindestens ein Zeichen weiter: geschätzt, am Stück gemessen, halbiert.
    private int Passend(string zeile, int[] grenzen, int von)
    {
        var bis = Geschaetzt(zeile, grenzen, von);

        if (Passt(zeile, grenzen, von, bis))
        {
            return bis;
        }

        var passt = von + 1;

        while (bis - passt > 1)
        {
            var mitte = passt + ((bis - passt) / 2);

            if (Passt(zeile, grenzen, von, mitte))
            {
                passt = mitte;
            }
            else
            {
                bis = mitte;
            }
        }

        return passt;
    }

    private bool Passt(string zeile, int[] grenzen, int von, int bis)
    {
        var stueck = zeile[grenzen[von]..grenzen[bis]];
        return weite(Anzeige(stueck.EndsWith(' ') ? stueck[..^1] : stueck)) <= _platz;
    }

    // Aus den Breiten der einzelnen Zeichen; reicht die Zeile nicht, endet sie am letzten Leerzeichen hinter der Mitte.
    private int Geschaetzt(string zeile, int[] grenzen, int von)
    {
        var summe = 0f;
        var spalte = 0;
        var leerzeichen = -1;

        for (var i = von; i < grenzen.Length - 1; i++)
        {
            var element = zeile[grenzen[i]..grenzen[i + 1]];
            var spalten = element == "\t" ? Tabweite - (spalte % Tabweite) : Umbruch.Breite(element);
            summe += element == "\t" ? spalten * Einzeln(" ") : Einzeln(element);

            if (i > von && (summe > _platz || i - von >= HoechstensJeZeile))
            {
                // Passt nur das Leerzeichen nicht mehr, bleibt es hier: sonst begänne die nächste Zeile damit.
                if (element == " " && i - von < HoechstensJeZeile)
                {
                    return i + 1;
                }

                return leerzeichen > von + ((i - von) / 2) ? leerzeichen : i;
            }

            spalte += spalten;

            if (element is " " or "\t")
            {
                leerzeichen = i + 1;
            }
        }

        return grenzen.Length - 1;
    }

    private float Einzeln(string element) =>
        _einzeln.TryGetValue(element, out var weit) ? weit : _einzeln[element] = weite(element);
}
