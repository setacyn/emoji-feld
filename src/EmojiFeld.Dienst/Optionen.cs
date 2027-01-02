using System.Text.Json;
using System.Text.Json.Serialization;
using EmojiFeld.Anwendung;
using EmojiFeld.Kern;
using EmojiFeld.Kern.Bausteine;
using EmojiFeld.Wayland;
using EmojiFeld.Zeichnen;
using SkiaSharp;

namespace EmojiFeld.Dienst;

/// <summary>
/// Die eine Konfigurationsdatei. Fehlt sie, gelten die Vorgaben; ein unbrauchbarer Wert wird gemeldet
/// und durch die Vorgabe ersetzt.
/// </summary>
internal sealed class Optionen
{
    public int Spalten { get; set; } = 10;

    public int Zeilen { get; set; } = 6;

    public int ZellePx { get; set; } = 44;

    /// <summary>So viele Einträge zeigt „Zuletzt“; gespeichert bleibt alles.</summary>
    public int ZuletztAnzahl { get; set; } = 500;

    public int HaeufigAnzahl { get; set; } = 20;

    /// <summary>
    /// So viele Zeilen zeigt „Häufig“ höchstens, gefüllt nach der aktuellen Breite; 0: unbegrenzt.
    /// „haeufigAnzahl“ bleibt die Obergrenze.
    /// </summary>
    public int HaeufigZeilen { get; set; } = 1;

    /// <summary>„suchen“: Buchstaben suchen. „durchreichen“: jedes Zeichen schließt und geht ins Programm.</summary>
    public string Tippen { get; set; } = "suchen";

    /// <summary>
    /// Feld an der Kopfleiste mit der Maus verschieben; verschoben bleibt es bis zum Schließen stehen, beim
    /// nächsten Öffnen hängt es wieder am Textcursor. Aus: es hängt immer dort und läuft mit.
    /// </summary>
    public bool Verschieben { get; set; } = true;

    /// <summary>
    /// Größe mit dem Griff unten rechts und mit Strg+Mausrad bzw. Strg+Plus/Minus/0 ändern; aus: kein Griff, die
    /// Tasten wirken wie ohne diese Funktion.
    /// </summary>
    public bool GroesseAenderbar { get; set; } = true;

    /// <summary>
    /// „beimOeffnen“: solange das Feld offen ist, wird nichts umsortiert. „sofort“: Zuletzt, Häufig und
    /// Favoriten ordnen sich nach jedem Einsetzen neu.
    /// </summary>
    public string Reihenfolge { get; set; } = "beimOeffnen";

    /// <summary>Bei „suchen“: die Leertaste schließt nur, das Leerzeichen erreicht das Programm nicht.</summary>
    public bool LeertasteVerschlucken { get; set; }

    public int TrefferAnzahl { get; set; } = 100;

    /// <summary>Zeilen je Raste des Mausrads.</summary>
    public int RadZeilen { get; set; } = 2;

    /// <summary>Deckkraft des Feldes in Prozent.</summary>
    public int Deckkraft { get; set; } = 100;

    public int Schriftgroesse { get; set; } = 13;

    /// <summary>Größe eines Emojis in Prozent der Zelle.</summary>
    public int EmojiProzent { get; set; } = 66;

    public int Eckenradius { get; set; } = 8;

    public int Rand { get; set; } = 8;

    public int AnsichtsleistePx { get; set; } = 30;

    public int SuchzeilePx { get; set; } = 30;

    public int AbschnittsleistePx { get; set; } = 32;

    public int FusszeilePx { get; set; } = 28;

    /// <summary>„r,g,b“; ohne Angabe gilt das KDE-Farbschema.</summary>
    public string? FarbeGrund { get; set; }

    public string? FarbeSchrift { get; set; }

    public string? FarbeMarkierung { get; set; }

    /// <summary>Gegen ein Nachbild beim Schließen: „bildschirm“, „puffer“ oder „aus“.</summary>
    public string Nachbild { get; set; } = "bildschirm";

