using EmojiFeld.Anwendung;
using EmojiFeld.Anwendung.Ablaeufe;
using EmojiFeld.Kern;
using EmojiFeld.Kern.Ablaeufe;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Tests;

/// <summary>Alle Ports in einem: merkt sich, was die Anwendung nach außen tut.</summary>
internal sealed class Attrappe : ITextziel, ITastenziel, ITastengriff, ITastenbelegung, IFeldanzeige, IFeldzeichner,
    IEmojikatalog, IEigeneNamen, IVerlaufspeicher, IErsatzauswahl, IBausteinverzeichnis, IBausteininhalt, IZielerkennung,
    IBausteinablage, IEditor, IGroessenspeicher, IAblaufinhalt, IAblaufausgabe, IFreigaben, IZeichenbildung,
    IEintragsschreiber, IEintragstexte, IEntwurfsspeicher, IBearbeitungsspeicher, IZwischenablage
{
    private const int TasteKomma = 51;

    public List<string> Eingesetzt { get; } = [];

    public List<(int Code, bool Gedrueckt)> Weitergereicht { get; } = [];

    /// <summary>Alles, was ans Programm ging, in seiner Reihenfolge: Text, Taste, Zusatztasten.</summary>
    public List<string> Ablauf { get; } = [];

    public Dictionary<int, string> Belegung { get; } = new() { [TasteKomma] = ",", [3] = "1" };

    public Dictionary<int, string> Beschriftung { get; } = new() { [34] = "g", [44] = "z", [TasteKomma] = "," };

    public IReadOnlyDictionary<string, Eigenname> Namen { get; set; } = new Dictionary<string, Eigenname>();

    public Modifikatoren Modifikator { get; private set; }

    public int Griffe { get; private set; }

    public int Ersatzstarts { get; private set; }

    public int Zeichnungen { get; private set; }

    public Feldbild? Sichtbar { get; private set; }

    public Verlauf Verlauf { get; private set; } = Verlauf.Leer;

    public Bausteinbestand Bestand { get; set; } = Bausteinbestand.Leer;

    public Dictionary<string, Ergebnis<string>> Texte { get; } = [];

    public Ziel Aktuell { get; set; } = new(Zieltyp.Anderes, "org.kde.kate");

    /// <summary>Was zuletzt gezeichnet wurde: das Blatt, die Auswahl und die Meldung in der Fußzeile.</summary>
    public Blatt? Blattbild { get; private set; }

    public Vorschau? Vorschaubild => Blattbild as Vorschau;

    public Menue? Menuebild => Blattbild as Menue;

    public Tastenbild? Tastenbild => Blattbild as Tastenbild;

    public Auswahl? Rasterbild { get; private set; }

    /// <summary>Was die Ablage und der Editor getan haben.</summary>
    public List<string> Getan { get; } = [];

    /// <summary>Womit die Ablage scheitert, sofern gesetzt.</summary>
    public string? Ablagefehler { get; set; }

    /// <summary>Was nach dem Schreiben gilt, so wie es das Verzeichnis neu läse.</summary>
    public Func<Bausteinbestand, Bausteinbestand> NachDemSchreiben { get; set; } = b => b;

    public string? Meldung { get; private set; }

    public int Skalierung { get; init; } = 1;

    public int Vorschauzeilen { get; set; } = 3;

    public Feldausgaenge Ausgaenge() => new(
        this, this, this, this, this, this, this, this, this, this, this, this, this, this, this, this, this, this, this,
        this, this, this, this, this, this);

    /// <summary>Jedes verlangte Lesen der Zwischenablage; der Test liefert selbst, wann er will.</summary>
    public List<Action<Ablagelesung>> Ablagelesen { get; } = [];

    void IZwischenablage.Lies(Action<Ablagelesung> fertig) => Ablagelesen.Add(fertig);

    /// <summary>Was als Entwurf auf der Platte steht; beim Start wird es geladen.</summary>
    public Entwurf? GemerkterEntwurf { get; set; }

    /// <summary>Was beim Laden gemeldet wird, sofern gesetzt.</summary>
    public string? Entwurfshinweis { get; set; }

    /// <summary>Jeder Schreibversuch in seiner Reihenfolge; nichts heißt entfernt.</summary>
    public List<Entwurf?> Entwurfsschreiben { get; } = [];

    /// <summary>Ob sich der Entwurf nicht speichern lässt.</summary>
    public bool Entwurfsfehler { get; set; }

    Entwurfsladung IEntwurfsspeicher.Lade() => new(GemerkterEntwurf, Entwurfshinweis);

    bool IEntwurfsspeicher.Speichere(Entwurf? entwurf)
    {
        Entwurfsschreiben.Add(entwurf);

        if (Entwurfsfehler)
        {
            return false;
        }

        GemerkterEntwurf = entwurf;
        return true;
    }

    /// <summary>Was das Häkchen gemerkt hat.</summary>
    public Bearbeitungsart? Wahl { get; set; }

    Bearbeitungsart? IBearbeitungsspeicher.Lade() => Wahl;

    void IBearbeitungsspeicher.Speichere(Bearbeitungsart? wahl) => Wahl = wahl;

    /// <summary>Ob das Programm zum Öffnen nicht startet.</summary>
    public bool Editorfehler { get; set; }

    /// <summary>Die Hinweiszeile des zuletzt gezeichneten Rasters.</summary>
    public string? Entwurfszeile { get; private set; }

    /// <summary>Tasten, die eine Akzent-Folge beginnen; die nächste Taste mit „e“ ergibt „é“.</summary>
    public HashSet<int> Akzenttasten { get; } = [];

    public bool Folge { get; private set; }

    public string Tippe(int code)
    {
        if (Tastencodes.IstHaltetaste(code))
        {
            return string.Empty;
        }

        if (Akzenttasten.Contains(code))
        {
            Folge = true;
            return string.Empty;
        }

        if (!Folge)
        {
            return Zeichen(code);
        }

        Folge = false;
        return Zeichen(code) == "e" ? "é" : string.Empty;
    }

    public void Vergiss() => Folge = false;

    /// <summary>Volle Namen, wo die Liste sie kappt.</summary>
    public Dictionary<string, string> VolleNamen { get; } = [];

    /// <summary>Womit das Lesen eines Namens scheitert, sofern gesetzt.</summary>
    public string? Namensfehler { get; set; }

    /// <summary>Was das Umbenennen ergibt; ohne Angabe gelingt es und der Schlüssel bekommt den neuen Namen.</summary>
    public Func<Baustein, string, Ergebnis<Umbenannt>>? Umbenennen { get; set; }

    public Ergebnis<string> Name(Baustein eintrag) => Namensfehler is { } fehler
        ? Ergebnis<string>.Schlecht(fehler)
        : Ergebnis<string>.Gut(VolleNamen.GetValueOrDefault(eintrag.Schluessel, eintrag.Name));

    public Ergebnis<Umbenannt> Benenne(Baustein eintrag, string name)
    {
        var ergebnis = Umbenennen?.Invoke(eintrag, name)
            ?? Ergebnis<Umbenannt>.Gut(new Umbenannt("datei:" + name));

        if (ergebnis.Ok)
        {
            Getan.Add($"benenne {eintrag.Schluessel} {name}");
            Bestand = NachDemSchreiben(Bestand);
        }

        return ergebnis;
    }

    public string? Sammlung(Baustein? nahe, bool ablauf) => ablauf ? "Abläufe" : "Eigene";

    /// <summary>Ob Verlauf und Freigaben sich nicht speichern lassen.</summary>
    public bool Speicherfehler { get; set; }

    public bool Ziehe(string von, string nach)
    {
        if (Speicherfehler)
        {
            return false;
        }

        foreach (var freigabe in Freigegeben.Where(f => f.Ablauf == von).ToList())
        {
            Freigegeben.Remove(freigabe);
            Freigegeben.Add((nach, freigabe.Abdruck, freigabe.Programm));
        }

        return true;
    }

    /// <summary>Das zuletzt gezeichnete Titelblatt.</summary>
    public Titelblatt? Titelbild => Blattbild as Titelblatt;

    // Zehn Punkte je Zeichen, ab dem linken Rand des Felds.
    public int Schreibstelle(Editierpuffer titel, double x) =>
        Math.Clamp((int)(x - Mass.Titelfeld.X) / 10, 0, titel.Text.Length);

    /// <summary>Der zuletzt gezeichnete Editor.</summary>
    public Editorblatt? Editorbild => Blattbild as Editorblatt;

    /// <summary>So viele Zeichen fasst eine Zeile des nachgestellten Textfelds, so viele Zeilen zeigt es.</summary>
    public (int Spalten, int Zeilen) Textfeld { get; set; } = (10, 3);

    public ITextbild Setze(string text, bool ablauf = false) => new Attrappenbild(text, Textfeld.Spalten, Textfeld.Zeilen);

    // In der Liste ebenso zehn Punkte je Zeichen.
    public double Wertbreite(string wert, int stelle) => stelle * 10;

    public int Wertstelle(string wert, double x) => Math.Clamp((int)Math.Round(x / 10), 0, wert.Length);

    /// <summary>Einträge, die nur außen bearbeitet werden können.</summary>
    public Dictionary<string, Aussengrund> NurAussen { get; } = [];

    public Oeffnung Oeffne(Baustein eintrag)
    {
        if (eintrag.Herkunft == Herkunft.Verweis)
        {
            return new Oeffnung.NurAussen(Aussengrund.Verweis);
        }

        if (NurAussen.TryGetValue(eintrag.Schluessel, out var grund))
        {
            return new Oeffnung.NurAussen(grund);
        }

        var text = Lies(eintrag);
        return text.Ok
            ? new Oeffnung.Gelesen(VolleNamen.GetValueOrDefault(eintrag.Schluessel, eintrag.Name), text.Wert, "stand")
            : new Oeffnung.Gescheitert(text.Fehler);
    }

    /// <summary>Was das Speichern ergibt; ohne Angabe gelingt es, mit neuem Namen unter neuem Schlüssel.</summary>
    public Func<Baustein, string?, string, Speicherung>? Speichern { get; set; }

    public Speicherung Speichere(Baustein eintrag, string? name, string text, string stand)
    {
        var ergebnis = Speichern?.Invoke(eintrag, name, text)
            ?? new Speicherung.Gespeichert(name is null ? eintrag.Schluessel : "datei:" + name);

        if (ergebnis is Speicherung.Gespeichert)
        {
            Getan.Add($"speichere {eintrag.Schluessel} {name ?? "-"} {text}");
            Bestand = NachDemSchreiben(Bestand);
        }

        return ergebnis;
    }

    /// <summary>Die Texte, mit denen angelegt wurde.</summary>
    public List<string> Angelegt { get; } = [];

    public Feldmass Mass { get; set; } = new(40, Beispiele.Klein);

    public Abmessung? Bildschirm { get; set; }

    /// <summary>Was als Größe gemerkt ist.</summary>
    public Groesse Gemerkt { get; set; } = new();

    /// <summary>Wie oft die Größe geschrieben wurde.</summary>
    public int Groessenschreiben { get; private set; }

    Groesse IGroessenspeicher.Lade() => Gemerkt;

    void IGroessenspeicher.Speichere(Groesse groesse)
    {
        Gemerkt = groesse;
        Groessenschreiben++;
    }

    public void Einsetzen(string text)
    {
        Eingesetzt.Add(text);
        Ablauf.Add("text " + text);
    }

    public void Taste(uint zeit, int code, bool gedrueckt)
    {
        Weitergereicht.Add((code, gedrueckt));
        Ablauf.Add($"taste {code} {(gedrueckt ? "ab" : "auf")}");
    }

    public void Modifikatoren(Modifikatoren stand)
    {
        Modifikator = stand;
        Ablauf.Add($"maske {stand.Gedrueckt}");
    }

    public void Greife() => Griffe++;

    public bool Steht { get; set; } = true;

    public bool TastenGehalten { get; set; }

    public TimeSpan Mindestruhe { get; set; } = TimeSpan.FromMilliseconds(100);

    /// <summary>Namen, die es auf der nachgestellten Tastatur nicht gibt.</summary>
    public HashSet<string> Fehlend { get; } = [];

    public bool Kann(Ablauftaste taste) => !Fehlend.Contains(taste.Name);

    void IAblaufausgabe.Schreibe(string text) => Einsetzen(text);

    public void Druecke(Ablauftaste taste) => Ablauf.Add("druecke " + taste);

    public Dictionary<string, Ergebnis<Ablauf>> Schritte { get; } = [];

    public Ergebnis<Ablauf> LiesAblauf(Baustein baustein) =>
        Schritte.GetValueOrDefault(baustein.Schluessel) ?? Ergebnis<Ablauf>.Schlecht("nicht lesbar");

    public HashSet<(string Ablauf, string Abdruck, string Programm)> Freigegeben { get; } = [];

    public bool Gilt(string ablauf, string abdruck, string programm) => Freigegeben.Contains((ablauf, abdruck, programm));

    public bool Erteilt(string ablauf) => Freigegeben.Any(f => f.Ablauf == ablauf);

    public void Erteile(string ablauf, string abdruck, string programm) => Freigegeben.Add((ablauf, abdruck, programm));

    public void Entziehe(string ablauf) => Freigegeben.RemoveWhere(f => f.Ablauf == ablauf);

    public string Ablaufvorlage => "# Vorlage\ntext \"Hallo\"";

    public string Listenvorlage => "# Notiz\ntext \"Hallo\"";

    public Ergebnis<string> LegeAnAblauf(string name, Baustein? nahe, string text)
    {
        var ergebnis = Schreibe($"lege Ablauf an {name} bei {nahe?.Schluessel ?? "-"}");

        if (!ergebnis.Ok)
        {
            return ergebnis;
        }

        Angelegt.Add(text);
        return Ergebnis<string>.Gut("ablauf:neu");
    }

    public Laufanzeige? Laufbild { get; private set; }

    public IReadOnlyList<string> UmbrecheGenau(string text) => [text];

    public Feldbild ZeichneLauf(Laufanzeige anzeige, int skalierung)
    {
        Laufbild = anzeige;
        return new Feldbild(1, 1, skalierung, new byte[4]);
    }

    public string Zeichen(int code) => Belegung.GetValueOrDefault(code, string.Empty);

    public string Grundzeichen(int code) => Beschriftung.GetValueOrDefault(code, string.Empty);

    public void Zeige(Feldbild bild) => Sichtbar = bild;

    public void Verbirg() => Sichtbar = null;

    public bool KannDarstellen(string zeichen) => true;

    public Feldbild Zeichne(
        Auswahl auswahl, Verlauf verlauf, int skalierung, string? meldung = null, string? ungespeichert = null)
    {
        Zeichnungen++;
        (Blattbild, Rasterbild, Meldung, Entwurfszeile) = (null, auswahl, meldung, ungespeichert);
        return new Feldbild(1, 1, skalierung, new byte[4]);
    }

    public Feldbild ZeichneBlatt(Blatt blatt, int skalierung)
    {
        Zeichnungen++;
        (Blattbild, Meldung) = (blatt, null);
        return new Feldbild(1, 1, skalierung, new byte[4]);
    }

    string IBausteinablage.Ordner => "/daten";

    public Ergebnis<string> Belege(Kuerzel kuerzel, Tasteninhalt inhalt) =>
        Schreibe($"belege {kuerzel} {inhalt.Baustein ?? "text " + inhalt.Text}");

    public Ergebnis<string> Loese(IReadOnlyList<Kuerzel> tasten) => Schreibe("loese " + string.Join(' ', tasten));

    public Ergebnis<string> Verlege(Kuerzel von, Kuerzel nach) => Schreibe($"verlege {von} {nach}");

    public Ergebnis<string> Stelle(string schluessel, Angaben angaben) =>
        Schreibe($"stelle {schluessel} {angaben.Einfuegen} {angaben.Sofort} {angaben.Danach}"
            + (angaben.Stopp is { } stopp ? $" {stopp}" : string.Empty));

    public Ergebnis<string> LegeAn(string name, Baustein? nahe, string text)
    {
        var ergebnis = Schreibe($"lege an {name} bei {nahe?.Schluessel ?? "-"}");

        if (!ergebnis.Ok)
        {
            return ergebnis;
        }

        Angelegt.Add(text);
        return Ergebnis<string>.Gut("datei:neu");
    }

    public Ergebnis<string> Datei(Baustein baustein) => Ergebnis<string>.Gut("/daten/" + baustein.Schluessel);

    bool IEditor.Oeffne(string datei)
    {
        Getan.Add("editor " + datei);
        return !Editorfehler;
    }

    public bool OeffneOrdner(string ordner)
    {
        Getan.Add("ordner " + ordner);
        return true;
    }

    private Ergebnis<string> Schreibe(string was)
    {
        if (Ablagefehler is not null)
        {
            return Ergebnis<string>.Schlecht(Ablagefehler);
        }

        Getan.Add(was);
        Bestand = NachDemSchreiben(Bestand);
        return Ergebnis<string>.Gut(was);
    }

    public IReadOnlyList<string> Umbreche(string text) => text.Split('\n');

    Ergebnis<Katalog> IEmojikatalog.Lade() => Ergebnis<Katalog>.Gut(Beispiele.Katalog());

    IReadOnlyDictionary<string, Eigenname> IEigeneNamen.Lade() => Namen;

    Verlauf IVerlaufspeicher.Lade() => Verlauf;

    public bool Speichere(Verlauf verlauf)
    {
        if (Speicherfehler)
        {
            return false;
        }

        Verlauf = verlauf;
        return true;
    }

    public bool Oeffne()
    {
        Ersatzstarts++;
        return true;
    }

    /// <summary>Womit das Lesen des Bestands unerwartet scheitert, sofern gesetzt.</summary>
    public Exception? Lesefehler { get; set; }

    Bausteinbestand IBausteinverzeichnis.Lies() => Lesefehler is null ? Bestand : throw Lesefehler;

    public Ergebnis<string> Lies(Baustein baustein) =>
        Texte.GetValueOrDefault(baustein.Schluessel) ?? Ergebnis<string>.Schlecht("nicht lesbar");
}

