using EmojiFeld.Daten;
using EmojiFeld.Kern.Ablaeufe;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Tests;

/// <summary>Die Dateien zu den Abläufen: „.ablauf“ lesen und anlegen, Stoppart merken, Freigaben ablegen.</summary>
public sealed class AblaufDatenTests : IDisposable
{
    private readonly string _ordner = Directory.CreateTempSubdirectory("ef-ablauf-").FullName;
    private readonly List<string> _warnungen = [];

    public void Dispose() => Directory.Delete(_ordner, recursive: true);

    private string Daten => Path.Combine(_ordner, "daten");

    private string Freigaben => Path.Combine(_ordner, "state", "emoji-feld", "freigaben.json");

    private void Schreibe(string relativ, string inhalt)
    {
        var pfad = Path.Combine(Daten, relativ);
        Directory.CreateDirectory(Path.GetDirectoryName(pfad)!);
        File.WriteAllText(pfad, inhalt);
    }

    private Bausteinverzeichnis Verzeichnis(bool mitAblaeufen = true) =>
        new(Daten, pfad => pfad, _warnungen.Add, mitAblaeufen);

    private static IEnumerable<Baustein> Eigene(Bausteinbestand bestand) =>
        bestand.Bausteine.Values.Where(b => b.Herkunft is Herkunft.Datei or Herkunft.Ablauf)
            .OrderBy(b => b.Schluessel, StringComparer.Ordinal);

    [Fact]
    public void Marken_und_Dateinamen_ergeben_Schluessel_Namen_und_Gruppen()
    {
        Schreibe("bausteine/Formulare.ablauf", "=== Eins\ntext \"a\"\n\n=== Zwei\r\ntaste tab\r\ntext \"b\"\r\n");
        Schreibe("bausteine/Büro/Allein.ablauf", "pause 5\n");
        Schreibe("bausteine/Text.md", "taste enter\n");
        var verzeichnis = Verzeichnis();

        var eigene = Eigene(verzeichnis.Lies()).ToList();

        Assert.Equal(
            [
                ("ablauf:Büro/Allein.ablauf", "Allein", "Büro", Herkunft.Ablauf, 1),
                ("ablauf:Formulare.ablauf#Eins", "Eins", "Formulare", Herkunft.Ablauf, 1),
                ("ablauf:Formulare.ablauf#Zwei", "Zwei", "Formulare", Herkunft.Ablauf, 2),
                ("datei:Text.md", "Text", "", Herkunft.Datei, 1),
            ],
            eigene.Select(b => (b.Schluessel, b.Name, b.Kategorie, b.Herkunft, b.Zeilen)));
        Assert.Equal("Tab", eigene[2].Auszug);
        Assert.Equal(2, verzeichnis.LiesAblauf(eigene[2]).Wert!.Schritte.Count);
        // Aus Text wird nie ein Ablauf, und ein Ablauf wird nie als Text eingesetzt.
        Assert.Equal("taste enter", verzeichnis.Lies(eigene[3]).Wert);
        Assert.False(verzeichnis.LiesAblauf(eigene[3]).Ok);
        Assert.False(verzeichnis.Lies(eigene[1]).Ok);
    }

    // Ausgegraut mit der Zeile in der Datei.
    [Fact]
    public void Ein_fehlerhafter_Ablauf_nennt_die_Zeile_seiner_Datei()
    {
        Schreibe("bausteine/a.ablauf", "Notiz davor\n\n=== Gut\ntext \"a\"\n\n=== Falsch\ntext \"a\"\ntaste meta+l\n");
        var verzeichnis = Verzeichnis();

        var bestand = verzeichnis.Lies();

        Assert.Null(bestand.Finde("ablauf:a.ablauf#Gut")!.Grund);
        var falsch = bestand.Finde("ablauf:a.ablauf#Falsch")!;
        Assert.StartsWith("Zeile 8: ", falsch.Grund);
        Assert.Equal(falsch.Grund, verzeichnis.LiesAblauf(falsch).Fehler);
        Assert.Empty(_warnungen); // nichts davon ins Protokoll
    }

    [Fact]
    public void Gelesen_wird_bei_jedem_Start_frisch()
    {
        Schreibe("bausteine/a.ablauf", "text \"alt\"\n");
        var verzeichnis = Verzeichnis();
        var baustein = verzeichnis.Lies().Finde("ablauf:a.ablauf")!;

        Schreibe("bausteine/a.ablauf", "text \"neu\"\n");

        Assert.Equal(new Textschritt("neu", 0), verzeichnis.LiesAblauf(baustein).Wert!.Schritte.Single());
        File.Delete(Path.Combine(Daten, "bausteine/a.ablauf"));
        Assert.False(verzeichnis.LiesAblauf(baustein).Ok);
    }

