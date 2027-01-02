using EmojiFeld.Kern;
using EmojiFeld.Kern.Ablaeufe;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Anwendung;

/// <summary>Modifikator-Stand, wie ihn der Tastengriff meldet und das Programm ihn zurückbekommt.</summary>
public readonly record struct Modifikatoren(uint Gedrueckt, uint Eingerastet, uint Gesperrt, uint Gruppe);

/// <summary>
/// Gezeichnetes Feld: Maße in logischen Punkten, Pixel als vormultipliziertes BGRA in
/// Breite·Skalierung × Höhe·Skalierung.
/// </summary>
public sealed record Feldbild(int Breite, int Hoehe, int Skalierung, byte[] Pixel)
{
    /// <summary>Mit welchem Zoom gezeichnet wurde, in Prozent.</summary>
    public int Zoom { get; init; } = 100;
}

/// <summary>Das Textfeld, in dem der Cursor steht.</summary>
public interface ITextziel
{
    void Einsetzen(string text);
}

/// <summary>Weg der Tasten in das Programm, solange der Dienst sie abfängt.</summary>
public interface ITastenziel
{
    void Taste(uint zeit, int code, bool gedrueckt);

    void Modifikatoren(Modifikatoren stand);
}

public interface ITastengriff
{
    /// <summary>Lenkt die Tastatur bis zum Fokuswechsel durch den Dienst.</summary>
    void Greife();

    /// <summary>Ob der Griff steht: der Compositor hat ihn bestätigt, Tasten kommen an.</summary>
    bool Steht { get; }

    /// <summary>Ob gerade eine Taste oder Zusatztaste gedrückt ist.</summary>
    bool TastenGehalten { get; }
}

public interface IFeldanzeige
{
    int Skalierung { get; }

    /// <summary>Größe des Bildschirms, auf dem das Feld steht; nichts, solange sie unbekannt ist.</summary>
    Abmessung? Bildschirm { get; }

    void Zeige(Feldbild bild);

    void Verbirg();
}

public interface IFeldzeichner
{
    /// <summary>Maße und Zoom, mit denen ab jetzt gezeichnet und umbrochen wird.</summary>
    Feldmass Mass { get; set; }

    bool KannDarstellen(string zeichen);

    /// <summary>Das Raster; eine Meldung (etwa: Baustein nicht lesbar) ersetzt die Fußzeile.</summary>
    /// <param name="auswahl">Was zu sehen ist.</param>
    /// <param name="verlauf">Favoriten und Hauttöne.</param>
    /// <param name="skalierung">Die der Ausgabe.</param>
    /// <param name="meldung">Steht statt der Fußzeile da.</param>
    /// <param name="ungespeichert">Titel eines ungespeicherten Entwurfs: dann steht links in der Fußzeile eine Marke.</param>
    Feldbild Zeichne(
        Auswahl auswahl, Verlauf verlauf, int skalierung, string? meldung = null, string? ungespeichert = null);

    /// <summary>Vorschau, Zahnrad-Menü, Tastenbild, Titelblatt oder Editor.</summary>
    Feldbild ZeichneBlatt(Blatt blatt, int skalierung);

    /// <summary>Bricht einen Text in die Zeilen um, wie die Vorschau sie zeigt.</summary>
    IReadOnlyList<string> Umbreche(string text);

    /// <summary>So viele Zeilen zeigt die Vorschau auf einmal.</summary>
    int Vorschauzeilen { get; }

    /// <summary>Die Stelle im Titel, die ein Klick bei <paramref name="x"/> meint.</summary>
    int Schreibstelle(Editierpuffer titel, double x);

    /// <summary>Wo in einem Wert der Liste die Stelle gezeichnet ist, gemessen ab seinem Anfang.</summary>
    double Wertbreite(string wert, int stelle);

    /// <summary>Die Stelle eines Werts der Liste, die <paramref name="x"/> ab seinem Anfang meint.</summary>
    int Wertstelle(string wert, double x);

    /// <summary>Der Text des Editors, umbrochen, wie er gezeichnet wird.</summary>
    /// <param name="text">Der ganze Text.</param>
    /// <param name="ablauf">Unter dem Text eines Ablaufs stehen Hilfe und Prüfzeile: sein Feld ist kleiner.</param>
    ITextbild Setze(string text, bool ablauf = false);

    /// <summary>
    /// Für die Vorschau eines Ablaufs: allein nach der gezeichneten Breite umbrochen, die Fortsetzung eingerückt.
    /// Was die Schrift leer malen würde, steht mit seinem Namen da. Wie bei <see cref="Umbreche"/> ragt nichts aus
    /// der Vorschau, auch nichts ungewöhnlich Breites.
    /// </summary>
    IReadOnlyList<string> UmbrecheGenau(string text);

