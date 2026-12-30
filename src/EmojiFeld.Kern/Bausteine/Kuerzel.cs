namespace EmojiFeld.Kern.Bausteine;

/// <summary>Welche Strg-Kürzel der Bausteine gelten.</summary>
public enum Kuerzelmodus
{
    Alle,

    /// <summary>Alle außer Strg+Pfeil; die springt dann wie gewohnt wortweise.</summary>
    OhnePfeile,

    /// <summary>Keine: die Tasten wirken wie ohne Bausteine.</summary>
    Aus,
}

/// <summary>Eine Taste, die zusammen mit Strg wirkt: „g“, „umschalt+g“, „links“.</summary>
public readonly record struct Kuerzel(string Taste, bool Umschalt)
{
    private const string MitUmschalt = "umschalt+";

    /// <summary>Liest die Schreibweise aus der Datei; nichts, wenn keine Taste genannt ist.</summary>
    public static Kuerzel? Aus(string text)
    {
        var taste = text.Trim().ToLowerInvariant();
        var umschalt = taste.StartsWith(MitUmschalt, StringComparison.Ordinal);

        if (umschalt)
        {
            taste = taste[MitUmschalt.Length..];
        }

        if (taste == "ruecktaste")
        {
            taste = Tastennamen.Ruecktaste;
        }

        return taste.Length == 0 ? null : new Kuerzel(taste, umschalt);
    }

    public override string ToString() => Umschalt ? MitUmschalt + Taste : Taste;
}

/// <summary>Die festen Namen der Tasten ohne Beschriftung.</summary>
public static class Tastennamen
{
    public const string Links = "links";
    public const string Rechts = "rechts";
    public const string Hoch = "hoch";
    public const string Runter = "runter";
    public const string Ruecktaste = "rücktaste";
    public const string Leertaste = "leertaste";

    public static bool IstPfeil(string taste) => taste is Links or Rechts or Hoch or Runter;

    private static readonly HashSet<string> Feste = Enumerable.Range(1, 255).Select(Fest).OfType<string>().ToHashSet();

    /// <summary>Ob eine Sondertaste so heißt; alle anderen heißen wie ihre Beschriftung.</summary>
    public static bool IstFest(string name) => Feste.Contains(name);

    /// <summary>Name einer Sondertaste; nichts bei Tasten, deren Beschriftung die Belegung bestimmt.</summary>
    public static string? Fest(int code) => code switch
    {
        Tastencodes.Links => Links,
        Tastencodes.Rechts => Rechts,
        Tastencodes.Hoch => Hoch,
        Tastencodes.Runter => Runter,
        Tastencodes.Pos1 => "pos1",
        Tastencodes.Ende => "ende",
        Tastencodes.BildHoch => "bildhoch",
        Tastencodes.BildRunter => "bildrunter",
        Tastencodes.Einfg => "einfg",
        Tastencodes.Entf => "entf",
        Tastencodes.Ruecktaste => Ruecktaste,
        Tastencodes.Leertaste => Leertaste,
        Tastencodes.Esc => "esc",
        Tastencodes.Tab => "tab",
        Tastencodes.Enter => "enter",
        >= Tastencodes.F1 and <= Tastencodes.F10 => "f" + (code - Tastencodes.F1 + 1),
        Tastencodes.F11 => "f11",
        Tastencodes.F12 => "f12",
        _ => null,
    };

    /// <summary>Haltetasten und der Ziffernblock lassen sich nicht belegen.</summary>
    public static bool NichtBelegbar(int code) =>
        Tastencodes.IstHaltetaste(code) || Tastencodes.IstZiffernblock(code);
}

/// <summary>Welche Kürzel dem Feld selbst gehören und welche dem Programm etwas wegnehmen.</summary>
public static class Kuerzelregeln
{
    private static readonly HashSet<string> Reserviert = ["tab", "enter", ","];
    private static readonly HashSet<string> Riskant = ["c", "v", "x", "z", "y", "s", "a", "w", "q", "d"];

    /// <summary>Strg+Tab, Strg+Enter und Strg+Komma behält das Feld.</summary>
    public static bool IstReserviert(Kuerzel kuerzel) => Reserviert.Contains(kuerzel.Taste);

    /// <summary>Geläufige Programmkürzel: erlaubt, bei offenem Feld bekommt das Programm sie dann nicht.</summary>
    public static bool IstRiskant(Kuerzel kuerzel) => Riskant.Contains(kuerzel.Taste);
}
