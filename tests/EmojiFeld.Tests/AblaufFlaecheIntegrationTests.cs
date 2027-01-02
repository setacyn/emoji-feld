using EmojiFeld.Daten;
using EmojiFeld.Dienst;
using EmojiFeld.Kern;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Tests;

/// <summary>
/// Zahnrad, Vorschauknöpfe und „＋ Neuer Ablauf“ mit der Maus im echten Dienst. Wohin geklickt wird, rechnet
/// dieselbe Aufteilung aus, nach der der Dienst zeichnet.
/// </summary>
[Trait("Ebene", "Integration")]
public sealed class AblaufFlaecheIntegrationTests
{
    private const string Werkzeuge = """
        "editor": ["/bin/sh", "-c", "echo \"$1\" >> \"$HOME/editor.log\"", "editor"]
        """;

    private const string Klick = "ablauf:klick.ablauf";

    private static readonly Feldmass Mass = new Optionen().Mass();

    [DesktopFact]
    public void Zahnrad_Vorschau_Freigabe_und_Neuer_Ablauf_gehen_mit_der_Maus()
    {
        // Mit der Text-Ansicht: dort bringt „Neuer Ablauf“ die ausführliche Vorlage mit.
        using var desktop = new Testdesktop(konfiguration: Werkzeuge + ", \"ablaufAnsicht\": \"text\"");
        var schritte = Enumerable.Range(1, 20).Select(i => $"{i};").ToList();
        Datei(desktop, "bausteine/klick.ablauf", string.Concat(schritte.Select(s => $"text \"{s}\"\n")));
        Datei(desktop, "bausteine.json", """{ "tasten": { "g": { "baustein": "ablauf:klick.ablauf" } } }""");
        var dialog = desktop.MitTextfeld("kdialog", "--inputbox", "Probe");

        // Zahnrad: „Ansehen“ und „Zurück“.
        OeffneBausteine(desktop);
        KlickeZahnrad(desktop);
        Assert.True(desktop.Ist("menue"), "das Zahnrad der Zeile öffnet kein Menü");
        Schirmfoto(desktop, "zahnrad");
        KlickePunkt(desktop, Menuewahl.Vorschau);
        Assert.True(desktop.Ist("vorschau"));
        Schirmfoto(desktop, "ansehen");
        KlickeVorschauknopf(desktop, Zielart.Zurueck);
        Assert.False(desktop.Ist("vorschau"));
        Assert.True(desktop.Ist("offen"));

        // Stoppart umstellen und zurück.
        KlickeZahnrad(desktop);
        KlickePunkt(desktop, Menuewahl.Stopp);
        WarteAufStoppart(desktop, "esc");
        Assert.True(desktop.Ist("menue"));
        KlickePunkt(desktop, Menuewahl.Stopp);
        WarteAufStoppart(desktop, "taste");
        desktop.Tippe(Tastencodes.Esc);
        Assert.False(desktop.Ist("menue"));

        // Die Zeile selbst: erst die Vorschau; ohne das Ende gesehen zu haben, gibt der Knopf nichts frei.
        KlickeZeile(desktop);
        Assert.True(desktop.Ist("vorschau"));
        Thread.Sleep(600);
        KlickeVorschauknopf(desktop, Zielart.Einsetzen);
        Assert.True(desktop.Ist("vorschau"));
        Assert.False(Freigaben(desktop).Contains(Klick, StringComparison.Ordinal));
        var feld = Mass.Textfeld;
        var panel = desktop.Panel();
        desktop.Rad(panel.X + feld.X + 40, panel.Y + feld.Y + 20, 12);
        Schirmfoto(desktop, "ende-gesehen");
        KlickeVorschauknopf(desktop, Zielart.Einsetzen);
        desktop.Warte(() => !desktop.Ist("ablauf") && !desktop.Ist("offen"), "der Ablauf endet nicht", 10_000);
        Assert.Contains(Klick, Freigaben(desktop), StringComparison.Ordinal);

        // „Freigabe zurücknehmen“: danach fragt dieselbe Zeile wieder.
        OeffneBausteine(desktop);
        KlickeZahnrad(desktop);
        Schirmfoto(desktop, "zahnrad-freigegeben");
        KlickePunkt(desktop, Menuewahl.FreigabeEntziehen, freigegeben: true);
        desktop.Warte(() => !Freigaben(desktop).Contains(Klick, StringComparison.Ordinal), "noch freigegeben", 3000);
        desktop.Tippe(Tastencodes.Esc);
        KlickeZeile(desktop);
        Assert.True(desktop.Ist("vorschau"));

        // „Bearbeiten“ unter der Vorschau und „Text bearbeiten“ im Zahnrad: der Editor im Feld, Esc führt zurück.
        KlickeVorschauknopf(desktop, Zielart.Bearbeiten);
        Assert.True(desktop.Ist("editor"), "„Bearbeiten“ öffnet den Editor nicht");
        Schirmfoto(desktop, "editor-ablauf");
        desktop.Tippe(Tastencodes.Esc);
        Assert.True(desktop.Ist("vorschau"));
        desktop.Tippe(Tastencodes.Esc);
        KlickeZahnrad(desktop);
        KlickePunkt(desktop, Menuewahl.Bearbeiten);
        Assert.True(desktop.Ist("editor"));
        desktop.Tippe(Tastencodes.Esc);
        Assert.True(desktop.Ist("menue"));
        desktop.Tippe(Tastencodes.Esc);

        // „＋ Neuer Ablauf“ am Ende der Liste.
        KlickeNeuerAblauf(desktop);
        Assert.True(desktop.Ist("editor"), "„Neuer Ablauf“ öffnet den Editor nicht");
        var neu = Path.Combine(desktop.Datenordner, "bausteine", "Abläufe.ablauf");
        Assert.False(File.Exists(neu));
        Schirmfoto(desktop, "neuer-ablauf");
        desktop.Druecke(Tastencodes.StrgLinks, true);
        desktop.Tippe(Tastencodes.Enter);
        desktop.Druecke(Tastencodes.StrgLinks, false);
        desktop.Warte(() => File.Exists(neu), "nicht gespeichert", 3000);
        Assert.StartsWith("=== Neuer Ablauf\n# Je Zeile ein Schritt", File.ReadAllText(neu), StringComparison.Ordinal);
        Assert.False(desktop.Ist("editor"));
        desktop.Tippe(Tastencodes.Enter); // der neue Eintrag ist gewählt: noch ohne Freigabe, also erst seine Vorschau
        Assert.True(desktop.Ist("vorschau"));

        // Gesendet wurde genau der eine freigegebene Lauf, und kein fremder Editor wurde gerufen.
        desktop.Tippe(Tastencodes.Esc, Tastencodes.Esc, Tastencodes.Enter);
        Assert.Equal(string.Concat(schritte), Testdesktop.Inhalt(dialog));
        Assert.False(File.Exists(Path.Combine(desktop.Heim, "editor.log")));
    }

