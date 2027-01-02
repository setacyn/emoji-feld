using System.Text;
using System.Text.Json;
using EmojiFeld.Anwendung;
using EmojiFeld.Daten;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Tests;

/// <summary>Texte im echten Datenordner öffnen und speichern: bytegleich, mit Konfliktprüfung, nie ein Verweis.</summary>
public sealed class EditorDatenTests : IDisposable
{
    private const string Alles = "    Einrückung\n\t(Klammern) {[<>]}\nÄ ö ü ß \u00a0fest 👨‍👩‍👧 é `x` @\n=== keine Marke\n\\=== auch\n";

    private readonly string _wurzel = Directory.CreateTempSubdirectory("ef-e-").FullName;
    private readonly string _ordner;
    private readonly List<string> _warnungen = [];

    public EditorDatenTests() => _ordner = Directory.CreateDirectory(Path.Combine(_wurzel, "daten")).FullName;

    public void Dispose() => Directory.Delete(_wurzel, recursive: true);

    private sealed record Welt(
        Bausteinverzeichnis Verzeichnis, Bausteinablage Ablage, Eintragstexte Texte, Eintragsschreiber Namen)
    {
        public Baustein Eintrag(string schluessel) => Assert.IsType<Baustein>(Verzeichnis.Lies().Finde(schluessel));

        public Oeffnung.Gelesen Oeffne(string schluessel) => Assert.IsType<Oeffnung.Gelesen>(Texte.Oeffne(Eintrag(schluessel)));

        public Speicherung Speichere(Baustein eintrag, string text, string stand, string? name = null) =>
            Texte.Speichere(eintrag, name, text, stand);

        // Öffnen und mit anderem Text speichern.
        public Speicherung Ersetze(string schluessel, string text, string? name = null)
        {
            var offen = Oeffne(schluessel);
            return Speichere(Eintrag(schluessel), text, offen.Stand, name);
        }

        public string Text(string schluessel) => Verzeichnis.Lies(Eintrag(schluessel)).Wert ?? "(leer)";
    }

    private Welt Baue()
    {
        var verzeichnis = new Bausteinverzeichnis(_ordner, p => p, _warnungen.Add, mitAblaeufen: true);
        verzeichnis.Lies();
        var ablage = new Bausteinablage(verzeichnis, _warnungen.Add);
        var namen = new Eintragsschreiber(ablage, verzeichnis, _warnungen.Add);
        return new(verzeichnis, ablage, new Eintragstexte(ablage, verzeichnis, namen, _warnungen.Add), namen);
    }

    private string Pfad(string relativ) => Testpfad.In(_ordner, relativ);

    private void Schreibe(string relativ, string inhalt) => Schreibe(relativ, Encoding.UTF8.GetBytes(inhalt));

