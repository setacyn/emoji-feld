namespace EmojiFeld.Kern.Bausteine;

/// <summary>Woher der Text eines Bausteins kommt.</summary>
public enum Herkunft
{
    /// <summary>Aus einer Datei im Datenordner.</summary>
    Datei,

    /// <summary>Aus einer verlinkten Datei an anderer Stelle; wird nie geschrieben.</summary>
    Verweis,

    /// <summary>Mit dem Programm ausgeliefert.</summary>
    Vorlage,

    /// <summary>Ein Text, der direkt an einer Taste steht.</summary>
    Text,

    /// <summary>Ein Ablauf aus einer „.ablauf“-Datei: er wird nie als Text eingesetzt.</summary>
    Ablauf,
}

/// <summary>Welche Taste einen laufenden Ablauf stoppt.</summary>
public enum Stoppart
{
    /// <summary>Jede neue Taste.</summary>
    Taste,

    /// <summary>Nur Esc; andere Tasten gehen ins Programm.</summary>
    Esc,
}

/// <summary>Wie der Text beim Programm ankommen soll.</summary>
public enum Einfuegeart
{
    /// <summary>Im Terminal mit Umbruch oder Tabulator „wie eingefügt“, sonst direkt.</summary>
    Automatisch,

    /// <summary>Der Text, wie er ist.</summary>
    Direkt,

    /// <summary>Zwischen den Einfüge-Klammern des Terminals, wie nach Strg+V.</summary>
    WieEingefuegt,

    /// <summary>Umbrüche samt Einrückung werden zu einem Leerzeichen.</summary>
    EineZeile,
}

/// <summary>Was mit dem Feld nach dem Einsetzen geschieht.</summary>
public enum Danach
{
    /// <summary>Langer Text: nach der Einstellung; sonst bleibt das Feld offen.</summary>
    Standard,
    Zu,
    Offen,
}

/// <summary>Was zu einem Baustein eingestellt ist.</summary>
public sealed record Angaben
{
    public static Angaben Keine { get; } = new();

    public IReadOnlyList<string> Stichworte { get; init; } = [];

    public Einfuegeart Einfuegen { get; init; }

    /// <summary>Langen Text ohne Vorschau einsetzen.</summary>
    public bool Sofort { get; init; }

    /// <summary>Ohne Angabe: an bei Vorlagen und Texttasten, aus bei Dateien und Verweisen.</summary>
    public bool? Platzhalter { get; init; }

    public Danach Danach { get; init; }

    /// <summary>Nur bei Abläufen: überschreibt, was in der Datei steht.</summary>
    public Stoppart? Stopp { get; init; }
}

/// <summary>Ein Textbaustein.</summary>
public sealed record Baustein(string Schluessel, string Name, string Kategorie, Herkunft Herkunft) : IEintrag
{
    public Angaben Angaben { get; init; } = Angaben.Keine;

    public bool MitPlatzhaltern => Angaben.Platzhalter ?? Herkunft is Herkunft.Vorlage or Herkunft.Text;

    /// <summary>So beginnt der Schlüssel eines Textes, der direkt an einer Taste steht (auch unter „angaben“).</summary>
    public const string TextPraefix = "taste:";

    private const int Namenslaenge = 100;

    public static string Textschluessel(Kuerzel kuerzel) => TextPraefix + kuerzel;

    /// <summary>
    /// Name und Gruppe auf eine zeichenbare Länge; der Schlüssel bleibt vollständig. Namen kommen aus Dateien
    /// und sind sonst unbegrenzt, das Kürzen beim Zeichnen dauert dann Sekunden.
    /// </summary>
    public Baustein Gekappt() => this with { Name = Kurz(Name), Kategorie = Kurz(Kategorie) };

    private static string Kurz(string text) => text.Length <= Namenslaenge
        ? text
        : text[..(char.IsHighSurrogate(text[Namenslaenge - 1]) ? Namenslaenge - 1 : Namenslaenge)] + "…";

    /// <summary>Zeilen des Textes, für die Liste.</summary>
    public int Zeilen { get; init; }

    /// <summary>Die erste Zeile mit Inhalt, für die Fußzeile.</summary>
    public string Auszug { get; init; } = string.Empty;

    /// <summary>Warum er sich nicht einsetzen lässt, etwa eine fehlende Datei.</summary>
    public string? Grund { get; init; }

    /// <summary>Die Taste, auf der er liegt, wie die Ansicht sie zeigt.</summary>
    public Kuerzel? Taste { get; init; }
}

/// <summary>Ein Eintrag der Ansicht, der etwas tut: neu anlegen oder den Ordner öffnen.</summary>
public sealed record Aktion(string Schluessel, string Name) : IEintrag
{
    public static Aktion Neu { get; } = new("aktion:neu", "＋ Neu   (Einfg)");

    public static Aktion Ordner { get; } = new("aktion:ordner", "Ordner öffnen   (Umschalt+Einfg)");

    public static Aktion NeuerAblauf { get; } = new("aktion:neuer-ablauf", "＋ Neuer Ablauf");
}