    // Ein großes Feld, das jeden Stand festhält: nach „ende“ lässt sich nichts mehr abschicken.
    private const string QtFeld = """
        import os, sys
        from PyQt6.QtWidgets import QApplication, QPlainTextEdit
        app = QApplication(sys.argv)
        ziel = sys.argv[1]
        feld = QPlainTextEdit()
        def schreibe():
            with open(ziel + '.neu', 'w', encoding='utf-8') as datei:
                datei.write(feld.toPlainText())
            os.replace(ziel + '.neu', ziel)
        feld.textChanged.connect(schreibe)
        feld.resize(500, 300)
        feld.show()
        schreibe()
        sys.exit(app.exec())
        """;

    [DesktopFact]
    public void Ende_des_Dienstes_haelt_den_Lauf_an()
    {
        using var desktop = new Testdesktop();
        Datei(desktop, "bausteine/ticker.ablauf", "wiederhole endlos\ntext \"x\"\npause 200\n");
        var inhalt = Path.Combine(desktop.Ordner, "feld.txt");
        var skript = Path.Combine(desktop.Ordner, "feld.py");
        File.WriteAllText(skript, QtFeld);
        desktop.MitTextfeld("python3", "-I", skript, inhalt);
        Assert.Equal("vorschau", desktop.Befehl("einsetzen", "ticker").Ausgabe);
        Thread.Sleep(600);
        desktop.Tippe(Tastencodes.Enter);
        desktop.Warte(() => File.ReadAllText(inhalt).Length >= 3, "der Ablauf schreibt nicht", 5000);

        Assert.Equal("ende", desktop.Feld("ende"));
        Thread.Sleep(500);
        var beimEnde = File.ReadAllText(inhalt);
        Thread.Sleep(1500);

        Assert.Equal(beimEnde, File.ReadAllText(inhalt));
        Assert.Matches("^x+$", beimEnde);
    }

