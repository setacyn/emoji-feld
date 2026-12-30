using System.Globalization;
using System.Text;

namespace EmojiFeld.Wayland;

/// <summary>
/// Teilt langen Text in Stücke: eine Wayland-Nachricht fasst höchstens 4096 Byte, eine größere beendet die
/// Verbindung. Geteilt wird nur zwischen sichtbaren Zeichen: beginnt ein Stück mitten in einer
/// Emoji-Verbindung, verlieren manche Editoren Text.
/// </summary>
public static class Stueckelung
{
    public const int HoechstensByte = 3000;

    public static IEnumerable<string> Teile(string text, int hoechstensByte = HoechstensByte)
    {
        var anfang = 0;
        var stelle = 0;
        var byteZahl = 0;

        foreach (var (laenge, groesse) in Einheiten(text, hoechstensByte))
        {
            if (byteZahl + groesse > hoechstensByte && stelle > anfang)
            {
                yield return text[anfang..stelle];
                (anfang, byteZahl) = (stelle, 0);
            }

            stelle += laenge;
            byteZahl += groesse;
        }

        if (stelle > anfang)
        {
            yield return text[anfang..];
        }
    }

    // Die unteilbaren Einheiten: je ein sichtbares Zeichen; nur eines, das allein kein Stück füllen darf, wird
    // nach Codepunkten geteilt. Jedes wird genau einmal bestimmt, sonst wächst die Zeit mit dem Quadrat.
    private static IEnumerable<(int Laenge, int Byte)> Einheiten(string text, int hoechstensByte)
    {
        for (var stelle = 0; stelle < text.Length;)
        {
            var laenge = StringInfo.GetNextTextElementLength(text.AsSpan(stelle));
            var ende = stelle + laenge;
            var groesse = Encoding.UTF8.GetByteCount(text.AsSpan(stelle, laenge));

            if (groesse <= hoechstensByte)
            {
                yield return (laenge, groesse);
                stelle = ende;
                continue;
            }

            while (stelle < ende)
            {
                Rune.DecodeFromUtf16(text.AsSpan(stelle, ende - stelle), out var codepunkt, out var zeichen);
                yield return (zeichen, codepunkt.Utf8SequenceLength);
                stelle += zeichen;
            }
        }
    }
}
