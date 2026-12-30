using System.Diagnostics;
using System.Text.Json;
using EmojiFeld.Anwendung;
using EmojiFeld.Daten;
using EmojiFeld.Dienst;
using EmojiFeld.Kern;
using EmojiFeld.Kern.Bausteine;
using EmojiFeld.Wayland;

namespace EmojiFeld.Tests;

/// <summary>
/// Fälle, die schon einmal schiefgingen: veraltete Treffer, umgezogene Texttasten, Ersatz bei Fehlern,
/// verknüpfte Ordner, Rechte, Kommentare, lange Namen.
/// </summary>
public sealed class BausteinRegressionTests : IDisposable
{
    private const int TasteK = 37;
    private const UnixFileMode NurIch = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;

    private readonly string _ordner = Directory.CreateTempSubdirectory("ef-r-").FullName;
    private readonly List<string> _warnungen = [];

    public void Dispose() => Directory.Delete(_ordner, recursive: true);

    private string Pfad(string relativ) => Path.Combine(_ordner, relativ);

    private string Json => Pfad("Emoji-Feld/bausteine.json");

    private void Schreibe(string relativ, string inhalt)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Pfad(relativ))!);
        File.WriteAllText(Pfad(relativ), inhalt);
    }

    private (Bausteinverzeichnis Verzeichnis, Bausteinablage Ablage) Beide()
    {
        var verzeichnis = new Bausteinverzeichnis(Pfad("Emoji-Feld"), p => p, _warnungen.Add);
        verzeichnis.Lies();
        return (verzeichnis, new Bausteinablage(verzeichnis, _warnungen.Add));
    }

    private static Kuerzel Taste(string text) => Kuerzel.Aus(text)!.Value;

    private JsonElement Gespeichert() => JsonDocument.Parse(File.ReadAllText(Json)).RootElement;

    // Die Steuerung mit den echten Datei-Adaptern; alles andere ist die Attrappe.
    private Feldsteuerung Offen(Attrappe welt)
    {
        var (verzeichnis, ablage) = Beide();
        var einstellungen = new Feldeinstellungen(
            Beispiele.Klein, 5, 3, TimeSpan.FromMilliseconds(400), TimeSpan.FromMilliseconds(40), Tastencodes.Punkt,
            Tippmodus.Suchen)
        {
            Bausteine = true,
        };
        var ausgaenge = new Feldausgaenge(
            welt, welt, welt, welt, welt, welt, welt, welt, welt, welt, verzeichnis, verzeichnis, welt, ablage, welt);
        var feld = new Feldsteuerung(ausgaenge, einstellungen, new Feldmass(40, Beispiele.Klein) { Knoepfe = true }, new Uhr());
        Assert.True(feld.Starte().Ok);
        feld.TextfeldAktiviert();
        Assert.Equal(Umschaltergebnis.Geoeffnet, feld.Umschalten());
        return feld;
    }

    private static void Tippe(Feldsteuerung feld, params int[] codes)
    {
        foreach (var code in codes)
        {
            feld.Taste(1, code, gedrueckt: true);
            feld.Taste(2, code, gedrueckt: false);
        }
    }

    private static void Menuepunkt(Feldsteuerung feld, Attrappe welt, Menuewahl wahl)
    {
        for (var i = 0; welt.Menuebild!.Gewaehlt.Wahl != wahl; i++)
        {
            Assert.True(i < 10, wahl + " fehlt im Menü");
            Tippe(feld, Tastencodes.Runter);
        }
    }

    [Fact]
    public void Das_Zahnrad_auf_einem_Suchtreffer_kennt_was_eben_gespeichert_wurde()
    {
        Schreibe("Emoji-Feld/bausteine/konzept.txt", "Erst Konzept");
        var welt = new Attrappe();
        (welt.Belegung[200], welt.Belegung[201], welt.Belegung[202]) = ("k", "o", "n");
        welt.Beschriftung[TasteK] = "k";
        var feld = Offen(welt);
        Tippe(feld, 200, 201, 202); // „kon“ suchen

        Tippe(feld, Tastencodes.F2);
        Menuepunkt(feld, welt, Menuewahl.Art);
        Tippe(feld, Tastencodes.Links); // eine Zeile
        Tippe(feld, Tastencodes.Esc, Tastencodes.F2);

        Assert.Contains(welt.Menuebild!.Punkte, p => p.Text == "Einfügen als ‹ eine Zeile ›");
        Menuepunkt(feld, welt, Menuewahl.Sofort);
        Tippe(feld, Tastencodes.Enter);
        var angaben = Gespeichert().GetProperty("angaben").GetProperty("datei:konzept.txt");
        Assert.Equal(("eineZeile", true), (angaben.GetProperty("einfuegen").GetString(), angaben.GetProperty("sofort").GetBoolean()));

        Menuepunkt(feld, welt, Menuewahl.TasteLegen);
        Tippe(feld, Tastencodes.Enter, TasteK);

        Assert.Equal("Suche", feld.Stand.Ansicht);
        Assert.Equal(Taste("k"), Assert.IsType<Baustein>(welt.Rasterbild!.Gewaehlt).Taste);
    }

    [Fact]
    public void Eine_Texttaste_zieht_samt_Angaben_um_und_der_naechste_Text_dort_erbt_nichts()
    {
        Schreibe("Emoji-Feld/bausteine.json", """
            { "tasten": { "h": { "text": "H!" } }, "angaben": { "taste:H": { "sofort": true, "danach": "zu" } } }
            """);
        var (verzeichnis, ablage) = Beide();

        Assert.True(ablage.Verlege(Taste("h"), Taste("k")).Ok);

        var bestand = verzeichnis.Lies();
        Assert.Equal((null, "taste:k"), (
            bestand.Tasten.Finde(Taste("h"), Kuerzelmodus.Alle), bestand.Tasten.Finde(Taste("k"), Kuerzelmodus.Alle)));
        Assert.Equal((true, Danach.Zu), (bestand.Finde("taste:k")!.Angaben.Sofort, bestand.Finde("taste:k")!.Angaben.Danach));
        Assert.DoesNotContain("taste:H", File.ReadAllText(Json));

        Assert.True(ablage.Belege(Taste("h"), new Tasteninhalt(null, "neu")).Ok);
        Assert.Equal(Angaben.Keine.Sofort, verzeichnis.Lies().Finde("taste:h")!.Angaben.Sofort);

        Assert.True(ablage.Loese([Taste("k")]).Ok);
        Assert.DoesNotContain("taste:k", File.ReadAllText(Json));
        Assert.True(ablage.Verlege(Taste("y"), Taste("x")).Ok); // nichts da, nichts zu tun
        Assert.Null(verzeichnis.Lies().Tasten.Finde(Taste("x"), Kuerzelmodus.Alle));
    }

    [Fact]
    public void Auf_eine_Taste_legen_verlegt_eine_Texttaste()
    {
        Schreibe("Emoji-Feld/bausteine.json", """{ "tasten": { "h": { "text": "H!" } } }""");
        var welt = new Attrappe();
        welt.Beschriftung[TasteK] = "k";
        welt.Beschriftung[35] = "h";
        var feld = Offen(welt);
        feld.Taste(1, Tastencodes.StrgLinks, gedrueckt: true);
        Tippe(feld, Tastencodes.Tab, Tastencodes.Tab, Tastencodes.Tab); // zu „Bausteine“
        feld.Taste(2, Tastencodes.StrgLinks, gedrueckt: false);

        Tippe(feld, Tastencodes.F2);
        Menuepunkt(feld, welt, Menuewahl.TasteLegen);
        Tippe(feld, Tastencodes.Enter, TasteK);

        var tasten = Gespeichert().GetProperty("tasten");
        Assert.Equal(["k"], tasten.EnumerateObject().Select(p => p.Name));
        Assert.Equal("Strg+k gehört jetzt „H!“.", welt.Meldung);
    }

    [Fact]
    public void Ein_gescheiterter_Befehl_wird_beantwortet_Verbindungsfehler_gehen_weiter()
    {
        var zu = 0;
        var schutz = new Absturzschutz(_warnungen.Add, () => zu++, () => Assert.Fail("kein hartes Ende"));

        Assert.Equal("geoeffnet", schutz.Beantworte(() => "geoeffnet"));
        Assert.Equal(Absturzschutz.Fehlerantwort, schutz.Beantworte(() => throw new FormatException("Inhalt")));
        Assert.Equal(1, zu);
        Assert.DoesNotContain(_warnungen, w => w.Contains("Inhalt", StringComparison.Ordinal));
        Assert.Throws<WaylandFehler>(() => schutz.Beantworte(() => throw new WaylandFehler("weg")));
    }

    [Theory]
    [InlineData(Absturzschutz.Fehlerantwort, true)]
    [InlineData("geoeffnet", false)]
    public async Task Meldet_der_Dienst_einen_Fehler_startet_die_Befehlszeile_die_Ersatzauswahl(string antwort, bool ersatz)
    {
        var laufzeit = Directory.CreateDirectory(Pfad("run")).FullName;
        var marke = Pfad("ersatz-gestartet");
        Schreibe("config/emoji-feld/emoji-feld.json", $$"""{ "ersatzbefehl": ["/usr/bin/touch", "{{marke}}"] }""");
        using var socket = Steuersocket.Oeffne(Path.Combine(laufzeit, "emoji-feld.sock")).Wert!;
        var dienst = Task.Run(() =>
        {
            Assert.True(socket.Lauscher.Poll(TimeSpan.FromSeconds(20), System.Net.Sockets.SelectMode.SelectRead));
            socket.Bediene(_ => antwort);
        });
        var start = new ProcessStartInfo(Testdesktop.Dienstdatei, "umschalten") { RedirectStandardOutput = true, RedirectStandardError = true };
        start.Environment["XDG_RUNTIME_DIR"] = laufzeit;
        start.Environment["XDG_CONFIG_HOME"] = Pfad("config");
        start.Environment["HOME"] = _ordner;
        start.Environment.Remove("WAYLAND_SOCKET");

        using var prozess = Process.Start(start)!;
        await prozess.WaitForExitAsync();
        await dienst;

        Assert.Equal(0, prozess.ExitCode);

        for (var i = 0; i < 100 && ersatz && !File.Exists(marke); i++)
        {
            await Task.Delay(50);
        }

        await Task.Delay(300); // käme doch ein Ersatz, läge die Marke jetzt da
        Assert.Equal(ersatz, File.Exists(marke));
    }

    [Fact]
    public void Verknuepfte_Ordner_werden_nicht_durchsucht_verknuepfte_Dateien_und_Wurzel_schon()
    {
        Schreibe("ausserhalb/fremd.txt", "f");
        Schreibe("Emoji-Feld/bausteine/eigen.txt", "e");
        Directory.CreateSymbolicLink(Pfad("Emoji-Feld/bausteine/verknuepft"), Pfad("ausserhalb"));
        File.CreateSymbolicLink(Pfad("Emoji-Feld/bausteine/datei.txt"), Pfad("ausserhalb/fremd.txt"));
        Directory.CreateDirectory(Pfad("Zweiter"));
        Directory.CreateSymbolicLink(Pfad("Zweiter/bausteine"), Pfad("ausserhalb"));
        var (verzeichnis, _) = Beide();

        var eigene = verzeichnis.Lies().Bausteine.Values.Where(b => b.Herkunft == Herkunft.Datei);
        var zweiter = new Bausteinverzeichnis(Pfad("Zweiter"), p => p, _warnungen.Add).Lies();

        Assert.Equal(["datei:datei.txt", "datei:eigen.txt"], eigene.Select(b => b.Schluessel).Order(StringComparer.Ordinal));
        Assert.NotNull(zweiter.Finde("datei:fremd.txt"));
    }

    [Theory]
    [InlineData(true, "alle", true)]
    [InlineData(true, "aus", true)]
    [InlineData(false, "alle", true)]
    [InlineData(false, "ohnePfeile", true)]
    [InlineData(false, "aus", false)]
    public void Ohne_Ansicht_und_ohne_Kuerzel_braucht_es_weder_Ordner_noch_Fensterliste(
        bool bausteine, string kuerzel, bool braucht)
    {
        Assert.Equal(braucht, new Optionen { Bausteine = bausteine, Kuerzel = kuerzel }.BrauchtBausteine());
    }

    [Fact]
    public void Jede_Ebene_des_Datenordners_ist_nur_fuer_den_Benutzer_auch_neu_angelegt_beim_Speichern()
    {
        Datenordner.LegeAn(Pfad("Emoji-Feld"), _warnungen.Add);
        string[] ebenen = ["Emoji-Feld", "Emoji-Feld/bausteine", "Emoji-Feld/bausteine/Grüße"];
        Assert.All(ebenen, e => Assert.Equal(NurIch, File.GetUnixFileMode(Pfad(e))));
        var (_, ablage) = Beide();
        Directory.Delete(Pfad("Emoji-Feld"), recursive: true);

        Assert.True(ablage.Belege(Taste("k"), new Tasteninhalt(null, "K")).Ok);
        Assert.True(ablage.LegeAn("Neu", null).Ok);

        Assert.All(ebenen[..2], e => Assert.Equal(NurIch, File.GetUnixFileMode(Pfad(e))));
    }

    [Fact]
    public void Auch_die_Vorfassung_behaelt_enger_gesetzte_Rechte()
    {
        const UnixFileMode Eng = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        Schreibe("Emoji-Feld/bausteine.json", """{ "tasten": {} }""");
        File.SetUnixFileMode(Json, Eng);
        var (_, ablage) = Beide();

        Assert.True(ablage.Belege(Taste("k"), new Tasteninhalt(null, "K")).Ok);

        Assert.Equal((Eng, Eng), (File.GetUnixFileMode(Json), File.GetUnixFileMode(Json + ".vorher")));
    }

    [Fact]
    public void Eine_kommentierte_Fassung_wird_einmal_aufgehoben()
    {
        const string Kommentiert = """
            {
              // meine Notiz zur Taste
              "tasten": {}
            }
            """;
        Schreibe("Emoji-Feld/bausteine.json", Kommentiert);
        var (_, ablage) = Beide();

        Assert.True(ablage.Belege(Taste("k"), new Tasteninhalt(null, "K")).Ok);
        Assert.True(ablage.Belege(Taste("j"), new Tasteninhalt(null, "J")).Ok);

        var kopie = Assert.Single(Directory.GetFiles(Pfad("Emoji-Feld"), "bausteine.json.kommentiert-*"));
        Assert.Equal(Kommentiert, File.ReadAllText(kopie));
        Assert.DoesNotContain("Notiz", File.ReadAllText(Json + ".vorher"));
    }

    [Fact]
    public void Doppelte_Schluessel_gelten_beim_Lesen_wie_beim_Speichern_als_beschaedigt()
    {
        Schreibe("Emoji-Feld/bausteine.json", """{ "tasten": { "g": { "text": "a" }, "g": { "text": "b" } } }""");

        var (verzeichnis, _) = Beide();

        Assert.Contains("beschädigt", verzeichnis.Lies().Hinweis);
    }

    [Fact]
    public void Ein_sehr_langer_Name_wird_gekappt_der_Schluessel_und_die_Datei_bleiben()
    {
        var name = new string('n', 4000);
        Schreibe("Emoji-Feld/bausteine/s.md", $"=== {name}\ninhalt\n");
        Schreibe("Emoji-Feld/bausteine.json", $$"""{ "verweise": [ { "id": "v", "name": "{{name}}", "datei": "x" } ] }""");
        var (verzeichnis, ablage) = Beide();

        var baustein = verzeichnis.Lies().Finde("datei:s.md#" + name)!;

        Assert.Equal((101, 101), (baustein.Name.Length, verzeichnis.Lies().Finde("verweis:v")!.Name.Length));
        Assert.Equal("inhalt", verzeichnis.Lies(baustein).Wert);
        Assert.Equal("datei:s.md#neu", ablage.LegeAn("neu", baustein).Wert);
        Assert.EndsWith("=== neu\n", File.ReadAllText(Pfad("Emoji-Feld/bausteine/s.md")));
    }

    [Fact]
    public void Eingesetzt_wird_fuer_das_Ziel_das_die_Vorschau_gezeigt_hat()
    {
        Schreibe("Emoji-Feld/bausteine.json", """{ "tasten": { "k": { "baustein": "datei:a.txt" } } }""");
        Schreibe("Emoji-Feld/bausteine/a.txt", "a\nb");
        var welt = new Attrappe { Aktuell = new Ziel(Zieltyp.Terminal, "org.kde.konsole") };
        welt.Beschriftung[TasteK] = "k";
        var feld = Offen(welt);
        feld.Taste(1, Tastencodes.StrgLinks, gedrueckt: true);
        Tippe(feld, TasteK);
        feld.Taste(2, Tastencodes.StrgLinks, gedrueckt: false);
        Assert.True(welt.Vorschaubild!.KlammertMehrzeilig);

        welt.Aktuell = Ziel.Unbekannt;
        Tippe(feld, Tastencodes.Enter);

        Assert.Equal(["\e[200~a\nb\e[201~"], welt.Eingesetzt);
    }
}
