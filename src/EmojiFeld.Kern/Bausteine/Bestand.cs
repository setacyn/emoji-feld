namespace EmojiFeld.Kern.Bausteine;

/// <summary>Welcher Baustein auf welcher Taste liegt.</summary>
public sealed class Belegungstafel
{
    private readonly Dictionary<Kuerzel, string> _tasten;

    /// <summary>Kürzel, die dem Feld gehören, werden nicht übernommen.</summary>
    public Belegungstafel(IEnumerable<KeyValuePair<Kuerzel, string>> tasten)
    {
        _tasten = tasten.Where(t => !Kuerzelregeln.IstReserviert(t.Key)).ToDictionary();
    }

    public static Belegungstafel Leer { get; } = new([]);

    public int Anzahl => _tasten.Count;

    /// <summary>Alle Belegungen, nach Taste geordnet.</summary>
    public IEnumerable<KeyValuePair<Kuerzel, string>> Alle =>
        _tasten.OrderBy(t => t.Key.Taste, StringComparer.Ordinal).ThenBy(t => t.Key.Umschalt);

    /// <summary>Die Tasten, auf denen ein Baustein liegt.</summary>
    public IEnumerable<Kuerzel> TastenFuer(string schluessel) => Alle.Where(t => t.Value == schluessel).Select(t => t.Key);

    /// <returns>Schlüssel des Bausteins auf dieser Taste, sonst null.</returns>
    public string? Finde(Kuerzel kuerzel, Kuerzelmodus modus) =>
        modus == Kuerzelmodus.Aus || (modus == Kuerzelmodus.OhnePfeile && Tastennamen.IstPfeil(kuerzel.Taste))
            ? null
            : _tasten.GetValueOrDefault(kuerzel);
}

/// <summary>Alle Bausteine samt Tastenbelegung, wie sie gerade gelten.</summary>
public sealed record Bausteinbestand(IReadOnlyDictionary<string, Baustein> Bausteine, Belegungstafel Tasten)
{
    public static Bausteinbestand Leer { get; } = new(new Dictionary<string, Baustein>(), Belegungstafel.Leer);

    /// <summary>Was beim Öffnen des Feldes gemeldet werden soll, etwa eine beschädigte Datei.</summary>
    public string? Hinweis { get; init; }

    public Baustein? Finde(string schluessel) => Bausteine.GetValueOrDefault(schluessel);
}
