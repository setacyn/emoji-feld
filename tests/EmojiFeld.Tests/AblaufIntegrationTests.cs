using System.Diagnostics;
using System.Globalization;
using System.Text;
using EmojiFeld.Kern;
using Xunit.Abstractions;

namespace EmojiFeld.Tests;

/// <summary>
/// Abläufe mit dem echten Dienst im verschachtelten KWin: Freigabe, Reihenfolge, Stoppwege und Kennwortfeld. Die
/// „Hand“ ist die Test-Eingabe; alles Angekommene wird aus dem Zielprogramm zurückgelesen.
/// </summary>
[Trait("Ebene", "Integration")]
public sealed class AblaufIntegrationTests(ITestOutputHelper ausgabe)
{
    private const int TasteA = 30;
    private const int TasteF9 = 67;

    // Zwei Zeilen untereinander; die zweite wahlweise ein Kennwortfeld oder ein Knopf. F9 leert, Esc wird vermerkt.
    private const string QtFormular = """
        import os, sys
        from PyQt6.QtWidgets import QApplication, QWidget, QVBoxLayout, QLineEdit, QPushButton
        from PyQt6.QtGui import QShortcut, QKeySequence
        app = QApplication(sys.argv)
        ziel, art = sys.argv[1], sys.argv[2]
        fenster = QWidget()
        fenster.setWindowTitle('ef-formular')
        lage = QVBoxLayout(fenster)
        erstes = QLineEdit()
        zweites = QPushButton('Knopf') if art == 'knopf' else QLineEdit()
        if art == 'kennwort':
            zweites.setEchoMode(QLineEdit.EchoMode.Password)
        lage.addWidget(erstes)
        lage.addWidget(zweites)
        merke = {'knopf': '', 'esc': ''}
        def schreibe(*_):
            zweiter = merke['knopf'] if art == 'knopf' else zweites.text()
            with open(ziel + '.neu', 'w', encoding='utf-8') as datei:
                datei.write(erstes.text() + '|' + zweiter + merke['esc'])
            os.replace(ziel + '.neu', ziel)
        def geklickt():
            merke['knopf'] = 'geklickt'
            schreibe()
        def leeren():
            erstes.clear()
            if art != 'knopf':
                zweites.clear()
            erstes.setFocus()
            schreibe()
        def esc():
            merke['esc'] = '|ESC'
            schreibe()
        erstes.textChanged.connect(schreibe)
        if art == 'knopf':
            zweites.clicked.connect(geklickt)
        else:
            zweites.textChanged.connect(schreibe)
        QShortcut(QKeySequence('F9'), fenster, leeren)
        QShortcut(QKeySequence('Esc'), fenster, esc)
        fenster.resize(600, 300)
        fenster.show()
        erstes.setFocus()
        schreibe()
        sys.exit(app.exec())
        """;

    private const string GtkFormular = """
        import os, sys, gi
        gi.require_version('Gtk', '3.0')
        from gi.repository import Gtk, Gdk
        ziel, art = sys.argv[1], sys.argv[2]
        fenster = Gtk.Window(title='ef-formular')
        lage = Gtk.Box(orientation=Gtk.Orientation.VERTICAL)
        erstes = Gtk.Entry()
        zweites = Gtk.Button(label='Knopf') if art == 'knopf' else Gtk.Entry()
        if art == 'kennwort':
            zweites.set_visibility(False)
            zweites.set_input_purpose(Gtk.InputPurpose.PASSWORD)
        lage.pack_start(erstes, True, True, 0)
        lage.pack_start(zweites, True, True, 0)
        fenster.add(lage)
        merke = {'knopf': ''}
        def schreibe(*_):
            zweiter = merke['knopf'] if art == 'knopf' else zweites.get_text()
            with open(ziel + '.neu', 'w', encoding='utf-8') as datei:
                datei.write(erstes.get_text() + '|' + zweiter)
            os.replace(ziel + '.neu', ziel)
        def geklickt(*_):
            merke['knopf'] = 'geklickt'
            schreibe()
        def taste(_, ereignis):
            if ereignis.keyval != Gdk.KEY_F9:
                return False
            erstes.set_text('')
            if art != 'knopf':
                zweites.set_text('')
            erstes.grab_focus()
            return True
        erstes.connect('changed', schreibe)
        zweites.connect('clicked' if art == 'knopf' else 'changed', geklickt if art == 'knopf' else schreibe)
        fenster.connect('key-press-event', taste)
        fenster.resize(600, 300)
        fenster.show_all()
        erstes.grab_focus()
        schreibe()
        Gtk.main()
        """;

