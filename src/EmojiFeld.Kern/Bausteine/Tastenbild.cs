namespace EmojiFeld.Kern.Bausteine;

/// <summary>Wozu das Tastenbild gerade dient.</summary>
public enum Tastenbildmodus
{
    /// <summary>Ansehen; ein Klick auf eine belegte Taste setzt ein.</summary>
    Zeigen,

    /// <summary>Ein Klick auf eine belegte Taste löst sie.</summary>
    Loesen,

    /// <summary>Die nächste Taste bekommt den Eintrag.</summary>
    Belegen,
}

/// <summary>Eine Taste im Bild: Lage in Tastenbreiten, Beschriftung der Belegung, Name darauf.</summary>
public sealed record Kappe(int Code, string Zeichen, double Spalte, int Reihe, string? Name);

/// <summary>Vor dem Speichern: die Taste gehört schon jemandem, oder Programme brauchen sie selbst.</summary>
public sealed record Rueckfrage(Kuerzel Kuerzel, string Text);

/// <summary>Was auf eine Taste gelegt wird: ein Baustein oder ein Text.</summary>
public sealed record Tasteninhalt(string? Baustein, string? Text);

/// <summary>Die Tastatur mit dem, was mit Strg darauf liegt.</summary>
public sealed record Tastenbild(IReadOnlyList<Kappe> Kappen, string Legende, Tastenbildmodus Modus) : Blatt
{
    /// <summary>Breite in Tasten.</summary>
    public const double Spalten = 16.25;

    /// <summary>Beim Belegen: was auf die Taste soll.</summary>
    public IEintrag? Eintrag { get; init; }

    public Rueckfrage? Frage { get; init; }

    /// <summary>Warum eine Taste nicht geht.</summary>
    public string? Hinweis { get; init; }

    /// <summary>Durch Halten von Strg geöffnet: das Loslassen blendet es aus.</summary>
    public bool Gehalten { get; init; }

    // Tastencode, Spalte, Reihe: die vier Buchstabenreihen und die Pfeile.
    private static readonly (int Code, double Spalte, int Reihe)[] Lage =
    [
        .. Reihe(0, 0, 2, 13),
        .. Reihe(1, 0.5, 16, 27),
        .. Reihe(2, 0.75, 30, 40),
        (43, 11.75, 2),
        .. Reihe(3, 1.25, 44, 53),
        (Tastencodes.Hoch, 14.25, 2),
        (Tastencodes.Links, 13.25, 3),
        (Tastencodes.Runter, 14.25, 3),
        (Tastencodes.Rechts, 15.25, 3),
    ];

    /// <summary><paramref name="beschriftung"/> nennt, wie eine Taste in der aktuellen Belegung heißt.</summary>
    public static Tastenbild Baue(
        Bausteinbestand bestand, Kuerzelmodus modus, Func<int, string> beschriftung, Tastenbildmodus wozu)
    {
        var kappen = new List<Kappe>();

        foreach (var (code, spalte, reihe) in Lage)
        {
            var taste = Tastennamen.Fest(code) ?? beschriftung(code);

            if (taste.Length == 0)
            {
                continue;
            }

            var zeichen = code switch
            {
                Tastencodes.Links => "←",
                Tastencodes.Rechts => "→",
                Tastencodes.Hoch => "↑",
                Tastencodes.Runter => "↓",
                _ => taste,
            };
            var schluessel = bestand.Tasten.Finde(new Kuerzel(taste, false), modus);
            kappen.Add(new Kappe(code, zeichen, spalte, reihe, schluessel is null ? null : Name(bestand, schluessel)));
        }

        var legende = bestand.Tasten.Alle
            .Where(t => bestand.Tasten.Finde(t.Key, modus) is not null && !Tastennamen.IstPfeil(t.Key.Taste))
            .Select(t => $"{(t.Key.Umschalt ? "⇧" : string.Empty)}{t.Key.Taste.ToUpperInvariant()} {Name(bestand, t.Value)}");
        return new Tastenbild(kappen, string.Join(" · ", legende), wozu);
    }

    // Texttasten tragen keinen Namen: dann steht der Text selbst da.
    private static string Name(Bausteinbestand bestand, string schluessel) => bestand.Finde(schluessel) switch
    {
        { Herkunft: Herkunft.Text } text => text.Auszug,
        { } baustein => baustein.Name,
        null => "?",
    };

    private static IEnumerable<(int, double, int)> Reihe(int reihe, double versatz, int von, int bis) =>
        Enumerable.Range(von, bis - von + 1).Select((code, i) => (code, versatz + i, reihe));
}
