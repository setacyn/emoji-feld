using EmojiFeld.Anwendung;
using EmojiFeld.Kern;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Tests;

/// <summary>
/// Bedienwege der Bausteine an ihren Rändern: Aktionen der Liste, Menüpunkte, Rückfrage mit der Maus, Rollen der
/// Vorschau und was beim Schließen oder Fokuswechsel verfällt.
/// </summary>
public sealed class BausteinBedienTests
{
    private const int TasteE = 18;
    private const int TasteG = 34;
    private const int TasteC = 46;
    private const string Lang = "eins\nzwei\ndrei\nvier\nfünf\nsechs\nsieben\nacht\nneun\nzehn";

    private static readonly Feldmass Mass = new(40, Beispiele.Klein) { Knoepfe = true };

    private readonly Attrappe _welt = new();
    private readonly Uhr _uhr = new();
    private Feldsteuerung _feld;

    public BausteinBedienTests()
    {
        _welt.Beschriftung[TasteG] = "g";
        _welt.Beschriftung[TasteC] = "c";
        _welt.Belegung[TasteE] = "e";
        var lang = new Baustein("datei:lang", "Auftrag", "", Herkunft.Datei);
        var kurz = new Baustein("datei:kurz", "Kurz", "", Herkunft.Datei);
        _welt.Bestand = new Bausteinbestand(
            new[] { lang, kurz }.ToDictionary(b => b.Schluessel),
            new Belegungstafel([KeyValuePair.Create(new Kuerzel("g", false), "datei:lang")]));
        _welt.Texte["datei:lang"] = Ergebnis<string>.Gut(Lang);
        _welt.Texte["datei:kurz"] = Ergebnis<string>.Gut("kurz");
        _feld = Baue();
    }

    private Feldsteuerung Baue(Feldausgaenge? ausgaenge = null)
    {
        var einstellungen = new Feldeinstellungen(
            Beispiele.Klein, 5, 3, TimeSpan.FromMilliseconds(400), TimeSpan.FromMilliseconds(40), Tastencodes.Punkt,
            Tippmodus.Suchen)
        {
            Bausteine = true,
        };
        var feld = new Feldsteuerung(ausgaenge ?? _welt.Ausgaenge(), einstellungen, Mass, _uhr);
        Assert.True(feld.Starte().Ok);
        return feld;
    }

    private void Offen()
    {
        _feld.TextfeldAktiviert();
        Assert.Equal(Umschaltergebnis.Geoeffnet, _feld.Umschalten());
    }

    private void Tippe(params int[] codes)
    {
        foreach (var code in codes)
        {
            _feld.Taste(1, code, gedrueckt: true);
            _feld.Taste(2, code, gedrueckt: false);
        }
    }

    private void Mit(int haltetaste, params int[] codes)
    {
        _feld.Taste(1, haltetaste, gedrueckt: true);
        Tippe(codes);
        _feld.Taste(2, haltetaste, gedrueckt: false);
    }

    private void Strg(params int[] codes) => Mit(Tastencodes.StrgLinks, codes);

    private void Klicke(Zielart art, int index = 0)
    {
        var plaetze = _welt.Blattbild is { } blatt ? Mass.Blattplaetze(blatt) : Mass.Ordne(_welt.Rasterbild!);
        var feld = plaetze.First(p => p.Art == art && p.Index == index).Feld;
        _feld.Klick(feld.X + (feld.Breite / 2.0), feld.Y + (feld.Hoehe / 2.0));
    }

    private void Waehle(string schluessel)
    {
        Offen();
        Strg(Tastencodes.Tab, Tastencodes.Tab, Tastencodes.Tab);
        Assert.Equal("Bausteine", _feld.Stand.Ansicht);
        Runter(() => _welt.Rasterbild!.Gewaehlt!.Schluessel == schluessel);
    }

    private void Menuepunkt(Menuewahl wahl) => Runter(() => _welt.Menuebild!.Gewaehlt.Wahl == wahl);

    // Pfeil runter, bis die Bedingung gilt; die Grenze verhindert ein endloses Suchen.
    private void Runter(Func<bool> erreicht)
    {
        for (var i = 0; !erreicht(); i++)
        {
            Assert.True(i < 20, "Der Eintrag steht nicht in der Liste");
            Tippe(Tastencodes.Runter);
        }
    }

