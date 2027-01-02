using System.Text;
using System.Text.Json;
using EmojiFeld.Anwendung;
using EmojiFeld.Daten;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Tests;

/// <summary>Umbenennen im echten Datenordner: was sich ändert, was mitzieht und was abgelehnt wird.</summary>
public sealed class UmbenennenTests : IDisposable
{
    private readonly string _wurzel = Directory.CreateTempSubdirectory("ef-u-").FullName;
    private readonly string _ordner;
    private readonly List<string> _warnungen = [];

    public UmbenennenTests() => _ordner = Directory.CreateDirectory(Path.Combine(_wurzel, "daten")).FullName;

    public void Dispose() => Directory.Delete(_wurzel, recursive: true);

    private (Bausteinverzeichnis Verzeichnis, Eintragsschreiber Schreiber) Beide(bool ablaeufe = true)
    {
        var verzeichnis = new Bausteinverzeichnis(_ordner, p => p, _warnungen.Add, ablaeufe);
        verzeichnis.Lies();
        return (verzeichnis, new Eintragsschreiber(new Bausteinablage(verzeichnis, _warnungen.Add), verzeichnis, _warnungen.Add));
    }

    private string Pfad(string relativ) => Testpfad.In(_ordner, relativ);

    private void Schreibe(string relativ, string inhalt) => Schreibe(relativ, Encoding.UTF8.GetBytes(inhalt));