    [DesktopFact]
    public void Ein_Ablauf_mit_langem_ersten_Schritt_haelt_den_Dienst_nicht_auf()
    {
        using var desktop = new Testdesktop();
        Datei(desktop, "bausteine/zzz.ablauf", $"text \"{new string('x', 65_000)}\"\n");
        desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        var vorher = desktop.Stand().GetProperty("pid").GetInt32();
        Assert.Equal("geoeffnet", desktop.Feld("umschalten"));

        desktop.Tippe(44, 44, 44); // „zzz“ suchen
        Thread.Sleep(5000);

        Assert.Equal("Suche", desktop.Stand().GetProperty("ansicht").GetString()); // die Tasten kamen an
        Assert.Equal(vorher, desktop.Stand().GetProperty("pid").GetInt32());
    }

    // Ein Textfeld am unteren Schirmrand (typisch: die Konsole): die Laufanzeige erscheint unter der Maus, wo eben
    // noch der Knopf der Vorschau war.
    [DesktopTheory]
    [InlineData(0, 0)] // ohne jede Bewegung: die Anzeige weiß noch nicht neu, dass die Maus auf ihr steht
    [InlineData(3, 40)] // bewegt und beim Klicken gerutscht: früher ein Ziehen
    public void Ein_Klick_auf_die_Laufanzeige_unter_der_Maus_stoppt_beim_ersten_Mal(int vorher, int gerutscht)
    {
        using var desktop = new Testdesktop();
        Datei(desktop, "bausteine/klick.ablauf", "wiederhole endlos\ntext \"x\"\npause 400\n");
        Datei(desktop, "bausteine.json", """{ "tasten": { "g": { "baustein": "ablauf:klick.ablauf" } } }""");
        desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        desktop.KWinSkript("""
            for (const w of workspace.windowList()) {
                if (w.resourceClass.indexOf('kdialog') >= 0) {
                    const g = w.frameGeometry;
                    w.frameGeometry = { x: g.x, y: 710, width: g.width, height: g.height };
                }
            }
            """);
        Thread.Sleep(600);
        Assert.Equal("geoeffnet", desktop.Feld("umschalten"));
        desktop.Druecke(Tastencodes.StrgLinks, true);
        desktop.Tippe(34); // Strg+G
        desktop.Druecke(Tastencodes.StrgLinks, false);
        desktop.Warte(() => desktop.Ist("vorschau"), "keine Vorschau", 5000);
        Thread.Sleep(700);
        var vorschau = desktop.Panel();
        var knopf = Mass.Ablaufplaetze().Single(p => p.Art == Zielart.Einsetzen).Feld;
        var (x, y) = (vorschau.X + knopf.X + (knopf.Breite / 2), vorschau.Y + knopf.Y + (knopf.Hoehe / 2));
        desktop.Klicke(x, y);
        desktop.Warte(() => desktop.Ist("ablauf"), "kein Lauf", 5000);
        Thread.Sleep(800);
        var balken = desktop.Panel();
        Assert.True(x >= balken.X && x < balken.X + balken.Breite && y >= balken.Y && y < balken.Y + balken.Hoehe,
            $"die Anzeige {balken} liegt nicht unter der Maus ({x},{y}): der Fall prüft nichts");

        if (vorher > 0)
        {
            desktop.Maus(x + vorher, y);
            Thread.Sleep(200);
        }

        desktop.Maustaste(true);
        desktop.Warte(() => !desktop.Ist("ablauf"), "schon der erste Druck stoppt nicht", 3000);

        if (gerutscht > 0)
        {
            desktop.Maus(x + vorher + gerutscht, y);
            Thread.Sleep(100);
        }

        desktop.Maustaste(false);
        Thread.Sleep(600);
        Assert.False(desktop.Ist("ablauf"));
    }

    private static Bausteinbestand Bestand(Testdesktop desktop) =>
        new Bausteinverzeichnis(desktop.Datenordner, p => p, _ => { }, mitAblaeufen: true).Lies();

    // Die Ansicht „Bausteine“, wie der Dienst sie frisch geöffnet zeigt.
    private static Auswahl Liste(Testdesktop desktop) => Auswahl.Oeffne(
        [Bausteinansicht.Baue(Bestand(desktop), Kuerzelmodus.Alle, mitAblaeufen: true)], Mass.Raster);