    // ---- „＋ Neu“ und „Ordner öffnen“ sind Aktionen, keine Bausteine ----

    [Theory]
    [InlineData("aktion:neu")]
    [InlineData("aktion:ordner")]
    public void Eine_Aktion_laesst_sich_weder_anheften_noch_im_Zahnrad_oeffnen(string aktion)
    {
        Waehle(aktion);

        Strg(Tastencodes.Enter);
        Tippe(Tastencodes.F2);
        Klicke(Zielart.Favorit);
        Klicke(Zielart.Zahnrad, -1);

        Assert.Empty(_welt.Verlauf.Favoriten);
        Assert.False(_feld.Stand.Menue);
        Assert.Empty(_welt.Getan);
    }

    [Theory]
    [InlineData("aktion:ordner", "ordner /daten", false)]
    [InlineData("aktion:neu", "lege an Neuer Baustein bei -", true)]
    public void Enter_auf_einer_Aktion_fuehrt_sie_aus_und_setzt_nichts_ein(string aktion, string getan, bool offen)
    {
        Waehle(aktion);

        Tippe(Tastencodes.Enter);

        if (aktion == "aktion:neu")
        {
            Assert.Empty(_welt.Getan); // erst der Editor, geschrieben wird beim Speichern
            Strg(Tastencodes.Enter);
        }

        Assert.Equal([getan], _welt.Getan);
        Assert.Equal(offen, _feld.Stand.Offen);
        Assert.Empty(_welt.Eingesetzt);
    }

    [Fact]
    public void Startet_der_Editor_nicht_bleibt_das_Feld_offen_und_nennt_es()
    {
        _feld = Baue(_welt.Ausgaenge() with { Editor = new OhneEditor() });
        _welt.NurAussen["datei:kurz"] = Aussengrund.ZuGross; // nur dann wird er gestartet
        Waehle("datei:kurz");

        Tippe(Tastencodes.F2, TasteE);

        Assert.True(_feld.Stand.Offen);
        Assert.False(_feld.Stand.Menue);
        Assert.Contains("startet nicht", _welt.Meldung, StringComparison.Ordinal);
    }

    // ---- Menüpunkte mit der Tastatur ----

    [Fact]
    public void Vorschau_im_Zahnrad_zeigt_auch_kurze_Texte_und_Enter_setzt_sie_ein()
    {
        Waehle("datei:kurz");
        Tippe(Tastencodes.F2);
        Menuepunkt(Menuewahl.Vorschau);

        Tippe(Tastencodes.Enter);
        Assert.Equal("kurz", _welt.Vorschaubild!.Text);
        Assert.Empty(_welt.Eingesetzt);
        Tippe(Tastencodes.Enter);

        Assert.Equal(["kurz"], _welt.Eingesetzt);
    }

    [Fact]
    public void Taste_loesen_und_Text_bearbeiten_wirken_auch_mit_Enter()
    {
        _welt.NurAussen["datei:lang"] = Aussengrund.ZuGross; // der Weg nach außen
        Waehle("datei:lang");
        Tippe(Tastencodes.F2);
        Menuepunkt(Menuewahl.TasteLoesen);
        Tippe(Tastencodes.Enter);
        Tippe(Tastencodes.F2);
        Menuepunkt(Menuewahl.Bearbeiten);
        Tippe(Tastencodes.Enter);

        Assert.Equal(["loese g", "editor /daten/datei:lang"], _welt.Getan);
    }

    [Fact]
    public void Das_Rad_laeuft_im_Zahnrad_rundum()
    {
        Waehle("datei:kurz");
        Tippe(Tastencodes.F2);
        var (erster, letzter) = (_welt.Menuebild!.Gewaehlt.Wahl, _welt.Menuebild.Punkte[^1].Wahl);

        _feld.Rollen(-3);
        Assert.Equal(letzter, _welt.Menuebild.Gewaehlt.Wahl);
        _feld.Rollen(1);

        Assert.Equal(erster, _welt.Menuebild.Gewaehlt.Wahl);
    }

    // ---- Vorschau rollen (drei sichtbare Zeilen, zehn Zeilen Text) ----

