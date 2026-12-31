using EmojiFeld.Anwendung;
using EmojiFeld.Kern;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Tests;

/// <summary>Titel beim Anlegen (im Editor) und Umbenennen an den Ports: Tasten, Maus, Entwurf, Schlüsselumzug.</summary>
public sealed class SchreibenAnwendungTests
{
    private const int TasteE = 18;
    private const int TasteU = 22;
    private const int TasteX = 45;
    private const int TasteC = 46;
    private const int Akzent = 13;
    private const int Zoomtaste = 27;
    private const int F2 = Tastencodes.F2;

    private static readonly Feldmass Mass = new(40, Beispiele.Klein) { Knoepfe = true };

    private readonly Attrappe _welt = new();
    private readonly Uhr _uhr = new();
    private readonly Feldsteuerung _feld;

    public SchreibenAnwendungTests()
    {
        _welt.Belegung[TasteE] = "e";
        _welt.Belegung[TasteU] = "u";
        _welt.Belegung[TasteX] = "x";
        _welt.Belegung[TasteC] = "c";
        _welt.Beschriftung[TasteC] = "c";
        _welt.Beschriftung[Zoomtaste] = "+";
        _welt.Akzenttasten.Add(Akzent);
        var gruss = new Baustein("datei:Eigene.md#Gruß", "Gruß", "Eigene", Herkunft.Datei) { Zeilen = 1 };
        var ablauf = new Baustein("ablauf:a.ablauf#Lauf", "Lauf", "a", Herkunft.Ablauf) { Zeilen = 1 };
        var vorlage = new Baustein("vorlage:datum", "Datum", "Datum und Zeit", Herkunft.Vorlage) { Zeilen = 1 };
        _welt.Bestand = new Bausteinbestand(
            new[] { gruss, ablauf, vorlage }.ToDictionary(b => b.Schluessel), Belegungstafel.Leer);
        _welt.Texte["datei:Eigene.md#Gruß"] = Ergebnis<string>.Gut("Viele Grüße");
        var einstellungen = new Feldeinstellungen(
            Beispiele.Klein, 5, 3, TimeSpan.FromMilliseconds(400), TimeSpan.FromMilliseconds(40), Tastencodes.Punkt,
            Tippmodus.Suchen)
        {
            Kuerzel = Kuerzelmodus.Alle,
            Bausteine = true,
            Ablaeufe = true,
            GroesseAenderbar = true,
        };
        _feld = new Feldsteuerung(_welt.Ausgaenge(), einstellungen, Mass, _uhr);
        Assert.True(_feld.Starte().Ok);
        _feld.TextfeldAktiviert();
        Assert.Equal(Umschaltergebnis.Geoeffnet, _feld.Umschalten());
    }

    private Entwurf Entwurf => _welt.Blattbild is Editorblatt editor
        ? editor.Entwurf
        : Assert.IsType<Titelblatt>(_welt.Blattbild).Entwurf;

    private void Speichere() => Mit(Tastencodes.StrgLinks, Tastencodes.Enter);

    private string Titel => Entwurf.Titel.Text;

    private void Tippe(params int[] codes)
    {
        foreach (var code in codes)
        {
            _feld.Taste(1, code, gedrueckt: true);
            _feld.Taste(2, code, gedrueckt: false);
        }
    }

    private void Mit(int zusatz, params int[] codes)
    {
        _feld.Taste(1, zusatz, gedrueckt: true);
        Tippe(codes);
        _feld.Taste(2, zusatz, gedrueckt: false);
    }

    // „x“ suchen, Einfg: der Editor für einen neuen Baustein, im Titel steht „x“ markiert.
    private void NeuerBaustein()
    {
        Tippe(TasteX, Tastencodes.Einfg);
        Assert.True(_feld.Stand.Editor);
    }

    private void Zur(string schluessel)
    {
        for (var i = 0; _feld.Stand.Ansicht != "Bausteine"; i++)
        {
            Assert.True(i < 8, "die Ansicht „Bausteine“ fehlt");
            Mit(Tastencodes.StrgLinks, Tastencodes.Tab);
        }

        for (var i = 0; _welt.Rasterbild!.Gewaehlt!.Schluessel != schluessel; i++)
        {
            Assert.True(i < 30, schluessel + " steht nicht in der Liste");
            Tippe(Tastencodes.Runter);
        }
    }

    // Zahnrad des Eintrags, „U“.
    private void Umbenennen(string schluessel = "datei:Eigene.md#Gruß")
    {
        Zur(schluessel);
        Tippe(F2, TasteU);
        Assert.True(_feld.Stand.Titel);
    }

