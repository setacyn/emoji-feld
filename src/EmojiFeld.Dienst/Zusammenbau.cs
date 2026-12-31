using System.Diagnostics;
using EmojiFeld.Anwendung;
using EmojiFeld.Daten;
using EmojiFeld.Kern;
using EmojiFeld.Kern.Bausteine;
using EmojiFeld.Wayland;
using EmojiFeld.Zeichnen;

namespace EmojiFeld.Dienst;

/// <summary>Der Ort, an dem Ports und Adapter zusammenfinden.</summary>
internal static class Zusammenbau
{
    /// <summary>So lange darf die Ereignisschleife bei aktivem Griff an einem Stück arbeiten.</summary>
    internal static readonly TimeSpan Haengefrist = TimeSpan.FromSeconds(2);

    public static IErsatzauswahl Ersatz(Optionen optionen, Action<string> warne) =>
        new Ersatzbefehl(optionen.Ersatzbefehl.Select(Pfade.Aufgeloest).ToList(), warne);

    /// <summary>Läuft als Eingabemethode, bis „ende“ kommt oder der Compositor geht.</summary>
    public static int Dienst(int waylandDeskriptor, Action<string> melde)
    {
        var optionen = Optionen.Lade(Pfade.Konfiguration, melde);
        var mass = optionen.Mass();
        var zeichner = Feldzeichner.Aus(
            mass,
            Pfade.Aufgeloest(optionen.EmojiSchriftPfad),
            optionen.Aussehen(KdeFarben.Lade(Pfade.KdeFarben, melde), melde),
            optionen.Tippmodus() == Tippmodus.Suchen);

        if (!zeichner.Ok)
        {
            melde(zeichner.Fehler);
            return 1;
        }

        var socket = Steuersocket.Oeffne(Pfade.Steuersocket);

        if (!socket.Ok)
        {
            melde(socket.Fehler);
            return 1;
        }

        using var steuersocket = socket.Wert;
        using var schrift = zeichner.Wert;
        using var verbindung = Verbindung.AusDeskriptor(waylandDeskriptor);
        using var methode = new Eingabemethode(verbindung, Sprachraum(Environment.GetEnvironmentVariable), melde);
        var flaeche = new Feldflaeche(verbindung);
        using var zwischenablage = new Zwischenablage(verbindung);
        var verlauf = new VerlaufDatei(
            Pfade.Aufgeloest(optionen.VerlaufPfad ?? Pfade.Verlauf),
            Pfade.Aufgeloest(optionen.StartbestandPfad ?? Pfade.Startbestand),
            melde)
        {
            FruehereListe = Pfade.Aufgeloest(optionen.ZuletztPfad ?? Pfade.FruehereListe),
        };
        var bausteine = Bausteine(optionen, melde);
        var ablage = new Bausteinablage(bausteine, melde);
        var fenster = new Fensterbeobachter(
            verbindung,
            new Terminalliste(optionen.Terminals, optionen.TerminalsImFenster),
            () => methode.SchlichtesFeld);
        IZielerkennung ziel = optionen.ErkenntZiele() ? fenster : new OhneZielerkennung();
        var namen = new Eintragsschreiber(ablage, bausteine, melde);
        var ausgaenge = new Feldausgaenge(
            methode,
            methode,
            methode,
            methode,
            flaeche,
            schrift,
            new Emojikatalog(Pfade.Aufgeloest(optionen.EmojiTestPfad)),
            new EigeneNamenDatei(Pfade.Aufgeloest(optionen.EigeneNamenPfad ?? Pfade.EigeneNamen), melde),
            verlauf,
            Ersatz(optionen, melde),
            bausteine,
            bausteine,
            ziel,
            ablage,
            Editor(optionen, melde),
            new GroessenDatei(Pfade.Groesse, melde),
            bausteine,
            methode,
            new FreigabenDatei(Pfade.Freigaben, melde),
            methode,
            namen,
            new Eintragstexte(ablage, bausteine, namen, melde),
            new EntwurfDatei(Pfade.Entwurf, melde),
            new BearbeitenDatei(Pfade.Bearbeiten, melde),
            zwischenablage);
        var steuerung = new Feldsteuerung(ausgaenge, optionen.Einstellungen(), mass, TimeProvider.System);
        var katalog = steuerung.Starte();

        if (!katalog.Ok)
        {
            melde(katalog.Fehler);
            return 1;
        }

        // Zuerst die Schleife samt Fläche, die Eingabemethode zuletzt: ab dann kommen Textfelder.
        var schleife = new Dienstschleife(verbindung, flaeche, zwischenablage, steuerung, steuersocket);
        flaeche.Nachputzen = Optionen.NachputzenVon(optionen.Nachbild) ?? Nachputzen.Bildschirm;
        flaeche.Kopfhoehe = optionen.Verschieben ? mass.Kopfhoehe : 0; // 0: kein Griff zum Ziehen
        flaeche.Binde(steuerung);

        // Abgeschaltet wird die Fensterliste gar nicht erst gebunden.
        if (optionen.ErkenntZiele() && !fenster.Binde())
        {
            melde("Der Compositor bietet keine Fensterliste an: Terminals werden nicht erkannt.");
        }

        methode.Binde(steuerung);

        if (flaeche.Nachputzen == Nachputzen.Bildschirm && !flaeche.KannBildschirmPutzen)
        {
            melde("Der Compositor bietet keine Ebenen an: gegen ein Nachbild bleibt nur der durchsichtige Puffer.");
        }
        melde("Dienst bereit.");

        var wachhund = new Wachhund(Haengefrist, () => steuerung.Stand.Griff, () =>
        {
            melde("Ereignisschleife hängt bei aktivem Tastengriff: Abbruch.");
            Beende();
        });
        // Vor dem Ende aus der Schleife heraus steht der Entwurf auf der Platte; der Wachhund darf das nicht, die
        // Schleife hängt dann ja.
        schleife.Laufe(wachhund, new Absturzschutz(melde, steuerung.Abbrechen, () =>
        {
            try
            {
                steuerung.SichereEntwurf();
            }
            finally
            {
                Beende();
            }
        }));
        return 0;
    }

