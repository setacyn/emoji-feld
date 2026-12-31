using System.Text.Json;
using EmojiFeld.Anwendung;
using EmojiFeld.Daten;
using EmojiFeld.Dienst;
using EmojiFeld.Kern;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Tests;

/// <summary>
/// „entwurf.json“ und „bearbeiten.json“ auf der Platte: nur für den Benutzer lesbar, nie stumm überschrieben, ohne
/// Entwurf keine Datei.
/// </summary>
public sealed class EntwurfDatenTests : IDisposable
{
    private const UnixFileMode NurIch = UnixFileMode.UserRead | UnixFileMode.UserWrite;

    private readonly string _wurzel = Directory.CreateTempSubdirectory("ef-w-").FullName;
    private readonly List<string> _warnungen = [];

    public void Dispose()
    {
        if (Directory.Exists(Ordner))
        {
            File.SetUnixFileMode(Ordner, NurIch | UnixFileMode.UserExecute);
        }

        Directory.Delete(_wurzel, recursive: true);
    }

    private string Ordner => Path.Combine(_wurzel, "state");

    private string Pfad => Path.Combine(Ordner, "entwurf.json");

    private EntwurfDatei Datei() => new(Pfad, _warnungen.Add);

    private static Entwurf Bearbeiten() => new(Titelziel.Bearbeiten, "datei:s.md#alt", "alt")
    {
        Titel = Editierpuffer.Aus("alt, neu", 3, 1),
        ImTitel = true,
        Zurueckgestellt = true,
        Inhalt = new(Herkunft.Ablauf, "text \"a\"")
        {
            Puffer = Editierpuffer.Aus("text \"a\"\n👨‍👩‍👧\tü `x`", 9, 0),
            Stand = "abc",
        },
    };

    // Die Felder, die ein Entwurf nach dem Neustart braucht; der Verlauf für Rückgängig gehört nicht dazu.
    private static object Stand(Entwurf e) => (
        e.Ziel, e.Bezug, e.Anfang, (e.Titel.Text, e.Titel.Cursor, e.Titel.Anker), e.ImTitel, e.Zurueckgestellt,
        e.Inhalt is { } i ? (i.Art, i.Anfang, i.Puffer.Text, i.Puffer.Cursor, i.Puffer.Anker, i.Stand) : default);

    [Fact]
    public void Was_gespeichert_wurde_kommt_nach_dem_Neustart_genauso_zurueck()
    {
        Entwurf[] alle =
        [
            Bearbeiten(),
            new(Titelziel.Umbenennen, "datei:a.txt", "a") { Titel = Editierpuffer.Am("b") },
            new(Titelziel.NeuerBaustein, null, "") { Titel = Editierpuffer.Am("x") },
            new(Titelziel.NeuerAblauf, "ablauf:a.ablauf#b", "") { Inhalt = new(Herkunft.Ablauf, "v") },
        ];

        foreach (var entwurf in alle)
        {
            Assert.True(Datei().Speichere(entwurf));

            var geladen = Datei().Lade();

            Assert.Null(geladen.Hinweis);
            Assert.Equal(Stand(entwurf), Stand(geladen.Entwurf!));
        }

        Assert.Empty(_warnungen);
    }

    [Fact]
    public void Ohne_Datei_gibt_es_keinen_Entwurf_und_keine_Meldung()
    {
        var geladen = Datei().Lade();

        Assert.Equal((null, null), (geladen.Entwurf, geladen.Hinweis));
        Assert.Empty(_warnungen);
    }

    [Fact]
    public void Der_Rueckgaengig_Verlauf_steht_nicht_in_der_Datei()
    {
        var puffer = Editierpuffer.Am("a").Wende(new(Pufferbefehl.Einfuegen) { Text = "GEHEIMNISVOLL" })
            .Wende(new(Pufferbefehl.Rueckgaengig));
        Assert.True(puffer.KannVor);

        Datei().Speichere(Bearbeiten() with { Inhalt = new(Herkunft.Datei, "a") { Puffer = puffer, Stand = "s" } });

        Assert.DoesNotContain("GEHEIMNISVOLL", File.ReadAllText(Pfad), StringComparison.Ordinal);
        Assert.False(Datei().Lade().Entwurf!.Inhalt!.Puffer.KannVor);
    }

    [Fact]
    public void Datei_und_Vorfassung_darf_nur_der_Benutzer_lesen_und_der_Ordner_ebenso()
    {
        var datei = Datei();
        datei.Speichere(Bearbeiten());
        datei.Speichere(Bearbeiten() with { Zurueckgestellt = false });

        Assert.Equal(NurIch, File.GetUnixFileMode(Pfad));
        Assert.Equal(NurIch, File.GetUnixFileMode(Pfad + ".vorher"));
        Assert.Equal(NurIch | UnixFileMode.UserExecute, File.GetUnixFileMode(Ordner));
    }

