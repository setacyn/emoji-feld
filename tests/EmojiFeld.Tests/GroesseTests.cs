using EmojiFeld.Anwendung;
using EmojiFeld.Daten;
using EmojiFeld.Dienst;
using EmojiFeld.Kern;
using EmojiFeld.Kern.Bausteine;
using EmojiFeld.Zeichnen;

namespace EmojiFeld.Tests;

public sealed class GroessenregelnTests
{
    private static readonly Feldmass Standard = new(44, new Rastermass(10, 6)) { Knoepfe = true, Griff = true };

    [Fact]
    public void Ohne_Gemerktes_ist_es_der_Standard_auch_auf_kleinem_Bildschirm()
    {
        Assert.Same(Standard, Groessenregeln.Passe(Standard, new Groesse(), new Abmessung(200, 200)));
    }

    [Theory]
    [InlineData(1, 1, 10, 8, 4, 70)]
    [InlineData(99, 99, 999, 30, 20, 200)]
    [InlineData(13, 9, 120, 13, 9, 120)]
    public void Gemerktes_wird_auf_die_Grenzen_gebracht(int spalten, int zeilen, int zoom, int zuSpalten, int zuZeilen, int zuZoom)
    {
        var mass = Groessenregeln.Passe(Standard, new Groesse(spalten, zeilen, zoom), null);

        Assert.Equal((new Rastermass(zuSpalten, zuZeilen), zuZoom), (mass.Raster, mass.Zoom));
    }

    [Fact]
    public void Ein_kleinerer_Standard_bleibt_die_Untergrenze()
    {
        var klein = Standard with { Raster = new(5, 2) };

        Assert.Equal(new Rastermass(5, 2), Groessenregeln.Kleinstes(klein));
    }

    [Fact]
    public void Auf_dem_Bildschirm_weichen_erst_Spalten_und_Zeilen_dann_der_Zoom()
    {
        var breit = Groessenregeln.Passe(Standard, new Groesse(30, 20), new Abmessung(1280, 800));
        var eng = Groessenregeln.Passe(Standard, new Groesse(Zoom: 200), new Abmessung(640, 480));

        Assert.True(breit.Aussen is { Breite: <= 1280, Hoehe: <= 800 });
        Assert.Equal((new Rastermass(28, 15), 100), (breit.Raster, breit.Zoom));
        Assert.True(eng.Aussen is { Breite: <= 640, Hoehe: <= 480 }, eng.Aussen.ToString());
        Assert.Equal(new Rastermass(8, 4), eng.Raster);
    }

    [Theory]
    [InlineData(100, 1, 110)]
    [InlineData(100, -1, 90)]
    [InlineData(100, 25, 200)]
    [InlineData(100, -25, 70)]
    [InlineData(200, 1, 200)]
    [InlineData(70, -1, 70)]
    [InlineData(105, 1, 110)]
    public void Der_Zoom_geht_in_Schritten_und_bleibt_in_seinen_Grenzen(int von, int schritte, int nach)
    {
        Assert.Equal(nach, Groessenregeln.Zoom(Standard with { Zoom = von }, schritte, null));
    }

    [Fact]
    public void Groesser_als_der_Bildschirm_zoomt_es_nicht_kleiner_geht_immer()
    {
        var platz = new Abmessung(600, 500);

        Assert.Equal(120, Groessenregeln.Zoom(Standard, 5, platz)); // 456 × 400: bei 130 % zu hoch
        Assert.Equal(150, Groessenregeln.Zoom(Standard with { Zoom = 150 }, 1, platz));
        Assert.Equal(140, Groessenregeln.Zoom(Standard with { Zoom = 150 }, -1, platz));
    }

    [Theory]
    [InlineData(100, 456, 400)]
    [InlineData(150, 684, 600)]
    [InlineData(70, 319, 280)]
    public void Aussen_ist_die_gerundete_vergroesserte_Flaeche(int zoom, int breite, int hoehe)
    {
        Assert.Equal(new Abmessung(breite, hoehe), (Standard with { Zoom = zoom }).Aussen);
    }

