using System.Globalization;
using System.Text;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Kern.Ablaeufe;

/// <summary>
/// Liest das Format der „.ablauf“-Dateien, eine Anweisung je Zeile. Eine einzige Zeile, die nicht verstanden
/// wird, macht den ganzen Ablauf ungültig: er läuft nie teilweise. Die Meldung nennt die Zeile, nie ihren Inhalt.
/// </summary>
public static class Ablaufleser
{
    public const int HoechstensSchritte = 500;
    public const int HoechstensByte = 64 * 1024;
    public const int HoechsterTaktMs = 5000;
    public const int HoechstePauseMs = 600_000;
    public const int HoechstensMal = 1000;
    public const int HoechstensRunden = 1_000_000;

    private static readonly char[] Leer = [' ', '\t'];

    /// <param name="inhalt">Die Zeilen eines Ablaufs, Umbrüche schon als „\n“.</param>
    /// <param name="ersteZeile">Nummer der ersten Zeile in ihrer Datei, für die Meldung.</param>
    public static Ergebnis<Ablauf> Lies(string inhalt, int ersteZeile = 1)
    {
        if (Encoding.UTF8.GetByteCount(inhalt) > HoechstensByte)
        {
            return Ergebnis<Ablauf>.Schlecht("Der Ablauf ist größer als 64 KiB.");
        }

        var entwurf = new Entwurf();
        var zeilen = inhalt.Split('\n');

        for (var i = 0; i < zeilen.Length; i++)
        {
            if (entwurf.Lies(zeilen[i]) is { } fehler)
            {
                return Ergebnis<Ablauf>.Schlecht($"Zeile {ersteZeile + i}: {fehler}");
            }
        }

        return entwurf.Schritte.Count == 0
            ? Ergebnis<Ablauf>.Schlecht("Noch keine Schritte.")
            : Ergebnis<Ablauf>.Gut(new Ablauf(entwurf.Schritte, entwurf.Runden ?? 1, entwurf.Stopp ?? Stoppart.Taste));
    }

    // Steuerzeichen könnten ein Terminal steuern, Zeilentrenner wirken wie ein verstecktes Enter, und die Zeichen
    // für die Schreibrichtung lassen die Vorschau etwas anderes zeigen, als ankommt.
    internal static bool Verboten(char zeichen) =>
        (char.IsControl(zeichen) && zeichen != '\t')
        || zeichen is (char)0x2028 or (char)0x2029
            or (>= (char)0x202A and <= (char)0x202E) or (>= (char)0x2066 and <= (char)0x2069);

    // Eine Anweisung ohne Leerraum am Rand: ihr Wort endet am ersten Leerzeichen oder Tabulator. Die Liste des
    // Editors liest ihre Zeilen genauso.
    internal static (string Wort, string Danach) Zerlege(string zeile)
    {
        var ende = zeile.IndexOfAny(Leer);
        return ende < 0 ? (zeile, string.Empty) : (zeile[..ende], zeile[ende..].Trim());
    }

    // Ob der Rest einer „text“-Anweisung zwischen Anführungszeichen steht.
    internal static bool InAnfuehrung(string rest) => rest.Length >= 2 && rest[0] == '"' && rest[^1] == '"';

    // Was an jeder Zeile falsch ist, auch hinter der ersten falschen; nichts, wo sie gilt. Wo eine Anweisung
    // stehen darf, hängt an den Zeilen davor.
    internal static IReadOnlyList<string?> Zeilenfehler(IReadOnlyList<string> zeilen)
    {
        var entwurf = new Entwurf();
        return [.. zeilen.Select(entwurf.Lies)];
    }

    private sealed class Entwurf
    {
        private int _takt;

        public List<Schritt> Schritte { get; } = [];

        public int? Runden { get; private set; }

        public Stoppart? Stopp { get; private set; }

        /// <returns>Was an der Zeile falsch ist; nichts, wenn sie gilt.</returns>
        public string? Lies(string roh)
        {
            if (roh.Any(Verboten))
            {
                return "Steuerzeichen";
            }

            var zeile = roh.Trim();

            if (zeile.Length == 0 || zeile[0] == '#')
            {
                return null;
            }

            var (wort, rest) = Zerlege(zeile);

            return wort.ToLowerInvariant() switch
            {
                "text" => Text(rest),
                "taste" => Taste(rest),
                "pause" => Pause(rest),
                "takt" => Takt(rest),
                "wiederhole" => Wiederhole(rest),
                "stopp" => Stoppe(rest),
                "klick" => "„klick“ kann diese Version noch nicht",
                _ => "unbekannte Anweisung",
            };
        }

