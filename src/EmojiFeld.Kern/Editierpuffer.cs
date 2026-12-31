using System.Collections.Immutable;
using System.Globalization;
using System.Text;

namespace EmojiFeld.Kern;

/// <summary>Was mit dem Text eines Schreibfelds geschehen soll.</summary>
public enum Pufferbefehl
{
    Einfuegen,
    LoescheZurueck,
    LoescheVor,
    Links,
    Rechts,
    Anfang,
    Ende,
    Alles,
    Rueckgaengig,
    Wiederholen,
}

/// <param name="Befehl">Was geschieht.</param>
public readonly record struct Pufferschritt(Pufferbefehl Befehl)
{
    /// <summary>Beim Einfügen: was.</summary>
    public string? Text { get; init; }

    /// <summary>Bewegen und Löschen gehen wortweise.</summary>
    public bool Wortweise { get; init; }

    /// <summary>Beim Bewegen: die Markierung wächst mit.</summary>
    public bool Markierend { get; init; }
}

/// <summary>
/// Der Text eines Schreibfelds mit Cursor und Anker; ohne Markierung stehen beide an derselben Stelle.
/// Bewegt und gelöscht wird in ganzen sichtbaren Zeichen. Jede Änderung lässt sich zurücknehmen. Unveränderlich.
/// </summary>
public sealed record Editierpuffer
{
    // Mehr Schritte braucht niemand zurück, und jeder hält seinen Text fest.
    private const int HoechstensSchritte = 500;

    private enum Zeichenart
    {
        Umbruch,
        Leer,
        Wort,
        Sonst,
    }

    // Ab „Stelle“ stand „Weg“, jetzt steht dort „Neu“.
    private sealed record Aenderung(int Stelle, string Weg, string Neu, int CursorVorher, int AnkerVorher);

    public string Text { get; private init; } = string.Empty;

    public int Cursor { get; private init; }

    public int Anker { get; private init; }

    private ImmutableList<Aenderung> Schritte { get; init; } = [];

    // So viele der Schritte gelten; dahinter liegt, was sich wiederholen lässt.
    private int Getan { get; init; }

    // Ob die nächste Änderung noch zum letzten Schritt gehört (ein Wort, eine Folge von Löschungen).
    private bool Anschliessbar { get; init; }

    public bool KannZurueck => Getan > 0;

    public bool KannVor => Getan < Schritte.Count;

    /// <summary>Anfang und Ende der Markierung; ohne eine sind beide gleich.</summary>
    public (int Von, int Bis) Markierung => (Math.Min(Cursor, Anker), Math.Max(Cursor, Anker));

    /// <summary>Ein vorgegebener Text, ganz markiert: Tippen ersetzt ihn.</summary>
    public static Editierpuffer Markiert(string text) => new() { Text = text, Cursor = text.Length };

    /// <summary>Ein vorhandener Text, der Cursor am Ende.</summary>
    public static Editierpuffer Am(string text) => new() { Text = text, Cursor = text.Length, Anker = text.Length };

    /// <summary>
    /// Ein gemerkter Stand. Stellen außerhalb des Textes oder mitten in einem Zeichen rücken an dessen Rand; was sich
    /// zurücknehmen ließ, gehört nicht dazu.
    /// </summary>
    public static Editierpuffer Aus(string text, int cursor, int anker) =>
        new Editierpuffer { Text = text }.Setze(anker).Setze(cursor, markierend: true);

    public Editierpuffer Wende(Pufferschritt schritt)
    {
        var (von, bis) = Markierung;
        var markiert = von != bis;
        var wortweise = schritt.Wortweise;
        var markierend = schritt.Markierend;
        // Eine Markierung fällt beim Schritt zur Seite auf ihren Rand zusammen.
        var zumRand = markiert && !markierend && !wortweise;

        return schritt.Befehl switch
        {
            Pufferbefehl.Einfuegen => Ersetze(von, bis, schritt.Text ?? string.Empty),
            Pufferbefehl.LoescheZurueck => markiert
                ? Ersetze(von, bis, string.Empty)
                : Ersetze(Links(Grenzen(), Cursor, wortweise), Cursor, string.Empty),
            Pufferbefehl.LoescheVor => markiert
                ? Ersetze(von, bis, string.Empty)
                : Ersetze(Cursor, Rechts(Grenzen(), Cursor, wortweise), string.Empty),
            Pufferbefehl.Links => Gehe(zumRand ? von : Links(Grenzen(), Cursor, wortweise), markierend),
            Pufferbefehl.Rechts => Gehe(zumRand ? bis : Rechts(Grenzen(), Cursor, wortweise), markierend),
            Pufferbefehl.Anfang => Gehe(0, markierend),
            Pufferbefehl.Ende => Gehe(Text.Length, markierend),
            Pufferbefehl.Alles => this with { Anker = 0, Cursor = Text.Length, Anschliessbar = false },
            Pufferbefehl.Rueckgaengig => Zurueck(),
            Pufferbefehl.Wiederholen => Vor(),
            _ => this,
        };
    }

