using EmojiFeld.Kern;
using EmojiFeld.Kern.Ablaeufe;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Daten;

/// <summary>Ein Baustein und der Weg zu seinem Text; gelesen wird erst beim Einsetzen.</summary>
/// <param name="Baustein">Wie er in der Liste steht.</param>
/// <param name="Text">Sein Inhalt.</param>
/// <param name="Datei">Die Datei dahinter, zum Bearbeiten; null bei Vorlagen und Texttasten.</param>
/// <param name="Ablauf">Nur bei Abläufen: ihre Schritte.</param>
internal sealed record Quelleneintrag(
    Baustein Baustein, Func<Ergebnis<string>> Text, string? Datei = null, Func<Ergebnis<Ablauf>>? Ablauf = null)
{
    private const int Auszuglaenge = 80;

    public static Quelleneintrag Fest(Baustein baustein, string text) =>
        new(MitAngaben(baustein, Ergebnis<string>.Gut(text)), () => Ergebnis<string>.Gut(text));

    /// <summary>Was die Liste zu einem Ablauf zeigt: Schrittzahl und ersten Schritt, oder die fehlerhafte Zeile.</summary>
    public static Baustein MitSchritten(Baustein baustein, Ergebnis<Ablauf> ablauf) => ablauf.Ok
        ? baustein with
        {
            Zeilen = ablauf.Wert.Schritte.Count,
            Auszug = Gekappt(Ablaufbeschreibung.Schritt(ablauf.Wert.Schritte[0]).Text),
        }
        : baustein with { Grund = ablauf.Fehler };

    /// <summary>Was die Liste zeigt: Zeilenzahl und erste Zeile, oder warum er nicht lesbar ist.</summary>
    public static Baustein MitAngaben(Baustein baustein, Ergebnis<string> text)
    {
        if (!text.Ok)
        {
            return baustein with { Grund = text.Fehler };
        }

        var erste = text.Wert.Split('\n').Select(z => z.Trim()).FirstOrDefault(z => z.Length > 0) ?? string.Empty;

        return baustein with
        {
            Zeilen = text.Wert.Length == 0 ? 0 : text.Wert.TrimEnd('\n').AsSpan().Count('\n') + 1,
            Auszug = Gekappt(erste),
        };
    }

    // Höchstens so viele Zeichen; ein Paar aus zwei UTF-16-Einheiten bleibt ganz.
    private static string Gekappt(string auszug) => auszug.Length <= Auszuglaenge
        ? auszug
        : auszug[..(char.IsHighSurrogate(auszug[Auszuglaenge - 1]) ? Auszuglaenge - 1 : Auszuglaenge)] + "…";
}
