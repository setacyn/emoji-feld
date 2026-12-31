using EmojiFeld.Anwendung;
using EmojiFeld.Daten;
using EmojiFeld.Kern;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Tests;

/// <summary>
/// Zusagen an den Grenzen: beschädigte und verlinkte Dateien, Dateirechte, unbrauchbare Werte.
/// </summary>
public sealed class BausteinOffenTests : IDisposable
{
    private readonly string _ordner = Directory.CreateTempSubdirectory("ef-o-").FullName;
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

    [Theory]
    [InlineData("""{ "fassung": "2", "tasten": {} }""")]
    [InlineData("""{ "fassung": 2.5, "tasten": {} }""")]
    [InlineData("""{ "tasten": { "g": "Hallo" } }""")]
    [InlineData("""{ "tasten": [ { "g": "Hallo" } ] }""")]
    [InlineData("""{ "verweise": {}, "tasten": {} }""")]
    public void Eine_als_beschaedigt_gemeldete_Datei_bleibt_wie_sie_ist(string inhalt)
    {
        Schreibe("Emoji-Feld/bausteine.json", inhalt);
        var (verzeichnis, ablage) = Beide();
        Assert.Contains("beschädigt", verzeichnis.Lies().Hinweis, StringComparison.Ordinal);

        var gespeichert = ablage.Belege(Taste("k"), new Tasteninhalt(null, "K"));

        Assert.False(gespeichert.Ok);
        Assert.Equal(inhalt, File.ReadAllText(Json));
    }

    [Fact]
    public void Eine_verlinkte_Einstellungsdatei_bleibt_ein_Link()
    {
        Schreibe("ablage/bausteine.json", """{ "tasten": {} }""");
        Directory.CreateDirectory(Pfad("Emoji-Feld"));
        File.CreateSymbolicLink(Json, Pfad("ablage/bausteine.json"));
        var (_, ablage) = Beide();

        Assert.True(ablage.Belege(Taste("k"), new Tasteninhalt(null, "K")).Ok);

        Assert.NotNull(new FileInfo(Json).LinkTarget);
        Assert.Contains("\"K\"", File.ReadAllText(Pfad("ablage/bausteine.json")), StringComparison.Ordinal);
    }

    [Fact]
    public void Aenderungen_am_Ziel_einer_verlinkten_Einstellungsdatei_gelten_beim_naechsten_Lesen()
    {
        Schreibe("ablage/bausteine.json", """{ "tasten": { "g": { "text": "alt" } } }""");
        Directory.CreateDirectory(Pfad("Emoji-Feld"));
        File.CreateSymbolicLink(Json, Pfad("ablage/bausteine.json"));
        var (verzeichnis, _) = Beide();

        Schreibe("ablage/bausteine.json", """{ "tasten": { "h": { "text": "neu und länger" } } }""");

        Assert.NotNull(verzeichnis.Lies().Tasten.Finde(Taste("h"), Kuerzelmodus.Alle));
    }

    [Fact]
    public void Neu_an_einer_verlinkten_Sammlung_schreibt_in_ihr_Ziel()
    {
        Schreibe("ablage/s.md", "=== A\nx\n");
        Directory.CreateDirectory(Pfad("Emoji-Feld/bausteine"));
        File.CreateSymbolicLink(Pfad("Emoji-Feld/bausteine/s.md"), Pfad("ablage/s.md"));
        var (verzeichnis, ablage) = Beide();

        Assert.True(ablage.LegeAn("Neu", verzeichnis.Lies().Finde("datei:s.md#A")).Ok);

        Assert.NotNull(new FileInfo(Pfad("Emoji-Feld/bausteine/s.md")).LinkTarget);
        Assert.Equal("=== A\nx\n\n=== Neu\n", File.ReadAllText(Pfad("ablage/s.md")));
    }

    [Fact]
    public void Enger_gesetzte_Dateirechte_bleiben_beim_Speichern()
    {
        Schreibe("Emoji-Feld/bausteine.json", """{ "tasten": {} }""");
        File.SetUnixFileMode(Json, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        var (_, ablage) = Beide();

        Assert.True(ablage.Belege(Taste("k"), new Tasteninhalt(null, "K")).Ok);

        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(Json));
    }

    [Fact]
    public void Laesst_sich_eine_Vorlage_nicht_uebernehmen_bleibt_keine_halbe_Kopie()
    {
        Schreibe("Emoji-Feld/bausteine.json", "{ kaputt");
        var (verzeichnis, ablage) = Beide();
        var vorlage = verzeichnis.Lies().Finde("vorlage:datum")!;

        var erster = ablage.Datei(vorlage);
        var zweiter = ablage.Datei(vorlage);

        Assert.False(erster.Ok || zweiter.Ok);
        Assert.False(File.Exists(Pfad("Emoji-Feld/bausteine/Eigene.md")));
    }