    // Ein großes Feld, das jeden Stand samt Zeitpunkt festhält; ein zweites Fenster derselben Anwendung.
    private const string QtFlaeche = """
        import os, sys, time
        from PyQt6.QtWidgets import QApplication, QPlainTextEdit
        app = QApplication(sys.argv)
        ziel = sys.argv[1]
        def feld(titel, datei):
            f = QPlainTextEdit()
            f.setWindowTitle(titel)
            stand = [None]
            def schreibe():
                if f.toPlainText() == stand[0]:
                    return
                stand[0] = f.toPlainText()
                with open(datei + '.neu', 'w', encoding='utf-8', newline='') as d:
                    d.write(stand[0])
                os.replace(datei + '.neu', datei)
                with open(datei + '.zeiten', 'a') as d:
                    d.write('%f\n' % time.monotonic())
            f.textChanged.connect(schreibe)
            f.resize(500, 300)
            f.show()
            schreibe()
            return f
        zwei = feld('ef-zwei', ziel + '.zwei') if len(sys.argv) > 2 else None
        eins = feld('ef-eins', ziel)
        sys.exit(app.exec())
        """;

    private sealed record Ziel(string Datei, Process Programm)
    {
        public string Inhalt => File.ReadAllText(Datei);
    }

    private static Ziel Formular(Testdesktop desktop, string werkzeug, string art = "text")
    {
        var datei = Path.Combine(desktop.Ordner, "formular.txt");
        var skript = Path.Combine(desktop.Ordner, "formular.py");
        File.WriteAllText(skript, werkzeug == "qt" ? QtFormular : GtkFormular);
        var programm = desktop.MitTextfeld("python3", "-I", skript, datei, art);
        desktop.Warte(() => File.Exists(datei), "das Formular erscheint nicht");
        return new Ziel(datei, programm);
    }

    private static Ziel Flaeche(Testdesktop desktop, bool zweiFenster = false)
    {
        var datei = Path.Combine(desktop.Ordner, "flaeche.txt");
        var skript = Path.Combine(desktop.Ordner, "flaeche.py");
        File.WriteAllText(skript, QtFlaeche);
        var programm = desktop.MitTextfeld("python3", ["-I", skript, datei, .. zweiFenster ? ["zwei"] : Array.Empty<string>()]);
        desktop.Warte(() => File.Exists(datei), "das Feld erscheint nicht");
        return new Ziel(datei, programm);
    }

    private static void Ablauf(Testdesktop desktop, string name, string inhalt)
    {
        var ordner = Path.Combine(desktop.Datenordner, "bausteine");
        Directory.CreateDirectory(ordner);
        File.WriteAllText(Path.Combine(ordner, name + ".ablauf"), inhalt);
    }

    private static string Einsetzen(Testdesktop desktop, string name)
    {
        var (endwert, antwort, fehler) = desktop.Befehl("einsetzen", name);
        Assert.True(endwert == 0, $"einsetzen {name}: {endwert} {fehler}");
        return antwort;
    }

    private static bool Laeuft(Testdesktop desktop) => desktop.StandAmSocket().Contains("\"ablauf\":true", StringComparison.Ordinal);

    private static void Ende(Testdesktop desktop, int millisekunden = 20_000) =>
        desktop.Warte(() => !Laeuft(desktop), "der Ablauf endet nicht", millisekunden);

    // Vorschau, eine halbe Sekunde warten, Ende der Liste, Enter.
    private static void Freigeben(Testdesktop desktop, string name)
    {
        Assert.Equal("vorschau", Einsetzen(desktop, name));
        Thread.Sleep(600);
        desktop.Tippe(Tastencodes.Ende, Tastencodes.Enter);
    }

    private static void Erwarte(Testdesktop desktop, Ziel ziel, string erwartet)
    {
        var uhr = Stopwatch.StartNew();

        while (ziel.Inhalt != erwartet && uhr.Elapsed < TimeSpan.FromSeconds(8))
        {
            Thread.Sleep(30);
        }

        Assert.True(ziel.Inhalt == erwartet, $"erwartet „{erwartet}“, da steht „{ziel.Inhalt}“\n{desktop.Protokoll}");
    }

