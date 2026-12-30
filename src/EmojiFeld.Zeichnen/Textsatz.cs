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

    public string Gekuerzt(string text, float grad, float breite)
    {
        if (Breite(text, grad) <= breite)
        {
            return text;
        }

        var laenge = text.Length - 1;
        while (laenge > 0 && Breite(text[..laenge] + "…", grad) > breite)
        {
            laenge--;
        }

        return text[..laenge] + "…";
    }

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

    // Zusammenhängende Stücke in derselben Schrift.
    private List<(SKTypeface Art, string Text)> Laeufe(string text)
    {
        var laeufe = new List<(SKTypeface Art, string Text)>();

        foreach (var rune in text.EnumerateRunes())
        {
            var art = Passend(rune);

            if (laeufe.Count > 0 && (laeufe[^1].Art == art || Rune.GetUnicodeCategory(rune)
                    is System.Globalization.UnicodeCategory.NonSpacingMark))
            {
                laeufe[^1] = (laeufe[^1].Art, laeufe[^1].Text + rune);
            }
            else
            {
                laeufe.Add((art, rune.ToString()));
            }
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