    [Fact]
    public void Ohne_Entwurf_bleiben_weder_Datei_noch_Vorfassung_noch_Rest()
    {
        var datei = Datei();
        datei.Speichere(Bearbeiten());
        datei.Speichere(Bearbeiten());
        File.WriteAllText(Pfad + ".neu", "Rest eines Absturzes");

        Assert.True(datei.Speichere(null));

        Assert.Empty(Directory.GetFiles(Ordner));
        Assert.True(Datei().Speichere(null)); // nichts da: auch gut
    }

    [Fact]
    public void Ohne_Ordner_ist_das_Entfernen_gelungen()
    {
        Assert.True(Datei().Speichere(null));
        Assert.False(Directory.Exists(Ordner));
    }

    // Die Datei liegt dann unter anderem Namen mit denselben Bytes da; überschrieben oder gelöscht ist nichts.
    private void Beiseitegelegt(string inhalt, string warum)
    {
        Directory.CreateDirectory(Ordner);
        File.WriteAllText(Pfad, inhalt);
        var datei = Datei();

        var geladen = datei.Lade();

        Assert.Null(geladen.Entwurf);
        Assert.NotNull(geladen.Hinweis);
        var beiseite = Assert.Single(Directory.GetFiles(Ordner));
        Assert.StartsWith(Pfad + "." + warum + "-", beiseite, StringComparison.Ordinal);
        Assert.Equal(inhalt, File.ReadAllText(beiseite));
        Assert.Single(_warnungen);

        // Danach wird wieder normal geschrieben, die beiseitegelegte Datei bleibt.
        Assert.True(datei.Speichere(Bearbeiten()));
        Assert.True(datei.Speichere(null));
        Assert.Equal(inhalt, File.ReadAllText(beiseite));
    }

    [Fact]
    public void Mit_einer_kaputten_Datei_geht_auch_ihre_Vorfassung_beiseite()
    {
        Directory.CreateDirectory(Ordner);
        File.WriteAllText(Pfad, "{ kaputt");
        File.WriteAllText(Pfad + ".vorher", "der letzte Stand");
        var datei = Datei();

        datei.Lade();
        Assert.True(datei.Speichere(Bearbeiten()));
        Assert.True(datei.Speichere(null));

        var vorfassung = Assert.Single(Directory.GetFiles(Ordner), f => f.StartsWith(Pfad + ".vorher.", StringComparison.Ordinal));
        Assert.Equal("der letzte Stand", File.ReadAllText(vorfassung));
    }