    [DesktopTheory]
    [InlineData("qt")]
    [InlineData("gtk")]
    public void Text_Tab_Text_kommt_zwanzigmal_in_seiner_Reihenfolge_an(string werkzeug)
    {
        using var desktop = new Testdesktop();
        Ablauf(desktop, "Formular", "text \"a\"\ntaste tab\ntext \"b\"\n");
        var ziel = Formular(desktop, werkzeug);

        Freigeben(desktop, "Formular");

        for (var lauf = 1; lauf <= 20; lauf++)
        {
            if (lauf > 1)
            {
                desktop.Tippe(TasteF9);
                Erwarte(desktop, ziel, "|");
                Assert.Equal("laeuft", Einsetzen(desktop, "Formular"));
            }

            Ende(desktop);
            Erwarte(desktop, ziel, "a|b");
        }

        ausgabe.WriteLine($"{werkzeug}: 20 von 20 Läufen a|b");
    }

    [DesktopFact]
    public void In_der_Konsole_steht_das_Enter_zwischen_den_Texten_zwanzigmal()
    {
        using var desktop = new Testdesktop();
        Ablauf(desktop, "Befehl", "text \"AAA\"\ntaste enter\ntext \"BBB\"\n");
        var datei = Path.Combine(desktop.Ordner, "roh.txt");
        var konsole = desktop.MitTextfeld(
            "konsole", "--separate", "--nofork", "-e", "sh", "-c", $"stty raw -echo; exec cat > '{datei}'");
        var ziel = new Ziel(datei, konsole);
        desktop.Warte(() => File.Exists(datei), "die Konsole ist nicht bereit");

        Freigeben(desktop, "Befehl");

        for (var lauf = 1; lauf <= 20; lauf++)
        {
            if (lauf > 1)
            {
                Assert.Equal("laeuft", Einsetzen(desktop, "Befehl"));
            }

            Ende(desktop);
            Erwarte(desktop, ziel, string.Concat(Enumerable.Repeat("AAA\rBBB", lauf)));
        }
    }

    [DesktopFact]
    public void Takt_haelt_den_Abstand_und_dreissig_Kilobyte_am_Stueck_kommen_byte_gleich_an()
    {
        using var desktop = new Testdesktop();
        const string Zeile = "Größe zählt: ä € 🚀 👨‍👩‍👧 und weiter im Text. ";
        var gross = new StringBuilder();

        while (Encoding.UTF8.GetByteCount(gross.ToString()) < 30 * 1024)
        {
            gross.Append(Zeile);
        }

        Ablauf(desktop, "Langsam", "takt 50\ntext \"0123456789\"\n");
        Ablauf(desktop, "Gross", $"text \"{gross}\"\n");
        var ziel = Flaeche(desktop);

        Freigeben(desktop, "Langsam");
        Ende(desktop);
        Erwarte(desktop, ziel, "0123456789");
        var zeiten = File.ReadAllLines(ziel.Datei + ".zeiten").TakeLast(10)
            .Select(z => double.Parse(z, CultureInfo.InvariantCulture)).ToList();
        var abstaende = zeiten.Zip(zeiten.Skip(1), (a, b) => (b - a) * 1000).ToList();
        ausgabe.WriteLine($"Abstände bei takt 50: {string.Join(' ', abstaende.Select(a => a.ToString("0", CultureInfo.InvariantCulture)))} ms");
        // Gemessen wird die Ankunft, sie schwankt um wenige Millisekunden; dass beim Senden nie weniger liegt, hält
        // die Maschine mit gestellter Uhr fest.
        Assert.True(zeiten[^1] - zeiten[0] >= 0.43, "neun Abstände zu je 50 ms");

        desktop.Tippe(Tastencodes.Esc); // nichts offen: geht ins Programm
        Freigeben(desktop, "Gross");
        Ende(desktop);
        Erwarte(desktop, ziel, "0123456789" + gross);
    }

    [DesktopFact]
    public void Endlos_ohne_Pause_dreht_hoechstens_zehnmal_je_Sekunde_und_der_Dienst_antwortet()
    {
        using var desktop = new Testdesktop();
        Ablauf(desktop, "Dauer", "wiederhole endlos\ntext \"x\"\n");
        var ziel = Flaeche(desktop);
        var pid = desktop.Stand().GetProperty("pid").GetInt32();
        Freigeben(desktop, "Dauer");
        var uhr = Stopwatch.StartNew();
        var laengste = 0.0;

        while (uhr.Elapsed < TimeSpan.FromSeconds(60))
        {
            var seit = Stopwatch.GetTimestamp();
            var stand = desktop.StandAmSocket();
            laengste = Math.Max(laengste, Stopwatch.GetElapsedTime(seit).TotalMilliseconds);
            Assert.Contains("\"ablauf\":true", stand);
            Assert.Contains("\"flaeche\":true", stand); // die Laufanzeige steht
            Thread.Sleep(200);
        }

        var runden = ziel.Inhalt.Length;
        var dauer = uhr.Elapsed.TotalSeconds;
        ausgabe.WriteLine($"{runden} Runden in {dauer:0.0} s, „stand“ höchstens {laengste:0.0} ms");
        Assert.InRange(runden, 300, (int)(dauer * 10) + 15);
        Assert.True(laengste < 200);
        Assert.Equal(pid, desktop.Stand().GetProperty("pid").GetInt32());
        Assert.Equal("gestoppt", desktop.Feld("stopp"));
        Assert.False(Laeuft(desktop));
    }

