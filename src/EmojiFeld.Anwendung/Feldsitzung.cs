using EmojiFeld.Kern;
using EmojiFeld.Kern.Bausteine;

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

    /// <summary>So viele Zeilen zeigt „Häufig“ höchstens, in der aktuellen Breite; 0: unbegrenzt.</summary>
    public int HaeufigZeilen { get; init; } = 1;

    /// <summary>So viele Treffer zeigt die Suche höchstens.</summary>
    public int TrefferAnzahl { get; init; } = 100;

    /// <summary>Zeilen je Raste des Mausrads.</summary>
    public int RadZeilen { get; init; } = 2;

    /// <summary>Abläufe aus „.ablauf“-Dateien zeigen und starten.</summary>
    public bool Ablaeufe { get; init; }

    /// <summary>Ruhe nach jeder Taste eines Ablaufs, ehe es weitergeht.</summary>
    public TimeSpan AblaufNachTaste { get; init; } = TimeSpan.FromMilliseconds(150);

    /// <summary>Danach endet jeder Ablauf; null Dauer: keine Grenze.</summary>
    public TimeSpan AblaufHoechstdauer { get; init; } = TimeSpan.FromMinutes(10);

    /// <summary>Welche Strg-Kürzel der Bausteine gelten.</summary>
    public Kuerzelmodus Kuerzel { get; init; }

    /// <summary>Nach einem langen Text schließt das Feld, damit Weitertippen im Programm landet.</summary>
    public bool NachLangemSchliessen { get; init; } = true;

    /// <summary>Ansicht „Bausteine“, Zahnrad, Tastenbild und die Knöpfe dazu.</summary>
    public bool Bausteine { get; init; }

    /// <summary>Wo bearbeitet wird, solange das Häkchen nichts anderes gemerkt hat.</summary>
    public Bearbeitungsart Bearbeiten { get; init; }

    /// <summary>Wie der Editor einen Ablauf zuerst zeigt.</summary>
    public Ablaufansicht AblaufAnsicht { get; init; } = Ablaufansicht.Liste;

    /// <summary>Griff, Strg+Mausrad und Strg+Plus/Minus/0 ändern die Größe.</summary>
    public bool GroesseAenderbar { get; init; }

    /// <summary>So lange Strg allein gehalten zeigt das Tastenbild; 0 schaltet das ab.</summary>
    public TimeSpan TastenbildNach { get; init; } = TimeSpan.FromMilliseconds(300);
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

    /// <summary>Maße und Zoom, die gerade gelten.</summary>
    public required Feldmass Mass { get; set; }

    public Bausteinbestand Bestand { get; set; } = Bausteinbestand.Leer;

    /// <summary>
    /// Gesetzt, solange statt des Rasters Vorschau, Menü, Tastenbild, Titelblatt oder Editor zu sehen ist.
    /// </summary>
    public Blatt? Blatt
    {
        get;
        set
        {
            if (!SchreibtWeiter(field, value))
            {
                Schreibfolge++;
            }

            field = value;
        }
    }

    /// <summary>
    /// Zählt, wie oft Titelblatt oder Editor verlassen oder gegen einen anderen Entwurf getauscht wurden. Was auf
    /// einen Stand wartet, erkennt daran, ob es ihn noch gibt.
    /// </summary>
    public int Schreibfolge { get; private set; }

    /// <summary>
    /// Zählt, was am Text eines Entwurfs anderes geschah als Schreiben in einem Wert der Liste. Danach kann an der
    /// Nummer einer Zeile eine andere stehen: wer auf eine Zeile wartet, erkennt es daran.
    /// </summary>
    public int Zeilenfolge { get; set; }

    /// <summary>
    /// Woran gerade geschrieben wird. Er überlebt das Blatt: ein geänderter steht beim nächsten Öffnen wieder da,
    /// auch nach einem Neustart.
    /// </summary>
    public Entwurf? Entwurf { get; set; }

    /// <summary>Der Titel eines geänderten Entwurfs; gibt es einen, steht im Raster seine Marke.</summary>
    public string? Ungespeichert => Entwurf is { Geaendert: true } entwurf ? entwurf.Name : null;

    /// <summary>Steht in der Fußzeile, bis die nächste Taste etwas tut.</summary>
    public string? Meldung { get; set; }

    /// <summary>Was beim nächsten Öffnen gemeldet wird, weil es kein Feld dafür gab.</summary>
    public string? Nachricht { get; set; }

    /// <summary>Stand und Zeit der letzten Meldung des Tastengriffs, für Tasten ans Programm.</summary>
    public Modifikatoren Modifikatoren { get; set; }

    public uint Tastenzeit { get; set; }

    private static bool SchreibtWeiter(Blatt? bisher, Blatt? neu) => (bisher, neu) switch
    {
        (Editorblatt a, Editorblatt b) => Ziel(a.Entwurf) == Ziel(b.Entwurf),
        (Titelblatt a, Titelblatt b) => Ziel(a.Entwurf) == Ziel(b.Entwurf),
        _ => false,
    };

    private static (Titelziel, string?, string) Ziel(Entwurf entwurf) => (entwurf.Ziel, entwurf.Bezug, entwurf.Anfang);
}