    public int WiederholVerzoegerungMs { get; set; } = 400;

    public int WiederholAbstandMs { get; set; } = 40;

    /// <summary>Tastencode, der zusammen mit Meta schließt, falls KWin ihn an den Griff liefert.</summary>
    public int Schliesstaste { get; set; } = Tastencodes.Punkt;

    public string EmojiTestPfad { get; set; } = "/usr/share/unicode/emoji/emoji-test.txt";

    public string EmojiSchriftPfad { get; set; } = "/usr/share/fonts/truetype/noto/NotoColorEmoji.ttf";

    public string? VerlaufPfad { get; set; }

    /// <summary>Die Liste der Fassung 0.1; nur noch zur einmaligen Übernahme gelesen.</summary>
    public string? ZuletztPfad { get; set; }

    /// <summary>Von Hand gepflegte Namen und Stichwörter.</summary>
    public string? EigeneNamenPfad { get; set; }

    /// <summary>Zustandsdatei der KDE-Emoji-Auswahl; nur beim ersten Start gelesen.</summary>
    public string? StartbestandPfad { get; set; }

    /// <summary>Programm und Argumente für Fenster ohne Textfeld; leer schaltet den Ersatz ab.</summary>
    public string[] Ersatzbefehl { get; set; } = ["plasma-emojier"];

    /// <summary>Hier liegen eigene Bausteine und ihre Tasten.</summary>
    public string Datenordner { get; set; } = "~/Emoji-Feld";

    /// <summary>Ansicht „Bausteine“, Zahnrad, Tastenbild und die Knöpfe dazu; false: das Feld sieht aus wie 0.3.</summary>
    public bool Bausteine { get; set; } = true;

    /// <summary>
    /// Wo „Text bearbeiten“ und „＋ Neu“ schreiben: „feld“ (der Editor im Feld) oder „extern“ (das Programm unter
    /// „editor“). Das Häkchen „extern öffnen“ und das Zahnrad ändern die Wahl für alle Einträge.
    /// </summary>
    public string Bearbeiten { get; set; } = "feld";

    /// <summary>
    /// Wie der Editor einen Ablauf zuerst zeigt: „liste“ (Schritte mit Art und Wert) oder „text“ (die Zeilen der
    /// Datei). „als Text“ und „als Liste“ im Editor ändern es für diesen Entwurf.
    /// </summary>
    public string AblaufAnsicht { get; set; } = "liste";

    /// <summary>
    /// Das Programm, mit dem extern bearbeitet wird; der Pfad wird angehängt. Im Feld nur für Verweise und was der
    /// Editor nicht kann.
    /// </summary>
    public string[] Editor { get; set; } = ["xdg-open"];

    /// <summary>Womit „Ordner öffnen“ den Datenordner zeigt.</summary>
    public string[] OrdnerBefehl { get; set; } = ["xdg-open"];

    /// <summary>So lange Strg allein gehalten zeigt das Tastenbild; 0 schaltet das ab.</summary>
    public int TastenbildNachMs { get; set; } = 300;

    /// <summary>
    /// Abläufe aus „.ablauf“-Dateien zeigen und starten; jeder läuft erst, nachdem er hier freigegeben wurde.
    /// </summary>
    public bool Ablaeufe { get; set; } = true;

    /// <summary>Ruhe nach jeder Taste eines Ablaufs in Millisekunden, ehe es weitergeht.</summary>
    public int AblaufNachTasteMs { get; set; } = 150;

    /// <summary>Danach endet jeder Ablauf; 0: keine Grenze.</summary>
    public int AblaufHoechstdauerMinuten { get; set; } = 10;

    /// <summary>„alle“, „ohnePfeile“ oder „aus“: welche Strg-Kürzel der Bausteine gelten.</summary>
    public string Kuerzel { get; set; } = "alle";