    [Theory]
    [InlineData("{ kaputt")]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("""{ "ziel": "Unbekannt" }""")]
    public void Eine_kaputte_Datei_wird_beiseitegelegt(string inhalt) => Beiseitegelegt(inhalt, "kaputt");

    private const string OhnePruefwert = """
        { "ziel": "Bearbeiten", "bezug": "x", "anfang": "a", "titel": { "text": "a" },
          "inhalt": { "art": "Datei", "anfang": "a", "puffer": { "text": "b" } } }
        """;

    [Theory]
    [InlineData("""{ "anfang": "a", "titel": { "text": "a" } }""")] // ohne Ziel
    [InlineData("""{ "ziel": "Bearbeiten", "bezug": "x", "anfang": "a", "titel": { "text": "a" } }""")] // ohne Text
    [InlineData(OhnePruefwert)]
    [InlineData("""{ "ziel": "Umbenennen", "anfang": "a", "titel": { "text": "b" } }""")] // ohne Bezug
    [InlineData("""{ "ziel": "NeuerBaustein", "anfang": "a", "titel": {} }""")] // Titel ohne Text
    [InlineData("""{ "ziel": "NeuerBaustein", "anfang": "a", "titel": { "text": "a" }, "inhalt": { "art": "Datei" } }""")]
    [InlineData("""{ "ziel": 99, "anfang": "a", "titel": { "text": "a" } }""")]
    public void Unvollstaendiges_ist_kaputt_und_wird_beiseitegelegt(string inhalt) => Beiseitegelegt(inhalt, "kaputt");

    [Fact]
    public void Eine_Datei_einer_neueren_Version_wird_beiseitegelegt() => Beiseitegelegt(
        """{ "fassung": 2, "etwas": "Neues" }""", "neuer");

    [Fact]
    public void Die_Meldung_zu_einer_kaputten_Datei_nennt_nichts_aus_ihr()
    {
        Directory.CreateDirectory(Ordner);
        File.WriteAllText(Pfad, """{ "anfang": "GEHEIMNIS" "x" }""");

        var geladen = Datei().Lade();

        Assert.DoesNotContain("GEHEIMNIS", geladen.Hinweis! + string.Concat(_warnungen), StringComparison.Ordinal);
    }

    [Fact]
    public void Eine_nicht_lesbare_Datei_wird_beiseitegelegt()
    {
        Directory.CreateDirectory(Ordner);
        File.WriteAllText(Pfad, "x");
        File.SetUnixFileMode(Pfad, UnixFileMode.None);

        var geladen = Datei().Lade();

        Assert.NotNull(geladen.Hinweis);
        var beiseite = Assert.Single(Directory.GetFiles(Ordner));
        Assert.StartsWith(Pfad + ".kaputt-", beiseite, StringComparison.Ordinal);
    }

    [Fact]
    public void Laesst_sie_sich_nicht_beiseitelegen_wird_nichts_mehr_geschrieben()
    {
        Directory.CreateDirectory(Ordner);
        File.WriteAllText(Pfad, "{ kaputt");
        File.SetUnixFileMode(Ordner, UnixFileMode.UserRead | UnixFileMode.UserExecute); // nichts anlegen oder umbenennen
        var datei = Datei();

        var geladen = datei.Lade();
        File.SetUnixFileMode(Ordner, NurIch | UnixFileMode.UserExecute);

        Assert.Contains("nicht gespeichert", geladen.Hinweis, StringComparison.Ordinal);
        Assert.False(datei.Speichere(Bearbeiten()));
        Assert.False(datei.Speichere(null));
        Assert.Equal("{ kaputt", File.ReadAllText(Pfad));
    }

    [Fact]
    public void Scheitert_das_Schreiben_bleibt_die_Datei_und_der_Grund_steht_im_Protokoll()
    {
        var datei = Datei();
        datei.Speichere(Bearbeiten());
        var vorher = File.ReadAllBytes(Pfad);
        File.SetUnixFileMode(Ordner, UnixFileMode.UserRead | UnixFileMode.UserExecute);

        Assert.False(datei.Speichere(Bearbeiten() with { Zurueckgestellt = false }));

        File.SetUnixFileMode(Ordner, NurIch | UnixFileMode.UserExecute);
        Assert.Equal(vorher, File.ReadAllBytes(Pfad));
        Assert.Single(_warnungen);
    }

    // ---- „extern öffnen“ ----

    [Theory]
    [InlineData("\"extern\"", Bearbeitungsart.Extern, 0)]
    [InlineData("\"Feld\"", Bearbeitungsart.Feld, 0)]
    [InlineData("\"nebenan\"", Bearbeitungsart.Feld, 1)]
    [InlineData("null", Bearbeitungsart.Feld, 1)]
    public void Die_Einstellung_bearbeiten_kennt_feld_und_extern(string wert, Bearbeitungsart art, int warnungen)
    {
        var pfad = Path.Combine(_wurzel, "emoji-feld.json");
        File.WriteAllText(pfad, $$"""{ "bearbeiten": {{wert}} }""");

        var optionen = Optionen.Lade(pfad, _warnungen.Add);

        Assert.Equal(art, optionen.Einstellungen().Bearbeiten);
        Assert.Equal(warnungen, _warnungen.Count);
    }

    private string Wahlpfad => Path.Combine(Ordner, "bearbeiten.json");

    private BearbeitenDatei Wahl() => new(Wahlpfad, _warnungen.Add);

    [Theory]
    [InlineData(Bearbeitungsart.Extern)]
    [InlineData(Bearbeitungsart.Feld)]
    public void Die_Wahl_wird_gemerkt(Bearbeitungsart art)
    {
        Assert.Null(Wahl().Lade());

        Wahl().Speichere(art);

        Assert.Equal(art, Wahl().Lade());
        using var baum = JsonDocument.Parse(File.ReadAllText(Wahlpfad));
        Assert.Equal(art.ToString(), baum.RootElement.GetProperty("bearbeiten").GetString());
    }

    [Fact]
    public void Ohne_Wahl_entfaellt_die_Datei()
    {
        var datei = Wahl();
        datei.Speichere(Bearbeitungsart.Extern);

        datei.Speichere(null);

        Assert.False(File.Exists(Wahlpfad));
        datei.Speichere(null);
    }

    [Theory]
    [InlineData("{ kaputt", true)]
    [InlineData("""{ "fassung": 2, "bearbeiten": "Extern" }""", false)]
    [InlineData("""{ "bearbeiten": 7 }""", false)]
    public void Kaputtes_und_Neueres_gilt_nicht_und_bleibt_erhalten(string inhalt, bool kaputt)
    {
        Directory.CreateDirectory(Ordner);
        File.WriteAllText(Wahlpfad, inhalt);
        var datei = Wahl();

        Assert.Null(datei.Lade());

        var alle = Directory.GetFiles(Ordner);
        Assert.Equal(inhalt, File.ReadAllText(Assert.Single(alle)));
        Assert.Equal(kaputt, alle[0] != Wahlpfad);
    }
}