    [Fact]
    public void Der_Neuumbruch_behaelt_Reihenfolge_und_Wahl_und_laesst_feste_Spalten()
    {
        var eintraege = Enumerable.Range(0, 30).Select(i => (IEintrag)new Emoji("e" + i, "n" + i)).ToList();
        var ansicht = new Ansicht(Ansichtsart.Senke,
            [new Abschnitt("A", "a", eintraege, 4), new Abschnitt("B", "b", eintraege, 1)]);
        var auswahl = Auswahl.Oeffne([ansicht], new Rastermass(4, 2)).Waehle(29);

        var breit = auswahl.MitRaster(new Rastermass(10, 2));

        Assert.Equal((29, "e29"), (breit.Index, breit.Gewaehlt!.Schluessel));
        Assert.Equal([10, 1], breit.Aktuell.Abschnitte.Select(a => a.Spalten));
        Assert.Equal(eintraege, breit.Aktuell.Abschnitte[0].Eintraege);
        Assert.InRange(breit.Aktuell.ZeileVon(29), breit.ErsteZeile, breit.ErsteZeile + 2);

        // Passt alles hinein, wird nicht mehr gerollt.
        Assert.Equal(0, auswahl.MitRaster(new Rastermass(30, 40)).ErsteZeile);
    }

    [Fact]
    public void Ein_hoeheres_Raster_laesst_unten_keinen_leeren_Platz()
    {
        var eintraege = Enumerable.Range(0, 32).Select(i => (IEintrag)new Emoji("e" + i, "n" + i)).ToList();
        var ansicht = new Ansicht(Ansichtsart.Emojis, [new Abschnitt("A", "a", eintraege, 4)]);
        var unten = Auswahl.Oeffne([ansicht], new Rastermass(4, 2)).Waehle(31);

        var hoeher = unten.MitRaster(new Rastermass(4, 4));

        // Acht Eintragszeilen, vier passen: ab der fünften, nicht ab der vorletzten.
        Assert.Equal((7, 5), (unten.ErsteZeile, hoeher.ErsteZeile));
    }

    [Fact]
    public void Nach_dem_Neuumbruch_stimmt_auch_die_Ansicht_unter_der_Suche()
    {
        var eintraege = Enumerable.Range(0, 40).Select(i => (IEintrag)new Emoji("e" + i, "n" + i)).ToList();
        var unten = new Ansicht(Ansichtsart.Emojis, [new Abschnitt("A", "a", eintraege, 4)]);
        var suche = new Ansicht(Ansichtsart.Suche, [new Abschnitt("T", "t", eintraege.Take(6).ToList(), 4)]);
        var auswahl = Auswahl.Oeffne([unten], new Rastermass(4, 2)).Waehle(33).MitSonder(suche, "n", 3);

        var breit = auswahl.MitRaster(new Rastermass(8, 2));
        var zurueck = breit.OhneSonder();

        Assert.Equal((8, 3), (breit.Aktuell.Abschnitte[0].Spalten, breit.Index));
        Assert.Equal(33, zurueck.Index);
        Assert.InRange(zurueck.Aktuell.ZeileVon(33), zurueck.ErsteZeile, zurueck.ErsteZeile + 2);
    }

    [Theory]
    [InlineData(13, "=", Tastenbefehl.Groesser)]
    [InlineData(27, "+", Tastenbefehl.Groesser)]
    [InlineData(Tastencodes.ZiffernblockPlus, "", Tastenbefehl.Groesser)]
    [InlineData(12, "-", Tastenbefehl.Kleiner)]
    [InlineData(Tastencodes.ZiffernblockMinus, "", Tastenbefehl.Kleiner)]
    [InlineData(11, "0", Tastenbefehl.Standardgroesse)]
    [InlineData(Tastencodes.ZiffernblockNull, "", Tastenbefehl.Standardgroesse)]
    [InlineData(34, "g", null)]
    [InlineData(59, "", null)]
    public void Welche_Tasten_die_Groesse_meinen(int code, string beschriftung, Tastenbefehl? befehl)
    {
        Assert.Equal(befehl, Tastendeutung.Groessentaste(code, beschriftung));
    }