    private void Schreibe(string relativ, byte[] inhalt)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Pfad(relativ))!);
        File.WriteAllBytes(Pfad(relativ), inhalt);
    }

    private byte[] Lies(string relativ) => File.ReadAllBytes(Pfad(relativ));

    private static byte[] Utf8(string text) => Encoding.UTF8.GetBytes(text);

    private Dictionary<string, string> Stand() => new DirectoryInfo(_wurzel)
        .EnumerateFiles("*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = 0 })
        .ToDictionary(e => Path.GetRelativePath(_wurzel, e.FullName), e => Convert.ToHexString(File.ReadAllBytes(e.FullName)));

    // ---- Bytegleich ----

    public static TheoryData<bool, string, bool> Schreibweisen()
    {
        var faelle = new TheoryData<bool, string, bool>();

        foreach (var kennung in new[] { false, true })
        {
            foreach (var umbruch in new[] { "\n", "\r\n" })
            {
                foreach (var endumbruch in new[] { false, true })
                {
                    faelle.Add(kennung, umbruch, endumbruch);
                }
            }
        }

        return faelle;
    }

    [Theory]
    [MemberData(nameof(Schreibweisen))]
    public void Beim_ersten_mittleren_und_letzten_Eintrag_aendert_sich_nur_der_Koerper(
        bool kennung, string umbruch, bool endumbruch)
    {
        string Datei(string eins, string zwei, string drei) =>
            (kennung ? "\uFEFF" : "") + string.Join(umbruch, "Notiz ü", "=== a", eins, "", "=== b", zwei, "", "=== c", drei)
            + (endumbruch ? umbruch : "");
        var neu = "neu\n\teingerückt\n=== wörtlich";
        var geschrieben = neu.Replace("=== w", "\\=== w").Replace("\n", umbruch);

        foreach (var (name, erwartet) in new[]
                 {
                     ("a", Datei(geschrieben, "zwei", "drei")), ("b", Datei("eins", geschrieben, "drei")),
                     ("c", Datei("eins", "zwei", geschrieben)),
                 })
        {
            Schreibe("bausteine/s.md", Datei("eins", "zwei", "drei"));
            var welt = Baue();

            var ergebnis = welt.Ersetze($"datei:s.md#{name}", neu);

            Assert.Equal(new Speicherung.Gespeichert($"datei:s.md#{name}"), ergebnis);
            Assert.Equal(Utf8(erwartet), Lies("bausteine/s.md"));
            Assert.Equal(Utf8(Datei("eins", "zwei", "drei")), Lies("bausteine/s.md.vorher"));
            Assert.Equal(neu, welt.Text($"datei:s.md#{name}"));
        }
    }

    [Theory]
    [InlineData("=== x\nalt\n", "datei:s.md#x")]
    [InlineData("alt", "datei:s.md")]
    public void Was_im_Editor_steht_wird_genau_so_gelesen(string datei, string schluessel)
    {
        Schreibe("bausteine/s.md", datei);
        var welt = Baue();
        var text = schluessel.Contains('#') ? Alles : Alles.Replace("=== ", "== ");

        Assert.IsType<Speicherung.Gespeichert>(welt.Ersetze(schluessel, text));

        Assert.Equal(text, welt.Oeffne(schluessel).Text);
    }

    [Fact]
    public void Folgt_eine_Marke_ohne_Trennzeile_bekommt_ein_Text_mit_Leerzeile_eine()
    {
        Schreibe("bausteine/s.md", "=== a\nalt\n=== b\nx\n");
        var welt = Baue();

        Assert.IsType<Speicherung.Gespeichert>(welt.Ersetze("datei:s.md#a", "neu\n"));

        Assert.Equal("=== a\nneu\n\n\n=== b\nx\n"u8.ToArray(), Lies("bausteine/s.md"));
        Assert.Equal("neu\n", welt.Text("datei:s.md#a"));
    }

    [Fact]
    public void In_einer_Datei_ohne_Marke_wird_eine_Markenzeile_abgelehnt()
    {
        Schreibe("bausteine/s.md", "alt\n");
        var welt = Baue();
        var vorher = Stand();

        var ergebnis = welt.Ersetze("datei:s.md", "a\n=== neu\nb");

        Assert.Contains("=== ", Assert.IsType<Speicherung.Gescheitert>(ergebnis).Grund, StringComparison.Ordinal);
        Assert.Equal(vorher, Stand());
    }

    [Fact]
    public void Ein_Text_einer_Datei_ohne_Marke_behaelt_Kennung_Umbruch_und_Endumbruch()
    {
        Schreibe("bausteine/Ordner/s.txt", [0xEF, 0xBB, 0xBF, .. "alt\r\nzwei\r\n"u8]);
        var welt = Baue();

        Assert.IsType<Speicherung.Gespeichert>(welt.Ersetze("datei:Ordner/s.txt", "neu\n=== "));

        Assert.Equal([0xEF, 0xBB, 0xBF, .. "neu\r\n=== \r\n"u8], Lies("bausteine/Ordner/s.txt"));
    }

    // ---- Titel und Text zusammen ----

    [Fact]
    public void Ein_neuer_Titel_und_neuer_Text_aendern_Marke_Koerper_und_bausteine_json()
    {
        Schreibe("bausteine/s.md", "=== Alt\nx\n\n=== Rest\ny\n");
        Schreibe("bausteine.json", """{ "tasten": { "g": { "baustein": "datei:s.md#Alt" } } }""");
        var welt = Baue();

        var ergebnis = welt.Ersetze("datei:s.md#Alt", "neuer Text", "  Neu ß ");

        Assert.Equal(new Speicherung.Gespeichert("datei:s.md#Neu ß"), ergebnis);
        Assert.Equal(Utf8("=== Neu ß\nneuer Text\n\n=== Rest\ny\n"), Lies("bausteine/s.md"));
        Assert.Contains("datei:s.md#Neu ß", File.ReadAllText(Pfad("bausteine.json")), StringComparison.Ordinal);
    }

    [Fact]
    public void Ohne_Marke_heisst_die_Datei_um_und_bekommt_den_neuen_Text()
    {
        Schreibe("bausteine/alt.md", "x\n");
        var welt = Baue();

        var ergebnis = welt.Ersetze("datei:alt.md", "y", "neu");

        Assert.Equal(new Speicherung.Gespeichert("datei:neu.md"), ergebnis);
        Assert.False(File.Exists(Pfad("bausteine/alt.md")));
        Assert.Equal("y\n"u8.ToArray(), Lies("bausteine/neu.md"));
        Assert.Equal("x\n"u8.ToArray(), Lies("bausteine/alt.md.vorher"));
    }

    [Theory]
    [InlineData("=== a\r\neins\nzwei\r\n\n=== b\nx\n", "datei:s.md#a", "=== neu\r\neins\nzwei\r\n\n=== b\nx\n", "s.md")]
    [InlineData("=== a\n=== \nzwei\n", "datei:s.md#a", "=== neu\n=== \nzwei\n", "s.md")]
    [InlineData("eins\r\nzwei\ndrei\r\n", "datei:s.md", "eins\r\nzwei\ndrei\r\n", "neu.md")]
    public void Nur_ein_neuer_Titel_laesst_den_Koerper_bytegleich(
        string vorher, string schluessel, string nachher, string datei)
    {
        Schreibe("bausteine/s.md", vorher);
        var welt = Baue();
        var offen = welt.Oeffne(schluessel);

        var ergebnis = welt.Speichere(welt.Eintrag(schluessel), offen.Text, offen.Stand, "neu");

        Assert.IsType<Speicherung.Gespeichert>(ergebnis);
        Assert.Equal(Utf8(nachher), Lies("bausteine/" + datei));
    }

    [Fact]
    public void Laesst_sich_die_geschriebene_Datei_nicht_umbenennen_steht_wieder_der_alte_Inhalt_da()
    {
        Schreibe("bausteine/alt.md", "x\n");
        Schreibe("bausteine.json", $$"""{ "verweise": [ { "id": "v", "datei": {{Testpfad.AlsJson(Pfad("fremd.txt"))}} } ] }""");
        Schreibe("fremd.txt", "f\n");
        var aufrufe = 0;
        var hindernisBeimAufruf = int.MaxValue;
        // Der Weg eines Verweises wird zuletzt nach der Prüfung des Zielnamens aufgelöst: da entsteht das Ziel.
        string Aufloesen(string pfad)
        {
            if (++aufrufe == hindernisBeimAufruf)
            {
                Directory.CreateDirectory(Pfad("bausteine/neu.md"));
            }

            return pfad;
        }

        var verzeichnis = new Bausteinverzeichnis(_ordner, Aufloesen, _warnungen.Add);
        verzeichnis.Lies();
        var ablage = new Bausteinablage(verzeichnis, _warnungen.Add);
        var namen = new Eintragsschreiber(ablage, verzeichnis, _warnungen.Add);
        var texte = new Eintragstexte(ablage, verzeichnis, namen, _warnungen.Add);
        var eintrag = Assert.IsType<Baustein>(verzeichnis.Lies().Finde("datei:alt.md"));
        var offen = Assert.IsType<Oeffnung.Gelesen>(texte.Oeffne(eintrag));
        hindernisBeimAufruf = aufrufe + 3;

        var ergebnis = texte.Speichere(eintrag, "neu", "y", offen.Stand);

        Assert.Equal(new Speicherung.Gescheitert("Die Datei lässt sich nicht ändern."), ergebnis);
        Assert.Equal("x\n"u8.ToArray(), Lies("bausteine/alt.md"));
        Assert.Equal("y\n"u8.ToArray(), Lies("bausteine/alt.md.vorher")); // geschrieben war schon
    }

    [Theory]
    [InlineData("datei:s.md#a", "b")] // der Name steht schon in der Sammlung
    [InlineData("datei:s.md#a", " ")]
    [InlineData("datei:alt.md", "a/b")]
    [InlineData("datei:alt.md", ".versteckt")]
    [InlineData("datei:alt.md", "da")] // die Datei gibt es
    [InlineData("datei:verlinkt.md", "frei")] // ein Verweis zeigt darauf
    public void Ist_der_neue_Titel_nicht_moeglich_wird_gar_nichts_geschrieben(string schluessel, string name)
    {
        Schreibe("bausteine/s.md", "=== a\nx\n\n=== b\ny\n");
        Schreibe("bausteine/alt.md", "x");
        Schreibe("bausteine/da.md", "y");
        Schreibe("bausteine/verlinkt.md", "z");
        Schreibe("bausteine.json", """{ "verweise": [ { "id": "v", "datei": "bausteine/verlinkt.md" } ] }""");
        var welt = Baue();
        var vorher = Stand();

        var ergebnis = welt.Ersetze(schluessel, "anderer Text", name);

        Assert.IsType<Speicherung.Gescheitert>(ergebnis);
        Assert.Equal(vorher, Stand());
    }

    [Fact]
    public void Ist_bausteine_json_kaputt_wird_kein_Titel_geschrieben_der_Text_aber_schon()
    {
        Schreibe("bausteine/s.md", "=== a\nx\n");
        Schreibe("bausteine.json", "{ kaputt");
        var welt = Baue();
        var vorher = Lies("bausteine/s.md");

        Assert.IsType<Speicherung.Gescheitert>(welt.Ersetze("datei:s.md#a", "y", "neu"));
        Assert.Equal(vorher, Lies("bausteine/s.md"));

        Assert.IsType<Speicherung.Gespeichert>(welt.Ersetze("datei:s.md#a", "y"));
        Assert.Equal("y", welt.Text("datei:s.md#a"));
    }

    [Fact]
    public void Laesst_sich_die_Datei_nicht_schreiben_bleibt_sie_und_der_Grund_wird_genannt()
    {
        Schreibe("bausteine/s.md", "=== a\nx\n");
        var welt = Baue();
        var offen = welt.Oeffne("datei:s.md#a");
        var eintrag = welt.Eintrag("datei:s.md#a");
        Directory.CreateDirectory(Pfad("bausteine/s.md.neu")); // dorthin schriebe der sichere Weg zuerst

        var ergebnis = welt.Speichere(eintrag, "y", offen.Stand);

        Assert.IsType<Speicherung.Gescheitert>(ergebnis);
        Assert.Equal("=== a\nx\n"u8.ToArray(), Lies("bausteine/s.md"));
        Assert.NotEmpty(_warnungen);
    }

    // ---- Gegenlesen: was nicht wörtlich zurückkäme, wird nicht geschrieben ----

    // Solches tippt niemand, es könnte aber mit einem eingefügten Text kommen.
    [Theory]
    [InlineData("datei:s.md#a", "a\r\nb")] // läse sich ohne „\r“
    [InlineData("datei:ganz.md", "\uFEFFx")] // die Kennung läse sich nicht mit
    [InlineData("taste:g", "a\r\nb")]
    public void Ein_Text_der_sich_anders_laese_wird_nicht_gespeichert(string schluessel, string text)
    {
        Schreibe("bausteine/s.md", "=== a\nx\n");
        Schreibe("bausteine/ganz.md", "x\n");
        Schreibe("bausteine.json", """{ "tasten": { "g": { "text": "x" } } }""");
        var welt = Baue();
        var vorher = Stand();

        var ergebnis = welt.Ersetze(schluessel, text);

        Assert.IsType<Speicherung.Gescheitert>(ergebnis);
        Assert.Equal(vorher, Stand());
    }

    [Fact]
    public void Ein_neuer_Eintrag_dessen_Text_sich_anders_laese_entsteht_nicht()
    {
        Schreibe("bausteine/Eigene.md", "=== alt\nx\n");
        var welt = Baue();
        var vorher = Stand();

        var neu = welt.Ablage.LegeAn("neu", null, "a\r\nb");

        Assert.False(neu.Ok);
        Assert.Equal(vorher, Stand());
    }

    // ---- Konflikt ----

    [Theory]
    [InlineData("=== a\nx\n\n=== b\naußen\n")] // ein anderer Eintrag
    [InlineData("=== a\naußen\n")]
    [InlineData("=== umbenannt\nx\n")]
    [InlineData("")]
    [InlineData(null)] // gelöscht
    public void Ist_die_Datei_inzwischen_eine_andere_wird_nichts_geschrieben(string? draussen)
    {
        Schreibe("bausteine/s.md", "=== a\nx\n");
        var welt = Baue();
        var offen = welt.Oeffne("datei:s.md#a");
        var eintrag = welt.Eintrag("datei:s.md#a");

        if (draussen is null)
        {
            File.Delete(Pfad("bausteine/s.md"));
        }
        else
        {
            Schreibe("bausteine/s.md", draussen);
        }

        var vorher = Stand();
        var ergebnis = welt.Speichere(eintrag, "meins", offen.Stand);

        Assert.IsType<Speicherung.Konflikt>(ergebnis);
        Assert.Equal(vorher, Stand());
    }

    // ---- Abläufe und neue Einträge ----

    [Fact]
    public void Ein_geaenderter_Ablauf_hat_einen_anderen_Abdruck_und_braucht_die_Freigabe_neu()
    {
        Schreibe("bausteine/a.ablauf", "=== x\ntext \"alt\"\n");
        var welt = Baue();
        var eintrag = welt.Eintrag("ablauf:a.ablauf#x");
        var freigaben = new FreigabenDatei(Path.Combine(_wurzel, "freigaben.json"), _warnungen.Add);
        var abdruck = welt.Verzeichnis.LiesAblauf(eintrag).Wert!.Abdruck;
        freigaben.Erteile(eintrag.Schluessel, abdruck, "kate");

        Assert.IsType<Speicherung.Gespeichert>(welt.Ersetze(eintrag.Schluessel, "text \"neu\""));

        var jetzt = welt.Verzeichnis.LiesAblauf(welt.Eintrag(eintrag.Schluessel)).Wert!.Abdruck;
        Assert.NotEqual(abdruck, jetzt);
        Assert.False(freigaben.Gilt(eintrag.Schluessel, jetzt, "kate"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("x")]
    [InlineData(Alles)]
    [InlineData("endet leer\n")]
    public void Ein_neuer_Eintrag_haengt_mit_genau_seinem_Text_an(string text)
    {
        Schreibe("bausteine/Eigene.md", "=== alt\r\nx\r\n");
        var welt = Baue();

        var neu = welt.Ablage.LegeAn("alt", null, text);

        Assert.Equal("datei:Eigene.md#alt 2", neu.Wert);
        var teile = Sammlung.Lies(Textpruefung.Normalisiert(File.ReadAllText(Pfad("bausteine/Eigene.md"))));
        Assert.Equal([new("alt", "x"), new("alt 2", text)], teile);
        Assert.StartsWith("=== alt\r\nx\r\n\r\n=== alt 2", File.ReadAllText(Pfad("bausteine/Eigene.md")), StringComparison.Ordinal);
    }

    [Fact]
    public void Ein_neuer_Ablauf_bekommt_den_Text_des_Editors_ohne_Angabe_die_Vorlage()
    {
        var welt = Baue();

        var eigen = welt.Ablage.LegeAnAblauf("meiner", null, "text \"ja\"");
        var vorgabe = welt.Ablage.LegeAnAblauf("vorgabe", null);

        var teile = Sammlung.Lies(File.ReadAllText(Pfad("bausteine/Abläufe.ablauf")));
        Assert.Equal("text \"ja\"", teile[0].Text);
        Assert.Equal(welt.Ablage.Ablaufvorlage, teile[1].Text);
        Assert.EndsWith("text \"Hallo\"", welt.Ablage.Ablaufvorlage, StringComparison.Ordinal);
        Assert.True(eigen.Ok && vorgabe.Ok);
    }

    // ---- Vorlagen ----

    [Fact]
    public void Eine_Vorlage_oeffnen_legt_nichts_an_erst_das_Speichern_kopiert_samt_Taste()
    {
        Schreibe("bausteine.json", """{ "tasten": { "d": { "baustein": "vorlage:datum" } } }""");
        var welt = Baue();
        var vorher = Stand();

        var offen = welt.Oeffne("vorlage:datum");

        Assert.Equal(("Datum", "{datum}"), (offen.Name, offen.Text));
        Assert.Equal(vorher, Stand());

        var ergebnis = welt.Speichere(welt.Eintrag("vorlage:datum"), "am {datum}", offen.Stand);

        Assert.Equal(new Speicherung.Gespeichert("datei:Eigene.md#Datum"), ergebnis);
        Assert.Equal("am {datum}", welt.Text("datei:Eigene.md#Datum"));
        Assert.True(welt.Eintrag("datei:Eigene.md#Datum").MitPlatzhaltern);
        Assert.Contains("datei:Eigene.md#Datum", File.ReadAllText(Pfad("bausteine.json")), StringComparison.Ordinal);
    }

    [Fact]
    public void Passt_der_Stand_einer_Vorlage_nicht_entsteht_keine_Kopie()
    {
        var welt = Baue();

        var ergebnis = welt.Speichere(welt.Eintrag("vorlage:datum"), "x", "ein anderer Stand");

        Assert.IsType<Speicherung.Konflikt>(ergebnis);
        Assert.False(File.Exists(Pfad("bausteine/Eigene.md")));
    }

    // ---- Texttasten: nur die Zeichenkette in bausteine.json ----

    private const string Json = """
        // meine Tasten
        {
          "fassung": 1,
          "Tasten": {
            "g": { "Text": "alt ← \"mit\" \\ Zeichen" }, /* daneben */
            "h": { "text": "bleibt" },
          },
          "eigenes": [1, {"g": {"text": "nicht gemeint"}}],
          "angaben": { "taste:g": { "sofort": true } }
        }

        """;

    [Theory]
    [MemberData(nameof(Schreibweisen))]
    public void Bei_einer_Texttaste_aendert_sich_nur_ihre_Zeichenkette_Byte_fuer_Byte(
        bool kennung, string umbruch, bool endumbruch)
    {
        var vorher = Json.Replace("\n", umbruch);
        vorher = endumbruch ? vorher : vorher.TrimEnd();
        byte[] Bytes(string text) => kennung ? [0xEF, 0xBB, 0xBF, .. Utf8(text)] : Utf8(text);
        Schreibe("bausteine.json", Bytes(vorher));
        var welt = Baue();

        Assert.Equal("alt ← \"mit\" \\ Zeichen", welt.Oeffne("taste:g").Text);
        Assert.IsType<Speicherung.Gespeichert>(welt.Ersetze("taste:g", "neu \"x\" \\ ü\n\tzwei"));

        var erwartet = vorher.Replace("\"alt ← \\\"mit\\\" \\\\ Zeichen\"", "\"neu \\\"x\\\" \\\\ ü\\n\\tzwei\"");
        Assert.NotEqual(vorher, erwartet);
        Assert.Equal(Bytes(erwartet), Lies("bausteine.json"));
        Assert.Equal(Bytes(vorher), Lies("bausteine.json.vorher"));
        Assert.Equal("neu \"x\" \\ ü\n\tzwei", welt.Text("taste:g"));
        Assert.Equal("bleibt", welt.Text("taste:h"));
    }

    [Fact]
    public void Jeder_Text_einer_Taste_wird_genau_so_gelesen_und_Umbrueche_bleiben_wie_sie_waren()
    {
        Schreibe("bausteine.json", """{ "tasten": { "g": { "text": "a\r\nb" } } }""");
        var welt = Baue();

        Assert.IsType<Speicherung.Gespeichert>(welt.Ersetze("taste:g", Alles));

        Assert.Equal(Alles, welt.Oeffne("taste:g").Text);
        using var baum = JsonDocument.Parse(File.ReadAllText(Pfad("bausteine.json")));
        var roh = baum.RootElement.GetProperty("tasten").GetProperty("g").GetProperty("text").GetString();
        Assert.Equal(Alles.Replace("\n", "\r\n"), roh);
    }

    [Theory]
    [InlineData(null)] // die Datei fehlt
    [InlineData("{}")]
    [InlineData("""{ "verweise": [] }""")]
    [InlineData("""{ "tasten": null }""")]
    public void Eine_Taste_ab_Werk_laesst_sich_aendern_und_die_uebrigen_bleiben(string? datei)
    {
        if (datei is not null)
        {
            Schreibe("bausteine.json", datei);
        }

        var welt = Baue();

        Assert.IsType<Speicherung.Gespeichert>(welt.Ersetze("taste:links", "<--"));

        Assert.Equal("<--", welt.Text("taste:links"));
        Assert.Equal("→", welt.Text("taste:rechts"));
        Assert.Equal("…", welt.Text("taste:."));
    }

    [Fact]
    public void Eine_Texttaste_nimmt_keinen_leeren_Text()
    {
        Schreibe("bausteine.json", """{ "tasten": { "g": { "text": "x" } } }""");
        var welt = Baue();
        var vorher = Stand();

        Assert.IsType<Speicherung.Gescheitert>(welt.Ersetze("taste:g", ""));
        Assert.Equal(vorher, Stand());
    }

    [Fact]
    public void Aendert_sich_bausteine_json_aussen_ist_das_ein_Konflikt()
    {
        Schreibe("bausteine.json", """{ "tasten": { "g": { "text": "x" } } }""");
        var welt = Baue();
        var offen = welt.Oeffne("taste:g");
        var eintrag = welt.Eintrag("taste:g");
        Schreibe("bausteine.json", """{ "tasten": { "g": { "text": "außen" } } }""");
        var vorher = Stand();

        Assert.IsType<Speicherung.Konflikt>(welt.Speichere(eintrag, "meins", offen.Stand));
        Assert.Equal(vorher, Stand());
    }

    [Theory]
    [InlineData("""{ "tasten": { "g": { "text": "x" }, "h": { "text": "anders" } } }""")]
    [InlineData("""{ "einfuegen": "umschalt", "tasten": { "g": { "text": "x" } } }""")]
    [InlineData("""{ "tasten": { "g": { "text": "x", "einfuegen": "umschalt" }, "j": { "text": "neu" } } }""")]
    public void Anderes_in_bausteine_json_steht_dem_Text_einer_Taste_nicht_im_Weg(string draussen)
    {
        Schreibe("bausteine.json", """{ "tasten": { "g": { "text": "x" } } }""");
        var welt = Baue();
        var offen = welt.Oeffne("taste:g");
        var eintrag = welt.Eintrag("taste:g");
        Schreibe("bausteine.json", draussen);

        Assert.IsType<Speicherung.Gespeichert>(welt.Speichere(eintrag, "meins", offen.Stand));

        Assert.Equal(Utf8(draussen.Replace("\"x\"", "\"meins\"", StringComparison.Ordinal)), Lies("bausteine.json"));
    }

    // ---- Was nur außen geht ----

    private Aussengrund Aussen(Welt welt, string schluessel) =>
        Assert.IsType<Oeffnung.NurAussen>(welt.Texte.Oeffne(welt.Eintrag(schluessel))).Grund;

    [Fact]
    public void Ein_Verweis_wird_weder_geoeffnet_noch_geschrieben()
    {
        var fremd = Path.Combine(_wurzel, "fremd.txt");
        File.WriteAllText(fremd, "fremd\n");
        Schreibe("bausteine.json", $$"""{ "verweise": [ { "id": "v", "datei": {{Testpfad.AlsJson(fremd)}} } ] }""");
        var welt = Baue();
        var vorher = Stand();

        Assert.Equal(Aussengrund.Verweis, Aussen(welt, "verweis:v"));
        Assert.IsType<Speicherung.Gescheitert>(welt.Speichere(welt.Eintrag("verweis:v"), "x", "s"));
        Assert.Equal(vorher, Stand());
    }

    [Theory]
    [InlineData("a\u0001b", Aussengrund.Steuerzeichen)]
    [InlineData("a\rb", Aussengrund.Steuerzeichen)]
    [InlineData("=== x\nkurz\n\n=== lang\n{0}", Aussengrund.ZuGross)]
    public void Steuerzeichen_und_zu_grosse_Texte_gehen_nach_aussen(string vorlage, Aussengrund grund)
    {
        Schreibe("bausteine/s.md", string.Format(System.Globalization.CultureInfo.InvariantCulture, vorlage, new string('a', 65537)));
        var welt = Baue();
        var schluessel = grund == Aussengrund.ZuGross ? "datei:s.md#lang" : "datei:s.md";

        Assert.Equal(grund, Aussen(welt, schluessel));
    }

    [Fact]
    public void Ein_kurzer_Eintrag_in_einer_grossen_Sammlung_bleibt_im_Feld_bearbeitbar()
    {
        Schreibe("bausteine/s.md", "=== x\nkurz\n\n=== lang\n" + new string('a', 200_000));
        var welt = Baue();

        Assert.Equal("kurz", welt.Oeffne("datei:s.md#x").Text);
    }

    [Fact]
    public void Kein_UTF_8_und_eine_uebergrosse_Datei_gehen_nach_aussen()
    {
        Schreibe("bausteine/latin.txt", [0x61, 0xE4, 0x62]);
        Schreibe("bausteine/riesig.txt", new byte[(4 * 1024 * 1024) + 1]);
        var welt = Baue();

        Assert.Equal(Aussengrund.KeinUtf8, Aussen(welt, "datei:latin.txt"));
        Assert.Equal(Aussengrund.ZuGross, Aussen(welt, "datei:riesig.txt"));
    }

    [Fact]
    public void Was_es_nicht_mehr_gibt_wird_mit_Grund_abgelehnt()
    {
        Schreibe("bausteine/s.md", "=== a\nx\n");
        var welt = Baue();
        var eintrag = welt.Eintrag("datei:s.md#a");
        File.Delete(Pfad("bausteine/s.md"));

        Assert.IsType<Oeffnung.Gescheitert>(welt.Texte.Oeffne(eintrag));
        Assert.IsType<Oeffnung.Gescheitert>(welt.Texte.Oeffne(new Baustein("taste:q", "Strg+q", "Tasten", Herkunft.Text)));
    }
}
