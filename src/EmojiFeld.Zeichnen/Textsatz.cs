using System.Text;
using SkiaSharp;
using SkiaSharp.HarfBuzz;

namespace EmojiFeld.Zeichnen;

/// <summary>
/// Setzt Schrift mit Ersatzschriften: Jedes Zeichen, das die Grundschrift nicht kennt, bekommt eine, die es
/// kennt (Sonderzeichen, Kaomoji).
/// </summary>
internal sealed class Textsatz(string grundschrift = "Noto Sans") : IDisposable
{
    // So viele Zeichen misst das Kürzen zuerst am Stück; ein Name oder eine Meldung ist selten länger.
    private const int ErsteProbe = 256;

    private readonly SKTypeface _grund = SKTypeface.FromFamilyName(grundschrift) ?? SKTypeface.Default;
    private readonly Dictionary<int, SKTypeface> _ersatz = [];
    private readonly Dictionary<SKTypeface, SKShaper> _former = [];

    public float Breite(string text, float grad) => Laeufe(text).Sum(lauf =>
    {
        using var schrift = Schrift(lauf.Art, grad);
        return Former(lauf.Art).Shape(lauf.Text, schrift).Width;
    });

    /// <summary>Zeichnet ab x auf der Grundlinie.</summary>
    public void Zeichne(SKCanvas leinwand, string text, float x, float grundlinie, float grad, SKPaint pinsel)
    {
        foreach (var lauf in Laeufe(text))
        {
            using var schrift = Schrift(lauf.Art, grad);
            var former = Former(lauf.Art);
            leinwand.DrawShapedText(former, lauf.Text, x, grundlinie, SKTextAlign.Left, schrift, pinsel);
            x += former.Shape(lauf.Text, schrift).Width;
        }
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
        var zuLang = Math.Min(text.Length, ErsteProbe);

        while (Breite(Anfang(text, zuLang) + anhang, grad) <= breite)
        {
            if (zuLang == text.Length)
            {
                return zuLang;
            }

            zuLang = Math.Min(text.Length, zuLang * 2);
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
