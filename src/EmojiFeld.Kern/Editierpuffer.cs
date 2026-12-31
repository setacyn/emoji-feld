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
/// Bewegt und gelöscht wird in ganzen sichtbaren Zeichen. Unveränderlich.
/// </summary>
public sealed record Editierpuffer
{
    private enum Zeichenart
    {
        Leer,
        Wort,
        Sonst,
    }

    public string Text { get; private init; } = string.Empty;

    public int Cursor { get; private init; }

    public int Anker { get; private init; }

    /// <summary>Anfang und Ende der Markierung; ohne eine sind beide gleich.</summary>
    public (int Von, int Bis) Markierung => (Math.Min(Cursor, Anker), Math.Max(Cursor, Anker));

    /// <summary>Ein vorgegebener Text, ganz markiert: Tippen ersetzt ihn.</summary>
    public static Editierpuffer Markiert(string text) => new() { Text = text, Cursor = text.Length };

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
            Pufferbefehl.LoescheZurueck => markiert ? Ersetze(von, bis, string.Empty) : Loesche(Links(wortweise), Cursor),
            Pufferbefehl.LoescheVor => markiert ? Ersetze(von, bis, string.Empty) : Loesche(Cursor, Rechts(wortweise)),
            Pufferbefehl.Links => Gehe(zumRand ? von : Links(wortweise), markierend),
            Pufferbefehl.Rechts => Gehe(zumRand ? bis : Rechts(wortweise), markierend),
            Pufferbefehl.Anfang => Gehe(0, markierend),
            Pufferbefehl.Ende => Gehe(Text.Length, markierend),
            Pufferbefehl.Alles => this with { Anker = 0, Cursor = Text.Length },
            _ => this,
        };
    }

    /// <summary>Setzt den Cursor an diese Stelle, ohne Markierung; mitten in einem Zeichen an dessen Anfang.</summary>
    public Editierpuffer Setze(int stelle)
    {
        var ziel = Grenzen().LastOrDefault(g => g <= stelle);
        return Gehe(ziel, markierend: false);
    }

    private Editierpuffer Gehe(int stelle, bool markierend) =>
        this with { Cursor = stelle, Anker = markierend ? Anker : stelle };

    private Editierpuffer Ersetze(int von, int bis, string neu) =>
        this with { Text = Text[..von] + neu + Text[bis..], Cursor = von + neu.Length, Anker = von + neu.Length };

    private Editierpuffer Loesche(int von, int bis) => von == bis ? this : Ersetze(von, bis, string.Empty);

    private int Links(bool wortweise)
    {
        if (!wortweise)
        {
            return Davor(Cursor);
        }

        var stelle = Cursor;

        while (stelle > 0 && Art(Davor(stelle)) == Zeichenart.Leer)
        {
            stelle = Davor(stelle);
        }

        if (stelle == 0)
        {
            return 0;
        }

        var art = Art(Davor(stelle));

        while (stelle > 0 && Art(Davor(stelle)) == art)
        {
            stelle = Davor(stelle);
        }

        return stelle;
    }

    private int Rechts(bool wortweise)
    {
        if (!wortweise)
        {
            return Danach(Cursor);
        }

        var stelle = Cursor;

        if (stelle < Text.Length && Art(stelle) is var art and not Zeichenart.Leer)
        {
            while (stelle < Text.Length && Art(stelle) == art)
            {
                stelle = Danach(stelle);
            }
        }

        while (stelle < Text.Length && Art(stelle) == Zeichenart.Leer)
        {
            stelle = Danach(stelle);
        }

        return stelle;
    }

    // Wo ein sichtbares Zeichen beginnt, dazu das Ende des Textes.
    private IEnumerable<int> Grenzen() => StringInfo.ParseCombiningCharacters(Text).Append(Text.Length);

    private int Davor(int stelle) => Grenzen().LastOrDefault(g => g < stelle);

    private int Danach(int stelle) => Grenzen().FirstOrDefault(g => g > stelle, Text.Length);

    private Zeichenart Art(int stelle) => !Rune.TryGetRuneAt(Text, stelle, out var rune) ? Zeichenart.Sonst
        : Rune.IsWhiteSpace(rune) ? Zeichenart.Leer
        : Rune.IsLetterOrDigit(rune) || rune.Value == '_' ? Zeichenart.Wort
        : Zeichenart.Sonst;
}
