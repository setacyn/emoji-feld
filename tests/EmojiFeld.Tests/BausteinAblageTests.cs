using System.Text;
using System.Text.Json;
using EmojiFeld.Daten;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Tests;

/// <summary>Der Schreiber im Datenordner, die Angaben für die Liste und der Editorstart.</summary>
public sealed class BausteinAblageTests : IDisposable
{
    private readonly string _ordner = Directory.CreateTempSubdirectory("ef-a-").FullName;
    private readonly List<string> _warnungen = [];

    public void Dispose() => Directory.Delete(_ordner, recursive: true);

    private Bausteinverzeichnis Verzeichnis() => new(_ordner, p => p, _warnungen.Add);

    private (Bausteinverzeichnis Verzeichnis, Bausteinablage Ablage) Beide()
    {
        var verzeichnis = Verzeichnis();
        verzeichnis.Lies();
        return (verzeichnis, new Bausteinablage(verzeichnis, _warnungen.Add));
    }

    private string Pfad(string relativ) => Testpfad.In(_ordner, relativ);

    private void Schreibe(string relativ, string inhalt)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Pfad(relativ))!);
        File.WriteAllText(Pfad(relativ), inhalt);
    }

    private JsonElement Json() => JsonDocument.Parse(File.ReadAllText(Pfad("bausteine.json"))).RootElement;

    private static Kuerzel Taste(string text) => Kuerzel.Aus(text)!.Value;

    private static string Text(Bausteinverzeichnis verzeichnis, string schluessel) =>
        verzeichnis.Lies(verzeichnis.Lies().Finde(schluessel)!) is var t && t.Ok ? t.Wert : "Fehler: " + t.Fehler;

    [Fact]
    public void Belegen_und_Loesen_gelten_sofort_behalten_Unbekanntes_und_die_Vorfassung()
    {
        const string Vorher = """
            {
              // Kommentar
              "meins": { "bleibt": true },
              "Tasten": { "G": { "text": "alt" }, "h": { "text": "H", "neu": 1 } }
            }
            """;
        Schreibe("bausteine.json", Vorher);
        var (verzeichnis, ablage) = Beide();

        Assert.True(ablage.Belege(Taste("g"), new Tasteninhalt(null, "←")).Ok);
        Assert.True(ablage.Belege(Taste("umschalt+k"), new Tasteninhalt("vorlage:datum", null)).Ok);
        Assert.Equal("←", Text(verzeichnis, verzeichnis.Lies().Tasten.Finde(Taste("g"), Kuerzelmodus.Alle)!));
        Assert.True(ablage.Loese([Taste("g")]).Ok);

        var json = Json();
        Assert.True(json.GetProperty("meins").GetProperty("bleibt").GetBoolean());
        var tasten = json.GetProperty("Tasten");
        Assert.Equal(["h", "umschalt+k"], tasten.EnumerateObject().Select(p => p.Name));
        Assert.Equal(1, tasten.GetProperty("h").GetProperty("neu").GetInt32());
        Assert.Contains("g", File.ReadAllText(Pfad("bausteine.json.vorher")));
        Assert.Null(verzeichnis.Lies().Tasten.Finde(Taste("g"), Kuerzelmodus.Alle));
        Assert.Equal("vorlage:datum", verzeichnis.Lies().Tasten.Finde(Taste("umschalt+k"), Kuerzelmodus.Alle));
        Assert.False(File.Exists(Pfad("bausteine.json.neu")));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("""{ "verweise": [] }""")]
    public void Ohne_Datei_oder_Angabe_tasten_bleiben_die_Tasten_ab_Werk_beim_ersten_Speichern_erhalten(string? inhalt)
    {
        if (inhalt is not null)
        {
            Schreibe("bausteine.json", inhalt);
        }

        var (verzeichnis, ablage) = Beide();

        Assert.True(ablage.Belege(Taste("g"), new Tasteninhalt(null, "G")).Ok);

        Assert.Equal(6, verzeichnis.Lies().Tasten.Anzahl);
        Assert.Contains("\"←\"", File.ReadAllText(Pfad("bausteine.json"))); // lesbar, nicht maskiert
        Assert.Contains("\"…\"", File.ReadAllText(Pfad("bausteine.json")));
    }

    [Theory]
    [InlineData("{ kaputt", "beschädigt")]
    [InlineData("""{ "fassung": 2 }""", "neueren")]
    [InlineData("""{ "tasten": { "g": {}, "g": {} } }""", "beschädigt")]
    public void Eine_kaputte_oder_neuere_Datei_wird_nie_ueberschrieben(string inhalt, string grund)
    {
        Schreibe("bausteine.json", inhalt);
        var (_, ablage) = Beide();

        var ergebnis = ablage.Belege(Taste("g"), new Tasteninhalt(null, "x"));

        Assert.Contains(grund, ergebnis.Fehler);
        Assert.Equal(inhalt, File.ReadAllText(Pfad("bausteine.json")));
    }

    [Fact]
    public void Angaben_werden_je_Baustein_gespeichert_und_wirken()
    {
        Schreibe("bausteine/a.txt", "A");
        Schreibe("bausteine.json", """{ "angaben": { "datei:a.txt": { "Sofort": false, "stichworte": ["s"] } } }""");
        var (verzeichnis, ablage) = Beide();

        var neu = new Angaben { Einfuegen = Einfuegeart.WieEingefuegt, Sofort = true, Danach = Danach.Offen };
        Assert.True(ablage.Stelle("datei:a.txt", neu).Ok);

        var angaben = verzeichnis.Lies().Finde("datei:a.txt")!.Angaben;
        Assert.Equal((Einfuegeart.WieEingefuegt, true, Danach.Offen, "s"), (
            angaben.Einfuegen, angaben.Sofort, angaben.Danach, Assert.Single(angaben.Stichworte)));
        Assert.Contains("\"wieEingefuegt\"", File.ReadAllText(Pfad("bausteine.json")));
        Assert.DoesNotContain("\"Sofort\"", File.ReadAllText(Pfad("bausteine.json")));
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void Anlegen_haengt_an_die_Sammlung_ohne_einen_Text_zu_aendern(string umbruch)
    {
        var alt = "=== Eins\nzwei Leerzeilen am Ende\n\n\n".Replace("\n", umbruch);
        Schreibe("bausteine/s.md", alt);
        var (verzeichnis, ablage) = Beide();
        var vorher = Text(verzeichnis, "datei:s.md#Eins");

        var neu = ablage.LegeAn("Eins", verzeichnis.Lies().Finde("datei:s.md#Eins"));

        Assert.Equal("datei:s.md#Eins 2", neu.Wert);
        var inhalt = File.ReadAllText(Pfad("bausteine/s.md"));
        Assert.StartsWith(alt, inhalt);
        Assert.Equal(umbruch == "\n" ? 0 : inhalt.Count(z => z == '\n'), inhalt.Count(z => z == '\r'));
        Assert.Equal(vorher, Text(verzeichnis, "datei:s.md#Eins"));
        Assert.NotNull(verzeichnis.Lies().Finde("datei:s.md#Eins 2"));
    }

    [Fact]
    public void Ohne_Sammlung_entsteht_der_Baustein_in_der_eigenen_und_nimmt_keine_fremde_Datei_um()
    {
        Schreibe("bausteine/einzeln.txt", "ein ganzer Text\n");
        Schreibe("bausteine/Eigene.md", "auch ohne Marke");
        var (verzeichnis, ablage) = Beide();

        var neu = ablage.LegeAn("  Mein\nName ", verzeichnis.Lies().Finde("datei:einzeln.txt"));

        Assert.Equal("datei:Eigene 2.md#Mein Name", neu.Wert);
        Assert.Equal("auch ohne Marke", File.ReadAllText(Pfad("bausteine/Eigene.md")));
        Assert.Equal("ein ganzer Text", Text(verzeichnis, "datei:einzeln.txt"));
        Assert.Equal("datei:Eigene 2.md#Neuer Baustein", ablage.LegeAn(" ", null).Wert);
    }

    [Fact]
    public void Eine_Vorlage_bearbeiten_heisst_sie_kopieren_samt_Taste_und_Platzhaltern()
    {
        Schreibe("bausteine.json", """{ "tasten": { "d": { "baustein": "vorlage:datum" } } }""");
        var (verzeichnis, ablage) = Beide();

        var datei = ablage.Datei(verzeichnis.Lies().Finde("vorlage:datum")!);

        Assert.Equal(Pfad("bausteine/Eigene.md"), datei.Wert);
        const string Kopie = "datei:Eigene.md#Datum";
        var bestand = verzeichnis.Lies();
        Assert.Equal(Kopie, bestand.Tasten.Finde(Taste("d"), Kuerzelmodus.Alle));
        Assert.True(bestand.Finde(Kopie)!.MitPlatzhaltern);
        Assert.Equal("{datum}", Text(verzeichnis, Kopie));
    }

    [Fact]
    public void Eine_Zeile_wie_eine_Marke_ueberlebt_die_Kopie_woertlich()
    {
        const string MitMarke = "=== keine Marke\n\\=== auch nicht";

        var teil = Assert.Single(Sammlung.Lies("=== x\n" + Sammlung.Maskiert(MitMarke) + "\n"));

        Assert.Equal(MitMarke, teil.Text);
    }

    [Fact]
    public void Bearbeiten_oeffnet_Datei_Verweis_und_bei_Texttasten_die_Einstellungsdatei()
    {
        var fremd = Pfad("fremd.txt");
        File.WriteAllText(fremd, "f");
        Schreibe("bausteine/a.md", "=== N#1\nx\n");
        Schreibe("bausteine.json", $$"""
            { "tasten": { "g": { "text": "G" } },
              "verweise": [ { "id": "v", "datei": {{Testpfad.AlsJson(fremd)}} }, { "id": "w", "datei": {{Testpfad.AlsJson(fremd + ".fehlt")}} } ] }
            """);
        var (verzeichnis, ablage) = Beide();
        var bestand = verzeichnis.Lies();

        Assert.Equal(Pfad("bausteine/a.md"), ablage.Datei(bestand.Finde("datei:a.md#N#1")!).Wert);
        Assert.Equal(fremd, ablage.Datei(bestand.Finde("verweis:v")!).Wert);
        Assert.False(ablage.Datei(bestand.Finde("verweis:w")!).Ok);
        Assert.Equal(Pfad("bausteine.json"), ablage.Datei(bestand.Finde("taste:g")!).Wert);
        Assert.Equal(_ordner, ablage.Ordner);
    }

    [Fact]
    public void Die_Liste_kennt_Zeilenzahl_Auszug_und_den_Grund_und_folgt_verlinkten_Dateien()
    {
        var fremd = Pfad("fremd.txt");
        File.WriteAllText(fremd, "\n  erste Zeile  \nzweite\n");
        Schreibe("bausteine/lang.txt", new string('a', 79) + "🚀rest\n");
        Schreibe("bausteine.json", $$"""
            { "verweise": [ { "id": "v", "datei": {{Testpfad.AlsJson(fremd)}} }, { "id": "w", "datei": {{Testpfad.AlsJson(fremd + ".fehlt")}} } ] }
            """);
        var verzeichnis = Verzeichnis();

        var bestand = verzeichnis.Lies();

        var verweis = bestand.Finde("verweis:v")!;
        Assert.Equal((3, "erste Zeile", (string?)null), (verweis.Zeilen, verweis.Auszug, verweis.Grund));
        Assert.StartsWith("Datei fehlt", bestand.Finde("verweis:w")!.Grund);
        Assert.Equal(new string('a', 79) + "…", bestand.Finde("datei:lang.txt")!.Auszug);
        Assert.Same(bestand, verzeichnis.Lies());

        File.WriteAllText(fremd, "nur eine");
        Assert.Equal(1, verzeichnis.Lies().Finde("verweis:v")!.Zeilen);
    }

    // Ein „Editor“, der nach dem Merker schreibt, womit er aufgerufen wurde. Unter Windows erst daneben, dann umbenannt:
    // die halb geschriebene Datei ließe sich dort nicht lesen.
    private string[] Aufzeichner(string merker)
    {
        if (!OperatingSystem.IsWindows())
        {
            return ["/bin/sh", "-c", $"printf '%s|' \"$0\" \"$@\" > '{merker}'", "editor", "--neu"];
        }

        var ziel = merker.Replace("'", "''", StringComparison.Ordinal);
        var skript = Pfad("aufzeichner.ps1");
        File.WriteAllText(skript, $"""
            [IO.File]::WriteAllText('{ziel}.teil', ($args -join '|') + '|')
            [IO.File]::Move('{ziel}.teil', '{ziel}')
            """);
        return
        [
            "powershell.exe", "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File", skript,
            "editor", "--neu",
        ];
    }

    [Fact]
    public async Task Der_Editor_bekommt_den_Pfad_angehaengt()
    {
        var merker = Pfad("aufruf");
        var editor = new Editorstart(Aufzeichner(merker), [], _warnungen.Add);

        Assert.True(editor.Oeffne("/pfad mit Leerzeichen/a.md"));
        Assert.False(editor.OeffneOrdner(_ordner)); // kein Programm eingestellt

        // Die PowerShell braucht zum Starten länger als eine Shell.
        for (var i = 0; i < 600 && (!File.Exists(merker) || new FileInfo(merker).Length == 0); i++)
        {
            await Task.Delay(50);
        }

        Assert.True(File.Exists(merker), "keine Aufzeichnung nach 30 s; Warnungen: " + string.Join(' ', _warnungen));
        Assert.Equal("editor|--neu|/pfad mit Leerzeichen/a.md|", File.ReadAllText(merker, Encoding.UTF8));
        Assert.False(new Editorstart(["/gibt/es/nicht"], [], _warnungen.Add).Oeffne("x"));
        Assert.Contains(_warnungen, w => w.StartsWith("Editor startet nicht", StringComparison.Ordinal));
    }
}
