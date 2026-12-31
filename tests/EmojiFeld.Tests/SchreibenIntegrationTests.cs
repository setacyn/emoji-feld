using System.Diagnostics;
using System.Text.Json;
using EmojiFeld.Kern;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Tests;

/// <summary>Titel schreiben im echten Dienst: beim Anlegen im Editor, Umbenennen, Akzent-Tasten, Entwurf.</summary>
[Trait("Ebene", "Integration")]
public sealed class SchreibenIntegrationTests
{
    private const int TasteQ = 16;
    private const int TasteE = 18;
    private const int TasteT = 20;
    private const int TasteY = 21;
    private const int TasteU = 22;
    private const int TasteA = 30;
    private const int TasteL = 38;
    private const int TasteX = 45;
    private const int TasteC = 46;
    private const int TasteV = 47;
    private const int TasteB = 48;
    private const int TasteN = 49;
    private const int Akut = 13;
    private const int Zirkumflex = 41;
    private const int F5 = 63;

    private static readonly Feldmass Mass = new(44, new Rastermass(10, 6)) { Knoepfe = true };

    private static string Eigene(Testdesktop desktop) => Path.Combine(desktop.Datenordner, "bausteine", "Eigene.md");

    private static void Oeffne(Testdesktop desktop) => Assert.Equal("geoeffnet", desktop.Feld("umschalten"));

    private static void Mit(Testdesktop desktop, int zusatz, params int[] codes)
    {
        desktop.Druecke(zusatz, true);
        desktop.Tippe(codes);
        desktop.Druecke(zusatz, false);
    }

    // Was der Dienst als Eingabemethode an KWin geschickt hat.
    private static List<string> Anfragen(Testdesktop desktop, string name) => desktop.Protokoll.Split('\n')
        .Where(z => z.Contains("zwp_input_method_context_v1", StringComparison.Ordinal)
            && z.Contains($".{name}(", StringComparison.Ordinal))
        .ToList();

    private static void Speichere(Testdesktop desktop) => Mit(desktop, Tastencodes.StrgLinks, Tastencodes.Enter);

    private static void Klicke(Testdesktop desktop, Zielart art)
    {
        var panel = desktop.Panel();
        var blatt = new Editorblatt(new Entwurf(Titelziel.NeuerBaustein, null, "") { Inhalt = new(Herkunft.Datei, "") });
        var feld = Mass.Editorplaetze(blatt).Single(p => p.Art == art).Feld;
        desktop.Klicke(panel.X + feld.X + (feld.Breite / 2), panel.Y + feld.Y + (feld.Hoehe / 2));
    }

    [DesktopFact]
    public void Neu_oeffnet_den_Editor_und_schreibt_erst_beim_Speichern()
    {
        using var desktop = new Testdesktop();
        var dialog = desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        Oeffne(desktop);

        desktop.Tippe(TasteX, TasteY, Tastencodes.Einfg);
        Assert.True(desktop.Ist("editor"));
        Assert.False(File.Exists(Eigene(desktop)));
        desktop.Tippe(Tastencodes.Esc);
        Assert.False(desktop.Ist("editor"));
        Assert.True(desktop.Ist("offen"));
        Assert.False(File.Exists(Eigene(desktop)));

        desktop.Tippe(Tastencodes.Einfg, TasteA, TasteB);
        desktop.Tippe(Tastencodes.Enter); // weiter in den Text
        Assert.False(File.Exists(Eigene(desktop)));
        Speichere(desktop);

        desktop.Warte(() => File.Exists(Eigene(desktop)), "nicht angelegt", 3000);
        Assert.False(desktop.Ist("editor"));
        Assert.Equal("=== ab\n", File.ReadAllText(Eigene(desktop)));
        desktop.Tippe(Tastencodes.Esc, Tastencodes.Enter);
        Assert.Equal(string.Empty, Testdesktop.Inhalt(dialog));
    }

