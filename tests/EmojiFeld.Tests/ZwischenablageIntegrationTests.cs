using System.Diagnostics;
using System.Text;
using EmojiFeld.Anwendung;
using EmojiFeld.Kern;
using EmojiFeld.Wayland;

namespace EmojiFeld.Tests;

/// <summary>Strg+V im echten Dienst, mit der Zwischenablage des Test-Desktops.</summary>
[Trait("Ebene", "Integration")]
public sealed class ZwischenablageIntegrationTests
{
    private const int TasteE = 18;
    private const int TasteT = 20;
    private const int TasteA = 30;
    private const int TasteL = 38;
    private const int TasteX = 45;
    private const int TasteC = 46;
    private const int TasteV = 47;
    private const string Anfang = "=== alt\nvorher\n";

    private static string Sammlung(Testdesktop desktop) => Path.Combine(desktop.Datenordner, "bausteine", "s.md");

    private static Dictionary<string, byte[]?> Text(string text) =>
        new() { ["text/plain;charset=utf-8"] = Encoding.UTF8.GetBytes(text) };

    private static void Lege(Testdesktop desktop)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Sammlung(desktop))!);
        File.WriteAllText(Sammlung(desktop), Anfang);
    }

    // Den Baustein „alt“ suchen, Zahnrad, „E“.
    private static void Bearbeite(Testdesktop desktop)
    {
        Assert.Equal("geoeffnet", desktop.Feld("umschalten"));
        desktop.Tippe(TasteA, TasteL, TasteT, Tastencodes.F2, TasteE);
        Assert.True(desktop.Ist("editor"), "der Editor ist nicht offen");
    }

    private static void Mit(Testdesktop desktop, int zusatz, params int[] codes)
    {
        desktop.Druecke(zusatz, true);
        desktop.Tippe(codes);
        desktop.Druecke(zusatz, false);
    }

    private static void StrgV(Testdesktop desktop) => Mit(desktop, Tastencodes.StrgLinks, TasteV);

    private static void SpeichereUndErwarte(Testdesktop desktop, string inhalt)
    {
        Mit(desktop, Tastencodes.StrgLinks, Tastencodes.Enter);
        var erwartet = Encoding.UTF8.GetBytes(inhalt);
        desktop.Warte(() => File.ReadAllBytes(Sammlung(desktop)).SequenceEqual(erwartet),
            "nicht bytegleich: " + Convert.ToHexString(File.ReadAllBytes(Sammlung(desktop))), 3000);
    }

    // So oft ging diese Anfrage der Datenkontrolle (oder der Eingabemethode) an KWin.
    private static int Anfragen(Testdesktop desktop, string schnittstelle, string name) => desktop.Protokoll.Split('\n')
        .Count(z => z.Contains(schnittstelle, StringComparison.Ordinal)
            && z.Contains($".{name}(", StringComparison.Ordinal));

    private static int Geraete(Testdesktop desktop) =>
        Anfragen(desktop, "ext_data_control_manager_v1", "get_data_device");

    [DesktopFact]
    public void Strg_V_fuegt_den_Text_bytegleich_ein_und_nichts_geht_ans_Programm()
    {
        // Mit den Rechteprüfungen des echten Desktops: ohne eigenen Desktop-Eintrag für die Datenkontrolle.
        using var desktop = new Testdesktop(waylandProtokoll: true, rechtepruefung: true);
        Lege(desktop);
        var dialog = desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        using var quelle = new Ablagequelle(
            desktop.Verbinde(), Text("eins\r\n\tzwei äöü ß 👨‍👩‍👧 🏳️‍🌈\r\n\r\ndrei"));
        Bearbeite(desktop);
        var (geraete, quellen, auswahlen, abbauten) = (
            Geraete(desktop), Anfragen(desktop, "ext_data_control_manager_v1", "create_data_source"),
            Anfragen(desktop, "ext_data_control_device_v1", "set_selection"),
            Anfragen(desktop, "ext_data_control_device_v1", "destroy"));

        desktop.Druecke(Tastencodes.StrgLinks, true);
        var tasten = Anfragen(desktop, "zwp_input_method_context_v1", "key");
        desktop.Tippe(TasteV);
        desktop.Druecke(Tastencodes.StrgLinks, false);
        SpeichereUndErwarte(desktop, "=== alt\nvorhereins\n\tzwei äöü ß 👨‍👩‍👧 🏳️‍🌈\n\ndrei\n");

        Assert.Equal(geraete + 1, Geraete(desktop));
        Assert.Equal(abbauten + 1, Anfragen(desktop, "ext_data_control_device_v1", "destroy"));
        Assert.Equal(quellen, Anfragen(desktop, "ext_data_control_manager_v1", "create_data_source"));
        Assert.Equal(auswahlen, Anfragen(desktop, "ext_data_control_device_v1", "set_selection"));
        Assert.Equal(tasten, Anfragen(desktop, "zwp_input_method_context_v1", "key"));
        Assert.Equal(0, Anfragen(desktop, "zwp_input_method_context_v1", "commit_string"));
        desktop.Tippe(Tastencodes.Esc, Tastencodes.Enter);
        Assert.Equal(string.Empty, Testdesktop.Inhalt(dialog));
    }

    [DesktopFact]
    public void Ohne_Strg_V_gibt_es_kein_Datengeraet_und_eine_leere_Zwischenablage_fuegt_nichts_ein()
    {
        using var desktop = new Testdesktop(waylandProtokoll: true);
        Lege(desktop);
        desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        Bearbeite(desktop);
        desktop.Tippe(TasteX);
        Assert.Equal(0, Geraete(desktop));

        StrgV(desktop);
        desktop.Tippe(TasteX);
        SpeichereUndErwarte(desktop, "=== alt\nvorherxx\n");

        Assert.Equal(1, Geraete(desktop));
    }

    [DesktopFact]
    public void Was_ein_anderes_Programm_kopiert_hat_laesst_sich_einfuegen()
    {
        using var desktop = new Testdesktop();
        Lege(desktop);
        desktop.MitTextfeld("kdialog", "--inputbox", "Probe", "aus Qt: ä 🎯");
        Mit(desktop, Tastencodes.StrgLinks, TasteA, TasteC);
        Bearbeite(desktop);

        StrgV(desktop);

        SpeichereUndErwarte(desktop, "=== alt\nvorheraus Qt: ä 🎯\n");
    }

    [DesktopTheory]
    [InlineData("zu gross")]
    [InlineData("Steuerzeichen")]
    [InlineData("kein UTF-8")]
    [InlineData("kein Text")]
    public void Was_die_Grenzen_verletzt_wird_nicht_eingefuegt(string fall)
    {
        var arten = fall switch
        {
            "zu gross" => Text(new string('a', 70_000)),
            "Steuerzeichen" => Text("rot\u001b[31m"),
            "kein UTF-8" => new() { ["text/plain"] = [0x61, 0xC3, 0x28] },
            _ => new Dictionary<string, byte[]?> { ["image/png"] = [1, 2, 3] },
        };
        using var desktop = new Testdesktop(waylandProtokoll: true);
        Lege(desktop);
        desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        using var quelle = new Ablagequelle(desktop.Verbinde(), arten);
        Bearbeite(desktop);
        var geraete = Geraete(desktop);

        StrgV(desktop);
        desktop.Tippe(TasteX);

        SpeichereUndErwarte(desktop, "=== alt\nvorherx\n");
        Assert.Equal(geraete + 1, Geraete(desktop));
    }

    [DesktopFact]
    public void Eine_haengende_Quelle_haelt_den_Dienst_nicht_auf()
    {
        using var desktop = new Testdesktop(waylandProtokoll: true);
        Lege(desktop);
        desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        using var quelle = new Ablagequelle(
            desktop.Verbinde(), new Dictionary<string, byte[]?> { ["UTF8_STRING"] = null });
        Bearbeite(desktop);
        var geraete = Geraete(desktop);

        StrgV(desktop);
        var uhr = Stopwatch.StartNew();
        Assert.Contains("\"editor\":true", desktop.StandAmSocket(), StringComparison.Ordinal);
        Assert.True(uhr.ElapsedMilliseconds < 500, $"„stand“ brauchte {uhr.ElapsedMilliseconds} ms");
        desktop.Tippe(TasteX);
        Thread.Sleep(1500); // über die Zeitgrenze
        StrgV(desktop);
        Thread.Sleep(1500);

        SpeichereUndErwarte(desktop, "=== alt\nvorherx\n");
        Assert.Equal(geraete + 2, Geraete(desktop));
    }

    // Der Adapter allein: was er zur Markierung als Kennwort liest, sieht man am Feld nur als Warnung.
    [DesktopTheory]
    [InlineData("secret", true)]
    [InlineData("public", false)]
    [InlineData(null, false)]
    public void Ein_Kennwort_erkennt_der_Adapter_an_der_Markierung_der_Quelle(string? markierung, bool kennwort)
    {
        using var desktop = new Testdesktop();
        var arten = Text("wort");

        if (markierung is not null)
        {
            arten["x-kde-passwordManagerHint"] = Encoding.UTF8.GetBytes(markierung);
        }

        using var quelle = new Ablagequelle(desktop.Verbinde(), arten);
        using var verbindung = desktop.Verbinde();
        using var ablage = new Zwischenablage(verbindung);
        Ablagelesung? gelesen = null;

        ablage.Lies(lesung => gelesen = lesung);
        desktop.Warte(() =>
        {
            if (verbindung.Socket.Poll(5000, System.Net.Sockets.SelectMode.SelectRead))
            {
                verbindung.Lies();
            }

            ablage.Takt();
            return gelesen is not null;
        }, "nichts gelesen", 3000);

        var text = Assert.IsType<Ablagelesung.Gelesen>(gelesen);
        Assert.Equal(("wort", kennwort), (Encoding.UTF8.GetString(text.Bytes), text.Kennwort));
        Assert.Null(ablage.Wartezeit);
    }

    [DesktopFact]
    public void Ein_Text_der_nach_dem_Schliessen_kommt_wird_verworfen()
    {
        using var desktop = new Testdesktop();
        Lege(desktop);
        var dialog = desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        using var quelle = new Ablagequelle(desktop.Verbinde(), Text("SPAET"), TimeSpan.FromMilliseconds(800));
        Bearbeite(desktop);

        StrgV(desktop);
        desktop.Tippe(Tastencodes.Esc, TasteE); // Editor zu (unverändert), aus dem Zahnrad gleich wieder auf
        Thread.Sleep(1200);
        desktop.Tippe(TasteX);

        SpeichereUndErwarte(desktop, "=== alt\nvorherx\n");
        desktop.Tippe(Tastencodes.Esc, Tastencodes.Enter);
        Assert.Equal(string.Empty, Testdesktop.Inhalt(dialog));
    }
}