    private void Schreibe(string relativ, byte[] inhalt)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Pfad(relativ))!);
        File.WriteAllBytes(Pfad(relativ), inhalt);
    }

    private static byte[] Bytes(string text) => [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(text)];

    // Alles unter der Wurzel: je Pfad die Bytes, bei Verknüpfungen ihr Ziel, bei Ordnern nichts.
    private Dictionary<string, string> Stand() => new DirectoryInfo(_wurzel)
        .EnumerateFileSystemInfos("*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = 0 })
        .ToDictionary(
            e => Path.GetRelativePath(_wurzel, e.FullName),
            e => e.LinkTarget is { } ziel ? "-> " + ziel
                : e is FileInfo ? Convert.ToHexString(File.ReadAllBytes(e.FullName)) : "Ordner");

    private Baustein Eintrag(Bausteinverzeichnis verzeichnis, string schluessel) =>
        Assert.IsType<Baustein>(verzeichnis.Lies().Finde(schluessel));

    private JsonElement Json() => JsonDocument.Parse(File.ReadAllText(Pfad("bausteine.json"))).RootElement;

    // ---- Sammlung mit Marken ----

    [Fact]
    public void In_einer_Sammlung_aendert_sich_nur_die_Markenzeile_Byte_fuer_Byte()
    {
        var vorher = Bytes("Notiz\r\n=== Alt\r\n\tzeile ü\r\n\r\n=== Rest\r\nohne Ende");
        Schreibe("bausteine/s.md", vorher);
        var (verzeichnis, schreiber) = Beide();
        var eintrag = Eintrag(verzeichnis, "datei:s.md#Alt");

        var ergebnis = schreiber.Benenne(eintrag, "  Neu ß ");

        Assert.Equal(new Umbenannt("datei:s.md#Neu ß"), ergebnis.Wert);
        Assert.Equal(Bytes("Notiz\r\n=== Neu ß\r\n\tzeile ü\r\n\r\n=== Rest\r\nohne Ende"), File.ReadAllBytes(Pfad("bausteine/s.md")));
        Assert.Equal(vorher, File.ReadAllBytes(Pfad("bausteine/s.md.vorher")));
        Assert.NotNull(verzeichnis.Lies().Finde("datei:s.md#Neu ß"));
        Assert.Null(verzeichnis.Lies().Finde("datei:s.md#Alt"));
        Assert.False(File.Exists(Pfad("bausteine.json"))); // nichts zeigte darauf
    }

    [Fact]
    public void Taste_und_Angaben_ziehen_auf_den_neuen_Schluessel_und_Fremdes_bleibt()
    {
        Schreibe("bausteine/s.md", "=== Alt\nx\n");
        Schreibe("bausteine.json", """
            {
              "meins": 1,
              "Tasten": { "g": { "Baustein": "datei:s.md#Alt" }, "h": { "baustein": "datei:s.md#AltX" } },
              "angaben": { "datei:s.md#Alt": { "sofort": true, "eigenes": 2 } }
            }
            """);
        var (verzeichnis, schreiber) = Beide();

        var ergebnis = schreiber.Benenne(Eintrag(verzeichnis, "datei:s.md#Alt"), "Neu");

        Assert.Null(ergebnis.Wert!.Warnung);
        var json = Json();
        Assert.Equal(1, json.GetProperty("meins").GetInt32());
        Assert.Equal("datei:s.md#Neu", json.GetProperty("Tasten").GetProperty("g").GetProperty("Baustein").GetString());
        Assert.Equal("datei:s.md#AltX", json.GetProperty("Tasten").GetProperty("h").GetProperty("baustein").GetString());
        var angaben = json.GetProperty("angaben");
        Assert.False(angaben.TryGetProperty("datei:s.md#Alt", out _));
        Assert.Equal(2, angaben.GetProperty("datei:s.md#Neu").GetProperty("eigenes").GetInt32());
        var bestand = verzeichnis.Lies();
        Assert.True(bestand.Finde("datei:s.md#Neu")!.Angaben.Sofort);
        Assert.Equal("datei:s.md#Neu", bestand.Tasten.Finde(Kuerzel.Aus("g")!.Value, Kuerzelmodus.Alle));
    }

    [Theory]
    [InlineData("Zwei", "Den Namen „Zwei“ gibt es in dieser Sammlung schon.")]
    [InlineData("  ", "Der Name darf nicht leer sein.")]
    [InlineData("Neu\n=== Fremd", "In dieser Datei lässt sich nicht nur der Name ändern: nichts gespeichert.")]
    public void Abgelehnte_Namen_lassen_in_der_Sammlung_alles_wie_es_ist(string name, string grund)
    {
        Schreibe("bausteine/s.md", "=== Alt\nx\n\n=== Zwei\ny\n");
        Schreibe("bausteine.json", """{ "tasten": { "g": { "baustein": "datei:s.md#Alt" } } }""");
        var (verzeichnis, schreiber) = Beide();
        var vorher = Stand();

        var ergebnis = schreiber.Benenne(Eintrag(verzeichnis, "datei:s.md#Alt"), name);

        Assert.Equal(grund, ergebnis.Fehler);
        Assert.Equal(vorher, Stand());
    }

    [Theory]
    [InlineData("{ kaputt", "bausteine.json ist beschädigt: nichts gespeichert.")]
    [InlineData("""{ "fassung": 2 }""", "bausteine.json ist von einer neueren Version: nichts gespeichert.")]
    public void Ist_bausteine_json_nicht_nachzuziehen_wird_gar_nicht_umbenannt(string json, string grund)
    {
        Schreibe("bausteine/s.md", "=== Alt\nx\n");
        Schreibe("bausteine/einzeln.txt", "y");
        var (verzeichnis, schreiber) = Beide();
        var sammlung = Eintrag(verzeichnis, "datei:s.md#Alt");
        var datei = Eintrag(verzeichnis, "datei:einzeln.txt");
        Schreibe("bausteine.json", json);
        var vorher = Stand();

        Assert.Equal(grund, schreiber.Benenne(sammlung, "Neu").Fehler);
        Assert.Equal(grund, schreiber.Benenne(datei, "Neu").Fehler);

        Assert.Equal(vorher, Stand());
    }

    [Fact]
    public void Scheitert_erst_das_Nachziehen_wird_es_gesagt()
    {
        Schreibe("bausteine/s.md", "=== Alt\nx\n");
        Schreibe("bausteine.json", """{ "tasten": { "g": { "baustein": "datei:s.md#Alt" } } }""");
        var (verzeichnis, schreiber) = Beide();
        var eintrag = Eintrag(verzeichnis, "datei:s.md#Alt");
        Directory.CreateDirectory(Pfad("bausteine.json.neu")); // daran scheitert das Schreiben

        var ergebnis = schreiber.Benenne(eintrag, "Neu");

        Assert.Equal("datei:s.md#Neu", ergebnis.Wert!.Schluessel);
        Assert.Equal("In bausteine.json zeigen Taste und Angaben noch auf den alten Namen.", ergebnis.Wert.Warnung);
        Assert.StartsWith("=== Neu", File.ReadAllText(Pfad("bausteine/s.md")));
    }

    [Fact]
    public void Ein_inzwischen_verschwundener_Eintrag_wird_gemeldet()
    {
        Schreibe("bausteine/s.md", "=== Alt\nx\n");
        var (verzeichnis, schreiber) = Beide();
        var eintrag = Eintrag(verzeichnis, "datei:s.md#Alt");
        Schreibe("bausteine/s.md", "=== Anders\nx\n\n");

        Assert.Equal("Diesen Eintrag gibt es nicht mehr.", schreiber.Benenne(eintrag, "Neu").Fehler);
        Assert.Equal("=== Anders\nx\n\n", File.ReadAllText(Pfad("bausteine/s.md")));
    }

    // ---- Datei ohne Marke ----

    [Fact]
    public void Eine_Datei_ohne_Marke_heisst_um_Endung_Inhalt_und_Taste_bleiben()
    {
        var inhalt = Bytes("kein Umbruch am Ende\r\n\tx");
        Schreibe("bausteine/Grüße/Alt.TXT", inhalt);
        Schreibe("bausteine.json", """{ "tasten": { "g": { "baustein": "datei:Grüße/Alt.TXT" } } }""");
        var (verzeichnis, schreiber) = Beide();

        var ergebnis = schreiber.Benenne(Eintrag(verzeichnis, "datei:Grüße/Alt.TXT"), "Neu.alt");

        Assert.Equal("datei:Grüße/Neu.alt.TXT", ergebnis.Wert!.Schluessel);
        Assert.False(File.Exists(Pfad("bausteine/Grüße/Alt.TXT")));
        Assert.Equal(inhalt, File.ReadAllBytes(Pfad("bausteine/Grüße/Neu.alt.TXT")));
        Assert.Equal("Neu.alt", Eintrag(verzeichnis, "datei:Grüße/Neu.alt.TXT").Name);
        Assert.Equal("datei:Grüße/Neu.alt.TXT",
            Json().GetProperty("tasten").GetProperty("g").GetProperty("baustein").GetString());
    }

    public static TheoryData<string, string> AbgelehnteDateinamen() => new()
    {
        { "a/b", "Ein Dateiname kann keinen „/“ enthalten." },
        { ".versteckt", "Der Name kann nicht mit einem Punkt beginnen." },
        { "..", "Der Name kann nicht mit einem Punkt beginnen." },
        { "Da", "Die Datei „Da.txt“ gibt es schon." },
        { "Anders", "Den Namen „Anders“ gibt es in dieser Sammlung schon." }, // „Anders.md“ liegt daneben
        { "Ordner", "Die Datei „Ordner.txt“ gibt es schon." },
        { "Tot", "Die Datei „Tot.txt“ gibt es schon." },
        { new string('ä', 126), "Der Name ist für das Dateisystem zu lang." }, // 252 Byte und „.txt“
    };

    [Theory]
    [MemberData(nameof(AbgelehnteDateinamen))]
    public void Ein_abgelehnter_Dateiname_aendert_nichts(string name, string grund)
    {
        Schreibe("bausteine/Alt.txt", "x");
        Schreibe("bausteine/Da.txt", "y");
        Schreibe("bausteine/Anders.md", "z");
        Directory.CreateDirectory(Pfad("bausteine/Ordner.txt"));
        File.CreateSymbolicLink(Pfad("bausteine/Tot.txt"), "/gibt/es/nicht");
        var (verzeichnis, schreiber) = Beide();
        var eintrag = Eintrag(verzeichnis, "datei:Alt.txt");
        var vorher = Stand();

        var ergebnis = schreiber.Benenne(eintrag, name);

        Assert.Equal(grund, ergebnis.Fehler);
        Assert.Equal(vorher, Stand());
    }

    [Fact]
    public void Der_laengste_Name_den_das_Dateisystem_traegt_geht()
    {
        Schreibe("bausteine/Alt.txt", "x");
        var (verzeichnis, schreiber) = Beide();
        var name = new string('a', 251);

        Assert.True(schreiber.Benenne(Eintrag(verzeichnis, "datei:Alt.txt"), name).Ok);

        Assert.Equal("x", File.ReadAllText(Pfad($"bausteine/{name}.txt")));
    }

    [Theory]
    [InlineData("direkt")]
    [InlineData("relativ")]
    [InlineData("ueber-verknuepfung")]
    [InlineData("ueber-verknuepften-ordner")]
    public void Zeigt_ein_Verweis_auf_die_Datei_bleibt_sie_wie_sie_heisst(string weg)
    {
        Schreibe("bausteine/u/Alt.txt", "x");
        File.CreateSymbolicLink(Path.Combine(_wurzel, "link.txt"), Pfad("bausteine/u/Alt.txt"));
        Directory.CreateSymbolicLink(Path.Combine(_wurzel, "ordnerlink"), Pfad("bausteine"));
        var ziel = weg switch
        {
            "direkt" => Pfad("bausteine/u/Alt.txt"),
            "relativ" => "bausteine/u/../u/Alt.txt",
            "ueber-verknuepfung" => Path.Combine(_wurzel, "link.txt"),
            _ => Path.Combine(_wurzel, "ordnerlink", "u", "Alt.txt"),
        };
        Schreibe("bausteine.json", $$"""{ "verweise": [ { "id": "v", "datei": {{Testpfad.AlsJson(ziel)}} } ] }""");
        var (verzeichnis, schreiber) = Beide();
        var eintrag = Eintrag(verzeichnis, "datei:u/Alt.txt");
        var vorher = Stand();

        var ergebnis = schreiber.Benenne(eintrag, "Neu");

        Assert.Equal("Ein Verweis in bausteine.json zeigt auf diese Datei: erst den Verweis ändern.", ergebnis.Fehler);
        Assert.Equal(vorher, Stand());
    }

    // Umbenannt wird die Verknüpfung selbst: ein Verweis auf ihr Ziel bricht nicht.
    [Fact]
    public void Eine_verknuepfte_Datei_heisst_um_auch_wenn_ein_Verweis_ihr_Ziel_nennt()
    {
        var draussen = Path.Combine(_wurzel, "draussen.txt");
        File.WriteAllText(draussen, "x");
        Directory.CreateDirectory(Pfad("bausteine"));
        File.CreateSymbolicLink(Pfad("bausteine/Alt.txt"), draussen);
        Schreibe("bausteine.json", $$"""{ "verweise": [ { "id": "v", "datei": {{Testpfad.AlsJson(draussen)}} } ] }""");
        var (verzeichnis, schreiber) = Beide();

        Assert.True(schreiber.Benenne(Eintrag(verzeichnis, "datei:Alt.txt"), "Neu").Ok);

        Assert.Equal(draussen, new FileInfo(Pfad("bausteine/Neu.txt")).LinkTarget);
        Assert.Equal("x", File.ReadAllText(draussen));
    }

    // ---- Abläufe ----

    [Fact]
    public void Ein_Ablauf_behaelt_seinen_Abdruck_und_die_Freigabe_geht_mit()
    {
        Schreibe("bausteine/a.ablauf", "=== Alt\ntext \"x\"\n\n=== B\ntext \"y\"\n");
        var (verzeichnis, schreiber) = Beide();
        var eintrag = Eintrag(verzeichnis, "ablauf:a.ablauf#Alt");
        var freigaben = new FreigabenDatei(Path.Combine(_wurzel, "freigaben.json"), _warnungen.Add);
        var abdruck = verzeichnis.LiesAblauf(eintrag).Wert!.Abdruck;
        freigaben.Erteile(eintrag.Schluessel, abdruck, "kate");
        freigaben.Erteile(eintrag.Schluessel, abdruck, "konsole");
        freigaben.Erteile("ablauf:a.ablauf#B", "anders", "kate");

        var neu = schreiber.Benenne(eintrag, "Neu").Wert!.Schluessel;
        Assert.True(freigaben.Ziehe(eintrag.Schluessel, neu));

        Assert.Equal("ablauf:a.ablauf#Neu", neu);
        Assert.Equal(abdruck, verzeichnis.LiesAblauf(Eintrag(verzeichnis, neu)).Wert!.Abdruck);
        Assert.True(freigaben.Gilt(neu, abdruck, "kate") && freigaben.Gilt(neu, abdruck, "konsole"));
        Assert.False(freigaben.Erteilt(eintrag.Schluessel));
        Assert.True(freigaben.Gilt("ablauf:a.ablauf#B", "anders", "kate"));
    }

    [Fact]
    public void Freigaben_von_neuerer_Fassung_bleiben_und_es_wird_gesagt()
    {
        var pfad = Path.Combine(_wurzel, "freigaben.json");
        File.WriteAllText(pfad, """{ "fassung": 2 }""");
        var freigaben = new FreigabenDatei(pfad, _warnungen.Add);

        Assert.False(freigaben.Ziehe("a", "b"));

        Assert.Equal("""{ "fassung": 2 }""", File.ReadAllText(pfad));
    }

    [Fact]
    public void Ohne_Freigabe_wird_nichts_geschrieben()
    {
        var pfad = Path.Combine(_wurzel, "freigaben.json");

        Assert.True(new FreigabenDatei(pfad, _warnungen.Add).Ziehe("a", "b"));

        Assert.False(File.Exists(pfad));
    }

    // ---- Verweise ----

    [Fact]
    public void Beim_Verweis_aendert_sich_nur_sein_Name_die_Datei_und_der_Schluessel_bleiben()
    {
        var draussen = Path.Combine(_wurzel, "lang.md");
        File.WriteAllText(draussen, "=== bleibt\n");
        Schreibe("bausteine.json",
            $$"""{ "verweise": [ { "id": "v", "name": "Alt", "datei": {{Testpfad.AlsJson(draussen)}}, "eigenes": 1 }, { "id": "w", "datei": {{Testpfad.AlsJson(draussen)}} } ] }""");
        var (verzeichnis, schreiber) = Beide();
        var eintrag = Eintrag(verzeichnis, "verweis:v");
        Assert.Equal("Alt", schreiber.Name(eintrag).Wert);

        var ergebnis = schreiber.Benenne(eintrag, "Neu");

        Assert.Equal(new Umbenannt("verweis:v"), ergebnis.Wert);
        var verweis = Json().GetProperty("verweise")[0];
        Assert.Equal(["id", "name", "datei", "eigenes"], verweis.EnumerateObject().Select(p => p.Name));
        Assert.Equal("Neu", verweis.GetProperty("name").GetString());
        Assert.Equal("=== bleibt\n", File.ReadAllText(draussen));
        Assert.Equal("Neu", Eintrag(verzeichnis, "verweis:v").Name);
        // Der zweite heißt nach der Datei; der Name ist vergeben.
        var vorher = Stand();
        Assert.Equal("Den Namen „lang“ gibt es in dieser Sammlung schon.", schreiber.Benenne(eintrag, "lang").Fehler);
        Assert.Equal(vorher, Stand());
        Assert.Equal("lang", schreiber.Name(Eintrag(verzeichnis, "verweis:w")).Wert);
    }

    // ---- Namen lesen und Sammlung nennen ----

    [Fact]
    public void Der_Name_kommt_ungekappt_und_ein_zu_langer_laesst_sich_nicht_im_Feld_aendern()
    {
        var lang = new string('n', 200);
        Schreibe("bausteine/s.md", $"=== {lang}\nx\n\n=== {new string('z', 300)}\ny\n");
        var (verzeichnis, schreiber) = Beide();
        var eintraege = verzeichnis.Lies().Bausteine.Values.Where(b => b.Herkunft == Herkunft.Datei)
            .OrderBy(b => b.Schluessel, StringComparer.Ordinal).ToList();

        Assert.True(eintraege[0].Name.Length < lang.Length);
        Assert.Equal(lang, schreiber.Name(eintraege[0]).Wert);
        Assert.Equal("Der Name ist zu lang, um ihn im Feld zu ändern.", schreiber.Name(eintraege[1]).Fehler);
    }

    [Theory]
    [InlineData(Herkunft.Vorlage, "vorlage:datum")]
    [InlineData(Herkunft.Text, "taste:g")]
    public void Vorlagen_und_Texttasten_lassen_sich_nicht_umbenennen(Herkunft herkunft, string schluessel)
    {
        var (_, schreiber) = Beide();
        var eintrag = new Baustein(schluessel, "x", "", herkunft);

        Assert.Equal("Diesen Eintrag kann man nicht umbenennen.", schreiber.Name(eintrag).Fehler);
        Assert.Equal("Diesen Eintrag kann man nicht umbenennen.", schreiber.Benenne(eintrag, "y").Fehler);
    }

    [Fact]
    public void Die_Sammlung_eines_neuen_Eintrags_ist_die_des_gewaehlten_sonst_die_eigene()
    {
        Schreibe("bausteine/u/meins.md", "=== A\nx\n");
        Schreibe("bausteine/einzeln.txt", "y");
        Schreibe("bausteine/b.ablauf", "=== L\ntext \"x\"\n");
        var (verzeichnis, schreiber) = Beide();

        Assert.Equal("u/meins", schreiber.Sammlung(Eintrag(verzeichnis, "datei:u/meins.md#A"), ablauf: false));
        Assert.Equal("Eigene", schreiber.Sammlung(Eintrag(verzeichnis, "datei:einzeln.txt"), ablauf: false));
        Assert.Equal("Eigene", schreiber.Sammlung(null, ablauf: false));
        Assert.Equal("Abläufe", schreiber.Sammlung(Eintrag(verzeichnis, "datei:u/meins.md#A"), ablauf: true));
        Assert.Equal("b", schreiber.Sammlung(Eintrag(verzeichnis, "ablauf:b.ablauf#L"), ablauf: true));
        Assert.False(Directory.Exists(Pfad("bausteine/Eigene.md")) || File.Exists(Pfad("bausteine/Eigene.md")));
    }
}
