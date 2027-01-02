using System.Diagnostics;
using System.Text.Json;
using EmojiFeld.Dienst;
using EmojiFeld.Kern;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Tests;

/// <summary>
/// Der Entwurf auf der Platte, „Später“ und „extern öffnen“ im echten Dienst: Neustart, Ende und Signal, F3, das
/// Häkchen mit einem Programm, das seinen Aufruf hinterlässt.
/// </summary>
[Trait("Ebene", "Integration")]
public sealed class EntwurfIntegrationTests
{
    private const int TasteE = 18;
    private const int TasteT = 20;
    private const int TasteA = 30;
    private const int TasteL = 38;
    private const int TasteX = 45;
    private const int TasteZ = 44;
    private const int F2 = Tastencodes.F2;
    private const int F3 = Tastencodes.F3;
    private const UnixFileMode NurIch = UnixFileMode.UserRead | UnixFileMode.UserWrite;

    // Statt eines Editors: „touch“ legt im Heim eine Marke an (und berührt die Datei, die es bekommt).
    private const string Attrappe = """ "editor": ["/usr/bin/touch", "~/editor-gestartet"] """;

    private static readonly Feldmass Mass = new Optionen().Mass();

    private static string Sammlung(Testdesktop desktop) => Path.Combine(desktop.Datenordner, "bausteine", "s.md");

    private static string Zustand(Testdesktop desktop, string name) =>
        Path.Combine(desktop.Ordner, "state", "emoji-feld", name);

    private static string Entwurf(Testdesktop desktop) => Zustand(desktop, "entwurf.json");

    private static string Marke(Testdesktop desktop) => Path.Combine(desktop.Heim, "editor-gestartet");