    [DesktopFact]
    public void Im_Titelblatt_getippt_kommt_nichts_im_Programm_an_und_keine_Zusatztaste_haengt()
    {
        using var desktop = new Testdesktop(waylandProtokoll: true);
        var datei = Path.Combine(desktop.Datenordner, "bausteine", "s.md");
        Directory.CreateDirectory(Path.GetDirectoryName(datei)!);
        File.WriteAllText(datei, "=== alt\nInhalt\n");
        var dialog = desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        Oeffne(desktop);
        desktop.Tippe(TasteA, TasteL, TasteT, Tastencodes.F2, TasteU); // suchen, Zahnrad, „U“
        Assert.True(desktop.Ist("titel"));
        var tasten = Anfragen(desktop, "key").Count;
        var zusatz = Anfragen(desktop, "modifiers").Count;

        desktop.Tippe(TasteA, 2, Tastencodes.Leertaste, Tastencodes.Tab, F5, Tastencodes.Links, Tastencodes.Hoch,
            Tastencodes.Ruecktaste, Tastencodes.Entf);
        Mit(desktop, Tastencodes.StrgLinks, TasteA, TasteC, TasteV, TasteX);
        Mit(desktop, Tastencodes.AltLinks, TasteX, Tastencodes.Tab + 1);
        Mit(desktop, Tastencodes.UmschaltLinks, TasteE);

        Assert.True(desktop.Ist("titel"));
        Assert.Equal(tasten, Anfragen(desktop, "key").Count);
        Assert.Empty(Anfragen(desktop, "commit_string"));
        // Stand der Zusatztasten: Seriennummer, gedrückt, eingerastet, gesperrt, Belegung. Alt (8) und Meta (64) fehlen.
        var staende = Anfragen(desktop, "modifiers").Skip(zusatz)
            .Select(z => z[(z.IndexOf(".modifiers(", StringComparison.Ordinal) + ".modifiers(".Length)..].TrimEnd(')', ' ')
                .Split(',', StringSplitOptions.TrimEntries))
            .ToList();
        Assert.NotEmpty(staende);
        Assert.All(staende, s => Assert.Equal(0u, uint.Parse(s[1], System.Globalization.CultureInfo.InvariantCulture) & (8 | 64)));

        // Umschalt wird im Blatt gedrückt und nach dem Schließen losgelassen.
        desktop.Druecke(Tastencodes.UmschaltLinks, true);
        desktop.Tippe(Tastencodes.Esc);
        desktop.Druecke(Tastencodes.UmschaltLinks, false);
        Assert.False(desktop.Ist("titel"));
        desktop.Tippe(Tastencodes.Esc, Tastencodes.Esc, TasteQ, Tastencodes.Enter); // Zahnrad zu, Feld zu

        Assert.Equal("q", Testdesktop.Inhalt(dialog));
        Assert.Equal("=== alt\nInhalt\n", File.ReadAllText(datei));
        // Gegenprobe: bei geschlossenem Feld durchgereichte Tasten stehen im Protokoll, der Vergleich oben greift also.
        Assert.True(Anfragen(desktop, "key").Count > tasten);
    }

    [DesktopFact]
    public void Auf_deutscher_Belegung_entstehen_Akzente_Dach_und_Backtick_im_Titel()
    {
        using var desktop = new Testdesktop(belegung: "de", sprache: "de_DE.UTF-8");
        var dialog = desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        Oeffne(desktop);
        desktop.Tippe(TasteX, TasteY, Tastencodes.Einfg); // trifft keinen Baustein
        Assert.True(desktop.Ist("editor"));

        desktop.Tippe(Akut, TasteE);
        Mit(desktop, Tastencodes.UmschaltLinks, Akut);
        desktop.Tippe(TasteE, Zirkumflex, TasteE, Zirkumflex, Tastencodes.Leertaste);
        Mit(desktop, Tastencodes.UmschaltLinks, Akut);
        desktop.Tippe(Tastencodes.Leertaste, Akut, Akut);
        Mit(desktop, Tastencodes.AltGr, TasteQ);
        desktop.Tippe(Akut, Tastencodes.Ruecktaste);
        Speichere(desktop);

        desktop.Warte(() => File.Exists(Eigene(desktop)), "nicht angelegt", 3000);
        Assert.Equal("=== éèê^`´@\n", File.ReadAllText(Eigene(desktop)));
        desktop.Tippe(Tastencodes.Esc, Tastencodes.Enter);
        Assert.Equal(string.Empty, Testdesktop.Inhalt(dialog));
    }