    /// <summary>
    /// Ersetzt die Markierung durch diesen Text, als eigenen Schritt: Zurücknehmen nimmt genau ihn weg, nicht das
    /// davor oder danach Getippte.
    /// </summary>
    public Editierpuffer FuegeEin(string text)
    {
        var (von, bis) = Markierung;
        return (this with { Anschliessbar = false }).Ersetze(von, bis, text) with { Anschliessbar = false };
    }

    /// <summary>Setzt den Cursor an diese Stelle; mitten in einem Zeichen an dessen Anfang.</summary>
    public Editierpuffer Setze(int stelle, bool markierend = false)
    {
        var grenzen = Grenzen();
        var treffer = Array.BinarySearch(grenzen, Math.Clamp(stelle, 0, Text.Length));
        return Gehe(grenzen[treffer >= 0 ? treffer : ~treffer - 1], markierend);
    }

    /// <summary>Markiert das Wort an dieser Stelle, ebenso eine Folge anderer Zeichen oder Leerraum.</summary>
    public Editierpuffer MarkiereWort(int stelle)
    {
        var grenzen = Grenzen();
        var hier = Setze(stelle).Cursor;

        // Am Ende einer Zeile ist das Zeichen davor gemeint.
        if ((hier == Text.Length || Text[hier] == '\n') && hier > 0 && Text[hier - 1] != '\n')
        {
            hier = Davor(grenzen, hier);
        }

        if (hier == Text.Length || Text[hier] == '\n')
        {
            return Gehe(hier, markierend: false);
        }

        var art = Art(hier);
        var von = hier;
        var bis = Danach(grenzen, hier);

        while (von > 0 && Art(Davor(grenzen, von)) == art)
        {
            von = Davor(grenzen, von);
        }

        while (bis < Text.Length && Art(bis) == art)
        {
            bis = Danach(grenzen, bis);
        }

        return this with { Anker = von, Cursor = bis, Anschliessbar = false };
    }

    private Editierpuffer Gehe(int stelle, bool markierend) =>
        this with { Cursor = stelle, Anker = markierend ? Anker : stelle, Anschliessbar = false };

    private Editierpuffer Ersetze(int von, int bis, string neu)
    {
        if (von == bis && neu.Length == 0)
        {
            return this;
        }

        var schritt = new Aenderung(von, Text[von..bis], neu, Cursor, Anker);
        var schritte = Schritte.GetRange(0, Getan);

        if (Anschliessbar && schritte.Count > 0 && Verbunden(schritte[^1], schritt) is { } zusammen)
        {
            schritte = schritte.SetItem(schritte.Count - 1, zusammen);
        }
        else
        {
            schritte = schritte.Add(schritt);
        }

        if (schritte.Count > HoechstensSchritte)
        {
            schritte = schritte.RemoveAt(0);
        }

        return this with
        {
            Text = Text[..von] + neu + Text[bis..],
            Cursor = von + neu.Length,
            Anker = von + neu.Length,
            Schritte = schritte,
            Getan = schritte.Count,
            Anschliessbar = true,
        };
    }