    [Fact]
    public void Ein_Baustein_geht_der_Groesse_vor_und_AltGr_meint_sie_nicht()
    {
        var lage = new Tastenlage(new Haltung(false, true, false, false), Tippmodus.Suchen, true, Tastencodes.Punkt)
        {
            Groessentaste = Tastenbefehl.Kleiner,
        };

        Assert.Equal(Tastenbefehl.Kleiner, Tastendeutung.Deute(12, lage).Befehl);
        Assert.Equal(Tastenbefehl.Baustein, Tastendeutung.Deute(12, lage with { Belegt = "x" }).Befehl);
        Assert.Equal(Tastenbefehl.Durchreichen,
            Tastendeutung.Deute(12, lage with { Haltung = lage.Haltung with { AltGr = true } }).Befehl);
        Assert.Equal(Tastenbefehl.TasteGewaehlt, Tastendeutung.Deute(12, lage with { Blatt = Blattart.Belegen }).Befehl);
    }
}

public sealed class GroesseAnwendungTests
{
    private const int TasteNull = 11;
    private const int TasteMinus = 12;
    private const int TasteGleich = 13;
    private const int TasteG = 34;
    private static readonly Feldmass Mass = new(40, Beispiele.Klein) { Griff = true };
    private readonly Attrappe _welt = new() { Mass = Mass };
    private readonly Uhr _uhr = new();

    public GroesseAnwendungTests()
    {
        _welt.Beschriftung[TasteNull] = "0";
        _welt.Beschriftung[TasteMinus] = "-";
        _welt.Beschriftung[TasteGleich] = "=";
    }

    private Feldsteuerung Baue(bool aenderbar = true, Kuerzelmodus kuerzel = Kuerzelmodus.Alle, Feldmass? mass = null)
    {
        var einstellungen = new Feldeinstellungen(
            Beispiele.Klein, 5, 3, TimeSpan.FromMilliseconds(400), TimeSpan.FromMilliseconds(40), Tastencodes.Punkt,
            Tippmodus.Suchen)
        {
            GroesseAenderbar = aenderbar,
            Kuerzel = kuerzel,
            Bausteine = true,
        };
        var feld = new Feldsteuerung(_welt.Ausgaenge(), einstellungen, mass ?? Mass, _uhr);
        Assert.True(feld.Starte().Ok);
        feld.TextfeldAktiviert();
        feld.Umschalten();
        return feld;
    }

    private static void Tippe(Feldsteuerung feld, int code)
    {
        feld.Taste(1, code, gedrueckt: true);
        feld.Taste(2, code, gedrueckt: false);
    }

    private static void Strg(Feldsteuerung feld, int code)
    {
        feld.Taste(1, Tastencodes.StrgLinks, gedrueckt: true);
        Tippe(feld, code);
        feld.Taste(2, Tastencodes.StrgLinks, gedrueckt: false);
    }

    private static (double X, double Y) Griff(Feldmass mass) =>
        ((mass.Breite - 4) * mass.Zoom / 100.0, (mass.Hoehe - 4) * mass.Zoom / 100.0);

    [Fact]
    public void Strg_Plus_Minus_Null_zoomen_und_merken_und_entfernen()
    {
        var feld = Baue();

        Strg(feld, TasteGleich);
        Assert.Equal((110, new Groesse(Zoom: 110)), (_welt.Mass.Zoom, _welt.Gemerkt));
        Strg(feld, TasteMinus);
        Strg(feld, TasteMinus);
        Assert.Equal(90, _welt.Mass.Zoom);
        Strg(feld, TasteNull);

        Assert.Equal((100, new Groesse()), (_welt.Mass.Zoom, _welt.Gemerkt));
        Assert.True(feld.Stand.Offen);
        Assert.DoesNotContain(_welt.Weitergereicht, w => w.Code is TasteGleich or TasteMinus or TasteNull);
    }

    [Fact]
    public void Abgeschaltet_gehen_die_Tasten_ins_Programm_und_Gemerktes_zaehlt_nicht()
    {
        _welt.Gemerkt = new Groesse(8, 4, 150);
        var feld = Baue(aenderbar: false);

        Assert.Equal((Mass.Raster, 100), (_welt.Mass.Raster, _welt.Mass.Zoom));
        Strg(feld, TasteMinus);

        Assert.False(feld.Stand.Offen);
        Assert.Contains((TasteMinus, true), _welt.Weitergereicht);
        Assert.Equal((new Groesse(8, 4, 150), 0), (_welt.Gemerkt, _welt.Groessenschreiben));
    }

