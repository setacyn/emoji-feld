using System.Diagnostics;
using EmojiFeld.Kern;
using Xunit.Abstractions;

namespace EmojiFeld.Tests;

/// <summary>Ansicht „Bausteine“, Zahnrad, Belegen und Tastenbild mit Tastatur und Maus im echten Dienst.</summary>
[Trait("Ebene", "Integration")]
public sealed class BausteinFlaecheIntegrationTests(ITestOutputHelper ausgabe)
{
    private const int TasteE = 18;
    private const int TasteK = 37;
    private const int F2 = Tastencodes.F2;

    private const string Werkzeuge = """
        "editor": ["/bin/sh", "-c", "echo \"$1\" >> \"$HOME/editor.log\"", "editor"],
        "ordnerBefehl": ["/bin/sh", "-c", "echo \"$1\" >> \"$HOME/ordner.log\"", "ordner"]
        """;

    private static readonly Feldmass Mass = new(44, new Rastermass(10, 6)) { Knoepfe = true };

    [DesktopFact]
    public void Die_Ansicht_Bausteine_wird_mit_Maus_und_Tastatur_erreicht_und_Enter_setzt_ein()
    {
        using var desktop = new Testdesktop(["🚀"]);
        Vorbereiten(desktop, """{ "tasten": { "g": {"baustein":"datei:Grüße/Viele Grüße.txt"} } }""");
        var dialog = desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        Oeffne(desktop);

        KlickeReiter(desktop, 4);
        Assert.Equal("Bausteine", desktop.Stand().GetProperty("ansicht").GetString());
        Schirmfoto(desktop, "EMOJI_FELD_SCHIRMFOTO_BAUSTEINE");
        Strg(desktop, Tastencodes.Tab);
        Assert.Equal("Senke", desktop.Stand().GetProperty("ansicht").GetString());
        desktop.Druecke(Tastencodes.UmschaltLinks, true);
        Strg(desktop, Tastencodes.Tab);
        desktop.Druecke(Tastencodes.UmschaltLinks, false);
        desktop.Tippe(Tastencodes.Enter); // der erste: auf G belegt
        desktop.Tippe(Tastencodes.Esc, Tastencodes.Enter);

        Assert.Equal("Viele Grüße", Testdesktop.Inhalt(dialog));
    }

    [DesktopFact]
    public void Die_Suche_findet_einen_Baustein_am_Stichwort_und_Enter_setzt_ihn_ein()
    {
        using var desktop = new Testdesktop();
        Datei(desktop, "bausteine/a.txt", "gefunden");
        Vorbereiten(desktop, """{ "angaben": { "datei:a.txt": { "stichworte": ["xylophon"] } } }""");
        var dialog = desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        Oeffne(desktop);

        desktop.Tippe(45, 21, 38); // x y l
        desktop.Tippe(Tastencodes.Enter, Tastencodes.Esc, Tastencodes.Enter);

        Assert.Equal("gefunden", Testdesktop.Inhalt(dialog));
    }

    [DesktopFact]
    public void F2_und_die_Taste_belegen_sofort_wirksam_mit_Vorfassung()
    {
        using var desktop = new Testdesktop(["🚀"]);
        var dialog = desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        Oeffne(desktop);

        desktop.Tippe(F2); // Zahnrad von 🚀
        Assert.True(desktop.Ist("menue"));
        Schirmfoto(desktop, "EMOJI_FELD_SCHIRMFOTO_MENUE");
        desktop.Tippe(Tastencodes.Enter);
        Assert.True(desktop.Ist("tastenbild"));
        Schirmfoto(desktop, "EMOJI_FELD_SCHIRMFOTO_BELEGEN");
        Strg(desktop, TasteK);
        Assert.False(desktop.Ist("tastenbild"));
        Strg(desktop, TasteK);
        desktop.Tippe(Tastencodes.Esc, Tastencodes.Enter);

        Assert.Equal("🚀", Testdesktop.Inhalt(dialog));
        Assert.Contains("\"k\"", File.ReadAllText(Path.Combine(desktop.Datenordner, "bausteine.json")));
        Assert.True(File.Exists(Path.Combine(desktop.Datenordner, "bausteine.json.vorher")));
    }