/// <summary>Ein Textfeld mit fester Spaltenzahl, zehn Punkte je Zeichen und zwanzig je Zeile, ohne Ränder.</summary>
internal sealed class Attrappenbild : ITextbild
{
    private readonly string _text;
    private readonly List<(int Anfang, int Ende, bool Letzte)> _zeilen = [];

    public Attrappenbild(string text, int spalten, int sichtbar)
    {
        _text = text;
        Sichtbar = sichtbar;
        var anfang = 0;

        foreach (var zeile in text.Split('\n'))
        {
            var ab = 0;

            do
            {
                var bis = Math.Min(ab + spalten, zeile.Length);
                _zeilen.Add((anfang + ab, anfang + bis, bis == zeile.Length));
                ab = bis;
            }
            while (ab < zeile.Length);

            anfang += zeile.Length + 1;
        }
    }

    public int Zeilen => _zeilen.Count;

    public int Sichtbar { get; }

    public int ZeileVon(int stelle) => _zeilen.FindLastIndex(z => z.Anfang <= stelle);

    public int Anfang(int zeile) => _zeilen[zeile].Anfang;

    public int Ende(int zeile) => _zeilen[zeile].Letzte ? _zeilen[zeile].Ende : _zeilen[zeile].Ende - 1;

    public double X(int stelle) => (stelle - Anfang(ZeileVon(stelle))) * 10;

    public int Stelle(int zeile, double x) =>
        Math.Clamp(Anfang(zeile) + (int)Math.Round(x / 10), Anfang(zeile), Ende(zeile));

    public int Treffer(double x, double y, int erste) =>
        Stelle(Math.Clamp(erste + (int)Math.Floor(y / 20), 0, Zeilen - 1), x);
}

internal sealed class Uhr : TimeProvider
{
    private long _jetzt;

    public override long TimestampFrequency => 1000;

    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

    public override long GetTimestamp() => _jetzt;

    /// <summary>29.12.2026 23:05, ein Dienstag in Kalenderwoche 53.</summary>
    public override DateTimeOffset GetUtcNow() => new(2026, 12, 29, 23, 5, 0, TimeSpan.Zero);

    public void Vor(int millisekunden) => _jetzt += millisekunden;
}
