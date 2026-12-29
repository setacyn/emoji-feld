using EmojiFeld.Anwendung;
using EmojiFeld.Kern;

namespace EmojiFeld.Tests;

public sealed class AnwendungTests
{
    private const int TasteA = 30;
    private const int TasteKomma = 51;
    private readonly Attrappe _welt = new();
    private readonly Uhr _uhr = new();
    private Feldsteuerung _feld;

    public AnwendungTests()
    {
        _feld = Baue(Tippmodus.Suchen);
    }

    private Feldsteuerung Baue(
        Tippmodus tippen,
        int zuletztAnzahl = 5,
        Reihenfolge reihenfolge = Reihenfolge.BeimOeffnen,
        bool leertasteVerschlucken = false)
    {
        var einstellungen = new Feldeinstellungen(
            Beispiele.Klein, zuletztAnzahl, 3, TimeSpan.FromMilliseconds(400), TimeSpan.FromMilliseconds(40), Tastencodes.Punkt, tippen)
        {
            Reihenfolge = reihenfolge,
            LeertasteVerschlucken = leertasteVerschlucken,
        };
        var ausgaenge = new Feldausgaenge(
            _welt, _welt, _welt, _welt, _welt, _welt, _welt, _welt, _welt, _welt);
        var feld = new Feldsteuerung(ausgaenge, einstellungen, new Feldmass(40, Beispiele.Klein), _uhr);
        Assert.True(feld.Starte().Ok);
        return feld;
    }

    private void ImTextfeld()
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

    private (string Ansicht, int Abschnitt, int Index) Stelle => (_feld.Stand.Ansicht, _feld.Stand.Abschnitt, _feld.Stand.Index);

    [Fact]
    public void Ohne_Textfeld_startet_die_Ersatzauswahl()
    {
        Assert.Equal(Umschaltergebnis.Ersatz, _feld.Umschalten());
        Assert.Equal((1, 0), (_welt.Ersatzstarts, _welt.Griffe));
        Assert.Null(_welt.Sichtbar);
    }

    [Fact]
    public void Im_Passwortfeld_gibt_es_kein_Feld_und_keinen_Griff()
    {
        _feld.TextfeldAktiviert();
        _feld.Inhaltstyp(passwort: true);

        Assert.Equal(Umschaltergebnis.Passwortfeld, _feld.Umschalten());
        Assert.Equal((0, 0), (_welt.Griffe, _welt.Ersatzstarts));
        Assert.Null(_welt.Sichtbar);
    }

    [Fact]
    public void Wird_das_Feld_zum_Passwortfeld_schliesst_es()
    {
        ImTextfeld();
        _feld.Inhaltstyp(passwort: true);

        Assert.False(_feld.Stand.Offen);
    }

    [Fact]
    public void Der_Griff_kommt_erst_beim_Oeffnen_und_nur_einmal_je_Textfeld()
    {
        _feld.TextfeldAktiviert();
        Assert.Equal(0, _welt.Griffe);

        _feld.Umschalten();
        Assert.Equal(Umschaltergebnis.Geschlossen, _feld.Umschalten());
        _feld.Umschalten();
        Assert.Equal(1, _welt.Griffe);

        _feld.TextfeldDeaktiviert();
        ImTextfeld();
        Assert.Equal(2, _welt.Griffe);
    }

    [Fact]
    public void Enter_setzt_ein_merkt_sich_das_und_das_Feld_bleibt()
    {
        ImTextfeld();

        Tippe(Tastencodes.Enter, Tastencodes.Rechts, Tastencodes.Rechts, Tastencodes.Enter);

        Assert.Equal(["e0", "e2"], _welt.Eingesetzt);
        Assert.Equal(["e2", "e0"], _welt.Verlauf.Zuletzt);
        Assert.True(_feld.Stand.Offen);
        Assert.Empty(_welt.Weitergereicht);
    }

    [Fact]
    public void Das_neu_geoeffnete_Feld_beginnt_in_der_Senke()
    {
        ImTextfeld();
        Tippe(Tastencodes.Rechts, Tastencodes.Rechts, Tastencodes.Enter, Tastencodes.Esc);

        _feld.Umschalten();
        Assert.Equal(("Senke", 0, 0), Stelle);
        Tippe(Tastencodes.Enter);

        Assert.Equal(["e2", "e2"], _welt.Eingesetzt);
    }