    /// <summary>Der schmale Balken, der während eines Ablaufs am Cursor steht.</summary>
    Feldbild ZeichneLauf(Laufanzeige anzeige, int skalierung);
}

/// <summary>Welche Bausteine es gibt und auf welcher Taste sie liegen.</summary>
public interface IBausteinverzeichnis
{
    /// <summary>Der Bestand; dieselbe Instanz, solange sich nichts geändert hat.</summary>
    Bausteinbestand Lies();
}

/// <summary>Der Text eines Bausteins, bei jedem Einsetzen frisch gelesen und geprüft.</summary>
public interface IBausteininhalt
{
    Ergebnis<string> Lies(Baustein baustein);
}

/// <summary>
/// Legt im Datenordner an und hält Tasten und Angaben. Was er ändert, gilt beim nächsten Lesen des Verzeichnisses;
/// eine beschädigte oder neuere „bausteine.json“ lässt er unangetastet.
/// </summary>
public interface IBausteinablage
{
    /// <summary>Der Datenordner.</summary>
    string Ordner { get; }

    Ergebnis<string> Belege(Kuerzel kuerzel, Tasteninhalt inhalt);

    Ergebnis<string> Loese(IReadOnlyList<Kuerzel> tasten);

    /// <summary>Zieht eine Texttaste samt ihren Angaben auf eine andere Taste; die alte wird frei.</summary>
    Ergebnis<string> Verlege(Kuerzel von, Kuerzel nach);

    Ergebnis<string> Stelle(string schluessel, Angaben angaben);

    /// <summary>Womit ein neuer Ablauf beginnt.</summary>
    string Ablaufvorlage { get; }

    /// <summary>Womit er beginnt, wenn er als Liste geschrieben wird: eine Notiz und ein Schritt.</summary>
    string Listenvorlage { get; }

    /// <summary>Hängt einen Baustein an die Sammlung von <paramref name="nahe"/>, sonst an die eigene.</summary>
    /// <returns>Der Schlüssel des neuen Bausteins.</returns>
    Ergebnis<string> LegeAn(string name, Baustein? nahe, string text);

    /// <summary>Hängt einen Ablauf an die Sammlung von <paramref name="nahe"/>, sonst an die eigene.</summary>
    /// <returns>Der Schlüssel des neuen Ablaufs.</returns>
    Ergebnis<string> LegeAnAblauf(string name, Baustein? nahe, string text);

    /// <summary>Die Datei zum Bearbeiten; eine Vorlage wird dafür in den Ordner kopiert.</summary>
    Ergebnis<string> Datei(Baustein baustein);
}

/// <summary>Nach dem Umbenennen: der Schlüssel, der jetzt gilt, und was dabei nicht gelang.</summary>
public sealed record Umbenannt(string Schluessel, string? Warnung = null);

/// <summary>Was das Schreiben im Feld am Datenordner braucht.</summary>
public interface IEintragsschreiber
{
    /// <summary>Der ganze Name, wie er jetzt in der Datei bzw. in „bausteine.json“ steht (die Liste kappt lange).</summary>
    Ergebnis<string> Name(Baustein eintrag);

    /// <summary>Gibt dem Eintrag diesen Namen; Tasten und Angaben in „bausteine.json“ ziehen mit.</summary>
    Ergebnis<Umbenannt> Benenne(Baustein eintrag, string name);

    /// <summary>In welche Sammlung ein neuer Eintrag käme; nichts, wenn keine frei ist.</summary>
    string? Sammlung(Baustein? nahe, bool ablauf);
}

/// <summary>Der umbrochene Text des Editors: seine sichtbaren Zeilen und die Stellen darin.</summary>
public interface ITextbild
{
    int Zeilen { get; }

    /// <summary>So viele Zeilen zeigt das Textfeld auf einmal.</summary>
    int Sichtbar { get; }

    /// <summary>Die Zeile, in der der Cursor an dieser Stelle steht.</summary>
    int ZeileVon(int stelle);

    /// <summary>Die erste Stelle der Zeile.</summary>
    int Anfang(int zeile);

    /// <summary>Die letzte Stelle, an der der Cursor noch in dieser Zeile steht.</summary>
    int Ende(int zeile);

    /// <summary>Wie weit rechts in ihrer Zeile die Stelle liegt.</summary>
    double X(int stelle);

    /// <summary>Die Stelle der Zeile, die <paramref name="x"/> am nächsten liegt.</summary>
    int Stelle(int zeile, double x);