    [DesktopTheory]
    [InlineData(TasteA)]
    [InlineData(Tastencodes.UmschaltLinks)]
    public void Eine_fremde_Taste_stoppt_und_kommt_nicht_an(int taste)
    {
        using var desktop = new Testdesktop();
        Ablauf(desktop, "Ticker", "wiederhole endlos\ntext \"x\"\npause 200\n");
        var ziel = Flaeche(desktop);
        Freigeben(desktop, "Ticker");
        desktop.Warte(() => ziel.Inhalt.Length >= 3, "der Ablauf schreibt nicht", 5000);

        desktop.Tippe(taste);

        Assert.False(Laeuft(desktop));
        var stand = ziel.Inhalt;
        Thread.Sleep(2000);
        Assert.Equal(stand, ziel.Inhalt);
        Assert.Matches("^x+$", stand);
    }

    [DesktopFact]
    public void Die_eigenen_Tasten_stoppen_nicht()
    {
        using var desktop = new Testdesktop();
        Ablauf(desktop, "Tasten", "wiederhole 20\ntaste a\n");
        var ziel = Flaeche(desktop);

        Freigeben(desktop, "Tasten");
        Ende(desktop);

        Erwarte(desktop, ziel, new string('a', 20));
    }

    [DesktopFact]
    public void Mit_stopp_esc_gehen_andere_Tasten_ins_Programm_und_Esc_stoppt_ohne_anzukommen()
    {
        using var desktop = new Testdesktop();
        Ablauf(desktop, "NurEsc", "stopp esc\nwiederhole endlos\ntext \"x\"\npause 300\n");
        var ziel = Formular(desktop, "qt");
        Freigeben(desktop, "NurEsc");
        desktop.Warte(() => ziel.Inhalt.StartsWith("xx", StringComparison.Ordinal), "der Ablauf schreibt nicht", 5000);

        desktop.Tippe(TasteA);
        desktop.Warte(() => ziel.Inhalt.Contains("ax", StringComparison.Ordinal), "„a“ kommt nicht an oder es endet", 3000);
        Assert.True(Laeuft(desktop));
        desktop.Tippe(Tastencodes.Esc);

        Assert.False(Laeuft(desktop));
        Thread.Sleep(700);
        Assert.DoesNotContain("ESC", ziel.Inhalt);
    }

    [DesktopFact]
    public void Mit_gehaltenem_Strg_geht_nichts_hinaus_bis_losgelassen_ist()
    {
        using var desktop = new Testdesktop();
        Ablauf(desktop, "Wartet", "text \"los\"\n");
        var ziel = Flaeche(desktop);
        Freigeben(desktop, "Wartet");
        Ende(desktop);
        Erwarte(desktop, ziel, "los");

        desktop.Druecke(Tastencodes.StrgLinks, true);
        Assert.Equal("laeuft", Einsetzen(desktop, "Wartet"));
        Thread.Sleep(900);
        Assert.Equal("los", ziel.Inhalt);
        desktop.Druecke(Tastencodes.StrgLinks, false);

        Ende(desktop);
        Erwarte(desktop, ziel, "loslos");

        // Ein frisches Feld ohne Griff, wie beim Kurzbefehl einer Maustaste: auch dort zählt das gehaltene Strg.
        ziel.Programm.Kill();
        desktop.Warte(() => !desktop.Ist("textfeld"), "das Feld ist noch da", 5000);
        var neu = Flaeche(desktop);
        desktop.Druecke(Tastencodes.StrgLinks, true);
        Assert.Equal("laeuft", Einsetzen(desktop, "Wartet"));
        Thread.Sleep(900);
        Assert.Equal(string.Empty, neu.Inhalt);
        desktop.Druecke(Tastencodes.StrgLinks, false);

        Ende(desktop);
        Erwarte(desktop, neu, "los");
    }