    /// <summary>Nach einem langen Text das Feld schließen.</summary>
    public bool NachLangemSchliessen { get; set; } = true;

    /// <summary>
    /// Ein Terminal am aktiven Fenster erkennen. Aus: die Fensterliste (sie enthält Titel) wird nicht
    /// angefragt.
    /// </summary>
    public bool Zielerkennung { get; set; } = true;

    /// <summary>
    /// Programme mit eingebettetem Terminal: dort ist ein Feld ohne Hinweise (Inhaltstyp 0/0) ein Terminal.
    /// </summary>
    public string[] TerminalsImFenster { get; set; } = ["org.kde.kate", "org.kde.dolphin"];

    /// <summary>Anwendungskennungen der Terminals.</summary>
    public string[] Terminals { get; set; } =
    [
        "org.kde.konsole", "org.kde.yakuake", "kitty", "Alacritty", "foot", "org.wezfurlong.wezterm",
        "com.mitchellh.ghostty", "org.gnome.Console", "org.gnome.Ptyxis",
    ];

    public static Optionen Lade(string pfad, Action<string> warne)
    {
        var optionen = new Optionen();

        try
        {
            if (File.Exists(pfad))
            {
                optionen = JsonSerializer.Deserialize(File.ReadAllText(pfad), OptionenJson.Default.Optionen) ?? optionen;
            }
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            warne($"Konfiguration {pfad} nicht lesbar, es gelten die Vorgaben: {e.Message}");
        }

        optionen.Begrenze(warne);
        return optionen;
    }

    /// <summary>Wert zu „bildschirm“, „puffer“ oder „aus“; sonst nichts.</summary>
    public static Nachputzen? NachputzenVon(string? text) => text?.ToLowerInvariant() switch
    {
        "aus" => Nachputzen.Aus,
        "puffer" => Nachputzen.Puffer,
        "bildschirm" => Nachputzen.Bildschirm,
        _ => null,
    };

    /// <summary>Ohne Ansicht und ohne Kürzel braucht es weder Datenordner noch Fensterliste.</summary>
    public bool BrauchtBausteine() => Bausteine || KuerzelWert() != Kuerzelmodus.Aus;

    /// <summary>Ob die Fensterliste (sie enthält Titel) angefragt wird.</summary>
    public bool ErkenntZiele() => Zielerkennung && BrauchtBausteine();

    public Kuerzelmodus KuerzelWert() => Enum.TryParse<Kuerzelmodus>(Kuerzel, ignoreCase: true, out var wert)
        && Enum.IsDefined(wert) ? wert : Kuerzelmodus.Alle;

    public Reihenfolge ReihenfolgeWert() =>
        string.Equals(Reihenfolge, "sofort", StringComparison.OrdinalIgnoreCase)
            ? Anwendung.Reihenfolge.Sofort
            : Anwendung.Reihenfolge.BeimOeffnen;

    public Feldmass Mass() => new(ZellePx, new Rastermass(Spalten, Zeilen))
    {
        Rand = Rand,
        Ansichtsleiste = AnsichtsleistePx,
        Suchzeile = SuchzeilePx,
        Abschnittsleiste = AbschnittsleistePx,
        Fusszeile = FusszeilePx,
        Knoepfe = Bausteine,
        Griff = GroesseAenderbar,
        // Eine Zeile der Liste fasst eine Zeile Text in der kleinen Schrift, dazu etwas Rand.
        Listenzeilenhoehe = (int)Math.Ceiling(Schriftgroesse * 0.88 * 1.45) + 3,
    };