    /// <summary>
    /// Die Stelle, die ein Punkt im Textfeld meint (gemessen ab dessen Ecke oben links), auch darüber oder darunter.
    /// </summary>
    /// <param name="x">Nach rechts.</param>
    /// <param name="y">Nach unten.</param>
    /// <param name="erste">Die oberste gezeigte Zeile.</param>
    int Treffer(double x, double y, int erste);
}

/// <summary>Was der Editor beim Öffnen eines Eintrags bekommt.</summary>
public abstract record Oeffnung
{
    /// <param name="Name">Der ganze Name.</param>
    /// <param name="Text">Der Text, Umbrüche als „\n“.</param>
    /// <param name="Stand">Prüfwert dessen, was jetzt in der Datei steht.</param>
    public sealed record Gelesen(string Name, string Text, string Stand) : Oeffnung;

    /// <summary>Das Feld kann diesen Text nicht bearbeiten.</summary>
    public sealed record NurAussen(Aussengrund Grund) : Oeffnung;

    public sealed record Gescheitert(string Grund) : Oeffnung;
}

/// <summary>Was das Speichern ergab.</summary>
public abstract record Speicherung
{
    /// <param name="Schluessel">Der Schlüssel, der jetzt gilt.</param>
    /// <param name="Warnung">Was dabei nicht gelang.</param>
    public sealed record Gespeichert(string Schluessel, string? Warnung = null) : Speicherung;

    /// <summary>Seit dem Öffnen hat sich die Datei geändert: nichts ist geschrieben.</summary>
    public sealed record Konflikt(string Grund) : Speicherung;

    public sealed record Gescheitert(string Grund) : Speicherung;
}

/// <summary>Die Texte vorhandener Einträge: lesen zum Bearbeiten und wieder schreiben.</summary>
public interface IEintragstexte
{
    Oeffnung Oeffne(Baustein eintrag);

    /// <summary>
    /// Schreibt den Text und gegebenenfalls den neuen Namen, beides oder nichts, und nur, wenn der Stand noch der
    /// vom Öffnen ist. Tasten und Angaben in „bausteine.json“ ziehen mit.
    /// </summary>
    /// <param name="eintrag">Was bearbeitet wurde.</param>
    /// <param name="name">Sein neuer Name; nichts, wenn er bleibt.</param>
    /// <param name="text">Der neue Text, Umbrüche als „\n“.</param>
    /// <param name="stand">Der Prüfwert vom Öffnen.</param>
    Speicherung Speichere(Baustein eintrag, string? name, string text, string stand);
}

/// <summary>Warum aus der Zwischenablage nichts kam.</summary>
public enum Ablagefehler
{
    /// <summary>Der Compositor gibt dem Feld keinen Zugang.</summary>
    KeinZugang,
    Leer,
    KeinText,
    ZuGross,

    /// <summary>Die Quelle hat nicht rechtzeitig geliefert.</summary>
    Zeitgrenze,
    Gescheitert,
}

/// <summary>Was das Lesen der Zwischenablage ergab.</summary>
public abstract record Ablagelesung
{
    /// <param name="Bytes">Der Text, wie er ankam, noch ungeprüft.</param>
    /// <param name="Kennwort">Die Quelle hat ihn als Kennwort markiert.</param>
    public sealed record Gelesen(byte[] Bytes, bool Kennwort) : Ablagelesung;

    public sealed record Gescheitert(Ablagefehler Fehler) : Ablagelesung;
}

/// <summary>Der Text der Zwischenablage: nur lesend und nur auf Verlangen. Er wird nirgends protokolliert.</summary>
public interface IZwischenablage
{
    /// <summary>
    /// Liest einmal, ohne zu warten: <paramref name="fertig"/> kommt genau einmal, auf dem Faden des Aufrufers.
    /// Ein noch laufendes Lesen ist damit hinfällig, sein Ergebnis kommt nicht mehr.
    /// </summary>
    void Lies(Action<Ablagelesung> fertig);
}

/// <summary>Öffnet Dateien und Ordner in fremden Programmen.</summary>
public interface IEditor
{
    bool Oeffne(string datei);

    bool OeffneOrdner(string ordner);
}

/// <summary>In welches Programm eingesetzt wird.</summary>
public interface IZielerkennung
{
    Ziel Aktuell { get; }
}

public interface IEmojikatalog
{
    Ergebnis<Katalog> Lade();
}

public interface IVerlaufspeicher
{
    Verlauf Lade();

    /// <returns>Ob er gespeichert ist.</returns>
    bool Speichere(Verlauf verlauf);
}

