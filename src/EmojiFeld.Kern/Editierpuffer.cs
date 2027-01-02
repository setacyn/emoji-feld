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

    // Ab „Stelle“ stand „Weg“, jetzt steht dort „Neu“. Wiederholen setzt den Cursor hinter das Neue, sonst nach
    // „Danach“.
    private sealed record Aenderung(int Stelle, string Weg, string Neu, int CursorVorher, int AnkerVorher)
    {
        public (int Cursor, int Anker)? Danach { get; init; }
    }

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

    /// <summary>
    /// Ob seit <paramref name="frueher"/> eingesetzt, gelöscht, zurückgenommen oder wiederholt wurde, auch wenn der
    /// Text dabei derselbe blieb. Bewegen und Markieren zählen nicht.
    /// </summary>
    public bool HatGeschrieben(Editierpuffer frueher) =>
        Getan != frueher.Getan || !ReferenceEquals(Schritte, frueher.Schritte);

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

    public Editierpuffer Wende(Pufferschritt schritt) => Wende(schritt, 0, Text.Length);

    /// <summary>
    /// Wie <see cref="Wende(Pufferschritt)"/>, aber allein im Stück von <paramref name="ab"/> bis
    /// <paramref name="bis"/>: Cursor, Markierung, Zeichengrenzen und „Anfang“, „Ende“ und „Alles“ gelten darin, als
    /// wäre es der ganze Text. Rückgängig und Wiederholen gelten immer dem ganzen.
    /// </summary>
    public Editierpuffer Wende(Pufferschritt schritt, int ab, int bis)
    {
        if (schritt.Befehl is Pufferbefehl.Rueckgaengig)
        {
            return Zurueck();
        }

        if (schritt.Befehl is Pufferbefehl.Wiederholen)
        {
            return Vor();
        }

        return Im(ab, bis).Aendere(schritt, ab, bis);
    }

    private Editierpuffer Aendere(Pufferschritt schritt, int ab, int bis)
    {
        var (von, zu) = Markierung;
        var markiert = von != zu;
        var wortweise = schritt.Wortweise;
        var markierend = schritt.Markierend;
        // Eine Markierung fällt beim Schritt zur Seite auf ihren Rand zusammen.
        var zumRand = markiert && !markierend && !wortweise;

        return schritt.Befehl switch
        {
            Pufferbefehl.Einfuegen => Ersetze(von, zu, schritt.Text ?? string.Empty),
            Pufferbefehl.LoescheZurueck => markiert
                ? Ersetze(von, zu, string.Empty)
                : Ersetze(Links(Grenzen(ab, bis), Cursor, ab, wortweise), Cursor, string.Empty),
            Pufferbefehl.LoescheVor => markiert
                ? Ersetze(von, zu, string.Empty)
                : Ersetze(Cursor, Rechts(Grenzen(ab, bis), Cursor, bis, wortweise), string.Empty),
            Pufferbefehl.Links => Gehe(zumRand ? von : Links(Grenzen(ab, bis), Cursor, ab, wortweise), markierend),
            Pufferbefehl.Rechts => Gehe(zumRand ? zu : Rechts(Grenzen(ab, bis), Cursor, bis, wortweise), markierend),
            Pufferbefehl.Anfang => Gehe(ab, markierend),
            Pufferbefehl.Ende => Gehe(bis, markierend),
            Pufferbefehl.Alles => this with { Anker = ab, Cursor = bis, Anschliessbar = false },
            _ => this,
        };
    }

    // Cursor und Anker, die außerhalb liegen, rücken an den Rand des Stücks.
    private Editierpuffer Im(int ab, int bis)
    {
        var (cursor, anker) = (Math.Clamp(Cursor, ab, bis), Math.Clamp(Anker, ab, bis));
        return cursor == Cursor && anker == Anker ? this : this with { Cursor = cursor, Anker = anker, Anschliessbar = false };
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

    /// <summary>
    /// Ersetzt genau den Bereich von <paramref name="von"/> bis <paramref name="bis"/> (auch mitten in einem
    /// zusammengesetzten Zeichen) als eigenen Schritt; Cursor und Anker stehen danach und nach dem Wiederholen, wie
    /// angegeben.
    /// </summary>
    public Editierpuffer Ersetzt(int von, int bis, string neu, int cursor, int anker)
    {
        var geaendert = (this with { Anschliessbar = false }).Ersetze(von, bis, neu);
        var schritte = ReferenceEquals(geaendert.Schritte, Schritte)
            ? Schritte
            : geaendert.Schritte.SetItem(
                geaendert.Getan - 1, geaendert.Schritte[geaendert.Getan - 1] with { Danach = (cursor, anker) });
        return geaendert with { Cursor = cursor, Anker = anker, Schritte = schritte, Anschliessbar = false };
    }

    /// <summary>Setzt den Cursor an diese Stelle; mitten in einem Zeichen an dessen Anfang.</summary>
    public Editierpuffer Setze(int stelle, bool markierend = false) => Setze(stelle, markierend, 0, Text.Length);

    /// <summary>Wie <see cref="Setze(int, bool)"/>, allein im Stück von <paramref name="ab"/> bis <paramref name="bis"/>.</summary>
    public Editierpuffer Setze(int stelle, bool markierend, int ab, int bis)
    {
        var grenzen = Grenzen(ab, bis);
        var treffer = Array.BinarySearch(grenzen, Math.Clamp(stelle, ab, bis));
        var ziel = grenzen[treffer >= 0 ? treffer : ~treffer - 1];
        return Im(ab, bis).Gehe(ziel, markierend);
    }

    /// <summary>Markiert das Wort an dieser Stelle, ebenso eine Folge anderer Zeichen oder Leerraum.</summary>
    public Editierpuffer MarkiereWort(int stelle) => MarkiereWort(stelle, 0, Text.Length);

    /// <summary>Wie <see cref="MarkiereWort(int)"/>, allein im Stück von <paramref name="ab"/> bis <paramref name="bis"/>.</summary>
    public Editierpuffer MarkiereWort(int stelle, int ab, int bis)
    {
        var grenzen = Grenzen(ab, bis);
        var hier = Setze(stelle, markierend: false, ab, bis).Cursor;

        // Am Ende einer Zeile ist das Zeichen davor gemeint.
        if ((hier == bis || Text[hier] == '\n') && hier > ab && Text[hier - 1] != '\n')
        {
            hier = Davor(grenzen, hier);
        }

        if (hier == bis || Text[hier] == '\n')
        {
            return Gehe(hier, markierend: false);
        }

        var art = Art(hier);
        var von = hier;
        var zu = Danach(grenzen, hier);

        while (von > ab && Art(Davor(grenzen, von)) == art)
        {
            von = Davor(grenzen, von);
        }

        while (zu < bis && Art(zu) == art)
        {
            zu = Danach(grenzen, zu);
        }

        return this with { Anker = von, Cursor = zu, Anschliessbar = false };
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
        var (cursor, anker) = s.Danach ?? (s.Stelle + s.Neu.Length, s.Stelle + s.Neu.Length);
        return this with
        {
            Text = Text[..s.Stelle] + s.Neu + Text[(s.Stelle + s.Weg.Length)..],
            Cursor = cursor,
            Anker = anker,
            Getan = Getan + 1,
            Anschliessbar = false,
        };
    }

    private int Links(int[] grenzen, int stelle, int ab, bool wortweise)
    {
        if (!wortweise)
        {
            return Davor(grenzen, stelle);
        }

        while (stelle > ab && IstLeer(Art(Davor(grenzen, stelle))))
        {
            stelle = Davor(grenzen, stelle);
        }

        if (stelle == ab)
        {
            return ab;
        }

        var art = Art(Davor(grenzen, stelle));

        while (stelle > ab && Art(Davor(grenzen, stelle)) == art)
        {
            stelle = Davor(grenzen, stelle);
        }

        return stelle;
    }

    private int Rechts(int[] grenzen, int stelle, int bis, bool wortweise)
    {
        if (!wortweise)
        {
            return Danach(grenzen, stelle);
        }

        if (stelle < bis && Art(stelle) is var art && !IstLeer(art))
        {
            while (stelle < bis && Art(stelle) == art)
            {
                stelle = Danach(grenzen, stelle);
            }
        }

        while (stelle < bis && IstLeer(Art(stelle)))
        {
            stelle = Danach(grenzen, stelle);
        }

        return stelle;
    }

    // Wo im Stück ein sichtbares Zeichen beginnt, dazu sein Ende. Einmal je Schritt: der Text kann lang sein.
    private int[] Grenzen(int ab, int bis)
    {
        var grenzen = StringInfo.ParseCombiningCharacters(ab == 0 && bis == Text.Length ? Text : Text[ab..bis]);

        for (var i = 0; i < grenzen.Length; i++)
        {
            grenzen[i] += ab;
        }

        return [.. grenzen, bis];
    }

    private static int Davor(int[] grenzen, int stelle)
    {
        var treffer = Array.BinarySearch(grenzen, stelle);
        var vorher = (treffer >= 0 ? treffer : ~treffer) - 1;
        return vorher < 0 ? grenzen[0] : grenzen[vorher];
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