        private string? Text(string rest)
        {
            if (!InAnfuehrung(rest))
            {
                return "der Text gehört in Anführungszeichen: text \"…\"";
            }

            var text = rest[1..^1];
            return text.Contains('\t')
                ? "Tabulator nur als eigener Schritt: taste tab"
                : Fuege(new Textschritt(text, _takt));
        }

        private string? Taste(string rest)
        {
            var teile = rest.Split(Leer, StringSplitOptions.RemoveEmptyEntries);
            var mal = 1;

            if (teile.Length is < 1 or > 2 || (teile.Length == 2 && !Zahl(teile[1], 1, HoechstensMal, out mal)))
            {
                return $"taste NAME oder taste NAME ANZAHL (1 bis {HoechstensMal})";
            }

            var name = teile[0].ToLowerInvariant();
            var strg = Nimm(ref name, "strg+");
            var umschalt = Nimm(ref name, "umschalt+");
            var alt = Nimm(ref name, "alt+");
            strg |= Nimm(ref name, "strg+"); // die Reihenfolge der Zusatztasten ist frei
            umschalt |= Nimm(ref name, "umschalt+");

            if (name == "meta" || name.StartsWith("meta+", StringComparison.Ordinal))
            {
                return "die Meta-Taste (Windows-Taste) geht nicht";
            }

            name = name == "ruecktaste" ? Tastennamen.Ruecktaste : name;

            return Tastennamen.IstFest(name) || IstEinZeichen(name)
                ? Fuege(new Tastenschritt(new Ablauftaste(strg, umschalt, alt, name), mal))
                : "unbekannte Taste";
        }

        private string? Pause(string rest) => Zahl(rest, 0, HoechstePauseMs, out var ms)
            ? Fuege(new Pausenschritt(ms))
            : $"pause MILLISEKUNDEN (0 bis {HoechstePauseMs})";

        private string? Takt(string rest)
        {
            if (!Zahl(rest, 0, HoechsterTaktMs, out var ms))
            {
                return $"takt MILLISEKUNDEN (0 bis {HoechsterTaktMs})";
            }

            _takt = ms;
            return null;
        }

        private string? Wiederhole(string rest)
        {
            if (Schritte.Count > 0 || Runden is not null)
            {
                return "„wiederhole“ steht einmal und vor dem ersten Schritt";
            }

            if (rest.Equals("endlos", StringComparison.OrdinalIgnoreCase))
            {
                Runden = Ablauf.Endlos;
                return null;
            }

            if (!Zahl(rest, 1, HoechstensRunden, out var runden))
            {
                return $"wiederhole ANZAHL (1 bis {HoechstensRunden}) oder wiederhole endlos";
            }

            Runden = runden;
            return null;
        }

        private string? Stoppe(string rest)
        {
            if (Schritte.Count > 0 || Stopp is not null)
            {
                return "„stopp“ steht einmal und vor dem ersten Schritt";
            }

            Stopp = rest.ToLowerInvariant() switch
            {
                "taste" => Stoppart.Taste,
                "esc" => Stoppart.Esc,
                _ => null,
            };
            return Stopp is null ? "stopp taste oder stopp esc" : null;
        }

        private string? Fuege(Schritt schritt)
        {
            if (Schritte.Count >= HoechstensSchritte)
            {
                return $"mehr als {HoechstensSchritte} Schritte";
            }

            Schritte.Add(schritt);
            return null;
        }

        private static bool Nimm(ref string name, string zusatz)
        {
            if (!name.StartsWith(zusatz, StringComparison.Ordinal))
            {
                return false;
            }

            name = name[zusatz.Length..];
            return true;
        }

        private static bool IstEinZeichen(string name) =>
            name.Length > 0 && Rune.TryGetRuneAt(name, 0, out var rune) && rune.Utf16SequenceLength == name.Length
            && !Rune.IsWhiteSpace(rune) && !Rune.IsControl(rune);

        // Nur Ziffern: kein Vorzeichen, keine Trennzeichen.
        private static bool Zahl(string text, int von, int bis, out int wert) =>
            int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out wert) && wert >= von && wert <= bis;
    }
}