/// <param name="Entwurf">Der gemerkte; nichts, wenn es keinen gibt oder er sich nicht lesen ließ.</param>
/// <param name="Hinweis">Was mit einer nicht lesbaren Datei geschah.</param>
public sealed record Entwurfsladung(Entwurf? Entwurf = null, string? Hinweis = null);

/// <summary>Der eine ungespeicherte Entwurf auf der Platte.</summary>
public interface IEntwurfsspeicher
{
    Entwurfsladung Lade();

    /// <param name="entwurf">Nichts entfernt das Gemerkte.</param>
    /// <returns>Ob es jetzt so auf der Platte steht.</returns>
    bool Speichere(Entwurf? entwurf);
}

/// <summary>Die gemerkte Wahl „im Feld oder extern bearbeiten“.</summary>
public interface IBearbeitungsspeicher
{
    /// <returns>Nichts, wenn die Konfiguration gilt.</returns>
    Bearbeitungsart? Lade();

    /// <param name="wahl">Nichts entfernt das Gemerkte.</param>
    void Speichere(Bearbeitungsart? wahl);
}

/// <summary>Die gemerkte Größe des Feldes.</summary>
public interface IGroessenspeicher
{
    Groesse Lade();

    /// <summary>Eine Größe ohne Abweichung entfernt das Gemerkte.</summary>
    void Speichere(Groesse groesse);
}

public interface IEigeneNamen
{
    /// <summary>Die von Hand gepflegten Namen; dieselbe Instanz, solange sich nichts geändert hat.</summary>
    IReadOnlyDictionary<string, Eigenname> Lade();
}

/// <summary>Die Tastaturbelegung; nur bei offenem Feld befragt, für die Suche.</summary>
public interface ITastenbelegung
{
    /// <summary>Was die Taste jetzt schreiben würde; leer, wenn nichts.</summary>
    string Zeichen(int code);

    /// <summary>Die Beschriftung der Taste (Grundebene, klein); leer, wenn sie keine hat.</summary>
    string Grundzeichen(int code);
}

/// <summary>Setzt beim Schreiben im Feld aus gedrückten Tasten Zeichen zusammen (Akzent-Tasten, Compose).</summary>
public interface IZeichenbildung
{
    /// <summary>Ob eine Folge angefangen ist, etwa nach „´“.</summary>
    bool Folge { get; }

    /// <summary>
    /// Die gedrückte Taste: was sie jetzt schreibt; leer, solange eine Folge läuft oder wenn sie nichts schreibt.
    /// </summary>
    string Tippe(int code);

    /// <summary>Vergisst eine angefangene Folge.</summary>
    void Vergiss();
}

/// <summary>Auswahl für Programme, die kein Textfeld melden.</summary>
public interface IErsatzauswahl
{
    /// <returns>Ob sie gestartet werden konnte.</returns>
    bool Oeffne();
}

/// <summary>Eingang der Anwendung: was Compositor und Tastengriff melden.</summary>
public interface IEingabeereignisse
{
    void TextfeldAktiviert();

    void TextfeldDeaktiviert();

    void Inhaltstyp(bool passwort);

    /// <summary>Das Programm hat das Feld zurückgesetzt oder seine Art geändert.</summary>
    void FeldGeaendert();

    void Taste(uint zeit, int code, bool gedrueckt);

    void Modifikatoren(Modifikatoren stand);

    /// <summary>Eine Maustaste geht auf der Fläche nieder.</summary>
    /// <returns>Ob sie einem laufenden Ablauf galt: er ist angehalten und der Druck damit verbraucht.</returns>
    bool DruckStoppt();

    void Klick(double x, double y);

    /// <summary>Druck auf ein Feld des Editors oder des Titelblatts.</summary>
    /// <returns>Ob dort geschrieben wird: dann markiert die Maus, solange die Taste unten ist.</returns>
    bool GreifeText(double x, double y);

    /// <summary>Die Maus zieht bei gedrückter Taste.</summary>
    void ZieheText(double x, double y);

    void Rechtsklick(double x, double y);

    /// <summary>Mausrad: positiv nach unten.</summary>
    void Rollen(int schritte);

    void SkalierungGeaendert();

    /// <summary>Liegt dort der Griff, an dem sich die Größe ziehen lässt?</summary>
    bool Groessengriff(double x, double y);

    /// <summary>Druck auf den Griff.</summary>
    /// <returns>Ob gezogen wird; nicht beim Doppelklick, der den Standard herstellt.</returns>
    bool GreifeGroesse(double x, double y);

    /// <summary>Weg der Maus seit dem Druck, in Bildpunkten des Bildschirms.</summary>
    void ZieheGroesse(double wegX, double wegY);

    void LasseGroesse();
}