    private void Klicke(Zielart art)
    {
        var feld = _welt.Blattbild is { } blatt
            ? Mass.Blattplaetze(blatt).First(p => p.Art == art).Feld
            : Mass.Ordne(_welt.Rasterbild!).First(p => p.Art == art).Feld;
        _feld.Klick(feld.X + (feld.Breite / 2.0), feld.Y + (feld.Hoehe / 2.0));
    }

    private void SchliesseUndOeffne()
    {
        Assert.Equal(Umschaltergebnis.Geschlossen, _feld.Umschalten());
        Assert.Equal(Umschaltergebnis.Geoeffnet, _feld.Umschalten());
    }

    // ---- Anlegen ----

    [Fact]
    public void Einfg_fragt_zuerst_nach_dem_Titel_und_schreibt_vor_der_Bestaetigung_nichts()
    {
        NeuerBaustein();

        Assert.Equal((Titelziel.NeuerBaustein, "x", (0, 1)), (Entwurf.Ziel, Titel, Entwurf.Titel.Markierung));
        Assert.Equal("Eigene", _welt.Editorbild!.Sammlung);
        Tippe(TasteE, TasteU);
        Assert.Equal("eu", Titel);
        Assert.Empty(_welt.Getan);
        Tippe(Tastencodes.Enter); // weiter in den Text
        Assert.Empty(_welt.Getan);

        Speichere();

        Assert.Equal(["lege an eu bei -"], _welt.Getan);
        Assert.False(_feld.Stand.Editor);
    }

    [Fact]
    public void Leer_bestaetigt_bekommt_die_Vorgabe()
    {
        NeuerBaustein();

        Tippe(Tastencodes.Ruecktaste);
        Speichere();

        Assert.Equal(["lege an Neuer Baustein bei -"], _welt.Getan);
    }

    [Theory]
    [InlineData(Tastencodes.Esc)]
    [InlineData(null)] // der Knopf „Verwerfen“
    public void Abbrechen_schreibt_nichts_und_fuehrt_zum_Raster_zurueck(int? taste)
    {
        NeuerBaustein();
        Tippe(TasteE);

        if (taste is { } code)
        {
            Tippe(code);
            Assert.True(_feld.Stand.Editor); // geändert: erst die Rückfrage
            Mit(Tastencodes.StrgLinks, Tastencodes.Entf);
        }
        else
        {
            Klicke(Zielart.Zurueck);
            Assert.True(_feld.Stand.Editor);
            Klicke(Zielart.Zurueck);
        }

        Assert.Empty(_welt.Getan);
        Assert.False(_feld.Stand.Editor);
        Assert.True(_feld.Stand.Offen);
        Assert.Equal("x", _welt.Rasterbild!.Suche);
        SchliesseUndOeffne();
        Assert.False(_feld.Stand.Editor); // verworfen ist verworfen
    }

    [Fact]
    public void Der_Knopf_Anlegen_legt_an()
    {
        NeuerBaustein();

        Klicke(Zielart.Einsetzen);

        Assert.Equal(["lege an x bei -"], _welt.Getan);
    }

    [Theory]
    [InlineData("aktion:neu", "lege an Neuer Baustein bei -", Titelziel.NeuerBaustein, "Eigene")]
    [InlineData("aktion:neuer-ablauf", "lege Ablauf an Neuer Ablauf bei -", Titelziel.NeuerAblauf, "Abläufe")]
    public void Die_Eintraege_der_Liste_fragen_mit_Enter_und_Maus_nach_dem_Titel(
        string aktion, string getan, Titelziel ziel, string sammlung)
    {
        Zur(aktion);
        Tippe(Tastencodes.Enter);
        Assert.Equal((ziel, sammlung, ""), (Entwurf.Ziel, _welt.Editorbild!.Sammlung, Titel));
        Assert.Empty(_welt.Getan);
        Tippe(Tastencodes.Esc);

        var platz = Mass.Ordne(_welt.Rasterbild!).First(p => p.Art == Zielart.Eintrag
            && _welt.Rasterbild!.Aktuell.Eintrag(p.Index)!.Schluessel == aktion).Feld;
        _feld.Klick(platz.X + 2, platz.Y + 2);
        Assert.Equal(ziel, Entwurf.Ziel);
        Assert.Empty(_welt.Getan);
        Speichere();

        Assert.Equal([getan], _welt.Getan);
    }

    [Fact]
    public void Scheitert_das_Anlegen_steht_der_Grund_da_und_der_Titel_kommt_wieder()
    {
        NeuerBaustein();
        Tippe(TasteE);
        _welt.Ablagefehler = "bausteine nicht beschreibbar";

        Speichere();

        Assert.Equal("bausteine nicht beschreibbar", _welt.Editorbild!.Hinweis);
        Assert.True(_feld.Stand.Editor);
        Assert.Equal("e", Titel);
        _welt.Ablagefehler = null;
        Speichere();
        Assert.Equal(["lege an e bei -"], _welt.Getan);
    }

