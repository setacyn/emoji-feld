using System.Text;

namespace EmojiFeld.Kern.Bausteine;

/// <summary>Die Regeln für jeden Text, der eingesetzt wird.</summary>
public static class Textpruefung
{
    public const int HoechstensByte = 64 * 1024;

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

        if (Encoding.UTF8.GetByteCount(text) > HoechstensByte)
        {
            return Ergebnis<string>.Schlecht("Der Text ist größer als 64 KiB.");
        }

        foreach (var zeichen in text)
        {
            if (char.IsControl(zeichen) && zeichen is not ('\n' or '\t'))
            {
                return Ergebnis<string>.Schlecht("Der Text enthält Steuerzeichen.");
            }
        }

        return Ergebnis<string>.Gut(text);
    }
}