    [Fact]
    public void Abgeschaltet_werden_die_Dateien_nicht_gelesen()
    {
        Schreibe("bausteine/a.ablauf", "text \"a\"\n");

        Assert.Empty(Eigene(Verzeichnis(mitAblaeufen: false).Lies()));
    }

    [Fact]
    public void Stoppart_aus_den_Angaben_wird_gelesen_und_geschrieben()
    {
        Schreibe("bausteine/a.ablauf", "text \"a\"\n");
        var verzeichnis = Verzeichnis();
        var ablage = new Bausteinablage(verzeichnis, _warnungen.Add);
        verzeichnis.Lies();

        Assert.True(ablage.Stelle("ablauf:a.ablauf", new Angaben { Stopp = Stoppart.Esc }).Ok);

        Assert.Equal(Stoppart.Esc, verzeichnis.Lies().Finde("ablauf:a.ablauf")!.Angaben.Stopp);
        Assert.Contains("\"stopp\": \"esc\"", File.ReadAllText(Path.Combine(Daten, "bausteine.json")));
        Schreibe("bausteine.json", """{ "angaben": { "ablauf:a.ablauf": { "stopp": "nie" } } }""");
        Assert.Equal(Stoppart.Taste, verzeichnis.Lies().Finde("ablauf:a.ablauf")!.Angaben.Stopp);
        Assert.Single(_warnungen);
    }

    [Fact]
    public void Ein_neuer_Ablauf_kommt_aus_der_Vorlage_in_die_eigene_Sammlung_und_ist_gueltig()
    {
        var verzeichnis = Verzeichnis();
        var ablage = new Bausteinablage(verzeichnis, _warnungen.Add);
        verzeichnis.Lies();

        var erster = ablage.LegeAnAblauf("Neuer Ablauf", null);
        var zweiter = ablage.LegeAnAblauf("Neuer Ablauf", verzeichnis.Lies().Finde(erster.Wert!));

        Assert.Equal(
            ("ablauf:Abläufe.ablauf#Neuer Ablauf", "ablauf:Abläufe.ablauf#Neuer Ablauf 2"), (erster.Wert, zweiter.Wert));
        var baustein = verzeichnis.Lies().Finde(zweiter.Wert!)!;
        Assert.Equal(new Textschritt("Hallo", 0), verzeichnis.LiesAblauf(baustein).Wert!.Schritte.Single());
        var datei = File.ReadAllText(Path.Combine(Daten, "bausteine", "Abläufe.ablauf"));
        Assert.Contains("Keine Kennwörter", datei);
    }

    // Ein neuer Textbaustein neben einem gewählten Ablauf geht nicht in dessen Datei.
    [Fact]
    public void Neben_einem_Ablauf_entsteht_ein_Textbaustein_in_der_Textsammlung()
    {
        Schreibe("bausteine/a.ablauf", "=== A\ntext \"a\"\n");
        var verzeichnis = Verzeichnis();
        var ablage = new Bausteinablage(verzeichnis, _warnungen.Add);

        var neu = ablage.LegeAn("Text", verzeichnis.Lies().Finde("ablauf:a.ablauf#A"));

        Assert.Equal("datei:Eigene.md#Text", neu.Wert);
        Assert.Equal("=== A\ntext \"a\"\n", File.ReadAllText(Path.Combine(Daten, "bausteine", "a.ablauf")));
    }