    private static void Datei(Testdesktop desktop, string inhalt)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Sammlung(desktop))!);
        File.WriteAllText(Sammlung(desktop), inhalt);
    }

    private static Testdesktop Bereit(string konfiguration = "", bool protokoll = false)
    {
        var desktop = new Testdesktop(konfiguration: konfiguration, waylandProtokoll: protokoll);
        Datei(desktop, "=== alt\nvorher\n");
        return desktop;
    }

    private static void Oeffne(Testdesktop desktop) => Assert.Equal("geoeffnet", desktop.Feld("umschalten"));

    private static void Mit(Testdesktop desktop, int zusatz, params int[] codes)
    {
        desktop.Druecke(zusatz, true);
        desktop.Tippe(codes);
        desktop.Druecke(zusatz, false);
    }

    private static void Speichere(Testdesktop desktop) => Mit(desktop, Tastencodes.StrgLinks, Tastencodes.Enter);

    private static void Haekchen(Testdesktop desktop) => Mit(desktop, Tastencodes.StrgLinks, TasteE);

    // Den Baustein „alt“ suchen, Zahnrad, „E“.
    private static void Bearbeite(Testdesktop desktop)
    {
        Oeffne(desktop);
        desktop.Tippe(TasteA, TasteL, TasteT, F2, TasteE);
    }

    private static void BearbeiteImFeld(Testdesktop desktop)
    {
        Bearbeite(desktop);
        Assert.True(desktop.Ist("editor"), "der Editor ist nicht offen");
    }

    private static int Pid(Testdesktop desktop) => desktop.Stand().GetProperty("pid").GetInt32();

    // Aus einer Antwort gelesen: zwischen zwei Anfragen kann der alte Dienst enden.
    private static void WarteAufNeuenDienst(Testdesktop desktop, int alt) => desktop.Warte(
        () => desktop.Feld("stand") is var s && s.StartsWith('{')
            && JsonDocument.Parse(s).RootElement.GetProperty("pid").GetInt32() != alt,
        "kein Neustart", 15_000);

    // Die Nummer nennt der Dienst dieses Test-Desktops selbst.
    private static void Schiesse(Testdesktop desktop)
    {
        var alt = Pid(desktop);

        using (var dienst = Process.GetProcessById(alt))
        {
            dienst.Kill();
        }

        WarteAufNeuenDienst(desktop, alt);
    }

    // Ein neues Textfeld beim neuen Dienst.
    private static Process NeuesTextfeld(Testdesktop desktop, Process altes)
    {
        altes.Kill();
        return desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
    }

    private static void Klicke(Testdesktop desktop, Rechteck feld, int zoom = 100)
    {
        var panel = desktop.Panel();
        desktop.Klicke(
            panel.X + ((feld.X + (feld.Breite / 2.0)) * zoom / 100), panel.Y + ((feld.Y + (feld.Hoehe / 2.0)) * zoom / 100));
    }

    private static Editorblatt Blatt(Editorfrage frage = Editorfrage.Keine) => new(
        new Entwurf(Titelziel.Bearbeiten, "x", "x") { Inhalt = new(Herkunft.Datei, "") })
    { Frage = frage };

    private static Rechteck Platz(Feldmass mass, Zielart art, Editorfrage frage = Editorfrage.Keine) =>
        mass.Editorplaetze(Blatt(frage)).Single(p => p.Art == art).Feld;

    [DesktopFact]
    public void Nach_dem_Abschuss_des_Dienstes_steht_derselbe_Entwurf_wieder_da()
    {
        using var desktop = Bereit();
        var dialog = desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        BearbeiteImFeld(desktop);
        desktop.Tippe(TasteX);
        Thread.Sleep(1500);
        Assert.Equal(NurIch, File.GetUnixFileMode(Entwurf(desktop)));

        Schiesse(desktop);
        dialog = NeuesTextfeld(desktop, dialog);
        Oeffne(desktop);

        Assert.True(desktop.Ist("editor"), "der Entwurf kommt nicht wieder");
        Assert.Equal("=== alt\nvorher\n", File.ReadAllText(Sammlung(desktop)));
        desktop.Tippe(TasteZ);
        Speichere(desktop);
        desktop.Warte(() => File.ReadAllText(Sammlung(desktop)) == "=== alt\nvorherxz\n", "nicht gespeichert", 3000);
        desktop.Warte(() => !File.Exists(Entwurf(desktop)), "der Entwurf bleibt nach dem Speichern", 3000);
        dialog.Kill();
    }

    [DesktopFact]
    public void Auch_nach_dem_Neustart_wird_eine_aussen_geaenderte_Datei_nicht_ueberschrieben()
    {
        using var desktop = Bereit();
        var dialog = desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        BearbeiteImFeld(desktop);
        desktop.Tippe(TasteX);
        Thread.Sleep(1000);
        Schiesse(desktop);
        File.WriteAllText(Sammlung(desktop), "=== alt\naußen\n");
        NeuesTextfeld(desktop, dialog);
        Oeffne(desktop);
        Assert.True(desktop.Ist("editor"));

        Speichere(desktop);

        Assert.True(desktop.Ist("editor"), "keine Rückfrage");
        Assert.Equal("=== alt\naußen\n", File.ReadAllText(Sammlung(desktop)));
        Speichere(desktop); // „als neu anlegen“
        desktop.Warte(() => File.ReadAllText(Sammlung(desktop)) == "=== alt\naußen\n\n=== alt 2\nvorherx\n",
            "nicht als neuer Eintrag angelegt: " + File.ReadAllText(Sammlung(desktop)), 3000);
    }

    [DesktopFact]
    public void Verwerfen_entfernt_die_Datei_samt_Vorfassung()
    {
        using var desktop = Bereit();
        desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        BearbeiteImFeld(desktop);
        desktop.Tippe(TasteX);
        Thread.Sleep(700);
        desktop.Tippe(TasteX);
        desktop.Warte(() => File.Exists(Entwurf(desktop) + ".vorher"), "kein Entwurf geschrieben", 3000);

        desktop.Tippe(Tastencodes.Esc);
        Mit(desktop, Tastencodes.StrgLinks, Tastencodes.Entf);

        desktop.Warte(() => !File.Exists(Entwurf(desktop)), "der Entwurf bleibt nach dem Verwerfen", 3000);
        Assert.False(File.Exists(Entwurf(desktop) + ".vorher"));
        Assert.Equal("=== alt\nvorher\n", File.ReadAllText(Sammlung(desktop)));
    }

    [DesktopFact]
    public void Ende_schreibt_den_Entwurf_sofort()
    {
        using var desktop = Bereit();
        desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        BearbeiteImFeld(desktop);
        desktop.Druecke(TasteX, true);
        desktop.Druecke(TasteX, false);

        Assert.Equal("ende", desktop.Feld("ende"));

        Assert.Contains("vorherx", File.ReadAllText(Entwurf(desktop)), StringComparison.Ordinal);
    }

    [DesktopFact]
    public void Ein_Signal_schreibt_erst_den_Entwurf_und_KWin_startet_den_Dienst_neu()
    {
        using var desktop = Bereit();
        var dialog = desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        BearbeiteImFeld(desktop);
        var alt = Pid(desktop);
        desktop.Druecke(TasteX, true);
        desktop.Druecke(TasteX, false);

        // Weit unter der halben Sekunde: ohne eigenes Schreiben wäre das Zeichen weg.
        using (var signal = Process.Start("/bin/kill", ["-TERM", $"{alt}"]))
        {
            signal.WaitForExit();
        }

        WarteAufNeuenDienst(desktop, alt);
        Assert.Contains("vorherx", File.ReadAllText(Entwurf(desktop)), StringComparison.Ordinal);
        NeuesTextfeld(desktop, dialog);
        Oeffne(desktop);
        Assert.True(desktop.Ist("editor"));
    }

    [DesktopFact]
    public void Ein_kaputter_Entwurf_bleibt_erhalten_und_der_Dienst_laeuft()
    {
        using var desktop = Bereit();
        var dialog = desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        Directory.CreateDirectory(Path.GetDirectoryName(Entwurf(desktop))!);
        File.WriteAllText(Entwurf(desktop), "{ \"fassung\": 9, \"neues\": 1 }");

        Schiesse(desktop);
        NeuesTextfeld(desktop, dialog);
        Oeffne(desktop);

        Assert.False(desktop.Ist("editor"));
        Assert.True(desktop.Ist("meldung"), "nichts sagt, was mit der Datei geschah");
        var beiseite = Assert.Single(Directory.GetFiles(Path.GetDirectoryName(Entwurf(desktop))!, "entwurf.json*"));
        Assert.StartsWith(Entwurf(desktop) + ".neuer-", beiseite, StringComparison.Ordinal);
        Assert.Equal("{ \"fassung\": 9, \"neues\": 1 }", File.ReadAllText(beiseite));
    }

    // So oft hat der Dienst als Eingabemethode diese Anfrage an KWin geschickt.
    private static int Anfragen(Testdesktop desktop, string name) => desktop.Protokoll.Split('\n')
        .Count(z => z.Contains("zwp_input_method_context_v1", StringComparison.Ordinal)
            && z.Contains($".{name}(", StringComparison.Ordinal));

    [DesktopFact]
    public void F3_schreibt_weiter_und_geht_ohne_Entwurf_wie_bisher_ins_Programm()
    {
        using var desktop = Bereit(protokoll: true);
        desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        Oeffne(desktop);
        var tasten = Anfragen(desktop, "key");

        desktop.Tippe(F3);

        Assert.False(desktop.Ist("offen"));
        Assert.True(Anfragen(desktop, "key") > tasten, "F3 kommt ohne Entwurf nicht im Programm an");
        BearbeiteImFeld(desktop);
        desktop.Tippe(TasteX);
        tasten = Anfragen(desktop, "key");

        desktop.Tippe(F3); // „Später“

        Assert.True(desktop.Ist("offen"));
        Assert.False(desktop.Ist("editor"));
        desktop.Warte(() => File.Exists(Entwurf(desktop))
            && File.ReadAllText(Entwurf(desktop)).Contains("\"zurueckgestellt\": true", StringComparison.Ordinal),
            "nicht zurückgestellt", 3000);
        desktop.Tippe(F3);
        Assert.True(desktop.Ist("editor"), "F3 schreibt nicht weiter");
        Assert.Equal(tasten, Anfragen(desktop, "key"));
    }

    [DesktopFact]
    public void Haekchen_startet_das_Programm_ist_nach_dem_Neustart_gemerkt_und_das_Zahnrad_fuehrt_zurueck()
    {
        using var desktop = Bereit(Attrappe);
        var dialog = desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        BearbeiteImFeld(desktop);
        Klicke(desktop, Platz(Mass, Zielart.Extern));
        desktop.Warte(() => File.Exists(Marke(desktop)), "das Programm startet nicht", 5000);
        desktop.Warte(() => !desktop.Ist("offen"), "das Feld bleibt offen", 3000);
        Assert.True(File.Exists(Zustand(desktop, "bearbeiten.json")));
        File.Delete(Marke(desktop));

        // Nach dem Neustart gilt die Wahl: „Text bearbeiten“ geht gleich nach außen.
        Schiesse(desktop);
        dialog = NeuesTextfeld(desktop, dialog);
        Bearbeite(desktop);
        desktop.Warte(() => File.Exists(Marke(desktop)), "die Wahl ist nicht gemerkt", 5000);
        Assert.False(desktop.Ist("editor"));
        File.Delete(Marke(desktop));

        // Zurück über das Zahnrad: „Öffnen ‹ außen ›“.
        Oeffne(desktop);
        desktop.Tippe(TasteA, TasteL, TasteT, F2);
        var menue = Menue.Fuer(new Baustein("datei:s.md#alt", "alt", "s", Herkunft.Datei), belegt: false, favorit: false);
        var index = menue.Punkte.ToList().FindIndex(p => p.Wahl == Menuewahl.Oeffnen);
        Klicke(desktop, Mass.Menueplaetze(menue).Single(p => p.Index == index).Feld);
        desktop.Warte(() => !File.Exists(Zustand(desktop, "bearbeiten.json")), "die Wahl bleibt gemerkt", 3000);
        desktop.Tippe(Tastencodes.Esc, Tastencodes.Esc);
        Bearbeite(desktop);
        Assert.True(desktop.Ist("editor"), "das Zahnrad führt nicht zurück");
        Assert.False(File.Exists(Marke(desktop)));
        dialog.Kill();
    }

    [DesktopFact]
    public void Mit_Aenderungen_fragt_das_Haekchen_erst_und_Speichern_und_oeffnen_schreibt()
    {
        using var desktop = Bereit(Attrappe);
        desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        BearbeiteImFeld(desktop);
        desktop.Tippe(TasteX);

        Haekchen(desktop);
        Assert.True(desktop.Ist("editor"));
        Assert.False(File.Exists(Marke(desktop)));
        desktop.Tippe(Tastencodes.Esc); // zurück
        Assert.True(desktop.Ist("editor"));
        Assert.Equal("=== alt\nvorher\n", File.ReadAllText(Sammlung(desktop)));
        Haekchen(desktop);
        Klicke(desktop, Platz(Mass, Zielart.Einsetzen, Editorfrage.Oeffnen));

        desktop.Warte(() => File.ReadAllText(Sammlung(desktop)) == "=== alt\nvorherx\n", "nicht gespeichert", 3000);
        desktop.Warte(() => File.Exists(Marke(desktop)), "das Programm startet nicht", 5000);
        Assert.True(File.Exists(Zustand(desktop, "bearbeiten.json")));
        desktop.Warte(() => !File.Exists(Entwurf(desktop)), "der Entwurf bleibt", 3000);
    }

    [DesktopFact]
    public void Ein_gescheiterter_Start_wird_nicht_gemerkt()
    {
        using var desktop = Bereit(""" "editor": ["/nicht/da"] """);
        desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        BearbeiteImFeld(desktop);

        Klicke(desktop, Platz(Mass, Zielart.Extern));

        Assert.True(desktop.Ist("editor"));
        Assert.False(File.Exists(Zustand(desktop, "bearbeiten.json")));
    }

    [DesktopFact]
    public void Aussen_gewaehlt_fragt_Neu_erst_den_Titel_und_oeffnet_dann_das_Programm()
    {
        using var desktop = Bereit(Attrappe + """, "bearbeiten": "extern" """);
        desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        Oeffne(desktop);
        desktop.Tippe(TasteZ, TasteZ, Tastencodes.Einfg);
        Assert.True(desktop.Ist("titel"), "kein Titelblatt");
        var eigene = Path.Combine(desktop.Datenordner, "bausteine", "Eigene.md");
        Assert.False(File.Exists(eigene));

        desktop.Tippe(Tastencodes.Enter);

        desktop.Warte(() => File.Exists(Marke(desktop)), "das Programm startet nicht", 5000);
        Assert.StartsWith("=== zz\n", File.ReadAllText(eigene), StringComparison.Ordinal);
        Assert.False(desktop.Ist("editor"));
        Assert.False(File.Exists(Zustand(desktop, "bearbeiten.json")));
    }

    [DesktopFact]
    public void Im_kleinsten_Raster_und_vergroessert_erreicht_die_Maus_Spaeter_Hinweiszeile_und_Haekchen()
    {
        using var desktop = Bereit(Attrappe + """, "spalten": 4, "zeilen": 2 """);
        desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        BearbeiteImFeld(desktop);
        desktop.Tippe(TasteX);
        Mit(desktop, Tastencodes.StrgLinks, 13); // größer (Strg+Plus)
        var klein = Mass with { Raster = new Rastermass(4, 2) };

        Klicke(desktop, Platz(klein, Zielart.Spaeter), zoom: 110);
        Assert.False(desktop.Ist("editor"), "„Später“ geht nicht");
        Klicke(desktop, klein.Entwurfsfeld, zoom: 110);
        Assert.True(desktop.Ist("editor"), "die Hinweiszeile geht nicht");
        Klicke(desktop, Platz(klein, Zielart.Extern), zoom: 110);
        Klicke(desktop, Platz(klein, Zielart.Einsetzen, Editorfrage.Oeffnen), zoom: 110);

        desktop.Warte(() => File.Exists(Marke(desktop)), "das Häkchen geht nicht", 5000);
        Assert.Equal("=== alt\nvorherx\n", File.ReadAllText(Sammlung(desktop)));
    }

    [DesktopFact]
    public void Ein_im_Feld_geaenderter_Ablauf_verlangt_wieder_die_Freigabe()
    {
        // Hier wird die Zeile als Text geschrieben; die Liste prüfen eigene Tests.
        using var desktop = new Testdesktop(konfiguration: "\"ablaufAnsicht\": \"text\"");
        var ablauf = Path.Combine(desktop.Datenordner, "bausteine", "a.ablauf");
        Directory.CreateDirectory(Path.GetDirectoryName(ablauf)!);
        File.WriteAllText(ablauf, "text \"alt\"\n");
        var dialog = desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        var freigaben = Zustand(desktop, "freigaben.json");

        // Zeigen, ansehen, freigeben; danach läuft er ohne Vorschau.
        Oeffne(desktop);
        desktop.Tippe(TasteA, Tastencodes.Enter);
        Assert.True(desktop.Ist("vorschau"));
        Thread.Sleep(600);
        desktop.Tippe(Tastencodes.Enter);
        desktop.Warte(() => File.Exists(freigaben) && !desktop.Ist("ablauf"), "nicht freigegeben", 5000);
        Thread.Sleep(700);
        Oeffne(desktop);
        desktop.Tippe(TasteA, F2, TasteE);
        Assert.True(desktop.Ist("editor"));
        desktop.Tippe(Tastencodes.Links, TasteX);
        Speichere(desktop);
        desktop.Warte(() => File.ReadAllText(ablauf) == "text \"altx\"\n", "nicht gespeichert", 3000);

        desktop.Tippe(Tastencodes.Enter);

        Assert.True(desktop.Ist("vorschau"), "der geänderte Ablauf läuft ohne neue Freigabe");
        Assert.False(desktop.Ist("ablauf"));
        desktop.Tippe(Tastencodes.Esc, Tastencodes.Esc, Tastencodes.Enter);
        Assert.Equal("alt", Testdesktop.Inhalt(dialog));
    }
}