    [DesktopFact]
    public void Strg_halten_zeigt_das_Tastenbild_der_Knopf_haelt_es_und_eine_Kappe_setzt_ein()
    {
        using var desktop = new Testdesktop();
        var dialog = desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        Oeffne(desktop);

        desktop.Druecke(Tastencodes.StrgLinks, true);
        desktop.Warte(() => desktop.Ist("tastenbild"), "kein Tastenbild nach dem Halten", 3000);
        Schirmfoto(desktop, "EMOJI_FELD_SCHIRMFOTO_TASTEN");
        desktop.Druecke(Tastencodes.StrgLinks, false);
        Assert.False(desktop.Ist("tastenbild"));

        Strg(desktop, Tastencodes.Rechts); // schnell: nur einsetzen
        Assert.False(desktop.Ist("tastenbild"));

        KlickeKnopf(desktop, Zielart.Tasten);
        Thread.Sleep(600);
        Assert.True(desktop.Ist("tastenbild"));
        var panel = desktop.Panel();
        var links = Mass.Tastenplaetze(Kern.Bausteine.Tastenbild.Baue(
                Kern.Bausteine.Bausteinbestand.Leer, Kern.Bausteine.Kuerzelmodus.Alle, _ => "a",
                Kern.Bausteine.Tastenbildmodus.Zeigen))
            .First(p => p.Art == Zielart.Kappe && p.Index == Tastencodes.Links).Feld;
        desktop.Klicke(panel.X + links.X + (links.Breite / 2), panel.Y + links.Y + (links.Hoehe / 2));
        Assert.False(desktop.Ist("tastenbild"));
        desktop.Tippe(Tastencodes.Esc, Tastencodes.Enter);

        Assert.Equal("→←", Testdesktop.Inhalt(dialog));
    }

    [DesktopFact]
    public void Die_Knoepfe_wirken_mit_der_Maus_allein()
    {
        using var desktop = new Testdesktop(["🚀"]);
        var dialog = desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        Oeffne(desktop);

        KlickeKnopf(desktop, Zielart.Favorit);
        Assert.Equal("🚀", desktop.Verlauf().GetProperty("favoriten")[0].GetString());
        KlickeKnopf(desktop, Zielart.Zahnrad);
        Assert.True(desktop.Ist("menue"));
        var panel = desktop.Panel();
        var kopf = Mass.Vorschaukopf;
        desktop.Klicke(panel.X + 100, panel.Y + kopf.Y + kopf.Hoehe + 4 + 17); // „Auf eine Taste legen“
        Assert.True(desktop.Ist("tastenbild"));
        panel = desktop.Panel();
        desktop.Klicke(panel.X + Mass.Rand + 440 - 12, panel.Y + Mass.Rand + 15); // ✕ des Tastenbilds
        Assert.False(desktop.Ist("tastenbild"));
        panel = desktop.Panel();
        var suche = Mass.Suchfeld;
        desktop.Klicke(panel.X + suche.X + suche.Breite - 10, panel.Y + suche.Y + (suche.Hoehe / 2)); // ✕
        Assert.False(desktop.Ist("offen"));
        desktop.Tippe(Tastencodes.Enter);

        Assert.Equal(string.Empty, Testdesktop.Inhalt(dialog));
    }

    [DesktopFact]
    public void Text_bearbeiten_oeffnet_den_Editor_im_Feld_und_fuer_Verweise_den_eingestellten()
    {
        using var desktop = new Testdesktop(konfiguration: Werkzeuge);
        var fremd = Path.Combine(desktop.Ordner, "fremd.txt");
        File.WriteAllText(fremd, "fremd");
        Vorbereiten(desktop, $$"""{ "verweise": [ { "id": "v", "name": "vv", "datei": {{Testpfad.AlsJson(fremd)}} } ] }""");
        var dialog = desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        var editorlog = Path.Combine(desktop.Heim, "editor.log");
        var eigene = Path.Combine(desktop.Datenordner, "bausteine", "Eigene.md");
        Oeffne(desktop);

        desktop.Tippe(45, 21); // „xy“ suchen
        desktop.Tippe(Tastencodes.Einfg);
        Assert.True(desktop.Ist("editor"));
        Strg(desktop, Tastencodes.Enter);
        desktop.Warte(() => File.Exists(eigene), "nicht angelegt", 3000);
        Assert.Equal("=== xy\n", File.ReadAllText(eigene));

        desktop.Tippe(F2, TasteE); // der neue ist gewählt: sein Text, hier im Feld
        Assert.True(desktop.Ist("editor"));
        desktop.Tippe(TasteE);
        Strg(desktop, Tastencodes.Enter);
        desktop.Warte(() => File.ReadAllText(eigene) == "=== xy\ne\n", "nicht gespeichert", 3000);
        Assert.Empty(Zeilen(editorlog));

        desktop.Tippe(Tastencodes.Esc);
        Oeffne(desktop);
        desktop.Tippe(47, 47, F2, TasteE); // „vv“: ein Verweis geht an den eingestellten Editor
        desktop.Warte(() => Zeilen(editorlog).Count == 1, "der Editor wurde nicht gerufen", 5000);
        Assert.Equal(fremd, Zeilen(editorlog)[0]);
        Assert.False(desktop.Ist("offen"));
        Assert.Equal("fremd", File.ReadAllText(fremd));
        Oeffne(desktop);
        desktop.Tippe(45);
        desktop.Druecke(Tastencodes.UmschaltLinks, true);
        desktop.Tippe(Tastencodes.Einfg);
        desktop.Druecke(Tastencodes.UmschaltLinks, false);
        var ordnerlog = Path.Combine(desktop.Heim, "ordner.log");
        desktop.Warte(() => Zeilen(ordnerlog).Count == 1, "der Ordner wurde nicht geöffnet", 5000);
        Assert.Equal(desktop.Datenordner, Zeilen(ordnerlog)[0]);
        desktop.Tippe(Tastencodes.Enter);
        Assert.Equal(string.Empty, Testdesktop.Inhalt(dialog));
    }

