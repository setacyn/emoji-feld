using EmojiFeld.Kern;
using SkiaSharp;

namespace EmojiFeld.Zeichnen;

/// <summary>Das Zeichen für „Einfügen“: gezeichnet, nicht aus der Schrift, damit es überall gleich aussieht.</summary>
internal static class Klemmbrett
{
    private const int Breite = 11;
    private const int Hoehe = 13;

    public static void Male(SKCanvas leinwand, SKPaint pinsel, Rechteck feld, SKColor farbe)
    {
        var x = feld.X + ((feld.Breite - Breite) / 2f);
        var y = feld.Y + ((feld.Hoehe - Hoehe) / 2f);
        using var rand = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 1.3f,
            Color = farbe,
        };
        leinwand.DrawRoundRect(x, y + 1.5f, Breite, Hoehe - 1.5f, 2, 2, rand);
        leinwand.DrawLine(x + 3, y + 6, x + Breite - 3, y + 6, rand);
        leinwand.DrawLine(x + 3, y + 9, x + Breite - 3, y + 9, rand);
        pinsel.Color = farbe;
        leinwand.DrawRoundRect(x + 2.5f, y, Breite - 5, 3.5f, 1, 1, pinsel);
    }
}
