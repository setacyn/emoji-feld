using System.Text;
using SkiaSharp;
using SkiaSharp.HarfBuzz;

namespace EmojiFeld.Zeichnen;

/// <summary>
/// Setzt Schrift mit Ersatzschriften: Jedes Zeichen, das die Grundschrift nicht kennt, bekommt eine, die es
/// kennt (Sonderzeichen, Kaomoji). Eingehegt belegt jeder Lauf mindestens den Platz, den er bemalt: nötig, wo
/// nichts unlesbar werden darf.
/// </summary>
internal sealed class Textsatz(string grundschrift = "Noto Sans", bool eingehegt = false) : IDisposable
{
    // So viele Zeichen misst das Kürzen zuerst am Stück; ein Name oder eine Meldung ist selten länger.
    private const int ErsteProbe = 256;

    // Längeres passt in keine Zeile. Nur Zeichen ohne Breite kämen beim Kürzen so weit, und sie alle mehrfach zu
    // formen kostete Sekunden.
    private const int HoechstensJeZeile = 4096;

    // So weit darf eingehegte Tinte über den Platz ihres Laufs ragen: gewöhnlicher Überhang eines Zeichens,
    // weniger als der Rand neben dem Text.
    private const float Ueberhang = 3;

    private readonly SKTypeface _grund = SKTypeface.FromFamilyName(grundschrift) ?? SKTypeface.Default;
    private readonly Dictionary<int, SKTypeface> _ersatz = [];
    private readonly Dictionary<SKTypeface, SKShaper> _former = [];

    public float Breite(string text, float grad) => Setze(text, grad).Sum(lauf => lauf.Weite);

    /// <summary>Zeichnet ab x auf der Grundlinie.</summary>
    public void Zeichne(SKCanvas leinwand, string text, float x, float grundlinie, float grad, SKPaint pinsel)
    {
        foreach (var lauf in Setze(text, grad))
        {
            using var schrift = Schrift(lauf.Art, grad);
            leinwand.DrawShapedText(
                Former(lauf.Art), lauf.Text, x + lauf.Versatz, grundlinie, SKTextAlign.Left, schrift, pinsel);
            x += lauf.Weite;
        }
    }

    // Der eine Rechenweg für Messen und Zeichnen: je Lauf, wo er beginnt und wie viel Platz er belegt.
    private IEnumerable<(SKTypeface Art, string Text, float Versatz, float Weite)> Setze(string text, float grad)
    {
        foreach (var (art, stueck) in Laeufe(text))
        {
            using var schrift = Schrift(art, grad);
            var geformt = Former(art).Shape(stueck, schrift);
            var (versatz, weite) = eingehegt ? Gehege(geformt, schrift) : (0f, geformt.Width);
            yield return (art, stueck, versatz, weite);
        }
    }

    // Manche Schriften laufen rückwärts oder malen weit neben ihren Vorschub (verbundene Ziffern). Dann belegt der
    // Lauf den Kasten seiner Tinte: so übermalt er keinen Nachbarn, und nichts rückt links aus dem Bild.
    private static (float Versatz, float Weite) Gehege(SKShaper.Result geformt, SKFont schrift)
    {
        var zeichen = Array.ConvertAll(geformt.Codepoints, c => (ushort)c);
        var kaesten = new SKRect[zeichen.Length];
        schrift.GetGlyphWidths(zeichen, [], kaesten);
        var (links, rechts) = (0f, 0f);

        for (var i = 0; i < kaesten.Length; i++)
        {
            if (!kaesten[i].IsEmpty)
            {
                links = Math.Min(links, geformt.Points[i].X + kaesten[i].Left);
                rechts = Math.Max(rechts, geformt.Points[i].X + kaesten[i].Right);
            }
        }

        var weite = Math.Max(0, geformt.Width);

        return links >= -Ueberhang && rechts <= weite + Ueberhang
            ? (0, weite)
            : (-links, Math.Max(weite, rechts) - links);
    }

