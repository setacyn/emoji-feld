using System.Text;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Kern;

/// <summary>Tastencodes aus linux/input-event-codes.h. Sie hängen nicht an der Tastaturbelegung.</summary>
public static class Tastencodes
{
    public const int Esc = 1;
    public const int Ruecktaste = 14;
    public const int Tab = 15;
    public const int Enter = 28;
    public const int StrgLinks = 29;
    public const int UmschaltLinks = 42;
    public const int Punkt = 52;
    public const int UmschaltRechts = 54;
    public const int AltLinks = 56;
    public const int Leertaste = 57;
    public const int Feststell = 58;
    public const int NumLock = 69;
    public const int ScrollLock = 70;
    public const int ZiffernblockEnter = 96;
    public const int StrgRechts = 97;
    public const int AltGr = 100;
    public const int Pos1 = 102;
    public const int Hoch = 103;
    public const int BildHoch = 104;
    public const int Links = 105;
    public const int Rechts = 106;
    public const int Ende = 107;
    public const int Runter = 108;
    public const int BildRunter = 109;
    public const int MetaLinks = 125;
    public const int MetaRechts = 126;
    public const int F1 = 59;
    public const int F2 = 60;
    public const int F3 = 61;
    public const int F8 = 66;
    public const int F10 = 68;
    public const int F11 = 87;
    public const int F12 = 88;
    public const int Einfg = 110;
    public const int Entf = 111;
    public const int ZiffernblockMinus = 74;
    public const int ZiffernblockPlus = 78;
    public const int ZiffernblockNull = 82;

    /// <summary>Die Tasten des Ziffernblocks samt seinem Enter.</summary>
    public static bool IstZiffernblock(int code) =>
        code is (>= 71 and <= 83) or 55 or 98 or ZiffernblockEnter or 117 or 118 or 121;

    /// <summary>Tasten, die allein nichts tun: Umschalten, Strg, Alt, Meta und die Sperrtasten.</summary>
    public static bool IstHaltetaste(int code) => code is UmschaltLinks or UmschaltRechts or StrgLinks or StrgRechts
        or AltLinks or AltGr or MetaLinks or MetaRechts or Feststell or NumLock or ScrollLock;
}

/// <summary>Welche Zusatztasten gerade gehalten werden.</summary>
public readonly record struct Haltung(bool Umschalt, bool Strg, bool Alt, bool Meta)
{
    /// <summary>Wählt nur eine Zeichenebene; zusammen mit Strg gilt kein Baustein-Kürzel.</summary>
    public bool AltGr { get; init; }
}

/// <summary>Was Buchstaben bei offenem Feld tun.</summary>
public enum Tippmodus
{
    /// <summary>Buchstaben und Ziffern suchen.</summary>
    Suchen,

    /// <summary>Jedes Zeichen schließt das Feld und geht ins Programm.</summary>
    Durchreichen,
}

public enum Tastenbefehl
{
    /// <summary>Gehört dem Programm: Feld schließen und die Taste weiterreichen.</summary>
    Durchreichen,

    /// <summary>Zusatztaste allein: weiterreichen, Feld bleibt.</summary>
    Haltetaste,
    Bewegen,
    NaechsterAbschnitt,
    VorigerAbschnitt,
    NaechsteAnsicht,
    VorigeAnsicht,
    Einsetzen,
    Hautton,
    Anheften,
    Schreiben,
    Loeschen,

    /// <summary>Feld schließen, die Taste erreicht das Programm nicht.</summary>
    Schliessen,

    /// <summary>Den Baustein auf dieser Taste einsetzen.</summary>
    Baustein,

    /// <summary>Auf einem Blatt: Text rollen bzw. den Menüpunkt wechseln.</summary>
    BlattBewegen,

    /// <summary>Auf einem Blatt: anderer Wert (links: voriger, rechts: nächster), etwa die Einfügeart.</summary>
    BlattWert,

    /// <summary>Ein Blatt zurück.</summary>
    BlattZurueck,

    /// <summary>Das Zahnrad des gewählten Eintrags.</summary>
    Menue,

    /// <summary>Im Menü: alle Tasten des Eintrags lösen.</summary>
    TasteLoesen,

    /// <summary>Im Menü: den Text im Editor öffnen.</summary>
    Bearbeiten,

    /// <summary>Beim Belegen: diese Taste soll es sein.</summary>
    TasteGewaehlt,

    NeuerBaustein,
    OrdnerOeffnen,

    /// <summary>Alles größer (Zoom).</summary>
    Groesser,

    /// <summary>Alles kleiner (Zoom).</summary>
    Kleiner,

    /// <summary>Zurück zur Größe aus der Konfiguration.</summary>
    Standardgroesse,

    /// <summary>Beim Schreiben im Feld: den Text oder den Cursor ändern.</summary>
    Puffer,