    [DesktopFact]
    public void Ein_anderes_Fenster_derselben_Anwendung_stoppt_und_bekommt_nichts()
    {
        using var desktop = new Testdesktop();
        Ablauf(desktop, "Ticker", "wiederhole endlos\ntext \"x\"\npause 300\n");
        var ziel = Flaeche(desktop, zweiFenster: true);
        desktop.KWinSkript("for (const w of workspace.windowList()) { if (w.caption === 'ef-eins') workspace.activeWindow = w; }");
        Freigeben(desktop, "Ticker");
        desktop.Warte(() => ziel.Inhalt.Length >= 3, "der Ablauf schreibt nicht", 5000);

        desktop.KWinSkript("for (const w of workspace.windowList()) { if (w.caption === 'ef-zwei') workspace.activeWindow = w; }");

        Ende(desktop, 3000);
        Thread.Sleep(1000);
        Assert.Equal(string.Empty, File.ReadAllText(ziel.Datei + ".zwei"));
    }

    [DesktopTheory]
    [InlineData("qt")]
    [InlineData("gtk")]
    public void Ein_Klick_in_ein_anderes_Feld_stoppt_und_dort_landet_nichts(string werkzeug)
    {
        using var desktop = new Testdesktop();
        Ablauf(desktop, "Ticker", "wiederhole endlos\ntext \"x\"\npause 600\n");
        var ziel = Formular(desktop, werkzeug);
        Freigeben(desktop, "Ticker");
        desktop.Warte(() => ziel.Inhalt.StartsWith("xx", StringComparison.Ordinal), "der Ablauf schreibt nicht", 5000);
        var fenster = desktop.Fenster("w.caption === 'ef-formular'");

        desktop.Klicke(fenster.X + 100, fenster.Y + fenster.Hoehe - 97); // das untere Feld
        Schirmfoto(desktop, "klick-" + werkzeug);

        Ende(desktop, 3000);
        Thread.Sleep(1500);
        Assert.EndsWith("|", ziel.Inhalt);
    }

    [DesktopTheory]
    [InlineData("qt")]
    [InlineData("gtk")]
    public void Tab_ins_Kennwortfeld_beendet_und_das_Kennwortfeld_bleibt_zwanzigmal_leer(string werkzeug)
    {
        using var desktop = new Testdesktop();
        Ablauf(desktop, "Anmelden", "text \"a\"\ntaste tab\ntext \"nie\"\ntaste enter\n");
        var ziel = Formular(desktop, werkzeug, "kennwort");

        Freigeben(desktop, "Anmelden");

        for (var lauf = 1; lauf <= 20; lauf++)
        {
            if (lauf > 1)
            {
                desktop.Tippe(TasteF9);
                Erwarte(desktop, ziel, "|");
                Thread.Sleep(600); // nach dem Abbruch startet eine halbe Sekunde lang nichts
                Assert.Equal("laeuft", Einsetzen(desktop, "Anmelden"));
            }

            Ende(desktop);
            Erwarte(desktop, ziel, "a|");
            Thread.Sleep(400);
            Assert.Equal("a|", ziel.Inhalt);
        }
    }

    [DesktopTheory]
    [InlineData("qt")]
    [InlineData("gtk")]
    public void Tab_auf_einen_Knopf_beendet_den_Ablauf_ehe_Enter_ihn_drueckt(string werkzeug)
    {
        using var desktop = new Testdesktop();
        Ablauf(desktop, "Knopf", "text \"a\"\ntaste tab\ntext \"nie\"\ntaste enter\n");
        var ziel = Formular(desktop, werkzeug, "knopf");

        Freigeben(desktop, "Knopf");
        Ende(desktop);
        Thread.Sleep(800);

        Assert.Equal("a|", ziel.Inhalt);
    }

    [DesktopFact]
    public void Alt_F4_aus_einem_Ablauf_schliesst_kein_Fenster()
    {
        using var desktop = new Testdesktop();
        Ablauf(desktop, "Zu", "taste alt+f4\npause 500\ntext \"noch da\"\n");
        var ziel = Flaeche(desktop);

        Freigeben(desktop, "Zu");
        Ende(desktop);

        Erwarte(desktop, ziel, "noch da");
        Assert.False(ziel.Programm.HasExited);
    }