    /// <summary>Aussehen: die Farben des Systems, sofern nicht einzeln angegeben.</summary>
    public Aussehen Aussehen(Farbschema system, Action<string> warne)
    {
        SKColor Farbe(string? wert, SKColor sonst, string name)
        {
            var gelesen = Farbschema.Lies(wert);

            if (wert is not null && gelesen is null)
            {
                warne($"{name} = {wert} ist keine Farbe „r,g,b“.");
            }

            return gelesen ?? sonst;
        }

        return new Aussehen
        {
            Farben = new Farbschema(
                Farbe(FarbeGrund, system.Grund, nameof(FarbeGrund)),
                Farbe(FarbeSchrift, system.Schrift, nameof(FarbeSchrift)),
                Farbe(FarbeMarkierung, system.Markierung, nameof(FarbeMarkierung))),
            Deckkraft = Deckkraft,
            Schriftgrad = Schriftgroesse,
            EmojiProzent = EmojiProzent,
            Eckenradius = Eckenradius,
        };
    }

    public Bearbeitungsart BearbeitenWert() =>
        string.Equals(Bearbeiten, "extern", StringComparison.OrdinalIgnoreCase)
            ? Bearbeitungsart.Extern
            : Bearbeitungsart.Feld;

    public Ablaufansicht AblaufAnsichtWert() =>
        string.Equals(AblaufAnsicht, "text", StringComparison.OrdinalIgnoreCase)
            ? Ablaufansicht.Text
            : Ablaufansicht.Liste;

    public Tippmodus Tippmodus() =>
        string.Equals(Tippen, "durchreichen", StringComparison.OrdinalIgnoreCase)
            ? Kern.Tippmodus.Durchreichen
            : Kern.Tippmodus.Suchen;

    public Feldeinstellungen Einstellungen() => new(
        new Rastermass(Spalten, Zeilen),
        ZuletztAnzahl,
        HaeufigAnzahl,
        TimeSpan.FromMilliseconds(WiederholVerzoegerungMs),
        TimeSpan.FromMilliseconds(WiederholAbstandMs),
        Schliesstaste,
        Tippmodus())
    {
        Reihenfolge = ReihenfolgeWert(),
        LeertasteVerschlucken = LeertasteVerschlucken,
        TrefferAnzahl = TrefferAnzahl,
        HaeufigZeilen = HaeufigZeilen,
        RadZeilen = RadZeilen,
        Kuerzel = KuerzelWert(),
        NachLangemSchliessen = NachLangemSchliessen,
        Bausteine = Bausteine,
        GroesseAenderbar = GroesseAenderbar,
        TastenbildNach = TimeSpan.FromMilliseconds(TastenbildNachMs),
        Ablaeufe = Ablaeufe,
        Bearbeiten = BearbeitenWert(),
        AblaufAnsicht = AblaufAnsichtWert(),
        AblaufNachTaste = TimeSpan.FromMilliseconds(AblaufNachTasteMs),
        AblaufHoechstdauer = TimeSpan.FromMinutes(AblaufHoechstdauerMinuten),
    };