    /// <summary>Beim Schreiben im Feld: die Taste tut nichts, auch das Programm bekommt sie nicht.</summary>
    Verschlucken,

    /// <summary>Beim Schreiben im Feld Strg+C und Strg+X: Kopieren gibt es dort noch nicht.</summary>
    Zwischenablage,

    /// <summary>Im Menü: dem Eintrag einen anderen Namen geben.</summary>
    Umbenennen,

    /// <summary>Im Editor: den Cursor um sichtbare Zeilen oder eine Seite bewegen.</summary>
    Zeile,

    /// <summary>Im Editor: zwischen Titel und Text wechseln.</summary>
    FeldWechsel,

    /// <summary>Im Editor: schreiben, bei einem Konflikt als neuen Eintrag.</summary>
    Speichern,

    /// <summary>Im Editor bei einer Rückfrage: den Entwurf wegwerfen.</summary>
    Verwerfen,

    /// <summary>Beim Schreiben im Feld Strg+V: den Text der Zwischenablage einfügen.</summary>
    ZwischenablageEinfuegen,

    /// <summary>Im Editor F3: den Entwurf zurückstellen und ins Raster.</summary>
    Spaeter,

    /// <summary>Im Raster F3: am zurückgestellten Entwurf weiterschreiben.</summary>
    Weiterschreiben,

    /// <summary>Im Editor Strg+E: das Häkchen „extern öffnen“.</summary>
    ExternOeffnen,

    /// <summary>In der Liste eines Ablaufs: eine andere Zeile wählen, auch aus dem Wert heraus.</summary>
    ListeWaehlen,

    /// <summary>In der Liste Enter und Tab: bei gewählter Zeile in den Wert, auf „＋ Schritt“ anlegen.</summary>
    ListeOeffnen,

    /// <summary>In der Liste im Wert Enter, Tab und Esc: zurück zur Zeile, nichts wird verworfen.</summary>
    ListeSchliessen,

    /// <summary>In der Liste ← →: die Art der Zeile wechseln.</summary>
    ArtWechseln,

    /// <summary>In der Liste Einfg: ein neuer Schritt nach der gewählten Zeile.</summary>
    ZeileNeu,

    /// <summary>In der Liste Entf: die gewählte Zeile löschen.</summary>
    ZeileLoeschen,

    /// <summary>In der Liste Strg+↑ ↓: die Zeile mit der Nachbarzeile tauschen.</summary>
    ZeileSchieben,

    /// <summary>In der Liste ein druckbares Zeichen bei gewählter Zeile.</summary>
    ListeZeichen,

    /// <summary>In der Liste die Rücktaste bei gewählter Zeile: sie löscht keine.</summary>
    ListeRuecktaste,

    /// <summary>In der Liste F8: zur Zeile, die nicht verstanden wird.</summary>
    ZumFehler,

    /// <summary>Im Editor eines Ablaufs Strg+L: „als Text“ oder „als Liste“.</summary>
    AnsichtWechseln,
}

/// <summary>Was statt des Rasters zu sehen ist.</summary>
public enum Blattart
{
    Keines,
    Vorschau,
    Menue,
    Tastenbild,

    /// <summary>Das Tastenbild wartet auf die Taste, die belegt werden soll.</summary>
    Belegen,

    /// <summary>Im Feld wird geschrieben; die Tasten deutet <see cref="Schreibtasten"/>.</summary>
    Schreiben,
}

public readonly record struct Deutung(Tastenbefehl Befehl, Bewegung Bewegung = default, string? Zeichen = null)
{
    /// <summary>Der Baustein auf der Taste.</summary>
    public string? Schluessel { get; init; }

    /// <summary>Beim Belegen: die gewählte Taste.</summary>
    public Kuerzel? Kuerzel { get; init; }

    /// <summary>Beim Schreiben im Feld: was mit dem Text geschieht.</summary>
    public Pufferschritt? Schritt { get; init; }

    /// <summary>Halten wiederholt diesen Befehl nicht.</summary>
    public bool Einmalig { get; init; }

    /// <summary>Bei der Bewegung nach Zeilen: die Markierung wächst mit.</summary>
    public bool Markierend { get; init; }
}