    [DesktopFact]
    public void Ein_Klick_auf_die_Laufanzeige_stoppt_und_Win_Punkt_auch()
    {
        using var desktop = new Testdesktop();
        Ablauf(desktop, "Ticker", "wiederhole endlos\ntext \"x\"\npause 400\n");
        var ziel = Flaeche(desktop);
        Freigeben(desktop, "Ticker");
        desktop.Warte(() => ziel.Inhalt.Length >= 2, "der Ablauf schreibt nicht", 5000);
        Schirmfoto(desktop, "laeuft");

        var panel = desktop.Panel();
        desktop.Klicke(panel.X + (panel.Breite / 2), panel.Y + (panel.Hoehe / 2));
        Assert.False(Laeuft(desktop));

        Thread.Sleep(600);
        Assert.Equal("laeuft", Einsetzen(desktop, "Ticker"));
        Thread.Sleep(300);
        Assert.Equal("gestoppt", desktop.Feld("umschalten")); // wie der Kurzbefehl Win+.
        Assert.False(desktop.Ist("offen"));
        Assert.False(Laeuft(desktop));

        Thread.Sleep(600);
        Assert.Equal("laeuft", Einsetzen(desktop, "Ticker"));
        Thread.Sleep(300);
        desktop.Druecke(Tastencodes.MetaLinks, true);
        desktop.Druecke(Tastencodes.MetaLinks, false);
        Assert.False(Laeuft(desktop));
        var stand = ziel.Inhalt;
        Thread.Sleep(1000);
        Assert.Equal(stand, ziel.Inhalt);
    }

    [DesktopFact]
    public void Einsetzen_und_stopp_verhalten_sich_wie_die_Taste()
    {
        using var desktop = new Testdesktop();
        var (endwert, _, fehler) = desktop.Befehl("einsetzen", "Langer Name mit Leerzeichen");
        Assert.Equal((1, true), (endwert, fehler.Contains("Kein Textfeld", StringComparison.Ordinal)));

        Ablauf(desktop, "Langer Name mit Leerzeichen", "wiederhole endlos\ntext \"x\"\npause 300\n");
        Ablauf(desktop, "Doppel", "=== Zweimal\ntext \"1\"\n");
        Directory.CreateDirectory(Path.Combine(desktop.Datenordner, "bausteine", "unter"));
        Ablauf(desktop, "unter/Doppel", "=== Zweimal\ntext \"2\"\n");
        Ablauf(desktop, "Kaputt", "text \"a\"\nspringe\n");
        var ziel = Flaeche(desktop);

        Assert.Equal(1, desktop.Befehl("einsetzen", "Zweimal").Endwert);
        Assert.Equal(1, desktop.Befehl("einsetzen", "gibt es nicht").Endwert);
        Assert.Equal(1, desktop.Befehl("einsetzen", "Kaputt").Endwert);
        Assert.Equal("kein-ablauf", desktop.Feld("stopp"));
        Assert.Equal(string.Empty, ziel.Inhalt);

        Freigeben(desktop, "Langer Name mit Leerzeichen");
        desktop.Warte(() => ziel.Inhalt.Length >= 2, "der Ablauf schreibt nicht", 5000);
        Assert.Equal("gestoppt", Einsetzen(desktop, "Langer Name mit Leerzeichen"));
        Assert.False(Laeuft(desktop));
        Assert.Equal("verworfen", Einsetzen(desktop, "Langer Name mit Leerzeichen"));
        Thread.Sleep(600);
        Assert.Equal("laeuft", Einsetzen(desktop, "ablauf:Langer Name mit Leerzeichen.ablauf"));
        desktop.Tippe(TasteA);
        Assert.Equal("verworfen", Einsetzen(desktop, "Langer Name mit Leerzeichen"));
        Assert.False(Laeuft(desktop));
        Thread.Sleep(600);
        Assert.Equal("laeuft", Einsetzen(desktop, "Langer Name mit Leerzeichen"));
        Assert.Equal("gestoppt", desktop.Feld("stopp"));
    }

    [DesktopFact]
    public void Marken_mit_LF_und_CRLF_ergeben_Ablaeufe_und_eine_md_Datei_bleibt_Text()
    {
        using var desktop = new Testdesktop();
        Ablauf(desktop, "Lf", "=== Erster\ntext \"1\"\n\n=== Zweiter\ntext \"2\"\n");
        Ablauf(desktop, "Crlf", "=== Dritter\r\ntext \"3\"\r\n\r\n=== Vierter\r\ntext \"4\"\r\n");
        Ablauf(desktop, "Falsch", "=== Meta\ntext \"a\"\ntaste meta+l\n=== Tabu\ntext \"a\tb\"\n");
        File.WriteAllText(Path.Combine(desktop.Datenordner, "bausteine", "Nur Text.md"), "taste enter\n");
        var ziel = Flaeche(desktop);

        foreach (var name in new[] { "Meta", "Tabu" })
        {
            Assert.Equal(1, desktop.Befehl("einsetzen", name).Endwert);
        }

        Assert.Equal("eingesetzt", Einsetzen(desktop, "Nur Text"));
        Erwarte(desktop, ziel, "taste enter");

        foreach (var name in new[] { "Erster", "Zweiter", "Dritter", "Vierter" })
        {
            Freigeben(desktop, name);
            Ende(desktop);
        }

        Erwarte(desktop, ziel, "taste enter1234");
    }

