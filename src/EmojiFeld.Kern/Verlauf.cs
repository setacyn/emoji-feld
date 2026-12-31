namespace EmojiFeld.Kern;

/// <summary>
/// Was über das Feld eingesetzt und gewählt wurde: Zuletzt, Zählstände, Favoriten, Hauttöne.
/// Unveränderlich; jede Änderung ergibt einen neuen Stand.
/// </summary>
public sealed record Verlauf
{
    public static Verlauf Leer { get; } = new();

    /// <summary>Neuestes zuerst.</summary>
    public IReadOnlyList<string> Zuletzt { get; init; } = [];

    /// <summary>In der Reihenfolge des Anheftens.</summary>
    public IReadOnlyList<string> Favoriten { get; init; } = [];

    public IReadOnlyDictionary<string, int> Zaehler { get; init; } = new Dictionary<string, int>();

    /// <summary>Neutrales Zeichen → zuletzt gewählte Fassung.</summary>
    public IReadOnlyDictionary<string, string> Toene { get; init; } = new Dictionary<string, string>();

    /// <summary>Die häufigsten zuerst, bei Gleichstand das jüngere.</summary>
    public IEnumerable<string> Haeufige
    {
        get
        {
            var rang = Zuletzt.Select((z, i) => (z, i)).ToDictionary(p => p.z, p => p.i, StringComparer.Ordinal);
            return Zaehler
                .OrderByDescending(p => p.Value)
                .ThenBy(p => rang.GetValueOrDefault(p.Key, int.MaxValue))
                .ThenBy(p => p.Key, StringComparer.Ordinal)
                .Select(p => p.Key);
        }
    }

    // Gespeichert wird alles: wie viel „Zuletzt“ zeigt, begrenzt allein die Ansicht.
    public Verlauf Benutzt(string zeichen)
    {
        var zaehler = new Dictionary<string, int>(Zaehler, StringComparer.Ordinal);
        zaehler[zeichen] = zaehler.GetValueOrDefault(zeichen) + 1;

        return this with
        {
            Zuletzt = Zuletzt.Where(e => e != zeichen).Prepend(zeichen).ToList(),
            Zaehler = zaehler,
        };
    }

    /// <summary>Heftet an oder löst.</summary>
    public Verlauf Hefte(string zeichen) => this with
    {
        Favoriten = Favoriten.Contains(zeichen)
            ? Favoriten.Where(f => f != zeichen).ToList()
            : [.. Favoriten, zeichen],
    };

    /// <summary>
    /// Ein Favorit folgt seinem Eintrag an derselben Stelle; ohne neuen Schlüssel verfällt er. Ohne Änderung
    /// dieselbe Instanz.
    /// </summary>
    public Verlauf Umgezogen(string von, string? nach) => von == nach || !Favoriten.Contains(von)
        ? this
        : this with
        {
            Favoriten = Favoriten.Select(f => f == von ? nach : f).OfType<string>().Distinct().ToList(),
        };

    /// <summary>
    /// Ein Eintrag hat einen neuen Schlüssel: Favorit, „Zuletzt“ und Zählstand folgen ihm. Ohne Änderung
    /// dieselbe Instanz.
    /// </summary>
    public Verlauf Umbenannt(string von, string nach)
    {
        if (von == nach || !(Favoriten.Contains(von) || Zuletzt.Contains(von) || Zaehler.ContainsKey(von)))
        {
            return this;
        }

        var zaehler = new Dictionary<string, int>(Zaehler, StringComparer.Ordinal);

        if (zaehler.Remove(von, out var mal))
        {
            zaehler[nach] = mal;
        }

        return this with
        {
            Favoriten = Ersetzt(Favoriten, von, nach),
            Zuletzt = Ersetzt(Zuletzt, von, nach),
            Zaehler = zaehler,
        };
    }

    // Ein alter Rest unter dem neuen Schlüssel weicht: sonst stünde der Eintrag doppelt da.
    private static IReadOnlyList<string> Ersetzt(IReadOnlyList<string> liste, string von, string nach) =>
        liste.Contains(von) ? liste.Where(e => e != nach).Select(e => e == von ? nach : e).ToList() : liste;

    public Verlauf MitTon(string basis, string fassung)
    {
        var toene = new Dictionary<string, string>(Toene, StringComparer.Ordinal) { [basis] = fassung };
        return this with { Toene = toene };
    }

    /// <summary>Was angezeigt und eingesetzt wird: die gemerkte Hautton-Fassung, sonst das Zeichen selbst.</summary>
    public string Fassung(Emoji emoji) =>
        emoji.Basis is null && Toene.TryGetValue(emoji.Zeichen, out var fassung) && emoji.Toene.Contains(fassung)
            ? fassung
            : emoji.Zeichen;
}