    [DesktopFact]
    public void Ein_getippter_Titel_ueberlebt_Fensterwechsel_Kennwortfeld_und_Schliessen()
    {
        using var desktop = new Testdesktop();
        var dialog = desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        Oeffne(desktop);
        desktop.Tippe(TasteX, TasteY, Tastencodes.Einfg, TasteA, TasteB);

        Fensterwechsel(desktop, "--inputbox");
        Oeffne(desktop);
        Assert.True(desktop.Ist("editor"));

        Fensterwechsel(desktop, "--password", amKennwortfeld: () => Assert.Equal("passwortfeld", desktop.Feld("umschalten")));
        Oeffne(desktop);
        Assert.True(desktop.Ist("editor"));

        Klicke(desktop, Zielart.Schliessen); // ✕
        desktop.Warte(() => !desktop.Ist("offen"), "✕ schließt nicht", 3000);
        Oeffne(desktop);
        Assert.True(desktop.Ist("editor"));
        Assert.Equal("geschlossen", desktop.Feld("umschalten")); // Win+.
        Oeffne(desktop);
        Assert.True(desktop.Ist("editor"));

        var (endwert, _, meldung) = desktop.Befehl("einsetzen", "Viele Grüße");
        Assert.Equal(1, endwert);
        Assert.Contains("Editor", meldung, StringComparison.Ordinal);

        // Klick links ins Titelfeld: der Cursor steht am Anfang.
        var panel = desktop.Panel();
        desktop.Klicke(panel.X + Mass.Titelfeld.X + 3, panel.Y + Mass.Titelfeld.Y + 10);
        desktop.Tippe(TasteY);
        Assert.False(File.Exists(Eigene(desktop)));
        Klicke(desktop, Zielart.Einsetzen); // „Speichern“

        desktop.Warte(() => File.Exists(Eigene(desktop)), "nicht angelegt", 3000);
        Assert.Equal("=== yab\n", File.ReadAllText(Eigene(desktop)));
        desktop.Tippe(Tastencodes.Esc, Tastencodes.Enter);
        Assert.Equal(string.Empty, Testdesktop.Inhalt(dialog));
    }

    [DesktopFact]
    public void Umbenennen_im_Zahnrad_aendert_die_Marke_und_Taste_und_Name_folgen()
    {
        using var desktop = new Testdesktop();
        var datei = Path.Combine(desktop.Datenordner, "bausteine", "s.md");
        var json = Path.Combine(desktop.Datenordner, "bausteine.json");
        Directory.CreateDirectory(Path.GetDirectoryName(datei)!);
        File.WriteAllText(datei, "=== alt\nInhalt\n");
        File.WriteAllText(json, """{ "tasten": { "g": { "baustein": "datei:s.md#alt" } } }""");
        var dialog = desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        Oeffne(desktop);

        desktop.Tippe(TasteA, TasteL, TasteT, Tastencodes.F2, TasteU); // suchen, Zahnrad, „U“
        Assert.True(desktop.Ist("titel"));
        desktop.Tippe(TasteN, TasteE, TasteU);
        Assert.Equal("=== alt\nInhalt\n", File.ReadAllText(datei));
        desktop.Tippe(Tastencodes.Enter);

        Assert.True(desktop.Ist("menue"));
        Assert.Equal("=== neu\nInhalt\n", File.ReadAllText(datei));
        using (var baum = JsonDocument.Parse(File.ReadAllText(json)))
        {
            Assert.Equal("datei:s.md#neu",
                baum.RootElement.GetProperty("tasten").GetProperty("g").GetProperty("baustein").GetString());
        }

        desktop.Tippe(Tastencodes.Esc, Tastencodes.Esc);
        Assert.Equal((0, "eingesetzt"), desktop.Befehl("einsetzen", "neu") is var (ende, ausgabe, _) ? (ende, ausgabe) : default);
        desktop.Tippe(Tastencodes.Enter);
        Assert.Equal("Inhalt", Testdesktop.Inhalt(dialog));
    }

    // Ein zweites Fenster nimmt den Cursor; das Feld geht zu. Nach seinem Ende hat das erste ihn wieder.
    private static void Fensterwechsel(Testdesktop desktop, string art, Action? amKennwortfeld = null)
    {
        using var zweites = Process.GetProcessById(desktop.Starte("kdialog", "wayland", art, "Zwei").Id);
        desktop.Warte(() => !desktop.Ist("offen") && desktop.Ist("textfeld") && desktop.Ist("passwort") == (art == "--password"),
            "das zweite Fenster hat den Cursor nicht", 8000);
        Thread.Sleep(700);
        amKennwortfeld?.Invoke();
        desktop.Tippe(Tastencodes.Esc);
        Assert.True(zweites.WaitForExit(8000), "das zweite Fenster endet nicht");
        desktop.Warte(() => desktop.Ist("textfeld") && !desktop.Ist("passwort"), "das erste Fenster hat den Cursor nicht", 8000);
        Thread.Sleep(700);
    }
}
