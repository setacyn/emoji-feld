using System.Text;
using System.Text.Json;
using EmojiFeld.Anwendung;
using EmojiFeld.Daten;
using EmojiFeld.Kern;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Tests;

/// <summary>
/// Editor und Zahnrad arbeiten an denselben Dateien; dazu der Weg von der Datei bis zum eingesetzten Text mit
/// den echten Datei-Adaptern hinter der Steuerung.
/// </summary>
public sealed class BausteinGleichzeitigTests : IDisposable
{
    private const int TasteG = 34;
    private const string KlammerAuf = "\u001b[200~";
    private const string KlammerZu = "\u001b[201~";

    private readonly string _ordner = Directory.CreateTempSubdirectory("ef-g-").FullName;
    private readonly List<string> _warnungen = [];
    private readonly Attrappe _welt = new();
    private readonly Bausteinverzeichnis _verzeichnis;
    private readonly Bausteinablage _ablage;

    public BausteinGleichzeitigTests()
    {
        _verzeichnis = new(_ordner, p => p, _warnungen.Add);
        _ablage = new(_verzeichnis, _warnungen.Add);
    }

    public void Dispose() => Directory.Delete(_ordner, recursive: true);

    private string Pfad(string relativ) => Path.Combine(_ordner, relativ);

    private string Json => Pfad("bausteine.json");