    // ---- Tasten gehören dem Feld ----

    [Fact]
    public void Solange_das_Titelblatt_offen_ist_kommt_keine_Taste_im_Programm_an()
    {
        NeuerBaustein();
        var vorher = _welt.Weitergereicht.Count;

        // F3 stellt im Editor zurück („Später“) und hat eigene Tests.
        Tippe([.. Enumerable.Range(2, 120).Where(c => c is not (Tastencodes.Esc or Tastencodes.Enter
            or Tastencodes.ZiffernblockEnter or Tastencodes.F3))]);

        foreach (var zusatz in new[]
                 {
                     Tastencodes.StrgLinks, Tastencodes.UmschaltLinks, Tastencodes.AltLinks, Tastencodes.MetaLinks,
                     Tastencodes.AltGr,
                 })
        {
            Mit(zusatz, TasteE, TasteC, TasteX, Tastencodes.Tab, F2, Tastencodes.Links, Tastencodes.Einfg);
        }

        Assert.Equal(vorher, _welt.Weitergereicht.Count);
        Assert.Empty(_welt.Eingesetzt);
        Assert.Empty(_welt.Getan);
        Assert.True(_feld.Stand.Editor);
    }

    [Fact]
    public void Eine_vorher_gehaltene_Taste_wird_auch_im_Titelblatt_losgelassen()
    {
        _feld.Taste(1, Tastencodes.UmschaltLinks, gedrueckt: true);
        Zur("aktion:neu");
        Tippe(Tastencodes.Enter);
        Assert.True(_feld.Stand.Editor);
        _welt.Weitergereicht.Clear();

        _feld.Taste(2, Tastencodes.UmschaltLinks, gedrueckt: false);

        Assert.Equal([(Tastencodes.UmschaltLinks, false)], _welt.Weitergereicht);
    }

