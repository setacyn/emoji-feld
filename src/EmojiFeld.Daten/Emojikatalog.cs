using EmojiFeld.Anwendung;
using EmojiFeld.Kern;

namespace EmojiFeld.Daten;

/// <summary>
/// Katalog aus emoji-test.txt des Systems, den mitgelieferten CLDR-Namen und -Stichwörtern (deutsch und
/// englisch) und den eigenen Listen für Sonderzeichen und Kaomoji.
/// </summary>
public sealed class Emojikatalog(string emojiTestPfad) : IEmojikatalog
{
    // Gruppe im Unicode-Wortlaut → deutscher Name und Sinnbild auf dem Reiter.
    private static readonly Dictionary<string, (string Name, string Sinnbild)> Gruppen = new(StringComparer.Ordinal)
    {
        ["Smileys & Emotion"] = ("Smileys", "😀"),
        ["People & Body"] = ("Personen", "👋"),
        ["Animals & Nature"] = ("Tiere und Natur", "🐻"),
        ["Food & Drink"] = ("Essen und Trinken", "🍔"),
        ["Travel & Places"] = ("Reisen und Orte", "🚗"),
        ["Activities"] = ("Aktivitäten", "⚽"),
        ["Objects"] = ("Objekte", "💡"),
        ["Symbols"] = ("Symbole", "🔣"),
        ["Flags"] = ("Flaggen", "🏁"),
    };

    public Ergebnis<Katalog> Lade()
    {
        try
        {
            using var quelle = File.OpenText(emojiTestPfad);
            var zeilen = EmojiTest.Lies(quelle).ToList();

            return zeilen.Count > 0
                ? Ergebnis<Katalog>.Gut(new Katalog(Emojis(zeilen), Liste("symbole.de.txt"), Liste("kaomoji.de.txt")))
                : Ergebnis<Katalog>.Schlecht($"Keine Emojis in {emojiTestPfad}.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or FormatException)
        {
            return Ergebnis<Katalog>.Schlecht($"Emoji-Liste nicht lesbar: {e.Message}");
        }
    }

    private static List<Kategorie> Emojis(List<Testzeile> zeilen)
    {
        var (namen, deutsch) = Annotationen("de");
        var (_, englisch) = Annotationen("en");
        var toene = zeilen.Where(z => z.Basis is not null).ToLookup(z => z.Basis!, z => z.Zeichen);
        var beliebt = Beliebte();

        Emoji Baue(Testzeile z)
        {
            var schluessel = Zeichenschluessel.Von(z.Zeichen);
            string[] worte =
            [
                .. deutsch.GetValueOrDefault(schluessel, []),
                z.EnglischerName,
                .. englisch.GetValueOrDefault(schluessel, []),
            ];

            return new Emoji(z.Zeichen, namen.GetValueOrDefault(schluessel, z.EnglischerName))
            {
                Woerter = worte.Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
                Toene = toene.Contains(schluessel) ? [z.Zeichen, .. toene[schluessel]] : [],
                Rang = beliebt.GetValueOrDefault(schluessel, int.MaxValue),
            };
        }

        return zeilen
            .Where(z => z.Basis is null)
            .GroupBy(z => z.Gruppe)
            .Select(gruppe =>
            {
                var (name, sinnbild) = Gruppen.TryGetValue(gruppe.Key, out var bekannt)
                    ? bekannt
                    : (gruppe.Key, gruppe.First().Zeichen);
                return new Kategorie(name, sinnbild, gruppe.Select(Baue).ToList());
            })
            .ToList();
    }

    // Zeichenschlüssel → Rang, aus der mitgelieferten Liste (Leerraum getrennt, Kommentare mit „# “).
    private static Dictionary<string, int> Beliebte()
    {
        using var quelle = new StreamReader(Eingebettet("beliebt.txt"));

        return quelle.ReadToEnd()
            .Split('\n')
            .Where(zeile => !zeile.StartsWith("# ", StringComparison.Ordinal))
            .SelectMany(zeile => zeile.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Select(Zeichenschluessel.Von)
            .Distinct()
            .Select((zeichen, rang) => (zeichen, rang))
            .ToDictionary(p => p.zeichen, p => p.rang, StringComparer.Ordinal);
    }

    private static List<Kategorie> Liste(string datei)
    {
        using var quelle = new StreamReader(Eingebettet(datei));

        return Zeichenliste.Lies(quelle)
            .GroupBy(z => (z.Gruppe, z.Sinnbild))
            .Select(g => new Kategorie(g.Key.Gruppe, g.Key.Sinnbild,
                g.Select(z => new Emoji(z.Zeichen, z.Name ?? z.Zeichen) { Woerter = z.Stichwoerter, Schrift = true }).ToList()))
            .ToList();
    }

    private static (Dictionary<string, string> Namen, Dictionary<string, string[]> Stichwoerter) Annotationen(string sprache)
    {
        var namen = new Dictionary<string, string>(StringComparer.Ordinal);
        var stichwoerter = new Dictionary<string, string[]>(StringComparer.Ordinal);

        foreach (var datei in new[] { $"cldr.annotations.{sprache}.xml", $"cldr.annotationsDerived.{sprache}.xml" })
        {
            using var quelle = Eingebettet(datei);
            CldrAnnotationen.Lies(quelle, namen, stichwoerter);
        }

        return (namen, stichwoerter);
    }

    private static Stream Eingebettet(string name) =>
        typeof(Emojikatalog).Assembly.GetManifestResourceStream(name)
        ?? throw new InvalidOperationException($"Eingebettete Daten fehlen: {name}");
}