    private void Schreibe(string relativ, string inhalt)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Pfad(relativ))!);
        File.WriteAllText(Pfad(relativ), inhalt);
    }

    // So speichern Editoren, die erst daneben schreiben und dann umbenennen.
    private void SchreibeErsetzend(string relativ, string inhalt)
    {
        Schreibe(relativ + ".tmp", inhalt);
        File.Move(Pfad(relativ + ".tmp"), Pfad(relativ), overwrite: true);
    }

    private static Kuerzel Taste(string text) => Kuerzel.Aus(text)!.Value;

    private JsonElement Gelesen() => JsonDocument.Parse(File.ReadAllText(Json)).RootElement;

    private string? Auf(string taste) => _verzeichnis.Lies().Tasten.Finde(Taste(taste), Kuerzelmodus.Alle);

    private string Text(string schluessel) => _verzeichnis.Lies(_verzeichnis.Lies().Finde(schluessel)!).Wert!;

    // ---- bausteine.json: Editor und Zahnrad ----

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Was_der_Editor_zuletzt_gespeichert_hat_bleibt_beim_Speichern_aus_dem_Zahnrad(bool ersetzend)
    {
        Schreibe("bausteine.json", """{ "tasten": { "g": { "text": "alt" } } }""");
        _verzeichnis.Lies();
        const string VomEditor = """{ "tasten": { "g": { "text": "neu" }, "h": { "text": "H" } }, "meins": 1 }""";
        Action<string, string> speichere = ersetzend ? SchreibeErsetzend : Schreibe;
        speichere("bausteine.json", VomEditor);

        Assert.True(_ablage.Belege(Taste("k"), new Tasteninhalt(null, "K")).Ok);

        Assert.Equal(1, Gelesen().GetProperty("meins").GetInt32());
        Assert.Equal(["neu", "H", "K"], new[] { "g", "h", "k" }.Select(t => Text(Auf(t)!)));
        Assert.Equal(VomEditor, File.ReadAllText(Json + ".vorher"));
        Assert.False(File.Exists(Json + ".neu"));
    }

    // Jeder Anfang der Datei, wie ihn ein gerade schreibender Editor hinterlässt, auch die leere Datei.
    [Fact]
    public void Eine_halb_geschriebene_Datei_wird_vom_Zahnrad_nicht_angefasst()
    {
        const string Ganz = """{ "fassung": 1, "tasten": { "g": { "text": "→ }" } }, "verweise": [] }""";

        var angefasst = Enumerable.Range(0, Ganz.Length).Where(laenge => !BleibtLiegen(Ganz[..laenge])).ToList();

        Assert.Empty(angefasst);
    }

    private bool BleibtLiegen(string anfang)
    {
        Schreibe("bausteine.json", anfang);
        var gespeichert = _ablage.Belege(Taste("k"), new Tasteninhalt(null, "K"));
        return !gespeichert.Ok && File.ReadAllText(Json) == anfang && !File.Exists(Json + ".neu");
    }

    [Fact]
    public void Ein_liegengebliebener_Zwischenstand_stoert_das_naechste_Speichern_nicht()
    {
        Schreibe("bausteine.json", BausteinDateiAnfang());
        Schreibe("bausteine.json.neu", new string('x', 4096));

        Assert.True(_ablage.Belege(Taste("g"), new Tasteninhalt(null, "G")).Ok);

        Assert.Equal("G", Text(Auf("g")!));
        Assert.False(File.Exists(Json + ".neu"));
    }

    private static string BausteinDateiAnfang() => """{ "fassung": 1, "tasten": {} }""";

    // ---- Sammlungen: Editor und „＋ Neu“ ----

    [Theory]
    [InlineData("=== A\nx")]
    [InlineData("=== A\nx\n")]
    [InlineData("=== A\nx\n\n")]
    [InlineData("=== A\nx\n\n\n")]
    [InlineData("=== A")]
    [InlineData("=== A\n")]
    [InlineData("=== A\n\\=== B\n  \n")]
    [InlineData("Notiz\n\n=== A\r\n  x\r\n\r\n")]
    [InlineData("\uFEFF=== A\nx\n")]
    public void Neu_anhaengen_aendert_keinen_vorhandenen_Text_egal_wie_die_Datei_endet(string inhalt)
    {
        Schreibe("bausteine/s.md", inhalt);
        var vorher = Sammlung.Lies(Textpruefung.Normalisiert(inhalt));
        var nahe = _verzeichnis.Lies().Finde("datei:s.md#A");

        Assert.True(_ablage.LegeAn("Neu", nahe).Ok);

        var nachher = Sammlung.Lies(Textpruefung.Normalisiert(File.ReadAllText(Pfad("bausteine/s.md"))));
        Assert.Equal([.. vorher, new Sammlungsteil("Neu", string.Empty)], nachher);
        var bisher = Encoding.UTF8.GetBytes(inhalt);
        Assert.Equal(bisher, File.ReadAllBytes(Pfad("bausteine/s.md.vorher")));
        Assert.Equal(bisher, File.ReadAllBytes(Pfad("bausteine/s.md")).Take(bisher.Length));
    }

    [Fact]
    public void Neu_haengt_an_den_Stand_an_den_der_Editor_inzwischen_gespeichert_hat()
    {
        Schreibe("bausteine/s.md", "=== A\nalt\n");
        var nahe = _verzeichnis.Lies().Finde("datei:s.md#A");
        SchreibeErsetzend("bausteine/s.md", "=== A\nneu\n\n=== Neu\nvom Editor\n");

        var angelegt = _ablage.LegeAn("Neu", nahe);

        Assert.Equal("datei:s.md#Neu 2", angelegt.Wert);
        Assert.Equal(["neu", "vom Editor"], new[] { "datei:s.md#A", "datei:s.md#Neu" }.Select(Text));
    }

    // Die Ablage liest streng: eine Datei in anderer Kodierung wird nicht „repariert“ überschrieben.
    [Fact]
    public void Eine_nicht_lesbare_Sammlung_bleibt_Byte_fuer_Byte_und_Neu_geht_in_die_eigene()
    {
        byte[] latin1 = [.. "=== A\n"u8, 0xE4, 0x0A];
        Schreibe("bausteine/s.md", "=== A\nx\n");
        var nahe = _verzeichnis.Lies().Finde("datei:s.md#A");
        File.WriteAllBytes(Pfad("bausteine/s.md"), latin1);

        var angelegt = _ablage.LegeAn("Neu", nahe);

        Assert.Equal("datei:Eigene.md#Neu", angelegt.Wert);
        Assert.Equal(latin1, File.ReadAllBytes(Pfad("bausteine/s.md")));
    }

    // ---- von der Datei bis zum eingesetzten Text ----

    private Feldsteuerung Offen()
    {
        _welt.Beschriftung[TasteG] = "g";
        var einstellungen = new Feldeinstellungen(
            Beispiele.Klein, 5, 3, TimeSpan.FromMilliseconds(400), TimeSpan.FromMilliseconds(40), Tastencodes.Punkt,
            Tippmodus.Suchen)
        {
            Bausteine = true,
        };
        var ausgaenge = _welt.Ausgaenge() with { Bausteine = _verzeichnis, Inhalt = _verzeichnis, Ablage = _ablage };
        var feld = new Feldsteuerung(ausgaenge, einstellungen, new Feldmass(40, Beispiele.Klein), new Uhr());
        Assert.True(feld.Starte().Ok);
        feld.TextfeldAktiviert();
        Assert.Equal(Umschaltergebnis.Geoeffnet, feld.Umschalten());
        return feld;
    }

    private static void Strg(Feldsteuerung feld, int code)
    {
        feld.Taste(1, Tastencodes.StrgLinks, gedrueckt: true);
        feld.Taste(1, code, gedrueckt: true);
        feld.Taste(2, code, gedrueckt: false);
        feld.Taste(2, Tastencodes.StrgLinks, gedrueckt: false);
    }

    // Vier Herkünfte desselben Textes auf Strg+G.
    private void Lege(string herkunft, string text)
    {
        var (schluessel, taste) = herkunft switch
        {
            "Datei" => ("datei:d.txt", """{ "baustein": "datei:d.txt" }"""),
            "Sammlung" => ("datei:s.md#A", """{ "baustein": "datei:s.md#A" }"""),
            "Verweis" => ("verweis:v", """{ "baustein": "verweis:v" }"""),
            _ => ("taste:g", $$"""{ "text": {{JsonSerializer.Serialize(text)}} }"""),
        };
        Schreibe("bausteine/d.txt", herkunft == "Datei" ? text : "x");
        Schreibe("bausteine/s.md", "=== A\n" + (herkunft == "Sammlung" ? text : "x") + "\n");
        Schreibe("v.txt", herkunft == "Verweis" ? text : "x");
        Schreibe("bausteine.json", $$"""
            { "tasten": { "g": {{taste}} },
              "verweise": [ { "id": "v", "datei": "v.txt" } ],
              "angaben": { "{{schluessel}}": { "sofort": true } } }
            """);
    }

    [Theory]
    [InlineData("Datei")]
    [InlineData("Sammlung")]
    [InlineData("Verweis")]
    [InlineData("Taste")]
    public void Im_Terminal_kommt_ein_mehrzeiliger_Text_jeder_Herkunft_geschlossen_geklammert_an(string herkunft)
    {
        const string Text = "cd /tmp\nrm -rf beispiel [201~";
        Lege(herkunft, Text);
        _welt.Aktuell = new Ziel(Zieltyp.Terminal, "org.kde.konsole");

        Strg(Offen(), TasteG);

        Assert.Equal([KlammerAuf + Text + KlammerZu], _welt.Eingesetzt);
        Assert.DoesNotContain(_welt.Weitergereicht, t => t.Code == TasteG);
    }

    [Theory]
    [InlineData("Datei")]
    [InlineData("Sammlung")]
    [InlineData("Verweis")]
    [InlineData("Taste")]
    public void Ein_Text_mit_Ausbruch_aus_der_Klammer_kommt_aus_keiner_Quelle_an(string herkunft)
    {
        Lege(herkunft, "harmlos\u001b[201~\nrm -rf beispiel\n");
        _welt.Aktuell = new Ziel(Zieltyp.Terminal, "org.kde.konsole");
        var feld = Offen();

        Strg(feld, TasteG);

        Assert.Empty(_welt.Eingesetzt);
        Assert.Equal("Der Text enthält Steuerzeichen.", _welt.Meldung);
        Assert.DoesNotContain(_warnungen, w => w.Contains("rm -rf", StringComparison.Ordinal));
    }

    [Fact]
    public void Ein_bei_offenem_Feld_entfernter_Block_wird_gemeldet_statt_alt_eingesetzt()
    {
        Lege("Sammlung", "alt");
        var feld = Offen();
        Schreibe("bausteine/s.md", "=== B\nanderes\n");

        Strg(feld, TasteG);

        Assert.Empty(_welt.Eingesetzt);
        Assert.Equal("Diesen Baustein gibt es in der Datei nicht mehr.", _welt.Meldung);
    }

    // Der Editor hat Murks gespeichert: die Tasten gelten weiter wie zuvor, das Zahnrad schreibt nicht.
    [Fact]
    public void Nach_einem_Schreibfehler_im_Editor_gelten_die_Tasten_weiter_und_das_Zahnrad_schreibt_nicht()
    {
        Lege("Taste", "gut");
        var feld = Offen();
        feld.Umschalten();
        const string Murks = """{ "tasten": { "g": { "text": "kaputt" }, """;
        Schreibe("bausteine.json", Murks);
        feld.Umschalten();
        Assert.StartsWith("bausteine.json ist beschädigt", _welt.Meldung);

        Strg(feld, TasteG);

        Assert.Equal(["gut"], _welt.Eingesetzt);
        Assert.False(_ablage.Loese([Taste("g")]).Ok);
        Assert.Equal(Murks, File.ReadAllText(Json, Encoding.UTF8));
    }
}
