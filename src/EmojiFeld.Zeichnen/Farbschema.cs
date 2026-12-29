using SkiaSharp;

namespace EmojiFeld.Zeichnen;

/// <summary>Farben des Feldes, aus Grund, Schrift und Markierung abgeleitet.</summary>
public sealed record Farbschema(SKColor Grund, SKColor Schrift, SKColor Markierung)
{
    public static Farbschema Dunkel { get; } =
        new(new SKColor(0x1E, 0x21, 0x25), new SKColor(0xE6, 0xE8, 0xEB), new SKColor(0x3D, 0x6F, 0xB4));

    /// <summary>Nebentexte: Überschriften, Platzhalter, Hinweise.</summary>
    public SKColor Gedaempft => Misch(0.62f);

    public SKColor Linie => Misch(0.16f);

    /// <summary>Hintergrund des Suchfelds.</summary>
    public SKColor Mulde => Misch(0.07f);

    /// <summary>Farbe aus „r,g,b“, wie KDE sie schreibt.</summary>
    public static SKColor? Lies(string? text)
    {
        var teile = (text ?? string.Empty).Split(',', StringSplitOptions.TrimEntries);

        return teile.Length >= 3 && byte.TryParse(teile[0], out var r) && byte.TryParse(teile[1], out var g)
            && byte.TryParse(teile[2], out var b)
                ? new SKColor(r, g, b)
                : null;
    }

    private SKColor Misch(float anteil)
    {
        byte Kanal(byte unten, byte oben) => (byte)(unten + ((oben - unten) * anteil));
        return new(Kanal(Grund.Red, Schrift.Red), Kanal(Grund.Green, Schrift.Green), Kanal(Grund.Blue, Schrift.Blue));
    }
}
