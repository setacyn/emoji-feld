using System.Globalization;
using System.Text;

namespace EmojiFeld.Kern.Ablaeufe;

/// <summary>
/// Benennt, was gesendet wird, aber nicht zu sehen wäre: was ankommt, soll auch dastehen. Ohne Namen bleiben nur
/// das Leerzeichen und die unsichtbaren Teile, aus denen sich ein Emoji zusammensetzt.
/// </summary>
public static class Unsichtbares
{
    // So viele übereinander gestapelte Zeichen an einem Grundzeichen bleiben lesbar; echte Schriften brauchen
    // selten mehr, und ein höherer Stapel ragt aus der Zeile.
    private const int HoechstensGestapelt = 4;

    private const int Verbinder = 0x200D;
    private const int Bildform = 0xFE0F;
    private const int Tastenkappe = 0x20E3;

    // „Default_Ignorable_Code_Point“ aus DerivedCoreProperties.txt, Unicode 16.0 bis 18.0 gleich.
    private static readonly (int Von, int Bis)[] Ignorierbare =
    [
        (0x00AD, 0x00AD), (0x034F, 0x034F), (0x061C, 0x061C), (0x115F, 0x1160), (0x17B4, 0x17B5),
        (0x180B, 0x180F), (0x200B, 0x200F), (0x202A, 0x202E), (0x2060, 0x206F), (0x3164, 0x3164),
        (0xFE00, 0xFE0F), (0xFEFF, 0xFEFF), (0xFFA0, 0xFFA0), (0xFFF0, 0xFFF8), (0x1BCA0, 0x1BCA3),
        (0x1D173, 0x1D17A), (0xE0000, 0xE0FFF),
    ];

    /// <summary>Ob Unicode vorsieht, für dieses Zeichen nichts anzuzeigen.</summary>
    public static bool IstIgnorierbar(Rune rune) =>
        Array.Exists(Ignorierbare, b => rune.Value >= b.Von && rune.Value <= b.Bis);

    /// <summary>So steht ein Zeichen da, das sich nicht selbst zeigt.</summary>
    public static string Name(Rune rune) => string.Create(CultureInfo.InvariantCulture, $"‹U+{rune.Value:X4}›");

    /// <summary>Der Text, jedes nicht sichtbare Zeichen darin durch seinen Namen ersetzt.</summary>
    public static string Benenne(string text)
    {
        var zeichen = text.EnumerateRunes().ToArray();
        var ergebnis = new StringBuilder(text.Length);
        var grundzeichen = default(Rune); // das letzte, an dem Bildform und Hautton hängen können
        var gestapelt = 0;

        for (var i = 0; i < zeichen.Length; i++)
        {
            var rune = zeichen[i];
            gestapelt = IstGestapelt(rune) ? gestapelt + 1 : 0;

            if (gestapelt > HoechstensGestapelt || (IstUnsichtbar(rune) && !GehoertZumEmoji(zeichen, i, grundzeichen)))
            {
                ergebnis.Append(Name(rune));
                grundzeichen = default;
                gestapelt = 0;
                continue;
            }

            ergebnis.Append(rune.ToString());

            if (!IstAnhang(rune))
            {
                grundzeichen = rune;
            }
        }

        return ergebnis.ToString();
    }

    private static bool IstUnsichtbar(Rune rune) =>
        IstIgnorierbar(rune) || (rune.Value != ' ' && Rune.GetUnicodeCategory(rune)
            is UnicodeCategory.Format or UnicodeCategory.Control or UnicodeCategory.SpaceSeparator
            or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator);

    // Der Verbinder zwischen zwei Bildzeichen und die Bildform dahinter (auch in einer Tastenkappe wie 1️⃣).
    private static bool GehoertZumEmoji(Rune[] zeichen, int i, Rune grundzeichen) => zeichen[i].Value switch
    {
        Verbinder => i + 1 < zeichen.Length && IstBildzeichen(grundzeichen) && IstBildzeichen(zeichen[i + 1]),
        Bildform => i > 0 && (IstBildzeichen(zeichen[i - 1])
            || (i + 1 < zeichen.Length && zeichen[i + 1].Value == Tastenkappe)),
        _ => false,
    };

    // Bildform und Hautton hängen am Bildzeichen davor.
    private static bool IstAnhang(Rune rune) => rune.Value is Bildform or (>= 0x1F3FB and <= 0x1F3FF);

    // „Extended_Pictographic“ kennt .NET nur über die Zeichengrenzen: ein folgendes Bildzeichen (©) hängt ein
    // Verbinder nur an ein Bildzeichen (UAX 29, GB11).
    private static bool IstBildzeichen(Rune rune)
    {
        var verbunden = $"{rune}\u200D©";
        return StringInfo.GetNextTextElementLength(verbunden) == verbunden.Length;
    }

    private static bool IstGestapelt(Rune rune) => !IstIgnorierbar(rune)
        && Rune.GetUnicodeCategory(rune) is UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark;
}