    [Fact]
    public void Ein_Baustein_auf_Strg_Minus_gewinnt_und_ohne_Kuerzel_wird_wieder_gezoomt()
    {
        var baustein = new Baustein("datei:a", "A", "", Herkunft.Datei);
        _welt.Bestand = new Bausteinbestand(
            new Dictionary<string, Baustein> { [baustein.Schluessel] = baustein },
            new Belegungstafel([KeyValuePair.Create(new Kuerzel("-", false), baustein.Schluessel)]));
        _welt.Texte[baustein.Schluessel] = Ergebnis<string>.Gut("x");
        var feld = Baue();

        Strg(feld, TasteMinus);
        Assert.Equal(["x"], _welt.Eingesetzt);
        Assert.Equal(100, _welt.Mass.Zoom);

        var ohne = Baue(kuerzel: Kuerzelmodus.Aus);
        Strg(ohne, TasteMinus);
        Assert.Equal(["x"], _welt.Eingesetzt);
        Assert.Equal(90, _welt.Mass.Zoom);
    }

    [Fact]
    public void Strg_Mausrad_zoomt_ohne_Strg_wird_gerollt()
    {
        var feld = Baue();

        feld.Rollen(-2);
        Assert.Equal(100, _welt.Mass.Zoom);
        feld.Taste(1, Tastencodes.StrgLinks, gedrueckt: true);
        feld.Rollen(-2);
        Assert.Equal(120, _welt.Mass.Zoom);
        feld.Rollen(3);
        Assert.Equal(90, _welt.Mass.Zoom);
    }

    [Fact]
    public void Nach_dem_Zoomen_mit_der_Maus_kommt_kein_Tastenbild()
    {
        var feld = Baue();
        feld.Taste(1, Tastencodes.StrgLinks, gedrueckt: true);
        feld.Rollen(-1);
        _uhr.Vor(1000);
        feld.Takt();

        Assert.False(feld.Stand.Tastenbild);
    }

    [Fact]
    public void Der_Zug_am_Griff_zaehlt_in_vergroesserten_Zellen_und_merkt_erst_beim_Loslassen()
    {
        _welt.Gemerkt = new Groesse(Zoom: 150);
        var feld = Baue();
        var (x, y) = Griff(_welt.Mass);

        Assert.True(feld.Groessengriff(x, y));
        Assert.True(feld.GreifeGroesse(x, y));
        feld.ZieheGroesse(2 * 60, 3 * 60);
        Assert.Equal(new Rastermass(Mass.Raster.Spalten + 2, Mass.Raster.Zeilen + 3), _welt.Mass.Raster);
        Assert.Equal(0, _welt.Groessenschreiben);
        feld.LasseGroesse();

        Assert.Equal(new Groesse(_welt.Mass.Raster.Spalten, _welt.Mass.Raster.Zeilen, 150), _welt.Gemerkt);
    }

    [Fact]
    public void Der_Doppelklick_stellt_den_Standard_her_zwei_langsame_Klicks_nicht()
    {
        _welt.Gemerkt = new Groesse(Zoom: 150);
        var feld = Baue();
        var (x, y) = Griff(_welt.Mass);

        Assert.True(feld.GreifeGroesse(x, y));
        feld.LasseGroesse();
        _uhr.Vor(500);
        Assert.True(feld.GreifeGroesse(x, y));
        feld.LasseGroesse();
        Assert.Equal(150, _welt.Mass.Zoom);
        _uhr.Vor(200);
        Assert.False(feld.GreifeGroesse(x, y));

        Assert.Equal((100, new Groesse()), (_welt.Mass.Zoom, _welt.Gemerkt));
    }

    [Fact]
    public void Der_Bildschirm_kuerzt_nur_die_Anzeige_das_Gemerkte_bleibt()
    {
        _welt.Gemerkt = new Groesse(20, 8);
        _welt.Bildschirm = new Abmessung(500, 2000);
        var feld = Baue();

        Assert.True(_welt.Mass.Aussen.Breite <= 500);
        Assert.Equal(new Groesse(20, 8), _welt.Gemerkt);

        Strg(feld, TasteMinus); // nur der Zoom ändert sich
        Assert.Equal(new Groesse(20, 8, 90), _welt.Gemerkt);

        _welt.Bildschirm = new Abmessung(3000, 2000);
        Tippe(feld, Tastencodes.Esc);
        feld.Takt(); // wie im Dienst: das nächste Bild entsteht vorab, noch in der alten Größe
        feld.Umschalten();
        Assert.Equal(new Rastermass(20, 8), _welt.Mass.Raster);
        Assert.Equal(new Rastermass(20, 8), _welt.Rasterbild!.Mass);
    }