    /// <summary>Der ganze Text, sonst sein längster passender Anfang mit „…“.</summary>
    public string Gekuerzt(string text, float grad, float breite) =>
        Passlaenge(text, grad, breite) == text.Length
            ? text
            : text[..Passlaenge(text, grad, breite, "…")] + "…";

    /// <summary>
    /// Länge des längsten Anfangs, der samt Anhang in die Breite passt; ein Ersatzpaar wird nicht geteilt.
    /// </summary>
    // Verdoppeln, dann halbieren: gemessen wird kaum mehr, als in die Zeile passt, auch bei sehr langem Text.
    // Ein Zeichen weniger je Versuch kostete quadratisch und hielte die Ereignisschleife an.
    public int Passlaenge(string text, float grad, float breite, string anhang = "")
    {
        var hoechstens = Math.Min(text.Length, HoechstensJeZeile);
        var zuLang = Math.Min(hoechstens, ErsteProbe);

        while (Breite(Anfang(text, zuLang) + anhang, grad) <= breite)
        {
            if (zuLang == hoechstens)
            {
                return Anfang(text, zuLang).Length;
            }

            zuLang = Math.Min(hoechstens, zuLang * 2);
        }

        var passt = 0;

        while (zuLang - passt > 1)
        {
            var mitte = passt + ((zuLang - passt) / 2);

            if (Breite(Anfang(text, mitte) + anhang, grad) <= breite)
            {
                passt = mitte;
            }
            else
            {
                zuLang = mitte;
            }
        }

        return Anfang(text, passt).Length;
    }

    /// <summary>Ob die Schrift für dieses Zeichen keinen einzigen Punkt malt.</summary>
    public bool MaltNichts(Rune rune)
    {
        using var schrift = Schrift(Passend(rune), 32);
        schrift.MeasureText(rune.ToString(), out var tinte);
        return tinte.IsEmpty;
    }

    private static string Anfang(string text, int laenge) =>
        text[..(laenge > 0 && char.IsHighSurrogate(text[laenge - 1]) ? laenge - 1 : laenge)];

    public void Dispose()
    {
        foreach (var former in _former.Values)
        {
            former.Dispose();
        }

        foreach (var schrift in _ersatz.Values.Distinct().Where(s => s != _grund))
        {
            schrift.Dispose();
        }

        _grund.Dispose();
    }

    private static SKFont Schrift(SKTypeface art, float grad) =>
        new(art, grad) { Edging = SKFontEdging.Antialias, Subpixel = true };

    // Zusammenhängende Stücke in derselben Schrift; kombinierende Zeichen bleiben bei ihrem Grundzeichen.
    private List<(SKTypeface Art, string Text)> Laeufe(string text)
    {
        var laeufe = new List<(SKTypeface Art, string Text)>();
        SKTypeface? art = null;
        var anfang = 0;
        var stelle = 0;

        foreach (var rune in text.EnumerateRunes())
        {
            var passend = Passend(rune);

            if (art is not null && art != passend && Rune.GetUnicodeCategory(rune)
                    is not System.Globalization.UnicodeCategory.NonSpacingMark)
            {
                laeufe.Add((art, text[anfang..stelle]));
                (art, anfang) = (passend, stelle);
            }

            art ??= passend;
            stelle += rune.Utf16SequenceLength;
        }

        if (art is not null)
        {
            laeufe.Add((art, text[anfang..]));
        }

        return laeufe;
    }

    private SKTypeface Passend(Rune rune)
    {
        if (!_ersatz.TryGetValue(rune.Value, out var art))
        {
            using var probe = Schrift(_grund, 12);
            art = probe.ContainsGlyph(rune.Value) ? _grund : SKFontManager.Default.MatchCharacter(rune.Value) ?? _grund;
            _ersatz[rune.Value] = art;
        }

        return art;
    }

    private SKShaper Former(SKTypeface art)
    {
        if (!_former.TryGetValue(art, out var former))
        {
            former = _former[art] = new SKShaper(art);
        }

        return former;
    }
}