    /// <summary>
    /// Der Sprachraum der Zeichen (für die Akzent-Tasten), wie libc ihn wählt: LC_ALL, sonst LC_CTYPE, sonst LANG.
    /// </summary>
    internal static string Sprachraum(Func<string, string?> umgebung) =>
        new[] { "LC_ALL", "LC_CTYPE", "LANG" }.Select(umgebung).FirstOrDefault(wert => !string.IsNullOrEmpty(wert))
        ?? "en_US.UTF-8";

    // Beim ersten Start entsteht der Datenordner mit den Tasten ab Werk und zwei Beispielen, sofern etwas ihn nutzt.
    private static Bausteinverzeichnis Bausteine(Optionen optionen, Action<string> melde)
    {
        var datenordner = Pfade.Aufgeloest(optionen.Datenordner);

        if (optionen.BrauchtBausteine())
        {
            Datenordner.LegeAn(datenordner, melde);
        }

        return new Bausteinverzeichnis(datenordner, Pfade.Aufgeloest, melde, optionen.Ablaeufe);
    }

    private static Editorstart Editor(Optionen optionen, Action<string> melde) => new(
        optionen.Editor.Select(Pfade.Aufgeloest).ToList(),
        optionen.OrdnerBefehl.Select(Pfade.Aufgeloest).ToList(),
        melde);

    // Per Signal: nur dann startet KWin die Eingabemethode neu.
    private static void Beende() => Process.GetCurrentProcess().Kill();

    private sealed class OhneZielerkennung : IZielerkennung
    {
        public Ziel Aktuell => Ziel.Unbekannt;
    }
}