    [Theory]
    [InlineData(25, 0)] // unter einer halben Zelle
    [InlineData(-900, -900)] // weit über die Untergrenze hinaus
    public void Nachfassen_nach_einem_Zug_ohne_Wirkung_ist_kein_Doppelklick(double wegX, double wegY)
    {
        var klein = Groessenregeln.Kleinstes(Mass);
        var gemerkt = new Groesse(klein.Spalten, klein.Zeilen, 150);
        _welt.Gemerkt = gemerkt;
        var feld = Baue();
        var (x, y) = Griff(_welt.Mass);

        feld.GreifeGroesse(x, y);
        feld.ZieheGroesse(wegX, wegY);
        feld.LasseGroesse();
        _uhr.Vor(300);

        Assert.True(feld.GreifeGroesse(x, y));
        Assert.Equal((150, gemerkt), (_welt.Mass.Zoom, _welt.Gemerkt));
    }

    [Fact]
    public void Ein_Klick_vor_dem_Schliessen_zaehlt_danach_nicht_als_halber_Doppelklick()
    {
        _welt.Gemerkt = new Groesse(Zoom: 150);
        var feld = Baue();
        var (x, y) = Griff(_welt.Mass);
        feld.GreifeGroesse(x, y);
        feld.LasseGroesse();
        Tippe(feld, Tastencodes.Esc);
        feld.Umschalten();

        Assert.True(feld.GreifeGroesse(x, y));
        Assert.Equal(150, _welt.Mass.Zoom);
    }

    [Fact]
    public void Nach_einem_Zug_stellt_der_Doppelklick_den_Standard_wieder_her()
    {
        var feld = Baue();
        var (x, y) = Griff(_welt.Mass);
        feld.GreifeGroesse(x, y);
        feld.ZieheGroesse(2 * 40, 0);
        feld.LasseGroesse();

        (x, y) = Griff(_welt.Mass);
        Assert.True(feld.GreifeGroesse(x, y));
        feld.LasseGroesse();
        _uhr.Vor(200);

        Assert.False(feld.GreifeGroesse(x, y));
        Assert.Equal((Mass.Raster, new Groesse()), (_welt.Mass.Raster, _welt.Gemerkt));
    }

    [Fact]
    public void Hin_und_zurueck_gezogen_ist_kein_Klick()
    {
        _welt.Gemerkt = new Groesse(Zoom: 150);
        var feld = Baue();
        var (x, y) = Griff(_welt.Mass);
        feld.GreifeGroesse(x, y);
        feld.ZieheGroesse(2 * 60, 0);
        feld.ZieheGroesse(0, 0);
        feld.LasseGroesse();
        _uhr.Vor(300);

        Assert.True(feld.GreifeGroesse(x, y));
        Assert.Equal((150, new Groesse(Zoom: 150)), (_welt.Mass.Zoom, _welt.Gemerkt));
    }

    [Fact]
    public void Eine_Groessentaste_laesst_das_per_Knopf_geoeffnete_Tastenbild_stehen()
    {
        var mass = Mass with { Knoepfe = true };
        _welt.Mass = mass;
        var feld = Baue(mass: mass);
        var knopf = mass.Ordne(_welt.Rasterbild!).First(p => p.Art == Zielart.Tasten).Feld;
        feld.Klick(knopf.X + (knopf.Breite / 2.0), knopf.Y + (knopf.Hoehe / 2.0));
        Assert.True(feld.Stand.Tastenbild);

        Strg(feld, TasteGleich);

        Assert.Equal((110, true), (_welt.Mass.Zoom, feld.Stand.Tastenbild));
    }

    private static void HalteStrgBisZumTastenbild(Feldsteuerung feld, Uhr uhr)
    {
        feld.Taste(1, Tastencodes.StrgLinks, gedrueckt: true);
        uhr.Vor(400);
        feld.Takt();
        Assert.True(feld.Stand.Tastenbild);
    }