    private static void OeffneBausteine(Testdesktop desktop)
    {
        Assert.Equal("geoeffnet", desktop.Feld("umschalten"));
        var breite = Mass.Raster.Spalten * Mass.Zelle / 5;
        Klicke(desktop, new Rechteck(Mass.Rand + (4 * breite), Mass.Rand, breite, Mass.Ansichtsleiste));
        Assert.Equal("Bausteine", desktop.Stand().GetProperty("ansicht").GetString());
    }

    private static void KlickeZeile(Testdesktop desktop)
    {
        var liste = Liste(desktop);
        var platz = Mass.Ordne(liste).First(p => p.Art == Zielart.Eintrag
            && liste.Aktuell.Eintrag(p.Index)?.Schluessel == Klick).Feld;
        Klicke(desktop, platz with { Breite = platz.Breite / 2 });
    }

    private static void KlickeZahnrad(Testdesktop desktop)
    {
        var liste = Liste(desktop);
        Klicke(desktop, Mass.Ordne(liste).First(p => p.Art == Zielart.Zahnrad && p.Index >= 0
            && liste.Aktuell.Eintrag(p.Index)?.Schluessel == Klick).Feld);
    }

    private static void KlickePunkt(Testdesktop desktop, Menuewahl wahl, bool freigegeben = false)
    {
        var baustein = Bestand(desktop).Finde(Klick)!;
        var menue = Menue.Fuer(baustein, belegt: true, favorit: false, new Ablaufpunkte(Stoppart.Taste, freigegeben));
        var index = menue.Punkte.ToList().FindIndex(p => p.Wahl == wahl);
        Klicke(desktop, Mass.Menueplaetze(menue).Single(p => p.Index == index).Feld);
    }

    private static void KlickeVorschauknopf(Testdesktop desktop, Zielart art) =>
        Klicke(desktop, Mass.Ablaufplaetze().Single(p => p.Art == art).Feld);

    // Mit dem Rad bis ans Ende rollen, dann die Zeile anklicken.
    private static void KlickeNeuerAblauf(Testdesktop desktop)
    {
        var liste = Liste(desktop);
        var rasten = 0;

        while (liste.Gewaehlt != (IEintrag)Aktion.Ordner)
        {
            Assert.True(rasten < 200, "das Ende der Liste ist nicht zu erreichen");
            liste = liste.Bewege(Bewegung.Runter).Bewege(Bewegung.Runter);
            rasten++;
        }

        var panel = desktop.Panel();
        desktop.Rad(panel.X + (panel.Breite / 2), panel.Y + (panel.Hoehe / 2), rasten);
        Schirmfoto(desktop, "liste-unten");
        Klicke(desktop, Mass.Ordne(liste).First(p => p.Art == Zielart.Eintrag
            && liste.Aktuell.Eintrag(p.Index) == (IEintrag)Aktion.NeuerAblauf).Feld);
    }

    private static void Klicke(Testdesktop desktop, Rechteck feld)
    {
        var panel = desktop.Panel();
        desktop.Klicke(panel.X + feld.X + (feld.Breite / 2), panel.Y + feld.Y + (feld.Hoehe / 2));
    }

    private static void WarteAufStoppart(Testdesktop desktop, string art) => desktop.Warte(
        () => File.ReadAllText(Path.Combine(desktop.Datenordner, "bausteine.json"))
            .Contains($"\"stopp\": \"{art}\"", StringComparison.Ordinal),
        "die Stoppart wurde nicht " + art, 3000);

    private static string Freigaben(Testdesktop desktop) =>
        Path.Combine(desktop.Ordner, "state", "emoji-feld", "freigaben.json") is var pfad && File.Exists(pfad)
            ? File.ReadAllText(pfad)
            : string.Empty;

    private static void Datei(Testdesktop desktop, string relativ, string inhalt)
    {
        var pfad = Path.Combine(desktop.Datenordner, relativ);
        Directory.CreateDirectory(Path.GetDirectoryName(pfad)!);
        File.WriteAllText(pfad, inhalt);
    }

    private static void Schirmfoto(Testdesktop desktop, string name)
    {
        var ziel = Environment.GetEnvironmentVariable("EF_BILDER");

        if (!string.IsNullOrEmpty(ziel) && File.Exists("/usr/bin/spectacle"))
        {
            desktop.Ausgabe("spectacle", "--background", "--nonotify", "--fullscreen", "--output",
                Path.Combine(ziel, "1b-" + name + ".png"));
        }
    }
}