    [Fact]
    public void Eine_Freigabe_gilt_fuer_Schluessel_Inhalt_und_Programm_und_liegt_nur_fuer_mich_lesbar_im_Zustand()
    {
        var freigaben = new FreigabenDatei(Freigaben, _warnungen.Add);
        Assert.False(freigaben.Gilt("ablauf:a", "abc", "kate"));
        Assert.False(File.Exists(Freigaben));

        freigaben.Erteile("ablauf:a", "abc", "kate");
        freigaben.Erteile("ablauf:a", "abc", "kate");
        freigaben.Erteile("ablauf:a", "abc", "konsole (Terminal)");
        freigaben.Erteile("ablauf:b", "abc", "kate");

        var neu = new FreigabenDatei(Freigaben, _warnungen.Add);
        Assert.True(neu.Gilt("ablauf:a", "abc", "kate"));
        Assert.All(
            new[] { ("ablauf:c", "abc", "kate"), ("ablauf:a", "abd", "kate"), ("ablauf:a", "abc", "kwrite") },
            f => Assert.False(neu.Gilt(f.Item1, f.Item2, f.Item3)));
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(Freigaben));
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(Freigaben + ".vorher"));
        Assert.Equal(
            UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute,
            File.GetUnixFileMode(Path.GetDirectoryName(Freigaben)!));

        neu.Entziehe("ablauf:a");
        Assert.Equal((false, true), (neu.Erteilt("ablauf:a"), neu.Gilt("ablauf:b", "abc", "kate")));
        Assert.Empty(_warnungen);
    }

    [Fact]
    public void Locker_gesetzte_Rechte_werden_beim_Schreiben_wieder_eng()
    {
        var freigaben = new FreigabenDatei(Freigaben, _warnungen.Add);
        freigaben.Erteile("ablauf:a", "abc", "kate");
        File.SetUnixFileMode(Freigaben, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.OtherRead);

        freigaben.Erteile("ablauf:b", "abc", "kate");

        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(Freigaben));
    }

    [Theory]
    [InlineData("{ kaputt", true)]
    [InlineData("""{ "fassung": 2, "freigaben": [ { "ablauf": "ablauf:a", "inhalt": "abc", "programm": "kate" } ] }""", false)]
    public void Beschaedigtes_und_Neueres_gibt_nichts_frei_und_Neueres_bleibt(string inhalt, bool ersetzt)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Freigaben)!);
        File.WriteAllText(Freigaben, inhalt);
        var freigaben = new FreigabenDatei(Freigaben, _warnungen.Add);

        Assert.False(freigaben.Gilt("ablauf:a", "abc", "kate"));
        freigaben.Erteile("ablauf:a", "abc", "kate");

        Assert.NotEmpty(_warnungen);
        Assert.Equal(ersetzt, freigaben.Gilt("ablauf:a", "abc", "kate"));
        Assert.Equal(!ersetzt, File.ReadAllText(Freigaben) == inhalt);
    }
}

/// <summary>Die Einstellungen der Abläufe und was „einsetzen“ der Befehlszeile antwortet.</summary>
public sealed class AblaufDienstTests : IDisposable
{
    private readonly string _ordner = Directory.CreateTempSubdirectory("ef-ablauf-").FullName;

    public void Dispose() => Directory.Delete(_ordner, recursive: true);

    [Theory]
    [InlineData("{}", true, 150, 10, 0)]
    [InlineData("""{ "ablaeufe": false, "ablaufNachTasteMs": 100, "ablaufHoechstdauerMinuten": 0 }""", false, 100, 0, 0)]
    [InlineData("""{ "ablaufNachTasteMs": 1000 }""", true, 1000, 10, 0)]
    [InlineData("""{ "ablaufNachTasteMs": 99, "ablaufHoechstdauerMinuten": -1 }""", true, 150, 10, 2)] // nie unter 100
    [InlineData("""{ "ablaufNachTasteMs": 1001 }""", true, 150, 10, 1)]
    public void Die_Einstellungen_haben_Vorgaben_und_Grenzen(
        string json, bool an, int ruhe, int minuten, int gemeldet)
    {
        var pfad = Path.Combine(_ordner, "k.json");
        File.WriteAllText(pfad, json);
        var warnungen = new List<string>();

        var einstellungen = Dienst.Optionen.Lade(pfad, warnungen.Add).Einstellungen();

        Assert.Equal(
            (an, TimeSpan.FromMilliseconds(ruhe), TimeSpan.FromMinutes(minuten), gemeldet),
            (einstellungen.Ablaeufe, einstellungen.AblaufNachTaste, einstellungen.AblaufHoechstdauer, warnungen.Count));
    }

    [Fact]
    public void Jeder_Ausgang_von_einsetzen_hat_eine_eigene_Antwort_und_nur_Fehlschlaege_einen_Grund()
    {
        var alle = Enum.GetValues<Anwendung.Einsetzausgang>();
        var antworten = alle.Select(Dienst.Befehle.Antwort).ToList();

        Assert.Equal(alle.Length, antworten.Distinct().Count());
        Assert.Equal(
            ["eingesetzt", "laeuft", "vorschau", "gestoppt", "verworfen"],
            antworten.Where(a => Dienst.Befehle.Grund(a) is null));
    }
}