    [Theory]
    [InlineData(TasteGleich)]
    [InlineData(TasteMinus)]
    [InlineData(TasteNull)]
    public void Eine_Groessentaste_nimmt_das_gehaltene_Tastenbild_weg(int taste)
    {
        var feld = Baue();
        HalteStrgBisZumTastenbild(feld, _uhr);

        Tippe(feld, taste);

        Assert.False(feld.Stand.Tastenbild);
        Assert.True(feld.Stand.Offen);
    }

    [Fact]
    public void Das_Mausrad_nimmt_das_gehaltene_Tastenbild_weg()
    {
        var feld = Baue();
        HalteStrgBisZumTastenbild(feld, _uhr);

        feld.Rollen(-1);

        Assert.False(feld.Stand.Tastenbild);
        Assert.Equal(110, _welt.Mass.Zoom);
    }

    [Fact]
    public void Am_Griff_mit_gehaltenem_Strg_kommt_kein_Tastenbild()
    {
        var feld = Baue();
        var (x, y) = Griff(_welt.Mass);
        feld.Taste(1, Tastencodes.StrgLinks, gedrueckt: true);

        feld.GreifeGroesse(x, y);
        _uhr.Vor(1000);
        feld.Takt();

        Assert.False(feld.Stand.Tastenbild);
    }

    [Fact]
    public void Unter_einem_Blatt_gibt_es_keinen_Griff_und_ein_neues_Raster_schliesst_es()
    {
        _welt.Gemerkt = new Groesse(Spalten: 8);
        var feld = Baue();
        var (x, y) = Griff(_welt.Mass);
        Tippe(feld, Tastencodes.F2);
        Assert.True(feld.Stand.Menue);
        Assert.False(feld.Groessengriff(x, y));

        Strg(feld, TasteGleich); // nur der Zoom: das Blatt bleibt
        Assert.True(feld.Stand.Menue);
        Strg(feld, TasteNull); // zurück zu den Spalten der Konfiguration

        Assert.False(feld.Stand.Menue);
        Assert.Equal(Mass.Raster, _welt.Rasterbild!.Mass);
    }

    [Fact]
    public void Ein_Zug_an_den_Zeilen_laesst_die_vom_Bildschirm_gekuerzten_Spalten_gemerkt()
    {
        _welt.Gemerkt = new Groesse(20, 4);
        _welt.Bildschirm = new Abmessung(500, 2000);
        var feld = Baue();
        Assert.True(_welt.Mass.Raster.Spalten < 20);
        var (x, y) = Griff(_welt.Mass);

        feld.GreifeGroesse(x, y);
        feld.ZieheGroesse(0, 2 * 40);
        feld.LasseGroesse();

        Assert.Equal(new Groesse(20, 6), _welt.Gemerkt);
    }

    [Fact]
    public void Geht_das_Feld_mitten_im_Ziehen_zu_bleibt_die_Groesse_trotzdem()
    {
        var feld = Baue();
        var (x, y) = Griff(_welt.Mass);
        feld.GreifeGroesse(x, y);
        feld.ZieheGroesse(80, 0);
        Tippe(feld, Tastencodes.Esc);

        feld.Umschalten();

        Assert.Equal(Mass.Raster.Spalten + 2, _welt.Mass.Raster.Spalten);
        Assert.Equal(new Groesse(Spalten: Mass.Raster.Spalten + 2), _welt.Gemerkt);
    }

    [Fact]
    public void Ein_Klick_trifft_auch_vergroessert()
    {
        _welt.Gemerkt = new Groesse(Zoom: 200);
        var feld = Baue();
        var platz = _welt.Mass.Ordne(_welt.Rasterbild!).First(p => p.Art == Zielart.Eintrag && p.Index == 1).Feld;

        feld.Klick((platz.X + 5) * 2, (platz.Y + 5) * 2);

        Assert.Equal(["e1"], _welt.Eingesetzt);
    }
}

public sealed class GroessenDateiTests : IDisposable
{
    private readonly string _ordner = Directory.CreateTempSubdirectory("ef-g-").FullName;
    private readonly List<string> _warnungen = [];

    private string Pfad => Path.Combine(_ordner, "tief", "groesse.json");

    private GroessenDatei Datei() => new(Pfad, _warnungen.Add);

