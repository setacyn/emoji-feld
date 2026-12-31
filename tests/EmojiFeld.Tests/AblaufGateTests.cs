using EmojiFeld.Anwendung;
using EmojiFeld.Kern;
using EmojiFeld.Kern.Ablaeufe;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Tests;

/// <summary>
/// Die Zusagen zur Sicherheit an den Ports: was nicht freigegeben ist, geht nie hinaus, und nach einem Stopp folgt
/// nichts. Ergänzt die Abläufe-Fälle um die Wege, auf denen sich beides umgehen ließe.
/// </summary>
public sealed class AblaufGateTests
{
    private const int TasteG = 34;
    private const int TasteZ = 44;
    private const int TasteA = 30;
    private const int Leertaste = 57;
    private const string Kate = "org.kde.kate";
    private const string Erster = "ablauf:erster.ablauf";
    private const string Zweiter = "ablauf:zweiter.ablauf";

    private static readonly Feldmass Mass = new(40, new Rastermass(8, 4)) { Knoepfe = true };

    private readonly Attrappe _welt = new() { Mass = Mass, Vorschauzeilen = 20 };
    private readonly Uhr _uhr = new();
    private readonly Feldsteuerung _feld;

    public AblaufGateTests()
    {
        Lege("text \"a\"\ntaste tab\ntext \"b\"");
        _welt.Aktuell = new Ziel(Zieltyp.Anderes, Kate) { Fenster = "eins" };
        _feld = Baue(ablaeufe: true);
    }

    private Feldsteuerung Baue(bool ablaeufe)
    {
        var einstellungen = new Feldeinstellungen(
            Mass.Raster, 5, 3, TimeSpan.FromMilliseconds(400), TimeSpan.FromMilliseconds(40), Tastencodes.Punkt,
            Tippmodus.Suchen)
        { Bausteine = true, Ablaeufe = ablaeufe };
        var feld = new Feldsteuerung(_welt.Ausgaenge(), einstellungen, Mass, _uhr);
        Assert.True(feld.Starte().Ok);
        return feld;
    }

    // Zwei Abläufe: „erster“ liegt auf G, „zweiter“ auf Z.
    private void Lege(string erster, string zweiter = "text \"zz\"")
    {
        _welt.Schritte[Erster] = Ergebnis<Ablauf>.Gut(Ablaufleser.Lies(erster).Wert!);
        _welt.Schritte[Zweiter] = Ergebnis<Ablauf>.Gut(Ablaufleser.Lies(zweiter).Wert!);
        _welt.Bestand = new Bausteinbestand(
            new[] { (Erster, "Erster"), (Zweiter, "Zweiter") }.ToDictionary(
                a => a.Item1, a => new Baustein(a.Item1, a.Item2, "", Herkunft.Ablauf)),
            new Belegungstafel(
            [
                KeyValuePair.Create(Kuerzel.Aus("g")!.Value, Erster),
                KeyValuePair.Create(Kuerzel.Aus("z")!.Value, Zweiter),
            ]));
    }

    private Ablauf Inhalt(string schluessel) => _welt.Schritte[schluessel].Wert!;