/// <summary>Der Zustand, von dem die Bedeutung einer Taste abhängt.</summary>
public readonly record struct Tastenlage(Haltung Haltung, Tippmodus Modus, bool SucheLeer, int Schliesstaste)
{
    /// <summary>Die Leertaste schließt nur, statt auch ins Programm zu gehen.</summary>
    public bool LeertasteVerschlucken { get; init; }

    /// <summary>Der Baustein, auf dessen Kürzel die Taste zusammen mit Strg liegt.</summary>
    public string? Belegt { get; init; }

    public Blattart Blatt { get; init; }

    /// <summary>Im Menü: ob sich sein Eintrag umbenennen lässt; sonst sucht „u“ wie jeder Buchstabe.</summary>
    public bool Umbenennbar { get; init; }

    /// <summary>F2 gehört dem Feld (Ansicht und Kürzel der Bausteine sind an).</summary>
    public bool Funktionen { get; init; }

    /// <summary>Es gibt einen ungespeicherten Entwurf: im Raster gehört F3 dann dem Feld.</summary>
    public bool Entwurf { get; init; }

    /// <summary>Dazu Einfg: nur wo ein neuer Baustein entstehen kann (Ansicht „Bausteine“ und Suche).</summary>
    public bool Anlegen { get; init; }

    /// <summary>Beim Belegen: wie die gedrückte Taste heißt, falls sie sich belegen lässt.</summary>
    public Kuerzel? Taste { get; init; }

    /// <summary>Was die Taste zusammen mit Strg an der Größe ändert; nichts, wenn sie das nicht tut.</summary>
    public Tastenbefehl? Groessentaste { get; init; }
}

/// <summary>Was eine gedrückte Taste bei offenem Feld bedeutet.</summary>
public static class Tastendeutung
{
    /// <summary>
    /// Plus, Minus und Null, auf der Haupttastatur nach ihrer Beschriftung. „=“ zählt wie Plus: auf US-Tastaturen
    /// teilen sich beide eine Taste.
    /// </summary>
    public static Tastenbefehl? Groessentaste(int code, string beschriftung) => (code, beschriftung) switch
    {
        (Tastencodes.ZiffernblockPlus, _) or (_, "+" or "=") => Tastenbefehl.Groesser,
        (Tastencodes.ZiffernblockMinus, _) or (_, "-") => Tastenbefehl.Kleiner,
        (Tastencodes.ZiffernblockNull, _) or (_, "0") => Tastenbefehl.Standardgroesse,
        _ => null,
    };

    // zeichen: was die Taste in der aktuellen Belegung schreibt; nur für die Suche gebraucht.
    public static Deutung Deute(int code, Tastenlage lage, string? zeichen = null)
    {
        if (Tastencodes.IstHaltetaste(code))
        {
            return new(Tastenbefehl.Haltetaste);
        }

        var haltung = lage.Haltung;

        // Win+. schließt, falls KWin den Kurzbefehl an den Griff liefert.
        if (haltung.Meta && code == lage.Schliesstaste)
        {
            return new(Tastenbefehl.Schliessen);
        }

        if (haltung.Meta || haltung.Alt)
        {
            return new(Tastenbefehl.Durchreichen);
        }

        // Beim Belegen zählt jede Taste, mit oder ohne Strg.
        if (lage.Blatt == Blattart.Belegen)
        {
            return BeimBelegen(code, lage);
        }

        if (haltung.Strg)
        {
            return MitStrg(code, lage);
        }

        return AufDemBlatt(code, lage, zeichen)
            ?? Funktionstaste(code, lage)
            ?? Ansteuerung(code, haltung.Umschalt)
            ?? Eingabe(code, lage, zeichen);
    }

    // Tab, Enter und Komma gehören dem Feld; danach gilt die eigene Belegung, sie geht der Größe vor.
    private static Deutung MitStrg(int code, Tastenlage lage) => code switch
    {
        Tastencodes.Tab => new(lage.Haltung.Umschalt ? Tastenbefehl.VorigeAnsicht : Tastenbefehl.NaechsteAnsicht),
        Tastencodes.Enter or Tastencodes.ZiffernblockEnter =>
            new(lage.Blatt == Blattart.Keines ? Tastenbefehl.Anheften : Tastenbefehl.Einsetzen),
        _ when lage.Belegt is { } belegt && !lage.Haltung.AltGr => new(Tastenbefehl.Baustein) { Schluessel = belegt },
        _ when lage.Groessentaste is { } groesse && !lage.Haltung.AltGr => new(groesse),
        _ => new(Tastenbefehl.Durchreichen),
    };

    private static Deutung BeimBelegen(int code, Tastenlage lage) => code switch
    {
        Tastencodes.Esc => new(Tastenbefehl.BlattZurueck),
        Tastencodes.Enter or Tastencodes.ZiffernblockEnter => new(Tastenbefehl.Einsetzen), // bestätigt die Rückfrage
        _ => new(Tastenbefehl.TasteGewaehlt) { Kuerzel = lage.Taste },
    };