    public void Dispose() => Directory.Delete(_ordner, recursive: true);

    [Fact]
    public void Gemerktes_kommt_wieder_und_die_Vorfassung_bleibt()
    {
        Assert.Equal(new Groesse(), Datei().Lade());

        Datei().Speichere(new Groesse(12, Zoom: 120));
        Datei().Speichere(new Groesse(Zeilen: 8));

        Assert.Equal(new Groesse(Zeilen: 8), Datei().Lade());
        Assert.Contains("\"spalten\": 12", File.ReadAllText(Pfad + ".vorher"));
        Assert.DoesNotContain("spalten", File.ReadAllText(Pfad));
        Assert.Empty(_warnungen);
    }

    [Fact]
    public void Der_Standard_entfernt_die_Datei_und_nichts_sonst()
    {
        Datei().Speichere(new Groesse(12));
        var daneben = Path.Combine(_ordner, "tief", "verlauf.json");
        File.WriteAllText(daneben, "x");

        Datei().Speichere(new Groesse());

        Assert.False(File.Exists(Pfad));
        Assert.Equal("x", File.ReadAllText(daneben));
        Assert.Equal(new Groesse(), Datei().Lade());
    }

    [Theory]
    [InlineData("kein json")]
    [InlineData("null")]
    public void Beschaedigtes_wird_beiseitegelegt(string inhalt)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Pfad)!);
        File.WriteAllText(Pfad, inhalt);

        Assert.Equal(new Groesse(), Datei().Lade());

        var beiseite = Assert.Single(Directory.GetFiles(Path.GetDirectoryName(Pfad)!, "groesse.json.kaputt-*"));
        Assert.Equal(inhalt, File.ReadAllText(beiseite));
        Assert.NotEmpty(_warnungen);
    }

    [Fact]
    public void Eine_neuere_Fassung_bleibt_wie_sie_ist()
    {
        const string Neuer = """{ "fassung": 2, "spalten": 12 }""";
        Directory.CreateDirectory(Path.GetDirectoryName(Pfad)!);
        File.WriteAllText(Pfad, Neuer);
        var datei = Datei();

        Assert.Equal(new Groesse(), datei.Lade());
        datei.Speichere(new Groesse(9));
        datei.Speichere(new Groesse());

        Assert.Equal(Neuer, File.ReadAllText(Pfad));
    }
}

public sealed class GroesseZeichnenTests
{
    [Fact]
    public void Verschieben_und_Groesse_sind_ab_Werk_an_und_abschaltbar()
    {
        Assert.True(new Optionen().Verschieben);
        Assert.True(new Optionen().Mass().Griff);
        Assert.True(new Optionen().Einstellungen().GroesseAenderbar);
        var aus = new Optionen { GroesseAenderbar = false };
        Assert.False(aus.Mass().Griff);
        Assert.False(aus.Einstellungen().GroesseAenderbar);
    }

    [Fact]
    public void Gezeichnet_wird_in_der_gewaehlten_Groesse_der_Griff_nur_mit_Knoepfen()
    {
        var optionen = Zeichenvorgaben.Neu();
        using var zeichner = Feldzeichner.Aus(optionen.Mass(), optionen.EmojiSchriftPfad).Wert!;
        var auswahl = Auswahl.Oeffne([new Ansicht(Ansichtsart.Senke, [])], new Rastermass(10, 6));

        Feldbild Bild(Feldmass mass)
        {
            zeichner.Mass = mass;
            return zeichner.Zeichne(auswahl, Verlauf.Leer, 2);
        }

        var gross = Bild(optionen.Mass() with { Zoom = 150 });
        var breit = Bild(optionen.Mass() with { Raster = new(13, 8) });

        Assert.Equal((684, 600, 150, 684 * 600 * 16), (gross.Breite, gross.Hoehe, gross.Zoom, gross.Pixel.Length));
        Assert.Equal((588, 488, 100), (breit.Breite, breit.Hoehe, breit.Zoom));
        Assert.NotEqual(Bild(optionen.Mass()).Pixel, Bild(optionen.Mass() with { Griff = false }).Pixel);
        var ohne = optionen.Mass() with { Knoepfe = false };
        Assert.Equal(Bild(ohne).Pixel, Bild(ohne with { Griff = false }).Pixel);
    }
}