    [DesktopFact]
    public void Ein_angehefteter_Baustein_uebersteht_den_Neustart()
    {
        using var desktop = new Testdesktop();
        Datei(desktop, "bausteine/a.txt", "angeheftet");
        var dialog = desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        Oeffne(desktop);
        desktop.Tippe(30, Tastencodes.F2); // „a“ suchen, Zahnrad
        desktop.Tippe(Tastencodes.Hoch, Tastencodes.Enter); // der letzte Punkt: „Favorit“
        desktop.Tippe(Tastencodes.Esc, Tastencodes.Esc);
        Assert.Contains("datei:a.txt", desktop.Verlauf().GetProperty("favoriten").ToString());

        var alt = desktop.Stand().GetProperty("pid").GetInt32();
        using (var dienst = Process.GetProcessById(alt))
        {
            dienst.Kill();
        }

        desktop.Warte(() => desktop.Feld("stand") is var s && s.StartsWith('{')
            && desktop.Stand().GetProperty("pid").GetInt32() != alt, "kein Neustart", 15_000);
        dialog.Kill();
        var neu = desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        Oeffne(desktop);
        Assert.Equal("Senke", desktop.Stand().GetProperty("ansicht").GetString());
        desktop.Tippe(Tastencodes.Enter, Tastencodes.Esc, Tastencodes.Enter);

        Assert.Equal("angeheftet", Testdesktop.Inhalt(neu));
        ausgabe.WriteLine("Favorit nach Neustart in „Start“, Enter setzt ihn ein");
    }

    private static List<string> Zeilen(string datei) => File.Exists(datei) ? [.. File.ReadAllLines(datei)] : [];

    private static void Datei(Testdesktop desktop, string relativ, string inhalt)
    {
        var pfad = Path.Combine(desktop.Datenordner, relativ);
        Directory.CreateDirectory(Path.GetDirectoryName(pfad)!);
        File.WriteAllText(pfad, inhalt);
    }

    private static void Vorbereiten(Testdesktop desktop, string json) => Datei(desktop, "bausteine.json", json);

    private static void Oeffne(Testdesktop desktop) => Assert.Equal("geoeffnet", desktop.Feld("umschalten"));

    private static void Strg(Testdesktop desktop, int code)
    {
        desktop.Druecke(Tastencodes.StrgLinks, true);
        desktop.Tippe(code);
        desktop.Druecke(Tastencodes.StrgLinks, false);
    }

    private static void KlickeReiter(Testdesktop desktop, int ansicht)
    {
        var panel = desktop.Panel();
        var breite = Mass.Raster.Spalten * Mass.Zelle / 5;
        desktop.Klicke(panel.X + Mass.Rand + (ansicht * breite) + (breite / 2), panel.Y + Mass.Rand + 15);
    }

    private static void KlickeKnopf(Testdesktop desktop, Zielart art)
    {
        var panel = desktop.Panel();
        var feld = Mass.Fussknoepfe().First(p => p.Art == art).Feld;
        desktop.Klicke(panel.X + feld.X + (feld.Breite / 2), panel.Y + feld.Y + (feld.Hoehe / 2));
    }

    private static void Schirmfoto(Testdesktop desktop, string variable)
    {
        if (Environment.GetEnvironmentVariable(variable) is { Length: > 0 } ziel && File.Exists("/usr/bin/spectacle"))
        {
            desktop.Ausgabe("spectacle", "--background", "--nonotify", "--fullscreen", "--output", ziel);
        }
    }
}