    private void Begrenze(Action<string> warne)
    {
        var vorgabe = new Optionen();
        Spalten = Zwischen(Spalten, 4, Groessenregeln.HoechsteSpalten, vorgabe.Spalten, nameof(Spalten), warne);
        Zeilen = Zwischen(Zeilen, 2, Groessenregeln.HoechsteZeilen, vorgabe.Zeilen, nameof(Zeilen), warne);
        ZellePx = Zwischen(ZellePx, 24, 128, vorgabe.ZellePx, nameof(ZellePx), warne);
        ZuletztAnzahl = Zwischen(ZuletztAnzahl, 0, 5000, vorgabe.ZuletztAnzahl, nameof(ZuletztAnzahl), warne);
        TrefferAnzahl = Zwischen(TrefferAnzahl, 1, 1000, vorgabe.TrefferAnzahl, nameof(TrefferAnzahl), warne);
        RadZeilen = Zwischen(RadZeilen, 1, 20, vorgabe.RadZeilen, nameof(RadZeilen), warne);
        Deckkraft = Zwischen(Deckkraft, 20, 100, vorgabe.Deckkraft, nameof(Deckkraft), warne);
        Schriftgroesse = Zwischen(Schriftgroesse, 8, 32, vorgabe.Schriftgroesse, nameof(Schriftgroesse), warne);
        EmojiProzent = Zwischen(EmojiProzent, 40, 90, vorgabe.EmojiProzent, nameof(EmojiProzent), warne);
        Eckenradius = Zwischen(Eckenradius, 0, 40, vorgabe.Eckenradius, nameof(Eckenradius), warne);
        Rand = Zwischen(Rand, 0, 40, vorgabe.Rand, nameof(Rand), warne);
        AnsichtsleistePx = Zwischen(AnsichtsleistePx, 20, 80, vorgabe.AnsichtsleistePx, nameof(AnsichtsleistePx), warne);
        SuchzeilePx = Zwischen(SuchzeilePx, 20, 80, vorgabe.SuchzeilePx, nameof(SuchzeilePx), warne);
        AbschnittsleistePx = Zwischen(AbschnittsleistePx, 20, 80, vorgabe.AbschnittsleistePx, nameof(AbschnittsleistePx), warne);
        FusszeilePx = Zwischen(FusszeilePx, 20, 80, vorgabe.FusszeilePx, nameof(FusszeilePx), warne);
        HaeufigAnzahl = Zwischen(HaeufigAnzahl, 0, 500, vorgabe.HaeufigAnzahl, nameof(HaeufigAnzahl), warne);
        HaeufigZeilen = Zwischen(HaeufigZeilen, 0, 500, vorgabe.HaeufigZeilen, nameof(HaeufigZeilen), warne);
        AblaufNachTasteMs = Zwischen(
            AblaufNachTasteMs, 100, 1000, vorgabe.AblaufNachTasteMs, nameof(AblaufNachTasteMs), warne);
        AblaufHoechstdauerMinuten = Zwischen(
            AblaufHoechstdauerMinuten, 0, 100_000, vorgabe.AblaufHoechstdauerMinuten, nameof(AblaufHoechstdauerMinuten),
            warne);

        if (Tippen is null || !(Tippen.Equals("suchen", StringComparison.OrdinalIgnoreCase)
            || Tippen.Equals("durchreichen", StringComparison.OrdinalIgnoreCase)))
        {
            warne($"Tippen = {Tippen} ist weder „suchen“ noch „durchreichen“, es gilt „{vorgabe.Tippen}“.");
            Tippen = vorgabe.Tippen;
        }

        if (Reihenfolge is null || !(Reihenfolge.Equals("beimOeffnen", StringComparison.OrdinalIgnoreCase)
            || Reihenfolge.Equals("sofort", StringComparison.OrdinalIgnoreCase)))
        {
            warne($"Reihenfolge = {Reihenfolge} ist weder „beimOeffnen“ noch „sofort“, es gilt „{vorgabe.Reihenfolge}“.");
            Reihenfolge = vorgabe.Reihenfolge;
        }

        if (NachputzenVon(Nachbild) is null)
        {
            warne($"Nachbild = {Nachbild} ist unbekannt, es gilt „{vorgabe.Nachbild}“.");
            Nachbild = vorgabe.Nachbild;
        }

        if (Kuerzel is null || !(Kuerzel.Equals("alle", StringComparison.OrdinalIgnoreCase)
            || Kuerzel.Equals("ohnePfeile", StringComparison.OrdinalIgnoreCase)
            || Kuerzel.Equals("aus", StringComparison.OrdinalIgnoreCase)))
        {
            warne($"Kuerzel = {Kuerzel} ist weder „alle“, „ohnePfeile“ noch „aus“, es gilt „{vorgabe.Kuerzel}“.");
            Kuerzel = vorgabe.Kuerzel;
        }

        if (Bearbeiten is null || !(Bearbeiten.Equals("feld", StringComparison.OrdinalIgnoreCase)
            || Bearbeiten.Equals("extern", StringComparison.OrdinalIgnoreCase)))
        {
            warne($"Bearbeiten = {Bearbeiten} ist weder „feld“ noch „extern“, es gilt „{vorgabe.Bearbeiten}“.");
            Bearbeiten = vorgabe.Bearbeiten;
        }

        if (AblaufAnsicht is null || !(AblaufAnsicht.Equals("liste", StringComparison.OrdinalIgnoreCase)
            || AblaufAnsicht.Equals("text", StringComparison.OrdinalIgnoreCase)))
        {
            warne($"AblaufAnsicht = {AblaufAnsicht} ist weder „liste“ noch „text“, es gilt „{vorgabe.AblaufAnsicht}“.");
            AblaufAnsicht = vorgabe.AblaufAnsicht;
        }

        if (string.IsNullOrWhiteSpace(Datenordner))
        {
            Datenordner = vorgabe.Datenordner;
        }

        if (TastenbildNachMs != 0)
        {
            TastenbildNachMs = Zwischen(TastenbildNachMs, 100, 5000, vorgabe.TastenbildNachMs, nameof(TastenbildNachMs), warne);
        }

        Editor = Befehl(Editor, vorgabe.Editor, nameof(Editor), warne);
        OrdnerBefehl = Befehl(OrdnerBefehl, vorgabe.OrdnerBefehl, nameof(OrdnerBefehl), warne);
        Ersatzbefehl = Befehl(Ersatzbefehl, vorgabe.Ersatzbefehl, nameof(Ersatzbefehl), warne);
        Terminals ??= vorgabe.Terminals;
        TerminalsImFenster ??= vorgabe.TerminalsImFenster;
        EmojiTestPfad = Pfadangabe(EmojiTestPfad, nameof(EmojiTestPfad), warne) ?? vorgabe.EmojiTestPfad;
        EmojiSchriftPfad = Pfadangabe(EmojiSchriftPfad, nameof(EmojiSchriftPfad), warne) ?? vorgabe.EmojiSchriftPfad;
        VerlaufPfad = Pfadangabe(VerlaufPfad, nameof(VerlaufPfad), warne);
        ZuletztPfad = Pfadangabe(ZuletztPfad, nameof(ZuletztPfad), warne);
        EigeneNamenPfad = Pfadangabe(EigeneNamenPfad, nameof(EigeneNamenPfad), warne);
        StartbestandPfad = Pfadangabe(StartbestandPfad, nameof(StartbestandPfad), warne);
    }

