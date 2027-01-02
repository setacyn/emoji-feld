using System.Diagnostics;
using System.Net.Sockets;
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

    private readonly string _ordner = Directory.CreateTempSubdirectory("ef-r-").FullName;
    private readonly List<string> _warnungen = [];

    public void Dispose()
    {
        Rechte.Beschreibbar(_ordner);
        Directory.Delete(_ordner, recursive: true);
    }

    private string Pfad(string relativ) => Testpfad.In(_ordner, relativ);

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
            welt, welt, welt, welt, welt, welt, welt, welt, welt, welt, verzeichnis, verzeichnis, welt, ablage, welt, welt,
            verzeichnis, welt, welt, welt, welt, welt, welt, welt, welt);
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
        Schreibe("Emoji-Feld/bausteine/merkblatt.txt", "Erst Konzept");
        var welt = new Attrappe();
        (welt.Belegung[200], welt.Belegung[201], welt.Belegung[202]) = ("m", "e", "r");
        welt.Beschriftung[TasteK] = "k";
        var feld = Offen(welt);
        Tippe(feld, 200, 201, 202); // „mer“ suchen

        Tippe(feld, Tastencodes.F2);
        Menuepunkt(feld, welt, Menuewahl.Art);
        Tippe(feld, Tastencodes.Links); // eine Zeile
        Tippe(feld, Tastencodes.Esc, Tastencodes.F2);

        Assert.Contains(welt.Menuebild!.Punkte, p => p.Text == "Einfügen als ‹ eine Zeile ›");
        Menuepunkt(feld, welt, Menuewahl.Sofort);
        Tippe(feld, Tastencodes.Enter);
        var angaben = Gespeichert().GetProperty("angaben").GetProperty("datei:merkblatt.txt");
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
        // Ein Programm, das die Marke anlegt und gleich endet.
        string[] anlegen = OperatingSystem.IsWindows() ? ["cmd.exe", "/c", "copy", "nul"] : ["/usr/bin/touch"];
        var befehl = string.Join(", ", anlegen.Append(marke).Select(Testpfad.AlsJson));
        Schreibe("config/emoji-feld/emoji-feld.json", $$"""{ "ersatzbefehl": [{{befehl}}] }""");
        using var socket = Steuersocket.Oeffne(Path.Combine(laufzeit, "emoji-feld.sock")).Wert!;
        var dienst = Task.Run(() =>
        {
            Assert.True(socket.Lauscher.Poll(TimeSpan.FromSeconds(20), SelectMode.SelectRead));
            socket.Bediene(_ => antwort);
        });
        var start = new ProcessStartInfo(Testdesktop.Dienstdatei, "umschalten") { RedirectStandardOutput = true, RedirectStandardError = true };
        start.Environment["XDG_RUNTIME_DIR"] = laufzeit;
        start.Environment["XDG_CONFIG_HOME"] = Pfad("config");
        start.Environment["HOME"] = _ordner;
        start.Environment.Remove("WAYLAND_SOCKET");

        using var prozess = Process.Start(start)!;
        var meldungen = prozess.StandardError.ReadToEndAsync();
        await prozess.WaitForExitAsync();
        await dienst;

        Assert.True(prozess.ExitCode == 0, $"Rückgabe {prozess.ExitCode}: {await meldungen}");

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
        var optionen = new Optionen { Bausteine = bausteine, Kuerzel = kuerzel };

        Assert.Equal((braucht, braucht), (optionen.BrauchtBausteine(), optionen.ErkenntZiele()));
        optionen.Zielerkennung = false;
        Assert.False(optionen.ErkenntZiele());
    }

    [Fact]
    public void Jede_Ebene_des_Datenordners_ist_nur_fuer_den_Benutzer_auch_neu_angelegt_beim_Speichern()
    {
        Datenordner.LegeAn(Pfad("Emoji-Feld"), _warnungen.Add);
        string[] ebenen = ["Emoji-Feld", "Emoji-Feld/bausteine", "Emoji-Feld/bausteine/Grüße"];
        Assert.All(ebenen, e => Rechte.NurIchOrdner(Pfad(e)));
        var (_, ablage) = Beide();
        Directory.Delete(Pfad("Emoji-Feld"), recursive: true);

        Assert.True(ablage.Belege(Taste("k"), new Tasteninhalt(null, "K")).Ok);
        Assert.True(ablage.LegeAn("Neu", null).Ok);

        Assert.All(ebenen[..2], e => Rechte.NurIchOrdner(Pfad(e)));
    }

    [Fact]
    public void Auch_die_Vorfassung_behaelt_enger_gesetzte_Rechte()
    {
        Schreibe("Emoji-Feld/bausteine.json", """{ "tasten": {} }""");
        Rechte.Enger(Json);
        var (_, ablage) = Beide();

        Assert.True(ablage.Belege(Taste("k"), new Tasteninhalt(null, "K")).Ok);

        Rechte.NurIch(Json);
        Rechte.NurIch(Json + ".vorher");
    }

    [Theory]
    [InlineData("{ kaputt", "kaputt")]
    [InlineData("{ /* meine Notiz */ \"tasten\": {} }", "kommentiert")]
    public void Die_aufgehobene_Kopie_traegt_die_engen_Rechte_der_Datei(string inhalt, string art)
    {
        Schreibe("Emoji-Feld/bausteine.json", inhalt);
        Rechte.Enger(Json);
        var (_, ablage) = Beide();

        ablage.Belege(Taste("k"), new Tasteninhalt(null, "K")); // die kommentierte wird erst beim Schreiben aufgehoben

        Rechte.NurIch(Assert.Single(Directory.GetFiles(Pfad("Emoji-Feld"), $"bausteine.json.{art}-*")));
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
    public void Ein_Favorit_folgt_an_seiner_Stelle_oder_verfaellt()
    {
        var verlauf = Verlauf.Leer.Hefte("a").Hefte("taste:h").Hefte("b");

        Assert.Equal(["a", "taste:k", "b"], verlauf.Umgezogen("taste:h", "taste:k").Favoriten);
        Assert.Equal(["a", "b"], verlauf.Umgezogen("taste:h", null).Favoriten);
        Assert.Equal(["a", "b"], verlauf.Umgezogen("taste:h", "b").Favoriten);
        Assert.Same(verlauf, verlauf.Umgezogen("fehlt", "x"));
        Assert.Same(verlauf, verlauf.Umgezogen("a", "a"));
    }

    // Die angeheftete Texttaste steht in „Start“ vorn: dort öffnet ihr Zahnrad.
    private (Attrappe Welt, Feldsteuerung Feld) MitAngehefteterTexttaste(string taste, string text)
    {
        Schreibe("Emoji-Feld/bausteine.json", $$"""{ "tasten": { "{{taste}}": { "text": "{{text}}" } } }""");
        var welt = new Attrappe();
        welt.Speichere(Verlauf.Leer.Hefte("taste:" + taste));
        (welt.Beschriftung[34], welt.Beschriftung[35], welt.Beschriftung[TasteK]) = ("g", "h", "k");
        var feld = Offen(welt);
        Assert.Equal("taste:" + taste, welt.Rasterbild!.Gewaehlt!.Schluessel);
        return (welt, feld);
    }

    [Fact]
    public void Beim_Umlegen_einer_Texttaste_zieht_ihr_Favorit_mit()
    {
        var (welt, feld) = MitAngehefteterTexttaste("h", "H!");

        Tippe(feld, Tastencodes.F2);
        Menuepunkt(feld, welt, Menuewahl.TasteLegen);
        Tippe(feld, Tastencodes.Enter, TasteK);

        Assert.Equal(["taste:k"], welt.Verlauf.Favoriten);
    }

    [Fact]
    public void Mit_der_geloesten_Texttaste_verfaellt_ihr_Favorit()
    {
        var (welt, feld) = MitAngehefteterTexttaste("h", "H!");

        Tippe(feld, Tastencodes.F2, Tastencodes.Entf);

        Assert.Empty(welt.Verlauf.Favoriten);
    }

    // Ein Zeichen aus „Emojis“ auf die belegte Taste legen: nur bei anderem Inhalt verfällt der Favorit.
    [Theory]
    [InlineData("alt", 0)]
    [InlineData("e0", 1)]
    public void Wird_eine_Texttaste_neu_belegt_erbt_der_neue_Inhalt_keinen_fremden_Favoriten(string text, int bleiben)
    {
        var (welt, feld) = MitAngehefteterTexttaste("g", text);
        feld.Taste(1, Tastencodes.StrgLinks, gedrueckt: true);
        Tippe(feld, Tastencodes.Tab); // „Emojis“
        feld.Taste(2, Tastencodes.StrgLinks, gedrueckt: false);
        Assert.Equal("e0", welt.Rasterbild!.Gewaehlt!.Schluessel);

        Tippe(feld, Tastencodes.F2);
        Menuepunkt(feld, welt, Menuewahl.TasteLegen);
        Tippe(feld, Tastencodes.Enter, 34, Tastencodes.Enter); // Taste g, gegebenenfalls Rückfrage bestätigen

        Assert.Equal("e0", Gespeichert().GetProperty("tasten").GetProperty("g").GetProperty("text").GetString());
        Assert.Equal(bleiben, welt.Verlauf.Favoriten.Count);
    }

    private void ZurAnsichtBausteine(Feldsteuerung feld, Attrappe welt, string schluessel)
    {
        feld.Taste(1, Tastencodes.StrgLinks, gedrueckt: true);

        for (var i = 0; feld.Stand.Ansicht != "Bausteine"; i++)
        {
            Assert.True(i < 10, "Die Ansicht „Bausteine“ fehlt");
            Tippe(feld, Tastencodes.Tab);
        }

        feld.Taste(2, Tastencodes.StrgLinks, gedrueckt: false);

        for (var i = 0; welt.Rasterbild!.Gewaehlt!.Schluessel != schluessel; i++)
        {
            Assert.True(i < 10, schluessel + " steht nicht in der Liste");
            Tippe(feld, Tastencodes.Runter);
        }
    }

    // Der umgezogene Text erbt nicht den Stern dessen, was er verdrängt.
    [Fact]
    public void Der_Favorit_des_Ziels_verfaellt_wenn_eine_Texttaste_darauf_zieht()
    {
        Schreibe("Emoji-Feld/bausteine.json", """{ "tasten": { "g": { "text": "G" }, "h": { "text": "H" } } }""");
        var welt = new Attrappe();
        welt.Speichere(Verlauf.Leer.Hefte("taste:g"));
        (welt.Beschriftung[34], welt.Beschriftung[35]) = ("g", "h");
        var feld = Offen(welt);
        ZurAnsichtBausteine(feld, welt, "taste:h");

        Tippe(feld, Tastencodes.F2);
        Menuepunkt(feld, welt, Menuewahl.TasteLegen);
        Tippe(feld, Tastencodes.Enter, 34, Tastencodes.Enter); // auf g, Rückfrage bestätigen

        Assert.Equal("H", Gespeichert().GetProperty("tasten").GetProperty("g").GetProperty("text").GetString());
        Assert.Empty(welt.Verlauf.Favoriten);
    }

    [Fact]
    public void Eine_Texttaste_auf_sich_selbst_gelegt_behaelt_ihren_Favoriten()
    {
        var (welt, feld) = MitAngehefteterTexttaste("h", "H!");
        var vorher = File.ReadAllText(Json);

        Tippe(feld, Tastencodes.F2);
        Menuepunkt(feld, welt, Menuewahl.TasteLegen);
        Tippe(feld, Tastencodes.Enter, 35);

        Assert.Equal(["taste:h"], welt.Verlauf.Favoriten);
        Assert.Equal(vorher, File.ReadAllText(Json));
    }

    [Fact]
    public void Denselben_Inhalt_noch_einmal_zu_legen_schreibt_nichts_und_laesst_die_Angaben()
    {
        const string Datei = """
            { "tasten": { "g": { "text": "e0" } }, "angaben": { "taste:g": { "danach": "zu" } } }
            """;
        Schreibe("Emoji-Feld/bausteine.json", Datei);
        var welt = new Attrappe();
        welt.Beschriftung[34] = "g";
        var feld = Offen(welt); // „Emojis“, gewählt ist e0

        Tippe(feld, Tastencodes.F2);
        Menuepunkt(feld, welt, Menuewahl.TasteLegen);
        Tippe(feld, Tastencodes.Enter, 34);

        Assert.Equal(Datei, File.ReadAllText(Json));
        Assert.Equal("Strg+g gehört jetzt „Erste 0“.", welt.Meldung);
    }

    [Fact]
    public void Denselben_Baustein_noch_einmal_zu_legen_schreibt_nichts()
    {
        const string Datei = """{ "tasten": { "g": { "baustein": "datei:konzept.txt" } } }""";
        Schreibe("Emoji-Feld/bausteine/konzept.txt", "Erst Konzept");
        Schreibe("Emoji-Feld/bausteine.json", Datei);
        var welt = new Attrappe();
        welt.Beschriftung[34] = "g";
        var feld = Offen(welt);
        ZurAnsichtBausteine(feld, welt, "datei:konzept.txt");

        Tippe(feld, Tastencodes.F2);
        Menuepunkt(feld, welt, Menuewahl.TasteLegen);
        Tippe(feld, Tastencodes.Enter, 34);

        Assert.Equal(Datei, File.ReadAllText(Json));
        Assert.Equal("Strg+g gehört jetzt „konzept“.", welt.Meldung);
    }

    [Fact]
    public void Wurde_die_Taste_bei_offenem_Feld_von_aussen_geaendert_wird_wieder_geschrieben()
    {
        Schreibe("Emoji-Feld/bausteine.json", """{ "tasten": { "g": { "text": "e0" } } }""");
        var welt = new Attrappe();
        welt.Beschriftung[34] = "g";
        var feld = Offen(welt); // „Emojis“, gewählt ist e0
        Schreibe("Emoji-Feld/bausteine.json", """{ "tasten": { "g": { "text": "von außen" } } }""");

        Tippe(feld, Tastencodes.F2);
        Menuepunkt(feld, welt, Menuewahl.TasteLegen);
        Tippe(feld, Tastencodes.Enter, 34);

        Assert.Equal("e0", Gespeichert().GetProperty("tasten").GetProperty("g").GetProperty("text").GetString());
        Assert.Equal("Strg+g gehört jetzt „Erste 0“.", welt.Meldung);
    }

    [Fact]
    public void Eine_Aenderung_am_Ziel_einer_verknuepften_Sammlung_kommt_an()
    {
        Schreibe("ausserhalb/ziel.md", "=== eins\nA\n");
        Directory.CreateDirectory(Pfad("Emoji-Feld/bausteine"));
        File.CreateSymbolicLink(Pfad("Emoji-Feld/bausteine/s.md"), Pfad("ausserhalb/ziel.md"));
        var (verzeichnis, _) = Beide();

        Schreibe("ausserhalb/ziel.md", "=== eins\nA\n=== zwei\nB\n");

        Assert.NotNull(verzeichnis.Lies().Finde("datei:s.md#zwei"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Eine_Verknuepfung_ohne_Ziel_ist_nicht_lesbar_die_Tasten_bleiben_und_nichts_wird_geschrieben(bool imKreis)
    {
        const string Inhalt = """{ "tasten": { "g": { "text": "G" } } }""";
        Schreibe("ablage/b.json", Inhalt);
        Directory.CreateDirectory(Pfad("Emoji-Feld"));
        File.CreateSymbolicLink(Json, Pfad("ablage/b.json"));
        var (verzeichnis, ablage) = Beide();

        File.Delete(Pfad("ablage/b.json"));

        if (imKreis)
        {
            File.CreateSymbolicLink(Pfad("ablage/b.json"), Json);
        }

        var bestand = verzeichnis.Lies();
        verzeichnis.Lies();
        Assert.Contains("nicht lesbar", bestand.Hinweis);
        Assert.NotNull(bestand.Tasten.Finde(Taste("g"), Kuerzelmodus.Alle));
        Assert.Single(_warnungen, w => w.Contains("Verknüpfung", StringComparison.Ordinal));
        Assert.Contains("nicht lesbar", ablage.Belege(Taste("k"), new Tasteninhalt(null, "K")).Fehler);
        Assert.Equal(imKreis, new FileInfo(Pfad("ablage/b.json")).LinkTarget is not null);
        Assert.NotNull(new FileInfo(Json).LinkTarget);

        File.Delete(Pfad("ablage/b.json"));
        Schreibe("ablage/b.json", Inhalt);
        Assert.Null(verzeichnis.Lies().Hinweis);
    }

    [Fact]
    public void Auch_eine_nur_lesbare_Datei_laesst_sich_mehrmals_speichern()
    {
        Schreibe("Emoji-Feld/bausteine.json", """{ "tasten": {} }""");
        Schreibe("Emoji-Feld/bausteine.json.neu", "Rest eines Abbruchs");
        Rechte.NurLesen(Pfad("Emoji-Feld/bausteine.json.neu"));
        Rechte.NurLesen(Json);
        var (_, ablage) = Beide();

        var erstes = ablage.Belege(Taste("k"), new Tasteninhalt(null, "K"));
        Assert.True(erstes.Ok, $"{erstes.Fehler} {string.Join(' ', _warnungen)}");
        var zweites = ablage.Belege(Taste("j"), new Tasteninhalt(null, "J"));
        Assert.True(zweites.Ok, $"{zweites.Fehler} {string.Join(' ', _warnungen)}");

        Rechte.PruefeNurLesen(Json);
        Rechte.PruefeNurLesen(Json + ".vorher");
        Assert.Contains("\"j\"", File.ReadAllText(Json));
    }

    // Die echte Schleife; die Gegenstelle des Compositors schweigt.
    [Fact]
    public async Task Scheitert_ein_Befehl_in_der_Dienstschleife_kommt_eine_Antwort_und_sie_laeuft_weiter()
    {
        using var lauscher = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        lauscher.Bind(new UnixDomainSocketEndPoint(Pfad("w")));
        lauscher.Listen(1);
        using var verbindung = Verbindung.Zu(Pfad("w"));
        using var compositor = lauscher.Accept();
        var welt = new Attrappe();
        var einstellungen = new Feldeinstellungen(
            Beispiele.Klein, 5, 3, TimeSpan.FromMilliseconds(400), TimeSpan.FromMilliseconds(40), Tastencodes.Punkt,
            Tippmodus.Suchen);
        var feld = new Feldsteuerung(welt.Ausgaenge(), einstellungen, new Feldmass(40, Beispiele.Klein), new Uhr());
        Assert.True(feld.Starte().Ok);
        feld.TextfeldAktiviert();
        using var steuerung = Steuersocket.Oeffne(Pfad("s")).Wert!;
        using var zwischenablage = new Zwischenablage(verbindung);
        var schleife = new Dienstschleife(verbindung, new Feldflaeche(verbindung), zwischenablage, feld, steuerung);
        var fertig = false;
        var wachhund = new Wachhund(TimeSpan.FromMilliseconds(500), () => Volatile.Read(ref fertig), () => { });
        welt.Lesefehler = new FormatException();
        var lauf = Task.Run(() => schleife.Laufe(wachhund, new Absturzschutz(_warnungen.Add, feld.Abbrechen, () => { })));

        Assert.Equal(Absturzschutz.Fehlerantwort, Steuersocket.Sende(Pfad("s"), "umschalten").Wert);
        welt.Lesefehler = null;
        Assert.Equal("geoeffnet", Steuersocket.Sende(Pfad("s"), "umschalten").Wert);
        Assert.Equal("ende", Steuersocket.Sende(Pfad("s"), "ende").Wert);
        await lauf.WaitAsync(TimeSpan.FromSeconds(10));
        Volatile.Write(ref fertig, true); // der Wächter-Faden darf enden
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