    [DesktopFact]
    public void Ohne_Freigabe_geht_nichts_hinaus_und_jede_Aenderung_fragt_neu()
    {
        const string Inhalt = "text \"frei\"\n";
        using var desktop = new Testdesktop();
        Ablauf(desktop, "Probe", Inhalt);
        var ziel = Flaeche(desktop);
        var freigaben = Path.Combine(desktop.Ordner, "state", "emoji-feld", "freigaben.json");
        desktop.Tippe(Tastencodes.Tab); // ein Tabulator im Feld, damit „leer“ sich unterscheidet

        Assert.Equal("vorschau", Einsetzen(desktop, "Probe"));
        desktop.Tippe(Tastencodes.Enter); // vor der halben Sekunde
        Assert.True(desktop.Ist("vorschau"));
        Assert.Equal("vorschau", Einsetzen(desktop, "Probe")); // der auslösende Befehl erneut
        Thread.Sleep(600);
        Schirmfoto(desktop, "vorschau");
        Assert.Equal("\t", ziel.Inhalt);
        Assert.False(File.Exists(freigaben));
        desktop.Tippe(Tastencodes.Enter);
        Ende(desktop);
        Erwarte(desktop, ziel, "\tfrei");

        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(freigaben));
        Assert.DoesNotContain("frei\"", File.ReadAllText(freigaben));
        Assert.False(File.Exists(Path.Combine(desktop.Datenordner, "freigaben.json")));

        Ablauf(desktop, "Probe", "text \"frei!\"\n"); // ein Zeichen mehr
        Assert.Equal("vorschau", Einsetzen(desktop, "Probe"));
        desktop.Tippe(Tastencodes.Esc);
        Ablauf(desktop, "Probe", "# nur eine Notiz dazu\n" + Inhalt);
        Assert.Equal("laeuft", Einsetzen(desktop, "Probe"));
        Ende(desktop);

        File.WriteAllText(Path.Combine(desktop.Datenordner, "bausteine.json"),
            """{ "angaben": { "ablauf:Probe.ablauf": { "sofort": true, "stopp": "esc" } } }""");
        Assert.Equal("vorschau", Einsetzen(desktop, "Probe")); // „sofort“ gilt nicht, die Stoppart zählt mit
        desktop.Tippe(Tastencodes.Esc);
        ziel.Programm.Kill();

        // Ein anderes Programm: dieselbe Datei fragt wieder.
        File.Delete(Path.Combine(desktop.Datenordner, "bausteine.json"));
        var dialog = desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        Assert.Equal("vorschau", Einsetzen(desktop, "Probe"));
        desktop.Tippe(Tastencodes.Esc, Tastencodes.Esc, Tastencodes.Enter); // Vorschau, Feld, Dialog
        Assert.Equal(string.Empty, Testdesktop.Inhalt(dialog));

