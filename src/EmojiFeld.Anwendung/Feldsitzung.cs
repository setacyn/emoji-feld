using EmojiFeld.Kern;

namespace EmojiFeld.Anwendung;

/// <summary>Wann die Start-Ansicht den neuen Verlauf zeigt. Gespeichert wird immer sofort.</summary>
public enum Reihenfolge
{
    /// <summary>Solange das Feld offen ist, bleibt alles an seinem Platz.</summary>
    BeimOeffnen,

    /// <summary>Nach jedem Einsetzen und Anheften; die Auswahl bleibt auf demselben Eintrag.</summary>
    Sofort,
}

/// <summary>Einstellungen, die das Verhalten des Feldes bestimmen.</summary>
public sealed record Feldeinstellungen(
    Rastermass Raster,
    int ZuletztAnzahl,
    int HaeufigAnzahl,
    TimeSpan WiederholVerzoegerung,
    TimeSpan WiederholAbstand,
    int Schliesstaste,
    Tippmodus Tippen)
{
    public Reihenfolge Reihenfolge { get; init; } = Reihenfolge.BeimOeffnen;

    public bool LeertasteVerschlucken { get; init; }

    /// <summary>So viele Treffer zeigt die Suche höchstens.</summary>
    public int TrefferAnzahl { get; init; } = 100;

    /// <summary>Zeilen je Raste des Mausrads.</summary>
    public int RadZeilen { get; init; } = 2;
}

/// <summary>Der eine veränderliche Zustand, auf dem die Anwendungsfälle arbeiten.</summary>
internal sealed class Feldsitzung
{
    public bool Textfeld { get; set; }

    public bool Passwort { get; set; }

    public bool Griff { get; set; }

    /// <summary>Gesetzt, solange das Feld offen ist.</summary>
    public Auswahl? Auswahl { get; set; }

    public bool Offen => Auswahl is not null;

    public Katalog Katalog { get; set; } = new([]);

    public Suchindex Suchindex { get; set; } = new(new Katalog([]));

    public Verlauf Verlauf { get; set; } = Verlauf.Leer;

    public Tastenspur Spur { get; } = new();
}