    // Getippte Buchstaben eines Worts und Löschungen hintereinander nimmt ein Schritt zurück.
    private static Aenderung? Verbunden(Aenderung zuvor, Aenderung jetzt)
    {
        if (zuvor.Weg.Length == 0 && jetzt.Weg.Length == 0)
        {
            var getippt = StringInfo.GetNextTextElementLength(jetzt.Neu) == jetzt.Neu.Length
                && jetzt.Stelle == zuvor.Stelle + zuvor.Neu.Length
                && jetzt.Neu != "\n" && !zuvor.Neu.EndsWith('\n')
                && !(char.IsWhiteSpace(zuvor.Neu[^1]) && !char.IsWhiteSpace(jetzt.Neu[0]));
            return getippt ? zuvor with { Neu = zuvor.Neu + jetzt.Neu } : null;
        }

        if (zuvor.Neu.Length != 0 || jetzt.Neu.Length != 0)
        {
            return null;
        }

        if (jetzt.Stelle + jetzt.Weg.Length == zuvor.Stelle)
        {
            return zuvor with { Stelle = jetzt.Stelle, Weg = jetzt.Weg + zuvor.Weg };
        }

        return jetzt.Stelle == zuvor.Stelle ? zuvor with { Weg = zuvor.Weg + jetzt.Weg } : null;
    }

    private Editierpuffer Zurueck()
    {
        if (!KannZurueck)
        {
            return this;
        }

        var s = Schritte[Getan - 1];
        return this with
        {
            Text = Text[..s.Stelle] + s.Weg + Text[(s.Stelle + s.Neu.Length)..],
            Cursor = s.CursorVorher,
            Anker = s.AnkerVorher,
            Getan = Getan - 1,
            Anschliessbar = false,
        };
    }

    private Editierpuffer Vor()
    {
        if (!KannVor)
        {
            return this;
        }

        var s = Schritte[Getan];
        return this with
        {
            Text = Text[..s.Stelle] + s.Neu + Text[(s.Stelle + s.Weg.Length)..],
            Cursor = s.Stelle + s.Neu.Length,
            Anker = s.Stelle + s.Neu.Length,
            Getan = Getan + 1,
            Anschliessbar = false,
        };
    }

    private int Links(int[] grenzen, int stelle, bool wortweise)
    {
        if (!wortweise)
        {
            return Davor(grenzen, stelle);
        }

        while (stelle > 0 && IstLeer(Art(Davor(grenzen, stelle))))
        {
            stelle = Davor(grenzen, stelle);
        }

        if (stelle == 0)
        {
            return 0;
        }

        var art = Art(Davor(grenzen, stelle));

        while (stelle > 0 && Art(Davor(grenzen, stelle)) == art)
        {
            stelle = Davor(grenzen, stelle);
        }

        return stelle;
    }

    private int Rechts(int[] grenzen, int stelle, bool wortweise)
    {
        if (!wortweise)
        {
            return Danach(grenzen, stelle);
        }

        if (stelle < Text.Length && Art(stelle) is var art && !IstLeer(art))
        {
            while (stelle < Text.Length && Art(stelle) == art)
            {
                stelle = Danach(grenzen, stelle);
            }
        }

        while (stelle < Text.Length && IstLeer(Art(stelle)))
        {
            stelle = Danach(grenzen, stelle);
        }

        return stelle;
    }

    // Wo ein sichtbares Zeichen beginnt, dazu das Ende des Textes. Einmal je Schritt: der Text kann lang sein.
    private int[] Grenzen() => [.. StringInfo.ParseCombiningCharacters(Text), Text.Length];

    private static int Davor(int[] grenzen, int stelle)
    {
        var treffer = Array.BinarySearch(grenzen, stelle);
        var vorher = (treffer >= 0 ? treffer : ~treffer) - 1;
        return vorher < 0 ? 0 : grenzen[vorher];
    }

    private static int Danach(int[] grenzen, int stelle)
    {
        var treffer = Array.BinarySearch(grenzen, stelle);
        var nachher = treffer >= 0 ? treffer + 1 : ~treffer;
        return nachher < grenzen.Length ? grenzen[nachher] : grenzen[^1];
    }

    private static bool IstLeer(Zeichenart art) => art is Zeichenart.Leer or Zeichenart.Umbruch;

    private Zeichenart Art(int stelle) => !Rune.TryGetRuneAt(Text, stelle, out var rune) ? Zeichenart.Sonst
        : rune.Value == '\n' ? Zeichenart.Umbruch
        : Rune.IsWhiteSpace(rune) ? Zeichenart.Leer
        : Rune.IsLetterOrDigit(rune) || rune.Value == '_' ? Zeichenart.Wort
        : Zeichenart.Sonst;
}