        // Derselbe Datenordner in einem neuen HOME: die Freigabe ist nicht mitgereist.
        using var neu = new Testdesktop();
        Ablauf(neu, "Probe", Inhalt);
        var dort = Flaeche(neu);
        Assert.Equal("vorschau", Einsetzen(neu, "Probe"));
        Assert.Equal(string.Empty, dort.Inhalt);
    }

    // Die auslösende Strg-Taste bestätigt nicht, Enter schon.
    [DesktopFact]
    public void Die_belegte_Taste_zeigt_erst_die_Schritte_und_bestaetigt_sie_nie()
    {
        using var desktop = new Testdesktop();
        var lang = string.Concat(Enumerable.Range(1, 30).Select(i => $"text \"{i} \"\n"));
        Ablauf(desktop, "Viele", lang);
        File.WriteAllText(Path.Combine(desktop.Datenordner, "bausteine.json"),
            """{ "tasten": { "g": { "baustein": "ablauf:Viele.ablauf" } } }""");
        var ziel = Flaeche(desktop);
        Assert.Equal("geoeffnet", desktop.Feld("umschalten"));

        Strg(desktop, 34);
        Thread.Sleep(600);
        Strg(desktop, 34);
        Assert.True(desktop.Ist("vorschau"));
        desktop.Tippe(Tastencodes.Enter); // das Ende der Liste war noch nicht zu sehen
        Assert.True(desktop.Ist("vorschau"));
        Schirmfoto(desktop, "vorschau-lang");
        Assert.Equal(string.Empty, ziel.Inhalt);
        desktop.Tippe(Tastencodes.Ende, Tastencodes.Enter);
        Ende(desktop);
        var erwartet = string.Concat(Enumerable.Range(1, 30).Select(i => $"{i} "));
        Erwarte(desktop, ziel, erwartet);

        Assert.Equal("geoeffnet", desktop.Feld("umschalten"));
        Strg(desktop, 34); // freigegeben: sofort
        Ende(desktop);
        Erwarte(desktop, ziel, erwartet + erwartet);
    }

    [DesktopFact]
    public void Protokoll_und_stand_nennen_keinen_Schritt()
    {
        using var desktop = new Testdesktop();
        Ablauf(desktop, "Leise", "takt 100\ntext \"Geheimschritt-eins\"\ntaste tab\ntext \"Geheimschritt-zwei\"\n");
        Ablauf(desktop, "Fehlerhaft", "Geheimschritt-kaputt\n");
        var ziel = Formular(desktop, "qt");
        Freigeben(desktop, "Leise");
        Thread.Sleep(400);
        var laufend = desktop.StandAmSocket();
        Ende(desktop);
        desktop.Befehl("einsetzen", "Fehlerhaft");

        Erwarte(desktop, ziel, "Geheimschritt-eins|Geheimschritt-zwei");
        Assert.Contains("\"ablauf\":true", laufend);
        Assert.DoesNotContain("Geheim", laufend);
        Assert.DoesNotContain("Geheim", desktop.StandAmSocket());
        Assert.Contains("Dienst bereit", desktop.Protokoll);
        Assert.DoesNotContain("Geheim", desktop.Protokoll);
    }

    [DesktopFact]
    public void Abgeschaltet_gibt_es_keinen_Ablauf()
    {
        using var desktop = new Testdesktop(konfiguration: "\"ablaeufe\": false");
        Ablauf(desktop, "Probe", "text \"x\"\n");
        var ziel = Flaeche(desktop);

        var (endwert, _, fehler) = desktop.Befehl("einsetzen", "Probe");

        Assert.Equal(1, endwert);
        Assert.Contains("Keinen Baustein", fehler);
        Assert.False(Laeuft(desktop));
        Assert.Equal(string.Empty, ziel.Inhalt);
        Assert.False(File.Exists(Path.Combine(desktop.Ordner, "state", "emoji-feld", "freigaben.json")));
    }

    // KWin prüft die Rechte wie am echten Desktop, der Dienst läuft ohne Fensterliste. Gemessen bietet KWin
    // sie seiner selbst gestarteten Eingabemethode auch dann an; „ohne“ stellt darum die Einstellung her.
    [DesktopFact]
    public void Ohne_Fensterliste_fragt_jeder_Start_und_jeder_Feldverlust_stoppt()
    {
        using var desktop = new Testdesktop(rechtepruefung: true, konfiguration: "\"zielerkennung\": false");
        Ablauf(desktop, "Formular", "text \"a\"\ntaste tab\ntext \"b\"\n");
        var ziel = Formular(desktop, "gtk");

        Freigeben(desktop, "Formular");
        Ende(desktop);
        Thread.Sleep(600);
        Assert.Equal("a|", ziel.Inhalt); // GTK: Tab bringt ein neues Feld, ohne Fensterliste ist das ein Verlust
        desktop.Tippe(TasteF9);
        Erwarte(desktop, ziel, "|");

        Assert.Equal("vorschau", Einsetzen(desktop, "Formular")); // und jeder Start fragt wieder
    }

    private static void Strg(Testdesktop desktop, int code)
    {
        desktop.Druecke(Tastencodes.StrgLinks, true);
        desktop.Tippe(code);
        desktop.Druecke(Tastencodes.StrgLinks, false);
    }

    private static void Schirmfoto(Testdesktop desktop, string name)
    {
        if (Environment.GetEnvironmentVariable("EF_BILDER") is { Length: > 0 } ziel && File.Exists("/usr/bin/spectacle"))
        {
            desktop.Ausgabe("spectacle", "--background", "--nonotify", "--fullscreen", "--output",
                Path.Combine(ziel, "ablauf-" + name + ".png"));
        }
    }
}
