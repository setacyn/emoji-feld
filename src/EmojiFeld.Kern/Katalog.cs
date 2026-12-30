namespace EmojiFeld.Kern;

/// <summary>Ein Eintrag des Feldes: Emoji, Symbol oder Kaomoji.</summary>
public sealed record Emoji(string Zeichen, string Name) : IEintrag
{
    /// <summary>Weitere Suchwörter, deutsch und englisch.</summary>
    public IReadOnlyList<string> Woerter { get; init; } = [];

    /// <summary>Von Hand gepflegte Suchwörter; sie gehen allen anderen vor.</summary>
    public IReadOnlyList<string> Eigene { get; init; } = [];

    /// <summary>Hautton-Fassungen, die neutrale zuerst; leer, wenn es keine gibt.</summary>
    public IReadOnlyList<string> Toene { get; init; } = [];

    /// <summary>Bei einer Hautton-Fassung das neutrale Zeichen.</summary>
    public string? Basis { get; init; }

    /// <summary>Sonderzeichen oder Kaomoji: wird als Schrift gezeichnet, nicht als Farb-Emoji.</summary>
    public bool Schrift { get; init; }

    /// <summary>Rang unter den geläufigen Emojis, 0 ist der geläufigste.</summary>
    public int Rang { get; init; } = int.MaxValue;

    /// <summary>Unter diesem Zeichen wird gezählt, angeheftet und gemerkt.</summary>
    public string Schluessel => Basis ?? Zeichen;
}

/// <summary>Eine Gruppe im Feld; das Sinnbild steht auf ihrem Reiter.</summary>
public sealed record Kategorie(string Name, string Sinnbild, IReadOnlyList<Emoji> Emojis);

/// <summary>Von Hand gepflegte Beschreibung eines Zeichens.</summary>
public sealed record Eigenname(string? Name, IReadOnlyList<string> Stichwoerter);

/// <summary>Alles, was das Feld anbietet: Emojis, Symbole und Kaomoji, je in Gruppen.</summary>
public sealed class Katalog
{
    private readonly Dictionary<string, Emoji> _nachZeichen = new(StringComparer.Ordinal);

    public Katalog(
        IReadOnlyList<Kategorie> emojis,
        IReadOnlyList<Kategorie>? symbole = null,
        IReadOnlyList<Kategorie>? kaomoji = null)
    {
        Emojis = emojis;
        Symbole = symbole ?? [];
        Kaomoji = kaomoji ?? [];

        foreach (var emoji in Alle)
        {
            _nachZeichen.TryAdd(emoji.Zeichen, emoji);
        }
    }

    public IReadOnlyList<Kategorie> Emojis { get; }

    public IReadOnlyList<Kategorie> Symbole { get; }

    public IReadOnlyList<Kategorie> Kaomoji { get; }

    /// <summary>Alle Einträge, Emojis zuerst.</summary>
    public IEnumerable<Emoji> Alle => Emojis.Concat(Symbole).Concat(Kaomoji).SelectMany(k => k.Emojis);

    public Emoji? Finde(string zeichen) => _nachZeichen.GetValueOrDefault(zeichen);

    /// <summary>Ohne die Emojis, die das Prädikat ablehnt; Hautton-Fassungen ebenso.</summary>
    public Katalog Nur(Func<string, bool> behalten) => new(
        Gefiltert(Emojis, emojis => emojis
            .Where(e => behalten(e.Zeichen))
            .Select(e => e with { Toene = e.Toene.Where(behalten).ToList() })),
        Symbole,
        Kaomoji);

    /// <summary>Mit den eigenen Namen und Stichwörtern über den Standard-Beschreibungen.</summary>
    public Katalog MitEigenen(IReadOnlyDictionary<string, Eigenname> eigene)
    {
        IEnumerable<Emoji> Benenne(IEnumerable<Emoji> emojis) => emojis.Select(e =>
            eigene.TryGetValue(Zeichenschluessel.Von(e.Zeichen), out var eigen)
                ? e with
                {
                    Name = eigen.Name ?? e.Name,
                    Woerter = [e.Name, .. e.Woerter],
                    Eigene = eigen.Name is null ? eigen.Stichwoerter : [eigen.Name, .. eigen.Stichwoerter],
                }
                : e);

        return new Katalog(Gefiltert(Emojis, Benenne), Gefiltert(Symbole, Benenne), Gefiltert(Kaomoji, Benenne));
    }

    private static List<Kategorie> Gefiltert(
        IReadOnlyList<Kategorie> gruppen, Func<IEnumerable<Emoji>, IEnumerable<Emoji>> wandle) =>
        gruppen
            .Select(k => k with { Emojis = wandle(k.Emojis).ToList() })
            .Where(k => k.Emojis.Count > 0)
            .ToList();
}

/// <summary>Vergleichsform eines Zeichens ohne die Darstellungswahl U+FE0F.</summary>
public static class Zeichenschluessel
{
    private const char Darstellungswahl = (char)0xFE0F;

    public static string Von(string zeichen) =>
        zeichen.Replace(Darstellungswahl.ToString(), string.Empty, StringComparison.Ordinal);
}