    [Fact]
    public void Eine_im_Blatt_gedrueckte_Zusatztaste_wird_auch_nach_dem_Schliessen_verschluckt()
    {
        NeuerBaustein();
        _feld.Taste(1, Tastencodes.UmschaltLinks, gedrueckt: true);
        Tippe(Tastencodes.Esc);
        _welt.Weitergereicht.Clear();

        _feld.Taste(2, Tastencodes.UmschaltLinks, gedrueckt: false);

        Assert.Empty(_welt.Weitergereicht);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Das_Programm_erfaehrt_Alt_und_Meta_nicht_solange_geschrieben_wird(bool imTitel)
    {
        if (imTitel)
        {
            NeuerBaustein();
        }

        _feld.Modifikatoren(new Modifikatoren(1 | 4 | 8 | 64, 8 | 1, 2, 1));

        Assert.Equal(
            imTitel ? new Modifikatoren(1 | 4, 1, 2, 1) : new Modifikatoren(1 | 4 | 8 | 64, 8 | 1, 2, 1),
            _welt.Modifikator);
    }

    [Fact]
    public void Strg_C_sagt_dass_die_Zwischenablage_nicht_geht_und_der_naechste_Schritt_raeumt_den_Hinweis()
    {
        NeuerBaustein();

        Mit(Tastencodes.StrgLinks, TasteC);

        Assert.Equal("Kopieren geht im Editor noch nicht", _welt.Editorbild!.Hinweis);
        Assert.Equal("x", Titel);
        Tippe(TasteE);
        Assert.Null(_welt.Editorbild!.Hinweis);
    }

    [Fact]
    public void Halten_wiederholt_Zeichen_und_Loeschen_aber_weder_Enter_noch_Esc()
    {
        NeuerBaustein();
        _feld.Taste(1, TasteE, gedrueckt: true);
        _feld.Taste(1, Tastencodes.UmschaltLinks, gedrueckt: true); // eine Zusatztaste stört das Wiederholen nicht
        Warte(400);
        Warte(40);
        _feld.Taste(2, TasteE, gedrueckt: false);
        _feld.Taste(2, Tastencodes.UmschaltLinks, gedrueckt: false);

        Assert.Equal("eee", Titel);

        _feld.Taste(1, Tastencodes.Ruecktaste, gedrueckt: true);
        Warte(400);
        _feld.Taste(2, Tastencodes.Ruecktaste, gedrueckt: false);
        Assert.Equal("e", Titel);

        _feld.Taste(1, Tastencodes.Enter, gedrueckt: true);
        Warte(1000);
        _feld.Taste(2, Tastencodes.Enter, gedrueckt: false);
        Assert.Equal(string.Empty, Entwurf.Inhalt!.Puffer.Text); // gehalten wechselt Enter nur in den Text

        _feld.Taste(1, Tastencodes.StrgLinks, gedrueckt: true);
        _feld.Taste(1, Tastencodes.Enter, gedrueckt: true);
        Warte(1000);
        _feld.Taste(2, Tastencodes.Enter, gedrueckt: false);
        _feld.Taste(2, Tastencodes.StrgLinks, gedrueckt: false);
        Assert.Single(_welt.Getan); // gehalten speichert nur einmal
        Assert.True(_feld.Stand.Offen);

        Tippe(Tastencodes.Einfg);
        _feld.Taste(1, Tastencodes.Esc, gedrueckt: true);
        Warte(1000);
        _feld.Taste(2, Tastencodes.Esc, gedrueckt: false);
        Assert.True(_feld.Stand.Offen); // ein zweites Esc hätte das Feld geschlossen
        Assert.False(_feld.Stand.Editor);
    }

    private void Warte(int millisekunden)
    {
        _uhr.Vor(millisekunden);
        _feld.Takt();
    }

    [Theory]
    [InlineData(Tastencodes.Ruecktaste)]
    [InlineData(TasteX)]
    public void Eine_gehaltene_Taste_wirkt_nach_dem_Klick_ins_Feld_des_Titelblatts_nicht_weiter(int code)
    {
        Umbenennen();
        Tippe(Tastencodes.Ende);
        _feld.Taste(1, code, gedrueckt: true);
        Warte(500);
        var titel = Titel;
        var feld = Mass.Titelfeld;

        Assert.True(_feld.GreifeText(feld.X + 20, feld.Y + 5));
        Warte(500);
        Warte(500);
        _feld.Taste(2, code, gedrueckt: false);

        Assert.Equal(titel, Titel);
    }

    [Fact]
    public void Ein_zusammengesetztes_Zeichen_wiederholt_sich_beim_Halten_nicht()
    {
        NeuerBaustein();
        Tippe(Akzent);

        _feld.Taste(1, TasteE, gedrueckt: true);
        Warte(400);
        Warte(40);

        Warte(500); // der Entwurf ist geschrieben; eine Wiederholung hätte weitergetippt
        Assert.Equal("é", Titel);
        Assert.Null(_feld.Wartezeit);
    }

    [Theory]
    [InlineData(Tastencodes.StrgLinks, Tastencodes.Ruecktaste)] // wortweise löschen
    [InlineData(Tastencodes.StrgLinks, Tastencodes.Links)] // wortweise springen
    [InlineData(Tastencodes.UmschaltLinks, Tastencodes.Links)] // markieren
    public void Ohne_die_Zusatztaste_wiederholt_sich_weder_Wortschritt_noch_Markieren(int zusatz, int taste)
    {
        _welt.VolleNamen["datei:Eigene.md#Gruß"] = "eins zwei drei vier";
        Umbenennen();
        Tippe(Tastencodes.Ende);
        _feld.Taste(1, zusatz, gedrueckt: true);
        _feld.Taste(1, taste, gedrueckt: true);
        var einmal = Entwurf.Titel;
        Warte(400);
        var zweimal = Entwurf.Titel;
        Assert.NotEqual(einmal, zweimal); // mit der Zusatztaste geht es weiter

        _feld.Taste(2, zusatz, gedrueckt: false);
        Warte(40);

        Warte(500); // der Entwurf ist geschrieben; eine Wiederholung liefe weiter
        Assert.Equal(zweimal, Entwurf.Titel);
        Assert.Null(_feld.Wartezeit);
    }

    [Fact]
    public void Eine_unbeteiligte_Zusatztaste_loszulassen_stoert_das_Wiederholen_nicht()
    {
        NeuerBaustein();
        _feld.Taste(1, TasteE, gedrueckt: true);

        Tippe(Tastencodes.UmschaltLinks);
        Warte(400);

        Assert.Equal("ee", Titel);
    }

    [Theory]
    [InlineData(Zielart.Einsetzen)] // „Anlegen“
    [InlineData(Zielart.Zurueck)] // „Abbrechen“
    public void Nach_Anlegen_oder_Abbrechen_mit_der_Maus_laeuft_keine_Wiederholung_weiter(Zielart knopf)
    {
        NeuerBaustein();
        _feld.Taste(1, TasteE, gedrueckt: true);
        Assert.NotNull(_feld.Wartezeit);

        Klicke(knopf);

        Assert.Null(_feld.Wartezeit);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Nach_Umbenennen_mit_der_Maus_laeuft_keine_Wiederholung_weiter(bool gelingt)
    {
        _welt.Umbenennen = (_, name) => gelingt
            ? Ergebnis<Umbenannt>.Gut(new Umbenannt("datei:" + name))
            : Ergebnis<Umbenannt>.Schlecht("Den Namen gibt es schon.");
        Umbenennen();
        _feld.Taste(1, TasteE, gedrueckt: true);
        Assert.NotNull(_feld.Wartezeit);

        Klicke(Zielart.Einsetzen);

        Assert.Null(_feld.Wartezeit);
    }

    [Fact]
    public void Eine_im_Raster_gehaltene_Taste_wirkt_im_Blatt_nicht_weiter()
    {
        Zur("aktion:neu");
        _feld.Taste(1, Tastencodes.Rechts, gedrueckt: true); // wiederholt sich im Raster
        var neu = Mass.Ordne(_welt.Rasterbild!).First(p => p.Art == Zielart.Eintrag
            && _welt.Rasterbild!.Aktuell.Eintrag(p.Index)!.Schluessel == "aktion:neu").Feld;
        _feld.Klick(neu.X + 2, neu.Y + 2);
        Assert.True(_feld.Stand.Editor);

        Warte(1000);

        Assert.True(_feld.Stand.Editor);
    }

    [Fact]
    public void Akzent_Tasten_setzen_zusammen_und_die_Ruecktaste_bricht_eine_Folge_ab()
    {
        NeuerBaustein();

        Tippe(Akzent, TasteE);
        Assert.Equal("é", Titel);
        Tippe(Akzent, Tastencodes.Ruecktaste);
        Assert.Equal("é", Titel); // nur die Folge ist weg
        Tippe(TasteE);
        Assert.Equal("ée", Titel);
    }

    [Fact]
    public void Esc_bricht_in_einer_Akzent_Folge_nur_diese_ab_und_verwirft_erst_beim_naechsten_Mal()
    {
        NeuerBaustein();
        Tippe(TasteE, Akzent);

        _feld.Taste(1, Tastencodes.Esc, gedrueckt: true);
        Warte(1000); // gehalten verwirft es nicht hinterher
        _feld.Taste(2, Tastencodes.Esc, gedrueckt: false);

        Assert.True(_feld.Stand.Editor);
        Assert.Equal("e", Titel);
        Tippe(TasteE);
        Assert.Equal("ee", Titel); // die Folge ist weg

        Tippe(Tastencodes.Esc);
        Mit(Tastencodes.StrgLinks, Tastencodes.Entf);

        Assert.False(_feld.Stand.Editor);
        Assert.Empty(_welt.Getan);
    }

    [Theory]
    [InlineData(Tastencodes.Esc)]
    [InlineData(Tastencodes.Ruecktaste)]
    public void Auch_eine_Folge_die_mit_der_Taste_weiterginge_ist_danach_vergessen(int taste)
    {
        NeuerBaustein();
        Tippe(Akzent);
        _welt.Akzenttasten.Add(taste); // wie eine eigene ~/.XCompose, deren Folge mit dieser Taste weiterginge

        Tippe(taste);

        Assert.False(_welt.Folge);
        Assert.True(_feld.Stand.Editor);
    }

    [Fact]
    public void Eine_angefangene_Folge_ueberlebt_das_Titelblatt_nicht()
    {
        NeuerBaustein();
        Tippe(TasteE, Akzent);
        SchliesseUndOeffne();

        Tippe(TasteE);

        Assert.Equal("ee", Titel);
    }

    [Fact]
    public void Eine_angefangene_Folge_ist_auch_ohne_aufgehobenen_Entwurf_vergessen()
    {
        NeuerBaustein();
        Tippe(Akzent);
        SchliesseUndOeffne(); // der Titel ist unverändert, das Raster steht da
        NeuerBaustein();

        Tippe(TasteE);

        Assert.Equal("e", Titel);
    }

    [Fact]
    public void Ein_Klick_ins_Titelfeld_vergisst_eine_angefangene_Folge()
    {
        NeuerBaustein();
        Tippe(Akzent);
        Klicke(Zielart.Titelfeld);

        Tippe(TasteE);

        Assert.Equal("xe", Titel);
    }

    // ---- Länge ----

    [Fact]
    public void Laenger_als_255_Zeichen_wird_ein_Titel_durch_Tippen_nicht()
    {
        NeuerBaustein();

        Tippe([.. Enumerable.Repeat(TasteE, 256)]);

        Assert.Equal(new string('e', 255), Titel);
    }

    [Fact]
    public void Ein_laengerer_vorhandener_Name_laesst_sich_kuerzen_aber_nicht_verlaengern()
    {
        _welt.VolleNamen["datei:Eigene.md#Gruß"] = new string('a', 300);
        Umbenennen();
        Tippe(Tastencodes.Ende, TasteE);
        Assert.Equal(300, Titel.Length);

        Tippe(Tastencodes.Ruecktaste, Tastencodes.Ruecktaste, TasteE);

        Assert.Equal(new string('a', 298), Titel);
    }

    [Fact]
    public void Im_Raster_bleibt_eine_Akzent_Taste_wie_bisher()
    {
        Tippe(Akzent);

        Assert.False(_welt.Folge); // die Zeichenbildung wird dort nicht gefüttert
        Assert.False(_feld.Stand.Offen);
        Assert.Contains((Akzent, true), _welt.Weitergereicht);
    }

    // ---- Maus und Größe ----

    [Fact]
    public void Ein_Klick_ins_Titelfeld_setzt_den_Cursor()
    {
        NeuerBaustein();
        Tippe(TasteE, TasteU, TasteE);
        var feld = Mass.Titelfeld;

        _feld.Klick(feld.X + 12, feld.Y + 5);

        Assert.Equal((1, (1, 1)), (Entwurf.Titel.Cursor, Entwurf.Titel.Markierung));
        Tippe(TasteX);
        Assert.Equal("exue", Titel);
    }

    [Fact]
    public void Zoomen_und_ein_anderes_Raster_lassen_das_Titelblatt_stehen()
    {
        var welt = new Attrappe { Gemerkt = new Groesse(20, 8) };
        welt.Belegung[TasteX] = "x";
        welt.Beschriftung[Zoomtaste] = "-";
        var breit = new Feldmass(40, new Rastermass(12, 8)) { Knoepfe = true };
        var einstellungen = new Feldeinstellungen(
            breit.Raster, 5, 3, TimeSpan.FromMilliseconds(400), TimeSpan.FromMilliseconds(40), Tastencodes.Punkt,
            Tippmodus.Suchen)
        {
            Bausteine = true,
            GroesseAenderbar = true,
        };
        var feld = new Feldsteuerung(welt.Ausgaenge(), einstellungen, breit, _uhr);
        Assert.True(feld.Starte().Ok);
        feld.TextfeldAktiviert();
        feld.Umschalten();

        foreach (var code in new[] { TasteX, Tastencodes.Einfg, TasteX })
        {
            feld.Taste(1, code, gedrueckt: true);
            feld.Taste(2, code, gedrueckt: false);
        }

        var spalten = welt.Mass.Raster.Spalten;
        welt.Bildschirm = new Abmessung(500, 900); // das Feld muss schmaler werden
        feld.Taste(1, Tastencodes.StrgLinks, gedrueckt: true);
        feld.Taste(1, Zoomtaste, gedrueckt: true);

        Assert.True(welt.Mass.Raster.Spalten < spalten);
        Assert.Equal(90, welt.Mass.Zoom);
        Assert.True(feld.Stand.Editor);
        Assert.Equal("x", welt.Editorbild!.Entwurf.Titel.Text);
    }

    // ---- Entwurf ----

    [Fact]
    public void Ein_geaenderter_Titel_steht_nach_Fokuswechsel_Schliessen_und_Passwortfeld_wieder_da()
    {
        NeuerBaustein();
        Tippe(TasteE);

        _feld.TextfeldDeaktiviert();
        _feld.TextfeldAktiviert();
        Assert.Equal(Umschaltergebnis.Geoeffnet, _feld.Umschalten());
        Assert.True(_feld.Stand.Editor);
        Assert.Equal("e", Titel);

        Klicke(Zielart.Schliessen); // ✕
        Assert.False(_feld.Stand.Offen);
        _feld.Umschalten();
        Assert.Equal("e", Titel);

        Mit(Tastencodes.MetaLinks, Tastencodes.Punkt); // Win+. am Griff
        Assert.False(_feld.Stand.Offen);
        _feld.Umschalten();
        Assert.Equal("e", Titel);

        _feld.Inhaltstyp(passwort: true);
        Assert.False(_feld.Stand.Offen);
        Assert.Equal(Umschaltergebnis.Passwortfeld, _feld.Umschalten());
        _feld.Inhaltstyp(passwort: false);
        _feld.Umschalten();
        Assert.Equal("e", Titel);

        _feld.Abbrechen(); // nach einem unerwarteten Fehler
        _feld.Umschalten();
        Assert.Equal("e", Titel);
        Assert.Empty(_welt.Getan);
    }

    [Fact]
    public void Ein_unveraenderter_Titel_wird_nicht_aufgehoben()
    {
        NeuerBaustein();
        SchliesseUndOeffne();

        Assert.False(_feld.Stand.Editor);
        Tippe(TasteU, Tastencodes.Einfg);
        Assert.Equal("u", Titel);
    }

    [Fact]
    public void Aus_dem_Zahnrad_zeigt_Umbenennen_zuerst_den_vorhandenen_Entwurf()
    {
        NeuerBaustein();
        Tippe(TasteE);
        _welt.Ablagefehler = "nicht beschreibbar";
        Speichere(); // der Entwurf bleibt, der Editor nennt den Grund
        _welt.Ablagefehler = null;
        SchliesseUndOeffne();

        Tippe(F2, TasteU); // ins Zahnrad kommt man nicht, solange der Entwurf da ist

        Assert.Equal((Titelziel.NeuerBaustein, "eu"), (Entwurf.Ziel, Titel));
        Assert.False(_feld.Stand.Titel);
        Assert.Empty(_welt.Getan);
    }

    [Fact]
    public void Ein_Hinweis_beim_Oeffnen_steht_im_Titelblatt()
    {
        NeuerBaustein();
        Tippe(TasteE);
        _welt.Bestand = _welt.Bestand with { Hinweis = "bausteine.json ist beschädigt." };

        SchliesseUndOeffne();
        _feld.Rollen(1); // ohne Wirkung auf dem Titelblatt

        Assert.Equal("bausteine.json ist beschädigt.", _welt.Editorbild!.Hinweis);
    }

    [Fact]
    public void Solange_das_Titelblatt_offen_ist_setzt_die_Befehlszeile_nichts_ein()
    {
        Umbenennen();
        Assert.Equal(Einsetzausgang.TitelOffen, _feld.Einsetzen("Gruß"));
        Tippe(Tastencodes.Esc, Tastencodes.Esc);
        Tippe(TasteX, Tastencodes.Einfg);

        Assert.Equal(Einsetzausgang.EditorOffen, _feld.Einsetzen("Gruß"));
        Assert.Empty(_welt.Eingesetzt);
        Assert.True(_feld.Stand.Editor);

        Tippe(TasteE);
        Assert.Equal(Umschaltergebnis.Geschlossen, _feld.Umschalten());
        Assert.Equal(Einsetzausgang.Eingesetzt, _feld.Einsetzen("Gruß"));
        Assert.Equal(["Viele Grüße"], _welt.Eingesetzt);
    }

    // ---- Umbenennen ----

    [Fact]
    public void Umbenennen_zeigt_den_vollen_Namen_markiert_und_Esc_fuehrt_ins_Zahnrad_zurueck()
    {
        _welt.VolleNamen["datei:Eigene.md#Gruß"] = "Gruß, der in der Liste gekappt wäre";

        Umbenennen();

        Assert.Equal((Titelziel.Umbenennen, "Gruß, der in der Liste gekappt wäre"), (Entwurf.Ziel, Titel));
        Assert.Equal((0, Titel.Length), Entwurf.Titel.Markierung);
        Assert.Equal("Eigene", _welt.Titelbild!.Sammlung);
        Tippe(TasteE, Tastencodes.Esc);
        Assert.Equal(("datei:Eigene.md#Gruß", Menuewahl.Umbenennen),
            (_welt.Menuebild!.Eintrag.Schluessel, _welt.Menuebild.Gewaehlt.Wahl));
        Assert.Empty(_welt.Getan);
    }

    [Fact]
    public void Der_Menuepunkt_Umbenennen_geht_auch_mit_der_Maus_und_ein_unveraenderter_Name_schreibt_nichts()
    {
        Zur("datei:Eigene.md#Gruß");
        Tippe(F2);
        var index = _welt.Menuebild!.Punkte.Select(p => p.Wahl).ToList().IndexOf(Menuewahl.Umbenennen);
        var punkt = Mass.Menueplaetze(_welt.Menuebild).Single(p => p.Index == index).Feld;

        _feld.Klick(punkt.X + 5, punkt.Y + 2);
        Assert.Equal("Gruß", Titel);
        Klicke(Zielart.Einsetzen);

        Assert.Empty(_welt.Getan);
        Assert.Equal(Menuewahl.Umbenennen, _welt.Menuebild!.Gewaehlt.Wahl);
    }

    [Fact]
    public void Ein_leerer_Name_wird_abgelehnt_und_das_Blatt_bleibt()
    {
        Umbenennen();

        Tippe(Tastencodes.Entf, Tastencodes.Enter);

        Assert.Equal("Der Name darf nicht leer sein.", _welt.Titelbild!.Hinweis);
        Assert.Empty(_welt.Getan);
        Assert.True(_feld.Stand.Titel);
    }

    [Fact]
    public void Lehnt_der_Datenordner_ab_steht_der_Grund_im_Blatt_und_der_Entwurf_bleibt()
    {
        _welt.Umbenennen = (_, _) => Ergebnis<Umbenannt>.Schlecht("Den Namen „x“ gibt es schon.");
        Umbenennen();

        Tippe(TasteX, Tastencodes.Enter);

        Assert.Equal("Den Namen „x“ gibt es schon.", _welt.Titelbild!.Hinweis);
        Assert.Equal("x", Titel);
        SchliesseUndOeffne();
        Assert.Equal(Titelziel.Umbenennen, Entwurf.Ziel);
    }

    [Fact]
    public void Laesst_sich_der_Name_nicht_lesen_steht_der_Grund_in_der_Fusszeile()
    {
        _welt.Namensfehler = "Diesen Eintrag gibt es nicht mehr.";
        Zur("datei:Eigene.md#Gruß");

        Tippe(F2, TasteU);

        Assert.Equal("Diesen Eintrag gibt es nicht mehr.", _welt.Meldung);
        Assert.False(_feld.Stand.Titel);
    }

    [Fact]
    public void U_sucht_bei_einer_Vorlage_wie_bisher()
    {
        Zur("vorlage:datum");
        Tippe(F2, TasteU);

        Assert.False(_feld.Stand.Titel);
        Assert.False(_feld.Stand.Menue);
        Assert.Equal("u", _welt.Rasterbild!.Suche);
    }

    [Fact]
    public void Nach_dem_Umbenennen_ziehen_Favorit_und_Zahnrad_mit()
    {
        var neu = new Baustein("datei:x", "x", "Eigene", Herkunft.Datei);
        _welt.NachDemSchreiben = b => b with
        {
            Bausteine = b.Bausteine.Values.Where(a => a.Name != "Gruß").Append(neu).ToDictionary(a => a.Schluessel),
        };
        Zur("datei:Eigene.md#Gruß");
        Mit(Tastencodes.StrgLinks, Tastencodes.Enter); // Favorit
        Assert.Equal(["datei:Eigene.md#Gruß"], _welt.Verlauf.Favoriten);
        Tippe(F2, TasteU);

        Tippe(TasteX, Tastencodes.Enter);

        Assert.Equal(["benenne datei:Eigene.md#Gruß x"], _welt.Getan);
        Assert.Equal(["datei:x"], _welt.Verlauf.Favoriten);
        Assert.Equal(("datei:x", Menuewahl.Umbenennen),
            (_welt.Menuebild!.Eintrag.Schluessel, _welt.Menuebild.Gewaehlt.Wahl));
    }

    [Fact]
    public void Die_Freigabe_eines_Ablaufs_geht_mit()
    {
        _welt.Freigegeben.Add(("ablauf:a.ablauf#Lauf", "abdruck", "kate"));
        _welt.Umbenennen = (_, name) => Ergebnis<Umbenannt>.Gut(new Umbenannt("ablauf:a.ablauf#" + name));
        Umbenennen("ablauf:a.ablauf#Lauf");

        Tippe(TasteX, Tastencodes.Enter);

        Assert.Equal(("ablauf:a.ablauf#x", "abdruck", "kate"), Assert.Single(_welt.Freigegeben));
    }

    [Fact]
    public void Was_beim_Mitziehen_nicht_gelingt_steht_in_der_Fusszeile()
    {
        Zur("datei:Eigene.md#Gruß");
        Mit(Tastencodes.StrgLinks, Tastencodes.Enter);
        Tippe(F2, TasteU);
        _welt.Speicherfehler = true;
        _welt.Umbenennen = (_, name) => Ergebnis<Umbenannt>.Gut(new Umbenannt("datei:" + name, "Tasten zeigen noch alt."));

        Tippe(TasteX, Tastencodes.Enter);

        Assert.Equal(
            "Umbenannt, aber: Tasten zeigen noch alt. Favorit und Zählstand sind nicht gespeichert.", _welt.Meldung);
        Assert.False(_feld.Stand.Titel);
    }

    [Fact]
    public void Scheitert_nur_die_Freigabe_wird_auch_das_gesagt()
    {
        _welt.Freigegeben.Add(("ablauf:a.ablauf#Lauf", "abdruck", "kate"));
        _welt.Umbenennen = (_, name) => Ergebnis<Umbenannt>.Gut(new Umbenannt("ablauf:a.ablauf#" + name));
        Umbenennen("ablauf:a.ablauf#Lauf");
        _welt.Speicherfehler = true;

        Tippe(TasteX, Tastencodes.Enter);

        Assert.Equal("Umbenannt, aber: Die Freigabe ging nicht mit.", _welt.Meldung);
    }
}