    [Fact]
    public void E_im_Zahnrad_bearbeitet_auch_ohne_Suche()
    {
        const int TasteE = 18;
        var welt = new Attrappe();
        welt.Belegung[TasteE] = "e";
        var baustein = new Baustein("datei:a", "A", "", Herkunft.Datei);
        welt.Bestand = new Bausteinbestand(
            new[] { baustein }.ToDictionary(b => b.Schluessel),
            new Belegungstafel([KeyValuePair.Create(new Kuerzel("g", false), "datei:a")]));
        welt.Beschriftung[34] = "g";
        welt.Texte["datei:a"] = Ergebnis<string>.Gut("a\nb");
        welt.NurAussen["datei:a"] = Aussengrund.ZuGross; // der Aufruf draußen ist zu sehen
        var feld = Offen(welt, Tippmodus.Durchreichen);
        feld.Taste(1, Tastencodes.StrgLinks, gedrueckt: true);
        feld.Taste(1, 34, gedrueckt: true); // Vorschau
        feld.Taste(1, 34, gedrueckt: false);
        feld.Taste(1, Tastencodes.StrgLinks, gedrueckt: false);
        feld.Taste(1, Tastencodes.F2, gedrueckt: true);
        Assert.True(feld.Stand.Menue);

        feld.Taste(2, TasteE, gedrueckt: true);

        Assert.Equal(["editor /daten/datei:a"], welt.Getan);
        Assert.DoesNotContain(welt.Weitergereicht, t => t.Code == TasteE);
    }

    [Fact]
    public void Ein_Text_ohne_Platzhalter_kommt_Zeichen_fuer_Zeichen_an()
    {
        const string Text = "a\uFDD0bc";
        var welt = new Attrappe();
        var baustein = new Baustein("datei:a", "A", "", Herkunft.Datei);
        welt.Bestand = new Bausteinbestand(
            new[] { baustein }.ToDictionary(b => b.Schluessel),
            new Belegungstafel([KeyValuePair.Create(new Kuerzel("g", false), "datei:a")]));
        welt.Beschriftung[34] = "g";
        welt.Texte["datei:a"] = Textpruefung.Pruefe(Text);
        var feld = Offen(welt, Tippmodus.Suchen);

        feld.Taste(1, Tastencodes.StrgLinks, gedrueckt: true);
        feld.Taste(1, 34, gedrueckt: true);

        Assert.Equal([Text], welt.Eingesetzt);
        Assert.DoesNotContain(welt.Weitergereicht, t => t.Code == Tastencodes.Links);
    }

    [Fact]
    public void Ein_leerer_Eintrag_unter_den_Stichwoertern_stoert_die_Suche_nicht()
    {
        Schreibe("Emoji-Feld/bausteine.json", """{ "angaben": { "vorlage:datum": { "stichworte": [ null ] } } }""");
        var (verzeichnis, _) = Beide();

        var treffer = Bausteinsuche.Finde(verzeichnis.Lies().Bausteine.Values, "datum");

        Assert.NotEmpty(treffer.Treffer);
    }

    [Fact]
    public void Ein_unbrauchbarer_Pfad_in_einem_Verweis_nimmt_die_uebrigen_Bausteine_nicht_mit()
    {
        Schreibe("Emoji-Feld/bausteine.json", """{ "verweise": [ { "id": "v", "datei": "a\u0000b" } ] }""");
        var verzeichnis = new Bausteinverzeichnis(Pfad("Emoji-Feld"), p => p, _warnungen.Add);

        var bestand = verzeichnis.Lies();

        Assert.NotNull(bestand.Finde("vorlage:datum"));
    }

    private static Feldsteuerung Offen(Attrappe welt, Tippmodus tippen)
    {
        var einstellungen = new Feldeinstellungen(
            Beispiele.Klein, 5, 3, TimeSpan.FromMilliseconds(400), TimeSpan.FromMilliseconds(40), Tastencodes.Punkt,
            tippen)
        {
            Bausteine = true,
        };
        var feld = new Feldsteuerung(welt.Ausgaenge(), einstellungen, new Feldmass(40, Beispiele.Klein), new Uhr());
        Assert.True(feld.Starte().Ok);
        feld.TextfeldAktiviert();
        Assert.Equal(Umschaltergebnis.Geoeffnet, feld.Umschalten());
        return feld;
    }
}