    // Was hier nicht steht, verlässt das Blatt und wirkt wie im Raster.
    private static Deutung? AufDemBlatt(int code, Tastenlage lage, string? zeichen) => (lage.Blatt, code) switch
    {
        (Blattart.Keines, _) => null,
        (Blattart.Menue, Tastencodes.F2) => new(Tastenbefehl.BlattZurueck),
        (_, Tastencodes.Esc) => new(Tastenbefehl.BlattZurueck),
        (Blattart.Tastenbild, _) => null,
        (_, Tastencodes.Enter or Tastencodes.ZiffernblockEnter) => new(Tastenbefehl.Einsetzen),
        (_, Tastencodes.Links) => new(Tastenbefehl.BlattWert, Bewegung.Links),
        (_, Tastencodes.Rechts) => new(Tastenbefehl.BlattWert, Bewegung.Rechts),
        (_, Tastencodes.Hoch) => new(Tastenbefehl.BlattBewegen, Bewegung.Hoch),
        (_, Tastencodes.Runter) => new(Tastenbefehl.BlattBewegen, Bewegung.Runter),
        (_, Tastencodes.BildHoch) => new(Tastenbefehl.BlattBewegen, Bewegung.SeiteHoch),
        (_, Tastencodes.BildRunter) => new(Tastenbefehl.BlattBewegen, Bewegung.SeiteRunter),
        (_, Tastencodes.Pos1) => new(Tastenbefehl.BlattBewegen, Bewegung.Anfang),
        (_, Tastencodes.Ende) => new(Tastenbefehl.BlattBewegen, Bewegung.Ende),
        (Blattart.Menue, Tastencodes.Entf) => new(Tastenbefehl.TasteLoesen),
        (Blattart.Menue, _) when zeichen is "e" or "E" => new(Tastenbefehl.Bearbeiten),
        (Blattart.Menue, _) when lage.Umbenennbar && zeichen is "u" or "U" => new(Tastenbefehl.Umbenennen),
        _ => null,
    };

    // F2, F3 und Einfg wirken nur, wo es die Funktion gibt; sonst gehen sie ins Programm.
    private static Deutung? Funktionstaste(int code, Tastenlage lage) => code switch
    {
        Tastencodes.F2 when lage.Funktionen => new(Tastenbefehl.Menue),
        Tastencodes.F3 when lage.Entwurf && lage.Blatt == Blattart.Keines && !lage.Haltung.Umschalt =>
            new(Tastenbefehl.Weiterschreiben),
        Tastencodes.Einfg when lage.Anlegen =>
            new(lage.Haltung.Umschalt ? Tastenbefehl.OrdnerOeffnen : Tastenbefehl.NeuerBaustein),
        _ => null,
    };

    private static Deutung? Ansteuerung(int code, bool umschalt) => code switch
    {
        Tastencodes.Links => new(Tastenbefehl.Bewegen, Bewegung.Links),
        Tastencodes.Rechts => new(Tastenbefehl.Bewegen, Bewegung.Rechts),
        Tastencodes.Hoch => new(Tastenbefehl.Bewegen, Bewegung.Hoch),
        Tastencodes.Runter => new(Tastenbefehl.Bewegen, Bewegung.Runter),
        Tastencodes.Pos1 => new(Tastenbefehl.Bewegen, Bewegung.Anfang),
        Tastencodes.Ende => new(Tastenbefehl.Bewegen, Bewegung.Ende),
        Tastencodes.BildHoch => new(Tastenbefehl.Bewegen, Bewegung.SeiteHoch),
        Tastencodes.BildRunter => new(Tastenbefehl.Bewegen, Bewegung.SeiteRunter),
        Tastencodes.Tab => new(umschalt ? Tastenbefehl.VorigerAbschnitt : Tastenbefehl.NaechsterAbschnitt),
        Tastencodes.Enter or Tastencodes.ZiffernblockEnter =>
            new(umschalt ? Tastenbefehl.Hautton : Tastenbefehl.Einsetzen),
        Tastencodes.Esc => new(Tastenbefehl.Schliessen),
        _ => null,
    };

    private static Deutung Eingabe(int code, Tastenlage lage, string? zeichen)
    {
        if (lage.Modus != Tippmodus.Suchen)
        {
            return new(Tastenbefehl.Durchreichen);
        }

        // Sonst ist das Leerzeichen ein Zeichen wie jedes andere: Feld zu, ab ins Programm.
        if (code == Tastencodes.Leertaste && lage.LeertasteVerschlucken)
        {
            return new(Tastenbefehl.Schliessen);
        }

        if (code == Tastencodes.Ruecktaste)
        {
            return new(lage.SucheLeer ? Tastenbefehl.Durchreichen : Tastenbefehl.Loeschen);
        }

        return zeichen is { Length: > 0 } && Rune.TryGetRuneAt(zeichen, 0, out var rune) && Rune.IsLetterOrDigit(rune)
            ? new(Tastenbefehl.Schreiben, Zeichen: zeichen)
            : new(Tastenbefehl.Durchreichen);
    }
}