    // Ein leerer Pfad ist keiner: dann gilt wie ohne Angabe die Vorgabe.
    private static string? Pfadangabe(string? wert, string name, Action<string> warne)
    {
        if (wert is null || !string.IsNullOrWhiteSpace(wert))
        {
            return wert;
        }

        warne($"{name} ist leer, es gilt die Vorgabe.");
        return null;
    }

    // Ein leerer Befehl schaltet ab. Ohne Programmnamen oder mit „null“ darin ließe er sich nie starten.
    private static string[] Befehl(string[]? wert, string[] vorgabe, string name, Action<string> warne)
    {
        if (wert is null)
        {
            return vorgabe;
        }

        if (wert.Length == 0 || (!string.IsNullOrWhiteSpace(wert[0]) && wert.All(teil => teil is not null)))
        {
            return wert;
        }

        warne($"{name} nennt kein Programm oder enthält „null“, es gilt die Vorgabe.");
        return vorgabe;
    }

    private static int Zwischen(int wert, int von, int bis, int vorgabe, string name, Action<string> warne)
    {
        if (wert >= von && wert <= bis)
        {
            return wert;
        }

        warne($"{name} = {wert} liegt nicht zwischen {von} und {bis}, es gilt {vorgabe}.");
        return vorgabe;
    }
}

[JsonSourceGenerationOptions(
    PropertyNameCaseInsensitive = true,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true)]
[JsonSerializable(typeof(Optionen))]
internal sealed partial class OptionenJson : JsonSerializerContext;