    private void Offen()
    {
        _feld.TextfeldAktiviert();
        _feld.Inhaltstyp(passwort: false);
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

    private void Mit(int zusatz, int code)
    {
        _feld.Taste(1, zusatz, gedrueckt: true);
        Tippe(code);
        _feld.Taste(2, zusatz, gedrueckt: false);
    }

    private void Vorschau(int taste = TasteG)
    {
        Offen();
        Mit(Tastencodes.StrgLinks, taste);
        Assert.IsType<Ablaufvorschau>(_welt.Blattbild);
    }

    private void Vor(int millisekunden)
    {
        _uhr.Vor(millisekunden);
        _feld.Takt();
    }

    private void Laufe()
    {
        _feld.Takt();

        for (var runden = 0; _feld.Stand.Ablauf; runden++)
        {
            Assert.True(runden < 10_000, "der Lauf endet nicht");
            Vor((int)Math.Ceiling(_feld.Wartezeit!.Value.TotalMilliseconds));
        }
    }

    private List<string> Gesendet() =>
        _welt.Ablauf.Where(a => a.StartsWith("text ", StringComparison.Ordinal)
            || a.StartsWith("druecke ", StringComparison.Ordinal)).ToList();

    private void Starte()
    {
        _welt.Freigegeben.Add((Erster, Inhalt(Erster).Abdruck, Kate));
        Offen();
        Mit(Tastencodes.StrgLinks, TasteG);
        Assert.True(_feld.Stand.Ablauf);
    }

    // „text a“ und „taste tab“ sind hinaus; der Lauf ruht nach der eigenen Taste.
    private void BisNachTab()
    {
        _feld.Takt();
        _feld.Takt();
        Assert.Equal(["text a", "druecke tab"], Gesendet());
    }

    private void NichtsGeschehen()
    {
        _feld.Takt();
        Vor(5000);
        Assert.Empty(Gesendet());
        Assert.Empty(_welt.Freigegeben);
        Assert.False(_feld.Stand.Ablauf);
    }

    private void Klicke(Rechteck feld) => _feld.Klick(feld.X + (feld.Breite / 2), feld.Y + (feld.Hoehe / 2));

    // ---- Freigabe: nur Enter und der Knopf, nur für das Gezeigte ----

    public static TheoryData<string> Flaechen => new() { "kopf", "text", "art", "warnung", "rand" };

    [Theory]
    [MemberData(nameof(Flaechen))]
    public void Ein_Klick_neben_die_Knoepfe_der_Vorschau_gibt_nichts_frei(string wohin)
    {
        var feld = new Dictionary<string, Rechteck>
        {
            ["kopf"] = Mass.Vorschaukopf,
            ["text"] = Mass.Textfeld,
            ["art"] = Mass.Artzeile,
            ["warnung"] = Mass.Warnzeile,
            ["rand"] = new(0, 0, 4, 4),
        }[wohin];
        Vorschau();
        _uhr.Vor(600);

        Klicke(feld);
        _feld.Rechtsklick(feld.X + 2, feld.Y + 2);

        NichtsGeschehen();
        Assert.True(_feld.Stand.Vorschau);
    }

    [Theory]
    [InlineData(Leertaste)]
    [InlineData(TasteA)]
    [InlineData(Tastencodes.Tab)]
    [InlineData(Tastencodes.Entf)]
    [InlineData(Tastencodes.F2)]
    public void Keine_andere_Taste_als_Enter_gibt_frei(int code)
    {
        Vorschau();
        _uhr.Vor(600);

        Tippe(code);

        NichtsGeschehen();
    }

    [Theory]
    [InlineData(0, Tastencodes.Enter)]
    [InlineData(0, Tastencodes.ZiffernblockEnter)]
    [InlineData(Tastencodes.StrgLinks, Tastencodes.Enter)]
    [InlineData(Tastencodes.UmschaltLinks, Tastencodes.Enter)]
    public void Jedes_Enter_gibt_erst_ab_genau_einer_halben_Sekunde_frei(int zusatz, int enter)
    {
        Vorschau();
        _uhr.Vor(499);
        Enter();
        NichtsGeschehen_ohne_Zeit();
        _uhr.Vor(1);

        Enter();
        Laufe();

        Assert.Equal(["text a", "druecke tab", "text b"], Gesendet());

        void Enter()
        {
            if (zusatz == 0)
            {
                Tippe(enter);
            }
            else
            {
                Mit(zusatz, enter);
            }
        }

        void NichtsGeschehen_ohne_Zeit()
        {
            _feld.Takt();
            Assert.Empty(Gesendet());
            Assert.Empty(_welt.Freigegeben);
        }
    }

    [Theory]
    [InlineData(Tastencodes.AltLinks)]
    [InlineData(Tastencodes.MetaLinks)]
    public void Alt_oder_Meta_mit_Enter_bestaetigt_nicht(int zusatz)
    {
        Vorschau();
        _uhr.Vor(600);

        Mit(zusatz, Tastencodes.Enter);

        NichtsGeschehen();
    }

    // Sonst bestätigte ein Enter, das der ersten Vorschau galt, die eben erst gezeigte zweite.
    [Fact]
    public void Eine_neue_Vorschau_beginnt_die_halbe_Sekunde_neu()
    {
        _uhr.Vor(1000); // die Uhr der Probe beginnt bei null
        Vorschau(TasteG);
        _uhr.Vor(5000);
        Mit(Tastencodes.StrgLinks, TasteZ);

        Tippe(Tastencodes.Enter);

        NichtsGeschehen();
        Assert.True(_feld.Stand.Vorschau);
    }

    [Fact]
    public void Nach_dem_Wechsel_der_Vorschau_gilt_die_Freigabe_nur_dem_gezeigten_Ablauf()
    {
        Vorschau(TasteG);
        Mit(Tastencodes.StrgLinks, TasteZ);
        _uhr.Vor(500);

        Tippe(Tastencodes.Enter);
        Laufe();

        Assert.Equal(["text zz"], Gesendet());
        Assert.Equal((Zweiter, Inhalt(Zweiter).Abdruck, Kate), Assert.Single(_welt.Freigegeben));
    }

    [Fact]
    public void Wieder_geoeffnet_muss_das_Ende_der_Liste_erneut_zu_sehen_sein()
    {
        _welt.Vorschauzeilen = 3;
        Lege(string.Join('\n', Enumerable.Range(0, 9).Select(i => $"text \"{i}\"")));
        Vorschau();
        Tippe(Tastencodes.Ende, Tastencodes.Esc);
        Mit(Tastencodes.StrgLinks, TasteG);
        _uhr.Vor(600);

        Tippe(Tastencodes.Enter);

        NichtsGeschehen();
    }

    // Zehn Zeilen, drei sichtbar: eine Raste (zwei Zeilen) reicht nicht.
    [Theory]
    [InlineData(1, 0)]
    [InlineData(3, 0)]
    [InlineData(4, 9)]
    [InlineData(100, 9)]
    public void Das_Mausrad_zaehlt_erst_am_Ende_der_Liste_als_gesehen(int rasten, int gesendet)
    {
        _welt.Vorschauzeilen = 3;
        Lege(string.Join('\n', Enumerable.Range(0, 9).Select(i => $"text \"{i}\"")));
        Vorschau();
        _uhr.Vor(600);

        _feld.Rollen(rasten);
        Klicke(Mass.Blattplaetze(_welt.Blattbild!).Single(p => p.Art == Zielart.Einsetzen).Feld);
        Laufe();

        Assert.Equal(gesendet, Gesendet().Count);
    }

    [Fact]
    public void Aendert_sich_die_Datei_unter_der_Vorschau_laeuft_das_Gezeigte_und_das_Neue_fragt()
    {
        Vorschau();
        var gezeigt = Inhalt(Erster);
        Lege("text \"ganz anders\"");
        _uhr.Vor(600);

        Tippe(Tastencodes.Enter);
        Laufe();

        Assert.Equal(["text a", "druecke tab", "text b"], Gesendet());
        Assert.Equal((Erster, gezeigt.Abdruck, Kate), Assert.Single(_welt.Freigegeben));
        Vorschau();
        Assert.Equal(3, Gesendet().Count);
    }

    [Theory]
    [InlineData("kennwort")]
    [InlineData("weg")]
    [InlineData("neu")]
    public void Verschwindet_das_Feld_unter_der_Vorschau_bestaetigt_Enter_nichts(string wechsel)
    {
        Vorschau();
        _uhr.Vor(600);
        var wege = new Dictionary<string, Action>
        {
            ["kennwort"] = () => _feld.Inhaltstyp(passwort: true),
            ["weg"] = _feld.TextfeldDeaktiviert,
            ["neu"] = _feld.TextfeldAktiviert,
        };

        wege[wechsel]();
        Tippe(Tastencodes.Enter);

        NichtsGeschehen();
        Assert.False(_feld.Stand.Offen);
    }

    [Fact]
    public void Bearbeiten_in_der_Vorschau_ruft_den_Editor_und_gibt_nichts_frei()
    {
        _welt.NurAussen[Erster] = Aussengrund.ZuGross; // der fremde Editor
        Vorschau();
        _uhr.Vor(600);

        Klicke(Mass.Blattplaetze(_welt.Blattbild!).Single(p => p.Art == Zielart.Bearbeiten).Feld);

        Assert.Equal(["editor /daten/" + Erster], _welt.Getan);
        NichtsGeschehen();
    }

    // ---- Stopp: vor, während und zwischen den Schritten ----

    [Theory]
    [InlineData("taste")]
    [InlineData("kennwort")]
    [InlineData("klick")]
    [InlineData("stopp")]
    public void Was_stoppt_waehrend_auf_losgelassene_Tasten_gewartet_wird_laesst_nichts_folgen(string weg)
    {
        _welt.TastenGehalten = true;
        Starte();
        Vor(100);
        var wege = new Dictionary<string, Action>
        {
            ["taste"] = () => Tippe(TasteA),
            ["kennwort"] = () => _feld.Inhaltstyp(passwort: true),
            ["klick"] = () => _feld.Klick(5, 5),
            ["stopp"] = () => _feld.Stoppe(),
        };

        wege[weg]();
        _welt.TastenGehalten = false;
        Vor(5000);

        Assert.False(_feld.Stand.Ablauf);
        Assert.Empty(Gesendet());
    }

    [Fact]
    public void Mitten_im_getakteten_Text_folgt_nach_der_Taste_kein_Zeichen_mehr()
    {
        Lege("takt 50\ntext \"abcdef\"\ntaste enter");
        Starte();
        _feld.Takt();
        Vor(50);

        Tippe(TasteA);
        Vor(5000);

        Assert.Equal(["text a", "text b"], Gesendet());
    }

    [Fact]
    public void Ein_neues_Feld_das_seine_Art_nie_nennt_bekommt_nichts()
    {
        Starte();
        BisNachTab();
        var griffe = _welt.Griffe;

        _feld.TextfeldDeaktiviert();
        _feld.TextfeldAktiviert();
        Laufe();

        Assert.Equal(griffe, _welt.Griffe);
        Assert.Equal(["text a", "druecke tab"], Gesendet());
        Assert.Contains("kein Stopp-Weg", _welt.Laufbild!.Links, StringComparison.Ordinal);
    }

    [Fact]
    public void Folgt_nach_dem_eigenen_Tab_kein_Feld_geht_nichts_mehr_hinaus()
    {
        Starte();
        BisNachTab();

        _feld.TextfeldDeaktiviert();
        Laufe();

        Assert.Equal(["text a", "druecke tab"], Gesendet());
        Offen_nach_der_Sperre();
        Assert.Contains("Textfeld weg", _welt.Meldung, StringComparison.Ordinal);

        void Offen_nach_der_Sperre()
        {
            _uhr.Vor(500);
            Offen();
        }
    }

    // Die Ruhezeit nach einer Taste duldet ein neues Feld, aber nicht ein anderes Ziel.
    [Theory]
    [InlineData(Zieltyp.Anderes, Kate, "zwei")]
    [InlineData(Zieltyp.Anderes, "org.kde.kwrite", "eins")]
    [InlineData(Zieltyp.Terminal, Kate, "eins")] // das eingebettete Terminal desselben Fensters
    [InlineData(Zieltyp.Unbekannt, Kate, "eins")]
    public void Fuehrt_die_eigene_Taste_zu_einem_anderen_Ziel_bekommt_es_nichts(
        Zieltyp typ, string kennung, string fenster)
    {
        Starte();
        BisNachTab();

        _welt.Aktuell = new Ziel(typ, kennung) { Fenster = fenster };
        _feld.TextfeldDeaktiviert();
        _feld.TextfeldAktiviert();
        _feld.Inhaltstyp(passwort: false);
        Laufe();

        Assert.Equal(["text a", "druecke tab"], Gesendet());
        Assert.Contains("anderes Fenster", _welt.Laufbild!.Links, StringComparison.Ordinal);
    }

    [Fact]
    public void Ein_Programm_das_nach_der_Taste_nicht_zur_Ruhe_kommt_wird_genannt()
    {
        Starte();
        BisNachTab();

        foreach (var _ in Enumerable.Range(0, 11))
        {
            _uhr.Vor(100);
            _feld.FeldGeaendert();
        }

        Assert.False(_feld.Stand.Ablauf);
        Assert.Equal(["text a", "druecke tab"], Gesendet());
        Assert.Equal("■ Ablauf beendet: das Programm kommt nicht zur Ruhe", _welt.Laufbild!.Links);
    }

    [Fact]
    public void Nach_einem_Wechsel_der_Skalierung_steht_die_Laufanzeige_wieder()
    {
        Lege("text \"a\"\npause 1000\ntext \"b\"");
        Starte();
        _feld.Takt();
        _welt.Verbirg(); // der Compositor hat die Fläche weggenommen

        _feld.SkalierungGeaendert();
        Vor(10);

        Assert.NotNull(_welt.Sichtbar);
    }

    private void Bausteine(Feldsteuerung feld)
    {
        feld.TextfeldAktiviert();
        feld.Inhaltstyp(passwort: false);
        Assert.Equal(Umschaltergebnis.Geoeffnet, feld.Umschalten());

        for (var i = 0; feld.Stand.Ansicht != "Bausteine"; i++)
        {
            Assert.True(i < 6, "die Ansicht „Bausteine“ fehlt");
            feld.Taste(1, Tastencodes.StrgLinks, gedrueckt: true);
            feld.Taste(1, Tastencodes.Tab, gedrueckt: true);
            feld.Taste(2, Tastencodes.Tab, gedrueckt: false);
            feld.Taste(2, Tastencodes.StrgLinks, gedrueckt: false);
        }
    }

    // ---- Abgeschaltet ----

    [Fact]
    public void Abgeschaltet_nennt_die_Liste_keinen_neuen_Ablauf()
    {
        var feld = Baue(ablaeufe: false);

        Bausteine(feld);

        Assert.Equal([Aktion.Neu, Aktion.Ordner], _welt.Rasterbild!.Aktuell.Abschnitte[^1].Eintraege.Cast<Aktion>());
    }

    // ---- Zahnrad ----

    private void Zahnrad(Menuewahl wahl)
    {
        Vorschau();
        Tippe(Tastencodes.F2);

        for (var i = 0; _welt.Menuebild!.Gewaehlt.Wahl != wahl; i++)
        {
            Assert.True(i < 10, wahl + " fehlt im Menü");
            Tippe(Tastencodes.Runter);
        }
    }

    [Theory]
    [InlineData(Tastencodes.Links)]
    [InlineData(Tastencodes.Rechts)]
    public void Die_Stoppart_wechselt_auch_mit_den_Pfeiltasten(int pfeil)
    {
        Zahnrad(Menuewahl.Stopp);

        Tippe(pfeil);

        Assert.Equal([$"stelle {Erster} Automatisch False Standard Esc"], _welt.Getan);
    }

    [Fact]
    public void Freigabe_zuruecknehmen_trifft_nur_diesen_Ablauf_in_allen_Programmen()
    {
        _welt.Freigegeben.Add((Erster, "x", Kate));
        _welt.Freigegeben.Add((Erster, "y", "konsole (Terminal)"));
        _welt.Freigegeben.Add((Zweiter, "z", Kate));
        Zahnrad(Menuewahl.FreigabeEntziehen);

        Tippe(Tastencodes.Enter);

        Assert.Equal((Zweiter, "z", Kate), Assert.Single(_welt.Freigegeben));
    }

    [Fact]
    public void Das_Zahnrad_eines_unlesbaren_Ablaufs_bietet_Bearbeiten_und_Ansehen_sagt_den_Grund()
    {
        Bausteine(_feld);
        _welt.Schritte[Erster] = Ergebnis<Ablauf>.Schlecht("Zeile 2: unbekannte Taste");

        Tippe(Tastencodes.F2);
        var punkte = _welt.Menuebild!.Punkte.Select(p => p.Wahl).ToList();
        Tippe(Tastencodes.Runter, Tastencodes.Runter, Tastencodes.Enter);

        Assert.Contains(Menuewahl.Bearbeiten, punkte);
        Assert.Equal("Zeile 2: unbekannte Taste", _welt.Meldung);
        NichtsGeschehen();
    }

    [Fact]
    public void Scheitert_Neuer_Ablauf_steht_der_Grund_im_Editor()
    {
        _welt.Ablagefehler = "Keine freie Sammlung „Abläufe“: bitte eine mit Marke versehen.";
        Bausteine(_feld);

        while (_welt.Rasterbild!.Gewaehlt is not Aktion)
        {
            Tippe(Tastencodes.Tab);
        }

        Tippe(Tastencodes.Rechts, Tastencodes.Enter); // die Aktion öffnet den Editor
        _feld.Taste(1, Tastencodes.StrgLinks, gedrueckt: true);
        Tippe(Tastencodes.Enter);
        _feld.Taste(2, Tastencodes.StrgLinks, gedrueckt: false);

        Assert.Equal(_welt.Ablagefehler, _welt.Editorbild!.Hinweis);
        Assert.True(_feld.Stand.Editor);
        Assert.Empty(_welt.Getan);
    }
}
