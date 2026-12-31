using System.Text;

namespace EmojiFeld.Kern.Bausteine;

/// <summary>Die Regeln für jeden Text, der eingesetzt wird.</summary>
public static class Textpruefung
{
    public const int HoechstensByte = 64 * 1024;

    private static readonly UTF8Encoding Streng = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>
    /// Was aus der Zwischenablage in ein Schreibfeld darf: nur strenges UTF-8, „\r\n“ als „\n“, keine anderen
    /// Steuerzeichen als Umbruch und Tabulator. Abgeschnitten wird nie. Die Gründe nennen nie den Inhalt.
    /// </summary>
    public static Ergebnis<string> AusZwischenablage(byte[] roh)
    {
        if (roh.Length > HoechstensByte)
        {
            return Ergebnis<string>.Schlecht("Mehr als 64 KiB: nicht eingefügt");
        }

        string text;

        try
        {
            text = Normalisiert(Streng.GetString(roh));
        }
        catch (DecoderFallbackException)
        {
            return Ergebnis<string>.Schlecht("Kein UTF-8-Text: nicht eingefügt");
        }

        if (text.Length == 0)
        {
            return Ergebnis<string>.Schlecht("Die Zwischenablage ist leer");
        }

        return HatSteuerzeichen(text)
            ? Ergebnis<string>.Schlecht("Mit Steuerzeichen: nicht eingefügt")
            : Ergebnis<string>.Gut(text);
    }

    /// <summary>Ohne Kennung am Anfang (BOM) und mit „\n“ als Umbruch; sonst bleibt alles, wie es ist.</summary>
    public static string Normalisiert(string roh) =>
        roh.TrimStart((char)0xFEFF).Replace("\r\n", "\n", StringComparison.Ordinal);

    /// <summary>
    /// Abgelehnt werden zu große Texte und Steuerzeichen außer Umbruch und Tabulator: kein Text soll aus den
    /// Einfüge-Klammern ausbrechen oder ein Terminal steuern.
    /// </summary>
    public static Ergebnis<string> Pruefe(string text)
    {
        if (text.Length == 0)
        {
            return Ergebnis<string>.Schlecht("Der Baustein ist leer.");
        }

        if (IstZuGross(text))
        {
            return Ergebnis<string>.Schlecht("Der Text ist größer als 64 KiB.");
        }

        if (HatSteuerzeichen(text))
        {
            return Ergebnis<string>.Schlecht("Der Text enthält Steuerzeichen.");
        }

        return Ergebnis<string>.Gut(text);
    }

    /// <summary>Warum sich dieser Text nicht im Feld bearbeiten lässt; nichts, wenn er es tut.</summary>
    public static Aussengrund? FuerDenEditor(string text) => IstZuGross(text)
        ? Aussengrund.ZuGross
        : HatSteuerzeichen(text) ? Aussengrund.Steuerzeichen : null;

    public static bool IstZuGross(string text) => Encoding.UTF8.GetByteCount(text) > HoechstensByte;

    private static bool HatSteuerzeichen(string text) => text.Any(z => char.IsControl(z) && z is not ('\n' or '\t'));
}