    [Fact]
    public void Buchstaben_suchen_und_Enter_setzt_den_Treffer_ein()
    {
        ImTextfeld();
        _welt.Belegung[TasteA] = "z";
        _welt.Belegung[17] = "w";

        Tippe(TasteA, 17);

        Assert.Equal("Suche", _feld.Stand.Ansicht);
        Tippe(Tastencodes.Enter);
        Assert.Equal(["f0"], _welt.Eingesetzt);
        Assert.Empty(_welt.Weitergereicht);
    }

    [Fact]
    public void Ruecktaste_loescht_in_der_Suche_und_geht_bei_leerer_ins_Programm()
    {
        ImTextfeld();
        _welt.Belegung[TasteA] = "f";
        Tippe(TasteA, Tastencodes.Ruecktaste);

        Assert.Equal("Emojis", _feld.Stand.Ansicht);
        Assert.Empty(_welt.Weitergereicht);

        Tippe(Tastencodes.Ruecktaste);
        Assert.False(_feld.Stand.Offen);
        Assert.Equal([(14, true), (14, false)], _welt.Weitergereicht);
    }

    [Theory]
    [InlineData(Tastencodes.Esc, false)]
    [InlineData(Tastencodes.Esc, true)]
    [InlineData(Tastencodes.Leertaste, true)]
    public void Esc_und_auf_Wunsch_die_Leertaste_schliessen_und_werden_verschluckt(int code, bool verschlucken)
    {
        _feld = Baue(Tippmodus.Suchen, leertasteVerschlucken: verschlucken);
        ImTextfeld();

        Tippe(code);

        Assert.False(_feld.Stand.Offen);
        Assert.Null(_welt.Sichtbar);
        Assert.Empty(_welt.Weitergereicht);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Die_Leertaste_schliesst_und_kommt_an_auch_aus_der_Suche_mit_Druck_und_Loslassen(bool suche)
    {
        ImTextfeld();

        if (suche)
        {
            _welt.Belegung[TasteA] = "z";
            Tippe(TasteA);
        }

        Tippe(Tastencodes.Leertaste);

        Assert.False(_feld.Stand.Offen);
        Assert.Equal([(Tastencodes.Leertaste, true), (Tastencodes.Leertaste, false)], _welt.Weitergereicht);
    }

    [Fact]
    public void Ein_Satzzeichen_schliesst_und_kommt_an_und_danach_alles()
    {
        ImTextfeld();

        Tippe(TasteKomma, Tastencodes.Enter, Tastencodes.Esc);

        Assert.False(_feld.Stand.Offen);
        Assert.Equal(
            [(TasteKomma, true), (TasteKomma, false), (28, true), (28, false), (1, true), (1, false)], _welt.Weitergereicht);
    }

    [Fact]
    public void Im_Durchreichen_schliesst_auch_ein_Buchstabe_und_kommt_an()
    {
        _feld = Baue(Tippmodus.Durchreichen);
        ImTextfeld();

        Tippe(TasteA);

        Assert.False(_feld.Stand.Offen);
        Assert.Equal([(TasteA, true), (TasteA, false)], _welt.Weitergereicht);
    }

    [Fact]
    public void Das_Loslassen_folgt_dem_Druck_auch_wenn_das_Feld_inzwischen_zu_ist()
    {
        ImTextfeld();
        _feld.Taste(1, Tastencodes.Enter, gedrueckt: true); // verbraucht
        _feld.Taste(2, TasteKomma, gedrueckt: true); // schließt, durchgereicht
        _feld.Taste(3, Tastencodes.Enter, gedrueckt: false);
        _feld.Taste(4, TasteKomma, gedrueckt: false);

        Assert.Equal([(TasteKomma, true), (TasteKomma, false)], _welt.Weitergereicht);
    }

    [Fact]
    public void Zusatztasten_allein_lassen_das_Feld_offen_und_haengen_nicht()
    {
        ImTextfeld();

        Tippe(Tastencodes.UmschaltLinks, Tastencodes.StrgLinks, Tastencodes.AltLinks, Tastencodes.MetaLinks);

        Assert.True(_feld.Stand.Offen);
        Assert.Equal(4, _welt.Weitergereicht.Count(t => t.Gedrueckt));
        Assert.Equal(4, _welt.Weitergereicht.Count(t => !t.Gedrueckt));
    }

    [Fact]
    public void Strg_V_schliesst_und_geht_ins_Programm()
    {
        ImTextfeld();
        _feld.Taste(1, Tastencodes.StrgLinks, gedrueckt: true);
        _feld.Taste(2, 47, gedrueckt: true);

        Assert.False(_feld.Stand.Offen);
        Assert.Equal([(29, true), (47, true)], _welt.Weitergereicht);
    }

    [Fact]
    public void Meta_Punkt_schliesst_auch_wenn_Meta_schon_vor_dem_Griff_gedrueckt_war()
    {
        ImTextfeld();
        _feld.Modifikatoren(new Modifikatoren(64, 0, 0, 0));

        Tippe(Tastencodes.Punkt);

        Assert.False(_feld.Stand.Offen);
        Assert.Empty(_welt.Weitergereicht);
        Assert.Equal(64u, _welt.Modifikator.Gedrueckt);
    }

    [Fact]
    public void Strg_Enter_heftet_an_und_loest_wieder()
    {
        ImTextfeld();
        Mit(Tastencodes.StrgLinks, Tastencodes.Enter);

        Assert.Equal(["e0"], _welt.Verlauf.Favoriten);
        Assert.Equal(("Emojis", 0, 0), Stelle);
        Assert.Empty(_welt.Eingesetzt);

        Mit(Tastencodes.StrgLinks, Tastencodes.Enter);
        Assert.Empty(_welt.Verlauf.Favoriten);
    }

    [Fact]
    public void Angeheftetes_steht_beim_naechsten_Oeffnen_ganz_oben()
    {
        ImTextfeld();
        Tippe(Tastencodes.Rechts, Tastencodes.Enter, Tastencodes.Rechts);
        Mit(Tastencodes.StrgLinks, Tastencodes.Enter);
        Tippe(Tastencodes.Esc);

        _feld.Umschalten();
        Tippe(Tastencodes.Enter);

        Assert.Equal(["e1", "e2"], _welt.Eingesetzt);
    }

    [Fact]
    public void Umschalt_Enter_waehlt_den_Hautton_und_er_bleibt_gemerkt()
    {
        ImTextfeld();
        Tippe(Tastencodes.Rechts);
        Mit(Tastencodes.UmschaltLinks, Tastencodes.Enter);
        Assert.Equal("Toene", _feld.Stand.Ansicht);

        Tippe(Tastencodes.Rechts, Tastencodes.Enter);

        Assert.Equal(("Emojis", 0, 1), Stelle);
        Tippe(Tastencodes.Enter);
        Assert.Equal(["e1-hell", "e1-hell"], _welt.Eingesetzt);
        Assert.Equal(["e1"], _welt.Verlauf.Zuletzt);
    }

    [Fact]
    public void Esc_schliesst_zuerst_nur_die_Hautton_Wahl()
    {
        ImTextfeld();
        Tippe(Tastencodes.Rechts);
        Mit(Tastencodes.UmschaltLinks, Tastencodes.Enter);

        Tippe(Tastencodes.Esc);
        Assert.Equal(("Emojis", 0, 1), Stelle);
        Tippe(Tastencodes.Esc);
        Assert.False(_feld.Stand.Offen);
    }

    [Fact]
    public void Tab_und_Strg_Tab_wechseln_Abschnitt_und_Ansicht()
    {
        ImTextfeld();

        Tippe(Tastencodes.Tab);
        Assert.Equal(("Emojis", 1, 8), Stelle);
        Mit(Tastencodes.StrgLinks, Tastencodes.Tab);
        Assert.Equal("Symbole", _feld.Stand.Ansicht);
        Mit(Tastencodes.UmschaltLinks, Tastencodes.Tab);
        Assert.Equal(("Emojis", 1, 8), Stelle);
    }

    [Fact]
    public void Gehaltene_Pfeiltaste_wiederholt_bis_zum_Loslassen()
    {
        ImTextfeld();
        _feld.Taste(1, Tastencodes.Rechts, gedrueckt: true);
        Assert.Equal(TimeSpan.FromMilliseconds(400), _feld.Wartezeit);

        _uhr.Vor(399);
        _feld.Takt();
        Assert.Equal(1, _feld.Stand.Index);

        _uhr.Vor(1);
        _feld.Takt();
        _uhr.Vor(40);
        _feld.Takt();
        Assert.Equal(3, _feld.Stand.Index);

        _feld.Taste(2, Tastencodes.Rechts, gedrueckt: false);
        Assert.Null(_feld.Wartezeit);
    }

    [Fact]
    public void Fokuswechsel_schliesst_und_vergisst_den_Griff()
    {
        ImTextfeld();

        _feld.TextfeldDeaktiviert();

        Assert.Equal(new Feldstand(false, false, false, false, string.Empty, 0, 0), _feld.Stand);
        Assert.Null(_welt.Sichtbar);
    }

    [Fact]
    public void Maus_setzt_ein_heftet_blaettert_und_rollt()
    {
        ImTextfeld();
        var mass = new Feldmass(40, Beispiele.Klein);
        var auswahl = Beispiele.Offen();
        var dritter = mass.Ordne(auswahl).Single(p => p.Art == Zielart.Eintrag && p.Index == 2).Feld;
        var symbole = mass.Ordne(auswahl).Single(p => p.Art == Zielart.Ansicht && p.Index == 2).Feld;

        _feld.Klick(dritter.X + 1, dritter.Y + 1);
        _feld.Rechtsklick(dritter.X + 1, dritter.Y + 1);
        Assert.Equal(["e2"], _welt.Eingesetzt);
        Assert.Equal(["e2"], _welt.Verlauf.Favoriten);

        _feld.Rollen(1); // zwei Zeilen tiefer, in die kürzere letzte Zeile
        Assert.Equal(7, _feld.Stand.Index);
        _feld.Klick(symbole.X + 1, symbole.Y + 1);
        Assert.Equal("Symbole", _feld.Stand.Ansicht);
    }

    [Fact]
    public void Geaenderte_eigene_Namen_gelten_beim_naechsten_Oeffnen()
    {
        _feld.TextfeldAktiviert();
        _welt.Namen = new Dictionary<string, Eigenname> { ["f1"] = new("Zauber", []) };
        _feld.Umschalten();
        _welt.Belegung[TasteA] = "z";

        Tippe(TasteA, Tastencodes.Enter);

        Assert.Equal(["f1"], _welt.Eingesetzt);
    }

    [Fact]
    public void Geoeffnet_wird_das_vorab_gezeichnete_Bild()
    {
        _feld.TextfeldAktiviert();
        var vorher = _welt.Zeichnungen;

        _feld.Umschalten();

        Assert.Equal(vorher, _welt.Zeichnungen);
        Assert.NotNull(_welt.Sichtbar);
    }

    [Fact]
    public void Die_schliessende_Taste_wartet_nicht_auf_das_Vorzeichnen()
    {
        ImTextfeld();
        var vorher = _welt.Zeichnungen;

        Tippe(TasteKomma);
        Assert.Equal((vorher, TimeSpan.Zero), (_welt.Zeichnungen, _feld.Wartezeit));

        _feld.Takt();
        Assert.Equal(vorher + 1, _welt.Zeichnungen);
        Assert.Null(_feld.Wartezeit);
    }

    [Fact]
    public void Bis_zum_Schliessen_wird_nichts_umsortiert()
    {
        ImTextfeld();
        Tippe(Tastencodes.Enter, Tastencodes.Rechts, Tastencodes.Enter, Tastencodes.Esc);
        _feld.Umschalten(); // Start: e1, e0 unter „Zuletzt“
        Tippe(Tastencodes.Rechts); // auf e0

        Tippe(Tastencodes.Enter, Tastencodes.Enter);
        Mit(Tastencodes.StrgLinks, Tastencodes.Enter); // anheften: nur die Marke

        Assert.Equal(("Senke", 0, 1), Stelle); // weder „Häufig“ noch „Favoriten“ schieben sich davor
        Tippe(Tastencodes.Links, Tastencodes.Enter);
        Assert.Equal(["e0", "e1", "e0", "e0", "e1"], _welt.Eingesetzt); // links steht noch e1
        Assert.Equal(["e1", "e0"], _welt.Verlauf.Zuletzt); // gespeichert wird sofort
        Assert.Equal(["e0"], _welt.Verlauf.Favoriten);

        Tippe(Tastencodes.Esc);
        _feld.Umschalten();
        Tippe(Tastencodes.Enter);
        Assert.Equal("e0", _welt.Eingesetzt[^1]); // beim Öffnen gilt die neue Ordnung: Favorit zuerst
    }

    [Fact]
    public void Mit_Reihenfolge_sofort_wandert_das_Eingesetzte_samt_Auswahl_nach_vorn()
    {
        _feld = Baue(Tippmodus.Suchen, reihenfolge: Reihenfolge.Sofort);
        ImTextfeld();
        Tippe(Tastencodes.Enter, Tastencodes.Rechts, Tastencodes.Enter, Tastencodes.Esc);
        _feld.Umschalten(); // Start: e1, e0 unter „Zuletzt“
        Tippe(Tastencodes.Rechts); // auf e0

        Tippe(Tastencodes.Enter);

        // e0 ist in „Zuletzt“ nach vorn gewandert, die Auswahl mit ihm; „Häufig“ (ab zweimal) steht jetzt davor.
        Assert.Equal(("Senke", 1, 1), Stelle);
        Tippe(Tastencodes.Enter);
        Assert.Equal(["e0", "e1", "e0", "e0"], _welt.Eingesetzt);
    }

    [Fact]
    public void Eine_kleinere_Anzeigezahl_kuerzt_den_gespeicherten_Verlauf_nie()
    {
        foreach (var zeichen in new[] { "e0", "e2", "e3" })
        {
            _welt.Speichere(_welt.Verlauf.Benutzt(zeichen));
        }

        _feld = Baue(Tippmodus.Suchen, zuletztAnzahl: 1);
        ImTextfeld();
        Tippe(Tastencodes.Rechts, Tastencodes.Ende, Tastencodes.Enter);

        Assert.Equal(["e3", "e2", "e0"], _welt.Verlauf.Zuletzt);
    }

    /// <summary>Alle Ports in einem: merkt sich, was die Anwendung nach außen tut.</summary>
    private sealed class Attrappe : ITextziel, ITastenziel, ITastengriff, ITastenbelegung, IFeldanzeige, IFeldzeichner,
        IEmojikatalog, IEigeneNamen, IVerlaufspeicher, IErsatzauswahl
    {
        public List<string> Eingesetzt { get; } = [];

        public List<(int Code, bool Gedrueckt)> Weitergereicht { get; } = [];

        public Dictionary<int, string> Belegung { get; } = new() { [TasteKomma] = ",", [3] = "1" };

        public IReadOnlyDictionary<string, Eigenname> Namen { get; set; } = new Dictionary<string, Eigenname>();

        public Modifikatoren Modifikator { get; private set; }

        public int Griffe { get; private set; }

        public int Ersatzstarts { get; private set; }

        public int Zeichnungen { get; private set; }

        public Feldbild? Sichtbar { get; private set; }

        public Verlauf Verlauf { get; private set; } = Verlauf.Leer;

        public int Skalierung => 1;

        public void Einsetzen(string text) => Eingesetzt.Add(text);

        public void Taste(uint zeit, int code, bool gedrueckt) => Weitergereicht.Add((code, gedrueckt));

        public void Modifikatoren(Modifikatoren stand) => Modifikator = stand;

        public void Greife() => Griffe++;

        public string Zeichen(int code) => Belegung.GetValueOrDefault(code, string.Empty);

        public void Zeige(Feldbild bild) => Sichtbar = bild;

        public void Verbirg() => Sichtbar = null;

        public bool KannDarstellen(string zeichen) => true;

        public Feldbild Zeichne(Auswahl auswahl, Verlauf verlauf, int skalierung)
        {
            Zeichnungen++;
            return new Feldbild(1, 1, skalierung, new byte[4]);
        }

        Ergebnis<Katalog> IEmojikatalog.Lade() => Ergebnis<Katalog>.Gut(Beispiele.Katalog());

        IReadOnlyDictionary<string, Eigenname> IEigeneNamen.Lade() => Namen;

        Verlauf IVerlaufspeicher.Lade() => Verlauf;

        public void Speichere(Verlauf verlauf) => Verlauf = verlauf;

        public bool Oeffne()
        {
            Ersatzstarts++;
            return true;
        }
    }

    private sealed class Uhr : TimeProvider
    {
        private long _jetzt;

        public override long TimestampFrequency => 1000;

        public override long GetTimestamp() => _jetzt;

        public void Vor(int millisekunden) => _jetzt += millisekunden;
    }
}