    [Theory]
    [InlineData(new[] { Tastencodes.BildRunter }, 2)]
    [InlineData(new[] { Tastencodes.BildRunter, Tastencodes.BildHoch }, 0)]
    [InlineData(new[] { Tastencodes.Ende }, 7)]
    [InlineData(new[] { Tastencodes.Ende, Tastencodes.Runter }, 7)]
    [InlineData(new[] { Tastencodes.Ende, Tastencodes.Pos1 }, 0)]
    [InlineData(new[] { Tastencodes.Hoch }, 0)]
    public void Die_Vorschau_rollt_seitenweise_und_bleibt_im_Text(int[] tasten, int erste)
    {
        Offen();
        Strg(TasteG);

        Tippe(tasten);

        Assert.Equal(erste, _welt.Vorschaubild!.ErsteZeile);
        Assert.Empty(_welt.Eingesetzt);
    }

    // ---- Rückfrage mit der Maus ----

    private void BelegeRiskant()
    {
        Waehle("datei:kurz");
        Tippe(Tastencodes.F2, Tastencodes.Enter, TasteC);
        Assert.NotNull(_welt.Tastenbild!.Frage);
    }

    [Fact]
    public void Nein_nimmt_die_Rueckfrage_zurueck_ohne_zu_speichern()
    {
        BelegeRiskant();

        Klicke(Zielart.Zurueck, 1);

        Assert.Null(_welt.Tastenbild!.Frage);
        Assert.Empty(_welt.Getan);
    }

    [Fact]
    public void Ja_speichert_die_gefragte_Taste()
    {
        BelegeRiskant();

        Klicke(Zielart.Einsetzen);

        Assert.Equal(["belege c datei:kurz"], _welt.Getan);
        Assert.Equal("Strg+c gehört jetzt „Kurz“.", _welt.Meldung);
    }

    // ---- Eine Taste ohne Ziel ----

    [Fact]
    public void Eine_Taste_deren_Baustein_fehlt_meldet_das_und_geht_nicht_ins_Programm()
    {
        _welt.Bestand = new Bausteinbestand(
            new Dictionary<string, Baustein>(),
            new Belegungstafel([KeyValuePair.Create(new Kuerzel("g", false), "datei:weg")]));
        Offen();

        Strg(TasteG);

        Assert.Empty(_welt.Eingesetzt);
        Assert.Contains("nicht (mehr) gibt", _welt.Meldung, StringComparison.Ordinal);
        Assert.DoesNotContain(_welt.Weitergereicht, t => t.Code == TasteG);
        Assert.True(_feld.Stand.Offen);
    }

    // ---- Nichts überlebt das Schließen: der „zweite Druck“ gilt nur für die sichtbare Vorschau ----

    public static TheoryData<string> Wege() => ["umschalten", "esc", "fokus", "neues Textfeld", "Fehler"];

    [Theory]
    [MemberData(nameof(Wege))]
    public void Nach_dem_Schliessen_zeigt_der_naechste_Druck_wieder_nur_die_Vorschau(string weg)
    {
        Offen();
        Strg(TasteG);
        Assert.True(_feld.Stand.Vorschau);

        Schliesse(weg);
        Assert.Equal((false, false), (_feld.Stand.Offen, _feld.Stand.Vorschau));
        Offen();
        Strg(TasteG);

        Assert.True(_feld.Stand.Vorschau);
        Assert.Empty(_welt.Eingesetzt);
    }

    private void Schliesse(string weg)
    {
        Action tun = weg switch
        {
            "umschalten" => () => _feld.Umschalten(),
            "esc" => () => Tippe(Tastencodes.Esc, Tastencodes.Esc),
            "fokus" => _feld.TextfeldDeaktiviert,
            "neues Textfeld" => _feld.TextfeldAktiviert,
            _ => _feld.Abbrechen,
        };
        tun();
    }

    [Fact]
    public void Wird_das_Feld_zum_Passwortfeld_setzt_die_offene_Vorschau_nichts_mehr_ein()
    {
        Offen();
        Strg(TasteG);

        _feld.Inhaltstyp(passwort: true);
        Tippe(Tastencodes.Enter);
        Strg(TasteG);

        Assert.Empty(_welt.Eingesetzt);
        Assert.Equal(Umschaltergebnis.Passwortfeld, _feld.Umschalten());
    }

    private sealed class OhneEditor : IEditor
    {
        public bool Oeffne(string datei) => false;

        public bool OeffneOrdner(string ordner) => false;
    }
}
