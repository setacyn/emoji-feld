using EmojiFeld.Anwendung;
using EmojiFeld.Kern;
using EmojiFeld.Kern.Ablaeufe;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Tests;

/// <summary>
/// Der gemerkte Entwurf, „Später“ und das Häkchen „extern öffnen“ an den Ports: wann geschrieben wird, was im Raster
/// steht, was außen aufgeht und was gemerkt bleibt.
/// </summary>
public sealed class EntwurfAnwendungTests
{
    private const int TasteE = 18;
    private const int TasteL = 38;
    private const int TasteS = 31;
    private const int TasteU = 22;
    private const int TasteX = 45;
    private const int TasteZ = 44;
    private const int Komma = 51;
    private const int F2 = Tastencodes.F2;
    private const int F3 = Tastencodes.F3;
    private const string Gruss = "datei:Eigene.md#Gruß";
    private const string Zwei = "datei:Eigene.md#Zwei";
    private const string Lauf = "ablauf:a.ablauf#Lauf";
    private const string Verweis = "verweis:regeln";
    private const string Neu = "datei:neu";
    private const string NeuerLauf = "ablauf:neu";

    private static readonly Feldmass Mass = new(40, Beispiele.Klein) { Knoepfe = true };

    private readonly Attrappe _welt = new();
    private readonly Uhr _uhr = new();
    private Feldsteuerung _feld = null!;

    public EntwurfAnwendungTests()
    {
        foreach (var (code, zeichen) in new[]
                 {
                     (TasteE, "e"), (TasteS, "s"), (TasteU, "u"), (TasteX, "x"), (TasteZ, "z"),
                 })
        {
            _welt.Belegung[code] = zeichen;
            _welt.Beschriftung[code] = zeichen;
        }

        var bausteine = new[]
        {
            new Baustein(Gruss, "Gruß", "Eigene", Herkunft.Datei) { Zeilen = 1 },
            new Baustein(Zwei, "Zwei", "Eigene", Herkunft.Datei) { Zeilen = 1 },
            new Baustein(Lauf, "Lauf", "a", Herkunft.Ablauf) { Zeilen = 1 },
            new Baustein(Verweis, "Regeln", "Eigene", Herkunft.Verweis) { Zeilen = 1 },
        };
        _welt.Bestand = new Bausteinbestand(bausteine.ToDictionary(b => b.Schluessel), new Belegungstafel([]));
        _welt.Texte[Gruss] = Ergebnis<string>.Gut("Gruß");
        _welt.Texte[Zwei] = Ergebnis<string>.Gut("2");
        _welt.Schritte[Lauf] = Ergebnis<Ablauf>.Gut(new Ablauf([new Textschritt("x", 0)], 1, Stoppart.Taste));
        _welt.Texte[Lauf] = Ergebnis<string>.Gut("text \"x\"");
        _welt.NachDemSchreiben = MitNeuem;
    }

    // Der nachgestellte Datenordner bekommt, was eben angelegt wurde.
    private Bausteinbestand MitNeuem(Bausteinbestand bisher)
    {
        var bausteine = bisher.Bausteine.ToDictionary();

        if (_welt.Getan.Any(g => g.StartsWith("lege an ", StringComparison.Ordinal)))
        {
            bausteine[Neu] = new Baustein(Neu, "Neu", "Eigene", Herkunft.Datei) { Zeilen = 1 };
        }

        if (_welt.Getan.Any(g => g.StartsWith("lege Ablauf an ", StringComparison.Ordinal)))
        {
            bausteine[NeuerLauf] = new Baustein(NeuerLauf, "Neu", "a", Herkunft.Ablauf) { Zeilen = 1 };
        }

        return new Bausteinbestand(bausteine, bisher.Tasten);
    }

    // Wie der Dienst: erst starten (dabei wird Gemerktes geladen), dann meldet sich ein Textfeld.
    private void Starte(Bearbeitungsart standard = Bearbeitungsart.Feld, Feldmass? mass = null)
    {
        var einstellungen = new Feldeinstellungen(
            (mass ?? Mass).Raster, 5, 3, TimeSpan.FromMilliseconds(400), TimeSpan.FromMilliseconds(40), Tastencodes.Punkt,
            Tippmodus.Suchen)
        {
            Kuerzel = Kuerzelmodus.Alle,
            Bausteine = true,
            Ablaeufe = true,
            Bearbeiten = standard,
        };
        _feld = new Feldsteuerung(_welt.Ausgaenge(), einstellungen, mass ?? Mass, _uhr);
        Assert.True(_feld.Starte().Ok);
        _feld.TextfeldAktiviert();
        Assert.Equal(Umschaltergebnis.Geoeffnet, _feld.Umschalten());
    }

    private Editorblatt Blatt => _welt.Editorbild ?? throw new Xunit.Sdk.XunitException("kein Editor offen");

    private string Text => Blatt.Entwurf.Inhalt!.Puffer.Text;

    private Entwurf? Gemerkt => _welt.GemerkterEntwurf;

    private void Tippe(params int[] codes)
    {
        foreach (var code in codes)
        {
            _feld.Taste(1, code, gedrueckt: true);
            _feld.Taste(2, code, gedrueckt: false);
            _feld.Takt(); // nach jedem Ereignis, wie in der Schleife des Dienstes
        }
    }

    private void Mit(int zusatz, params int[] codes)
    {
        _feld.Taste(1, zusatz, gedrueckt: true);
        Tippe(codes);
        _feld.Taste(2, zusatz, gedrueckt: false);
        _feld.Takt();
    }

    private void Strg(params int[] codes) => Mit(Tastencodes.StrgLinks, codes);

    private void Warte(int millisekunden)
    {
        _uhr.Vor(millisekunden);
        _feld.Takt();
    }

    // Einfg und „＋ Neu“ gibt es nur in der Ansicht „Bausteine“ (und in der Suche).
    private void ZuBausteinen()
    {
        if (_feld.Stand.Menue)
        {
            Tippe(Tastencodes.Esc);
        }

        for (var i = 0; _feld.Stand.Ansicht != "Bausteine"; i++)
        {
            Assert.True(i < 8, "die Ansicht „Bausteine“ fehlt");
            Strg(Tastencodes.Tab);
        }
    }

    private void Zur(string schluessel)
    {
        ZuBausteinen();
        Tippe(Tastencodes.Pos1);

        for (var i = 0; _welt.Rasterbild!.Gewaehlt!.Schluessel != schluessel; i++)
        {
            Assert.True(i < 60, schluessel + " steht nicht in der Liste");
            Tippe(i < 30 ? Tastencodes.Runter : Tastencodes.Hoch);
        }
    }

    private void Bearbeite(string schluessel = Gruss)
    {
        Zur(schluessel);
        Tippe(F2, TasteE);
    }

    private void Klicke(Zielart art)
    {
        var feld = Mass.Blattplaetze(_welt.Blattbild!).First(p => p.Art == art).Feld;
        _feld.Klick(feld.X + (feld.Breite / 2.0), feld.Y + (feld.Hoehe / 2.0));
        _feld.Takt();
    }

    private void Menuepunkt(Menuewahl wahl)
    {
        for (var i = 0; _welt.Menuebild!.Gewaehlt.Wahl != wahl; i++)
        {
            Assert.True(i < 20, $"der Punkt {wahl} fehlt");
            Tippe(Tastencodes.Runter);
        }
    }

    private void SchliesseUndOeffne()
    {
        Assert.Equal(Umschaltergebnis.Geschlossen, _feld.Umschalten());
        _feld.Takt();
        Assert.Equal(Umschaltergebnis.Geoeffnet, _feld.Umschalten());
        _feld.Takt();
    }

    // ---- Auf die Platte ----

    [Fact]
    public void Eine_Aenderung_steht_spaetestens_nach_einer_halben_Sekunde_auf_der_Platte()
    {
        Starte();
        Bearbeite();
        _welt.Entwurfsschreiben.Clear();

        Tippe(TasteX);
        Warte(499);

        Assert.Empty(_welt.Entwurfsschreiben);
        Assert.Equal(TimeSpan.FromMilliseconds(1), _feld.Wartezeit);
        Warte(1);
        Assert.Equal("Grußx", Assert.Single(_welt.Entwurfsschreiben)!.Inhalt!.Puffer.Text);
        Assert.Null(_feld.Wartezeit);
    }

    [Fact]
    public void Ununterbrochenes_Tippen_schiebt_das_Schreiben_nicht_hinaus()
    {
        Starte();
        Bearbeite();
        _welt.Entwurfsschreiben.Clear();

        for (var i = 0; i < 6; i++)
        {
            Tippe(TasteX);
            Warte(100);
        }

        // Alle 100 ms ein Zeichen: geschrieben wird trotzdem alle halbe Sekunde.
        Assert.Equal("Grußxxxxx", Assert.Single(_welt.Entwurfsschreiben)!.Inhalt!.Puffer.Text);
    }

    [Fact]
    public void Nur_ein_geaenderter_Entwurf_wird_gehalten_und_nach_Zuruecknehmen_wieder_entfernt()
    {
        Starte();
        Bearbeite();
        Tippe(Tastencodes.Links);
        Warte(1000);

        Assert.Empty(_welt.Entwurfsschreiben);

        Tippe(TasteX);
        Warte(500);
        Assert.NotNull(Gemerkt);
        Strg(TasteZ);
        Warte(500);

        Assert.Null(Gemerkt);
    }

    [Fact]
    public void Titel_und_Umbenennen_werden_ebenso_gehalten()
    {
        Starte();
        Zur(Gruss);
        Tippe(F2, TasteU, TasteX);
        Warte(500);

        Assert.Equal((Titelziel.Umbenennen, Gruss, "x"), (Gemerkt!.Ziel, Gemerkt.Bezug, Gemerkt.Titel.Text));
    }

    public static TheoryData<string> Schliessen => new() { "kreuz", "umschalten", "fokus", "kennwort", "abbrechen" };

    [Theory]
    [MemberData(nameof(Schliessen))]
    public void Beim_Schliessen_wird_sofort_geschrieben(string weg)
    {
        Starte();
        Bearbeite();
        Tippe(TasteX);

        switch (weg)
        {
            case "kreuz":
                Klicke(Zielart.Schliessen);
                break;
            case "umschalten":
                Assert.Equal(Umschaltergebnis.Geschlossen, _feld.Umschalten());
                break;
            case "fokus":
                _feld.TextfeldDeaktiviert();
                break;
            case "kennwort":
                _feld.Inhaltstyp(passwort: true);
                break;
            default:
                _feld.Abbrechen();
                break;
        }

        _feld.Takt();

        Assert.False(_feld.Stand.Offen);
        Assert.Equal("Grußx", Gemerkt!.Inhalt!.Puffer.Text);
    }

    [Fact]
    public void Vor_dem_Ende_des_Dienstes_wird_sofort_geschrieben()
    {
        Starte();
        Bearbeite();
        Tippe(TasteX);
        Assert.Null(Gemerkt);

        _feld.SichereEntwurf();

        Assert.Equal("Grußx", Gemerkt!.Inhalt!.Puffer.Text);
        _welt.Entwurfsschreiben.Clear();
        _feld.SichereEntwurf();
        Assert.Empty(_welt.Entwurfsschreiben);
    }

    [Theory]
    [InlineData("speichern")]
    [InlineData("verwerfen")]
    [InlineData("als neu")]
    public void Nach_Speichern_und_Verwerfen_ist_er_von_der_Platte_weg(string weg)
    {
        _welt.Speichern = weg == "als neu" ? (_, _, _) => new Speicherung.Konflikt("anders") : null;
        Starte();
        Bearbeite();
        Tippe(TasteX);
        Warte(500);
        Assert.NotNull(Gemerkt);

        if (weg == "verwerfen")
        {
            Tippe(Tastencodes.Esc);
            Strg(Tastencodes.Entf);
        }
        else
        {
            Strg(Tastencodes.Enter);

            if (weg == "als neu")
            {
                Assert.Equal(Editorfrage.Konflikt, Blatt.Frage);
                Strg(Tastencodes.Enter);
            }
        }

        Warte(500);
        Assert.Null(Gemerkt);
    }

    [Fact]
    public void Scheitert_das_Sichern_sagt_es_der_Editor_und_die_naechste_Aenderung_versucht_es_wieder()
    {
        _welt.Entwurfsfehler = true;
        Starte();
        Bearbeite();
        Tippe(TasteX);
        Warte(500);

        Assert.Equal("Der Entwurf lässt sich nicht sichern.", Blatt.Hinweis);
        Assert.Null(_feld.Wartezeit); // kein Drehen im Kreis
        _welt.Entwurfsfehler = false;
        _feld.SichereEntwurf();
        Assert.Equal("Grußx", Gemerkt!.Inhalt!.Puffer.Text);
    }

    // ---- Nach einem Neustart ----

    private Entwurf Gehalten(string text = "Grußx", bool zurueckgestellt = false) =>
        new(Titelziel.Bearbeiten, Gruss, "Gruß")
        {
            Titel = Editierpuffer.Am("Gruß"),
            Inhalt = new(Herkunft.Datei, "Gruß") { Puffer = Editierpuffer.Aus(text, 2, 2), Stand = "stand" },
            Zurueckgestellt = zurueckgestellt,
        };

    [Fact]
    public void Nach_dem_Start_steht_der_gemerkte_Entwurf_beim_ersten_Oeffnen_wieder_da()
    {
        _welt.GemerkterEntwurf = Gehalten();

        Starte();

        Assert.Equal(("Grußx", 2, "Gruß", "stand"), (Text, Blatt.Entwurf.Inhalt!.Puffer.Cursor,
            Blatt.Entwurf.Titel.Text, Blatt.Entwurf.Inhalt.Stand));
        Assert.Empty(_welt.Entwurfsschreiben);
        Assert.False(Blatt.Entwurf.Zurueckgestellt);
    }

    [Fact]
    public void Ein_zurueckgestellter_Entwurf_steht_nach_dem_Start_als_Hinweiszeile_im_Raster()
    {
        _welt.GemerkterEntwurf = Gehalten(zurueckgestellt: true);

        Starte();

        Assert.False(_feld.Stand.Editor);
        Assert.Equal("Gruß", _welt.Entwurfszeile);
        Assert.Empty(_welt.Entwurfsschreiben);
    }

    [Fact]
    public void Was_beim_Laden_geschah_steht_beim_ersten_Oeffnen_in_der_Fusszeile()
    {
        _welt.Entwurfshinweis = "Der gemerkte Entwurf war nicht lesbar; er liegt beiseite.";

        Starte();

        Assert.Equal(_welt.Entwurfshinweis, _welt.Meldung);
    }

    [Fact]
    public void Gibt_es_den_Eintrag_nach_dem_Neustart_nicht_mehr_wird_der_Text_als_neu_gerettet()
    {
        _welt.GemerkterEntwurf = Gehalten() with { Bezug = "datei:weg" };
        Starte();

        Strg(Tastencodes.Enter);
        Assert.Equal(Editorfrage.Konflikt, Blatt.Frage);
        Strg(Tastencodes.Enter);

        Assert.Equal(["Grußx"], _welt.Angelegt);
        Warte(500);
        Assert.Null(Gemerkt);
    }

    // ---- Später und F3 ----

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Spaeter_zeigt_das_Raster_mit_der_Hinweiszeile_und_haelt_den_Entwurf(bool mitTaste)
    {
        Starte();
        Bearbeite();
        Tippe(TasteX);

        if (mitTaste)
        {
            Tippe(F3);
        }
        else
        {
            Klicke(Zielart.Spaeter);
        }

        Assert.False(_feld.Stand.Editor);
        Assert.True(_feld.Stand.Offen);
        Assert.Equal("Gruß", _welt.Entwurfszeile);
        Assert.Empty(_welt.Getan);
        Warte(500);
        Assert.True(Gemerkt!.Zurueckgestellt);
    }

    [Fact]
    public void Spaeter_ohne_Aenderung_hebt_nichts_auf()
    {
        Starte();
        Bearbeite();

        Tippe(F3);

        Assert.False(_feld.Stand.Editor);
        Assert.Null(_welt.Entwurfszeile);
        Warte(500);
        Assert.Null(Gemerkt);
    }

    private void Zurueckgestellt()
    {
        Bearbeite();
        Tippe(TasteX, F3);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void F3_und_ein_Klick_auf_die_Hinweiszeile_schreiben_weiter(bool mitTaste)
    {
        Starte();
        Zurueckgestellt();
        _welt.Weitergereicht.Clear();

        if (mitTaste)
        {
            Tippe(F3);
        }
        else
        {
            var feld = Mass.Entwurfsfeld;
            _feld.Klick(feld.X + 5, feld.Y + (feld.Hoehe / 2.0));
            _feld.Takt();
        }

        Assert.Equal("Grußx", Text);
        Assert.False(Blatt.Entwurf.Zurueckgestellt);
        Assert.Equal(Rueckweg.Raster, Blatt.Rueckweg);
        Assert.Empty(_welt.Weitergereicht);
        // Nochmal „Später“ geht wieder zurück.
        Tippe(F3);
        Assert.Equal("Gruß", _welt.Entwurfszeile);
    }

    [Fact]
    public void Ein_Doppelklick_auf_Spaeter_oeffnet_den_Editor_nicht_wieder()
    {
        var gross = new Feldmass(44, new(10, 6)) { Knoepfe = true }; // die Vorgabegröße
        Starte(mass: gross);
        Bearbeite();
        Tippe(TasteX);
        var knopf = gross.Blattplaetze(_welt.Blattbild!).First(p => p.Art == Zielart.Spaeter).Feld;
        var (x, y) = (knopf.X + (knopf.Breite / 2.0), knopf.Y + (knopf.Hoehe / 2.0));

        _feld.Klick(x, y);
        Warte(120);
        _feld.Klick(x, y);
        _feld.Takt();

        Assert.False(_feld.Stand.Editor);
        Assert.Equal("Gruß", _welt.Entwurfszeile);
    }

    // Ein Doppelklick auf einen Knopf: der erste wechselt die Fläche, der zweite und dritte treffen dort nichts. Nach
    // der Frist wirkt dieselbe Stelle wieder; das belegt, dass dort etwas liegt.
    private void DoppelklickTrifftNichts(double x, double y)
    {
        _feld.Klick(x, y);
        _feld.Takt();
        var (menue, meldung, zeichnungen) = (_feld.Stand.Menue, _feld.Stand.Meldung, _welt.Zeichnungen);
        var favoriten = _welt.Verlauf.Favoriten.Count;

        foreach (var abstand in new[] { 120, 300 })
        {
            Warte(abstand);
            _feld.Klick(x + 2, y);
            _feld.Takt();
        }

        Assert.Equal(
            (menue, meldung, zeichnungen, favoriten),
            (_feld.Stand.Menue, _feld.Stand.Meldung, _welt.Zeichnungen, _welt.Verlauf.Favoriten.Count));
        Warte(500);
        _feld.Klick(x, y);
        Assert.NotEqual(zeichnungen, _welt.Zeichnungen);
    }

    // Schmal liegen unter „Später“ die Knöpfe der Fußzeile.
    [Theory]
    [InlineData(4, 2)]
    [InlineData(6, 3)]
    public void Der_zweite_Klick_eines_Doppelklicks_auf_Spaeter_trifft_keinen_Knopf_der_Fusszeile(int spalten, int zeilen)
    {
        var schmal = new Feldmass(44, new(spalten, zeilen)) { Knoepfe = true };
        Starte(mass: schmal);
        Bearbeite();
        Tippe(TasteX);
        var knopf = schmal.Blattplaetze(_welt.Blattbild!).First(p => p.Art == Zielart.Spaeter).Feld;
        var (x, y) = (knopf.X + knopf.Breite - 6.0, knopf.Y + (knopf.Hoehe / 2.0));
        Assert.Contains(schmal.Fussknoepfe(), k => k.Feld.Enthaelt(x, y));

        DoppelklickTrifftNichts(x, y);

        Assert.Equal("Gruß", _welt.GemerkterEntwurf!.Name);
    }

    private (double X, double Y) Knopfmitte(Zielart art)
    {
        var feld = Mass.Blattplaetze(_welt.Blattbild!).First(p => p.Art == art).Feld;
        return (feld.X + (feld.Breite / 2.0), feld.Y + (feld.Hoehe / 2.0));
    }

    // Das Programm startet nicht: nach „Anlegen“ steht die Meldung im Raster, ein weiterer Klick nähme sie weg.
    [Fact]
    public void Der_zweite_Klick_eines_Doppelklicks_auf_Anlegen_nimmt_die_Meldung_nicht_weg()
    {
        _welt.Editorfehler = true;
        Starte(Bearbeitungsart.Extern);
        ZuBausteinen();
        Tippe(Tastencodes.Einfg);
        Assert.True(_feld.Stand.Titel);
        var (x, y) = Knopfmitte(Zielart.Einsetzen);

        DoppelklickTrifftNichts(x, y);

        Assert.False(_feld.Stand.Meldung); // der spätere Klick hat sie weggenommen
    }

    [Fact]
    public void Der_zweite_Klick_eines_Doppelklicks_auf_Abbrechen_waehlt_nichts_im_Zahnrad()
    {
        Starte();
        Zur(Gruss);
        Tippe(F2, TasteU);
        Assert.True(_feld.Stand.Titel);
        var (x, y) = Knopfmitte(Zielart.Zurueck);

        DoppelklickTrifftNichts(x, y);

        Assert.Empty(_welt.Getan);
    }

    // Die Marke liegt auf der Stelle von „Speichern“: der zweite Klick schriebe den Entwurf ungesehen.
    [Theory]
    [InlineData(3, 2)]
    [InlineData(10, 6)]
    public void Ein_Doppelklick_auf_die_Marke_oeffnet_den_Editor_und_schreibt_nichts(int spalten, int zeilen)
    {
        var mass = new Feldmass(spalten == 3 ? 40 : 44, new(spalten, zeilen)) { Knoepfe = true };
        Starte(mass: mass);
        Zurueckgestellt();
        var marke = mass.Entwurfsfeld;
        var (x, y) = (marke.X + (marke.Breite / 2.0), marke.Y + (marke.Hoehe / 2.0));

        _feld.Klick(x, y);
        Warte(120);
        _feld.Klick(x, y);
        _feld.Takt();

        Assert.Contains(mass.Blattplaetze(Blatt), p => p.Art == Zielart.Einsetzen && p.Feld.Enthaelt(x, y));
        Assert.True(_feld.Stand.Editor);
        Assert.Empty(_welt.Getan);
        Assert.Equal("Grußx", Text);
    }

    // ---- Doppelklick, durch den der Editor erscheint ----

    private static readonly Feldmass Vorgabegroesse = new(44, new(10, 6)) { Knoepfe = true };

    // Wie der Zeiger: erst wird gefragt, ob dort geschrieben wird; sonst ist es ein Klick.
    private void Druecke(double x, double y)
    {
        if (!_feld.GreifeText(x, y))
        {
            _feld.Klick(x, y);
        }

        _feld.Takt();
    }

    // Der erste Druck öffnet den Editor, der zweite an derselben Stelle tut nichts.
    private void DoppelklickOeffnetNur(Rechteck stelle)
    {
        var (x, y) = (stelle.X + (stelle.Breite / 2.0), stelle.Y + (stelle.Hoehe / 2.0));
        Druecke(x, y);
        Assert.True(_feld.Stand.Editor);
        var (bisher, blatt) = (_welt.Zeichnungen, Blatt);

        Warte(120);
        Druecke(x + 2, y);

        Assert.Equal((true, bisher), (_feld.Stand.Editor, _welt.Zeichnungen));
        Assert.Same(blatt, _welt.Blattbild);
        Assert.Empty(_welt.Getan);
        Assert.Empty(_welt.Angelegt);
    }

    [Fact]
    public void Ein_Doppelklick_auf_Neu_im_Raster_oeffnet_nur_den_Editor()
    {
        Starte(mass: Vorgabegroesse);
        Zur("aktion:neu");

        DoppelklickOeffnetNur(Vorgabegroesse.Ordne(_welt.Rasterbild!)
            .First(p => p.Art == Zielart.Eintrag && p.Index == _welt.Rasterbild!.Index).Feld);

        Assert.True(Blatt.Entwurf.ImTitel); // getippt wird weiter in den Titel
    }

    [Fact]
    public void Ein_Doppelklick_auf_Text_bearbeiten_im_Zahnrad_oeffnet_nur_den_Editor()
    {
        Starte(mass: Vorgabegroesse);
        Zur(Gruss);
        Tippe(F2);
        var punkt = _welt.Menuebild!.Punkte.Select(p => p.Wahl).ToList().IndexOf(Menuewahl.Bearbeiten);

        DoppelklickOeffnetNur(Vorgabegroesse.Menueplaetze(_welt.Menuebild!).ElementAt(punkt).Feld);
    }

    [Theory]
    [InlineData(Zwei)]
    [InlineData(Lauf)]
    public void Ein_Doppelklick_auf_Bearbeiten_unter_der_Vorschau_oeffnet_nur_den_Editor(string schluessel)
    {
        _welt.Texte[Zwei] = Ergebnis<string>.Gut("a\nb");
        Starte(mass: Vorgabegroesse);
        Zur(schluessel);
        Tippe(Tastencodes.Enter);
        Assert.True(_feld.Stand.Vorschau);

        DoppelklickOeffnetNur(
            Vorgabegroesse.Blattplaetze(_welt.Blattbild!).First(p => p.Art == Zielart.Bearbeiten).Feld);
    }

    [Fact]
    public void Ohne_Entwurf_geht_F3_wie_bisher_ins_Programm_und_das_Feld_zu()
    {
        Starte();

        Tippe(F3);

        Assert.False(_feld.Stand.Offen);
        Assert.Equal([(F3, true), (F3, false)], _welt.Weitergereicht);
    }

    [Theory]
    [InlineData(Tastencodes.UmschaltLinks)]
    [InlineData(Tastencodes.StrgLinks)]
    [InlineData(Tastencodes.AltLinks)]
    public void F3_mit_Zusatztaste_gehoert_auch_mit_Entwurf_dem_Programm(int zusatz)
    {
        Starte();
        Zurueckgestellt();
        _welt.Weitergereicht.Clear();

        Mit(zusatz, F3);

        Assert.Contains((F3, true), _welt.Weitergereicht);
        Assert.False(_feld.Stand.Editor);
    }

    [Fact]
    public void Ist_der_Entwurf_gespeichert_geht_F3_wieder_ins_Programm()
    {
        Starte();
        Zurueckgestellt();
        Tippe(F3);
        Strg(Tastencodes.Enter);
        _welt.Weitergereicht.Clear();

        Tippe(F3);

        Assert.Contains((F3, true), _welt.Weitergereicht);
    }

    [Theory]
    [InlineData("neu")]
    [InlineData("neuer ablauf")]
    [InlineData("anderen bearbeiten")]
    [InlineData("selben bearbeiten")]
    [InlineData("umbenennen")]
    [InlineData("vorschau")]
    public void Neu_Bearbeiten_und_Umbenennen_zeigen_zuerst_den_vorhandenen_Entwurf(string weg)
    {
        _welt.Texte[Zwei] = Ergebnis<string>.Gut("a\nb");
        Starte();
        Zurueckgestellt();

        switch (weg)
        {
            case "neu":
                Tippe(Tastencodes.Einfg);
                break;
            case "neuer ablauf":
                Zur("aktion:neuer-ablauf");
                Tippe(Tastencodes.Enter);
                break;
            case "anderen bearbeiten":
                Bearbeite(Zwei);
                break;
            case "selben bearbeiten":
                Bearbeite();
                break;
            case "umbenennen":
                Zur(Zwei);
                Tippe(F2, TasteU);
                break;
            default:
                Zur(Zwei);
                Tippe(Tastencodes.Enter); // die Vorschau des langen Texts
                Klicke(Zielart.Bearbeiten);
                break;
        }

        Assert.Equal(("Grußx", Gruss), (Text, Blatt.Entwurf.Bezug));
        Assert.Equal(weg == "selben bearbeiten" ? null : "Zuerst das Ungespeicherte hier: speichern oder verwerfen.",
            Blatt.Hinweis);
        Assert.Empty(_welt.Getan);
    }

    [Fact]
    public void Einsetzen_geht_mit_zurueckgestelltem_Entwurf_und_wird_nur_bei_offenem_Editor_abgelehnt()
    {
        Starte();
        Bearbeite();
        Tippe(TasteX);

        Assert.Equal(Einsetzausgang.EditorOffen, _feld.Einsetzen(Zwei));
        Tippe(F3);

        Assert.Equal(Einsetzausgang.Eingesetzt, _feld.Einsetzen(Zwei));
        Assert.Equal(["2"], _welt.Eingesetzt);
        Tippe(F3);
        Assert.Equal("Grußx", Text);
    }

    [Fact]
    public void Ein_Ablauf_mit_Fehler_laesst_sich_trotzdem_speichern()
    {
        _welt.Beschriftung[TasteL] = "l";
        Starte();
        Bearbeite(Lauf);
        Strg(TasteL); // als Text
        Tippe(TasteX); // hinter dem schließenden Anführungszeichen
        Assert.False(Ablaufpruefung.Von(Text).Gilt);

        Strg(Tastencodes.Enter);

        Assert.Equal([$"speichere {Lauf} - text \"x\"x"], _welt.Getan);
        Assert.False(_feld.Stand.Editor);
    }

    // ---- Häkchen „extern öffnen“ ----

    private void Haekchen(bool mitMaus)
    {
        if (mitMaus)
        {
            Klicke(Zielart.Extern);
        }
        else
        {
            Strg(TasteE);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Angehakt_geht_der_Eintrag_sofort_aussen_auf_und_die_Wahl_ist_gemerkt(bool mitMaus)
    {
        Starte();
        Bearbeite();
        Assert.False(Blatt.Extern);

        Haekchen(mitMaus);

        Assert.Equal(["editor /daten/" + Gruss], _welt.Getan);
        Assert.False(_feld.Stand.Offen);
        Assert.Equal(Bearbeitungsart.Extern, _welt.Wahl);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Ein_gescheiterter_Start_wird_nicht_gemerkt_und_der_Editor_bleibt(bool mitMaus)
    {
        _welt.Editorfehler = true;
        Starte();
        Bearbeite();

        Haekchen(mitMaus);

        Assert.True(_feld.Stand.Editor);
        Assert.Null(_welt.Wahl);
        Assert.False(Blatt.Extern);
        Assert.StartsWith("Das Programm zum Öffnen startet nicht", Blatt.Hinweis, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Mit_Aenderungen_fragt_das_Haekchen_erst_und_zurueck_verliert_nichts(bool mitMaus)
    {
        Starte();
        Bearbeite();
        Tippe(TasteX);

        Haekchen(mitMaus);

        Assert.Equal((Editorfrage.Oeffnen, "Grußx"), (Blatt.Frage, Text));
        Assert.Empty(_welt.Getan);
        Assert.Null(_welt.Wahl);

        // Verwerfen gibt es hier nicht; getippt wird in der Rückfrage auch nicht.
        Strg(Tastencodes.Entf);
        Tippe(TasteX);
        Assert.Equal((Editorfrage.Oeffnen, "Grußx"), (Blatt.Frage, Text));

        if (mitMaus)
        {
            Klicke(Zielart.Weiter);
        }
        else
        {
            Tippe(Tastencodes.Esc);
        }

        Assert.Equal((Editorfrage.Keine, "Grußx"), (Blatt.Frage, Text));
        Assert.Empty(_welt.Getan);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Speichern_und_oeffnen_schreibt_zuerst_und_oeffnet_dann(bool mitMaus)
    {
        Starte();
        Bearbeite();
        Tippe(TasteX);
        Haekchen(mitMaus);

        if (mitMaus)
        {
            Klicke(Zielart.Einsetzen);
        }
        else
        {
            Strg(Tastencodes.Enter);
        }

        Assert.Equal([$"speichere {Gruss} - Grußx", "editor /daten/" + Gruss], _welt.Getan);
        Assert.False(_feld.Stand.Offen);
        Assert.Equal(Bearbeitungsart.Extern, _welt.Wahl);
        Warte(500);
        Assert.Null(Gemerkt);
    }

    [Fact]
    public void Startet_nach_dem_Speichern_das_Programm_nicht_ist_gespeichert_aber_nichts_gemerkt()
    {
        _welt.Editorfehler = true;
        Starte();
        Bearbeite();
        Tippe(TasteX);
        Strg(TasteE);

        Strg(Tastencodes.Enter);

        Assert.True(_feld.Stand.Offen);
        Assert.False(_feld.Stand.Editor);
        Assert.StartsWith("Gespeichert. Das Programm zum Öffnen startet nicht", _welt.Meldung, StringComparison.Ordinal);
        Assert.Null(_welt.Wahl);
        Assert.Contains($"speichere {Gruss} - Grußx", _welt.Getan);
    }

    [Fact]
    public void Ein_Konflikt_beim_Speichern_und_oeffnen_fragt_wie_sonst_und_oeffnet_nichts()
    {
        _welt.Speichern = (_, _, _) => new Speicherung.Konflikt("anders");
        Starte();
        Bearbeite();
        Tippe(TasteX);
        Strg(TasteE);

        Strg(Tastencodes.Enter);

        Assert.Equal((Editorfrage.Konflikt, "Grußx"), (Blatt.Frage, Text));
        Assert.Empty(_welt.Getan);
        Assert.Null(_welt.Wahl);
    }

    [Fact]
    public void Ein_leerer_Titel_beim_Speichern_und_oeffnen_fuehrt_zurueck_in_den_Editor()
    {
        Starte();
        Bearbeite();
        Tippe(TasteX, Tastencodes.Tab); // Tab im Text ist ein Tabulator
        Mit(Tastencodes.UmschaltLinks, Tastencodes.Tab); // in den Titel
        Strg(TasteE);
        Tippe(Tastencodes.Esc);
        Strg(Tastencodes.Ruecktaste);
        Strg(TasteE);

        Strg(Tastencodes.Enter);

        Assert.Equal((Editorfrage.Keine, "Der Name darf nicht leer sein."), (Blatt.Frage, Blatt.Hinweis));
        Assert.Empty(_welt.Getan);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Bei_einem_neuen_Eintrag_fragt_das_Haekchen_immer_und_vorher_wird_nichts_geschrieben(bool ablauf)
    {
        Starte();

        if (ablauf)
        {
            Zur("aktion:neuer-ablauf");
            Tippe(Tastencodes.Enter);
        }
        else
        {
            ZuBausteinen();
            Tippe(Tastencodes.Einfg);
        }

        Strg(TasteE);

        Assert.Equal(Editorfrage.Oeffnen, Blatt.Frage);
        Assert.Empty(_welt.Getan);

        Strg(Tastencodes.Enter);

        var angelegt = ablauf ? "lege Ablauf an Neuer Ablauf bei" : "lege an Neuer Baustein bei";
        var schluessel = ablauf ? NeuerLauf : Neu;
        Assert.Collection(_welt.Getan,
            g => Assert.StartsWith(angelegt, g, StringComparison.Ordinal),
            g => Assert.Equal("editor /daten/" + schluessel, g));
        Assert.Equal(Bearbeitungsart.Extern, _welt.Wahl);
        Assert.False(_feld.Stand.Offen);
    }

    [Fact]
    public void Ein_noch_gehaltenes_Zeichen_tippt_nach_dem_Haekchen_nicht_in_die_Rueckfrage()
    {
        Starte();
        Bearbeite();
        _feld.Taste(1, TasteX, gedrueckt: true);

        Klicke(Zielart.Extern);
        Warte(1000);
        Warte(1000);

        Assert.Equal((Editorfrage.Oeffnen, "Grußx"), (Blatt.Frage, Text));
    }

    [Fact]
    public void Ein_Haekchen_das_schon_gilt_wird_mit_einem_Klick_abgehakt()
    {
        _welt.Wahl = Bearbeitungsart.Extern;
        _welt.GemerkterEntwurf = Gehalten();
        Starte();
        Assert.True(Blatt.Extern);

        Klicke(Zielart.Extern);

        Assert.False(Blatt.Extern);
        Assert.Null(_welt.Wahl);
        Assert.Equal("Grußx", Text);
        Assert.Empty(_welt.Getan);
    }

    [Fact]
    public void Gleicht_die_Wahl_der_Konfiguration_wird_nichts_gemerkt()
    {
        _welt.GemerkterEntwurf = Gehalten();
        Starte(Bearbeitungsart.Extern);
        Assert.True(Blatt.Extern);

        Klicke(Zielart.Extern);
        Assert.Equal(Bearbeitungsart.Feld, _welt.Wahl);

        Strg(TasteE); // wieder angehakt: ungespeichert, also erst fragen
        Strg(Tastencodes.Enter);

        Assert.Null(_welt.Wahl);
    }

    // ---- „Außen“ gewählt ----

    private void Aussen()
    {
        _welt.Wahl = Bearbeitungsart.Extern;
        Starte();
    }

    [Theory]
    [InlineData(Gruss)]
    [InlineData(Lauf)]
    public void Bearbeiten_folgt_der_Wahl(string schluessel)
    {
        Aussen();

        Bearbeite(schluessel);

        Assert.Equal(["editor /daten/" + schluessel], _welt.Getan);
        Assert.False(_feld.Stand.Offen);
    }

    [Theory]
    [InlineData(Lauf)]
    [InlineData(Zwei)]
    public void Auch_Bearbeiten_unter_der_Vorschau_folgt_der_Wahl(string schluessel)
    {
        _welt.Texte[Zwei] = Ergebnis<string>.Gut("a\nb");
        Aussen();
        Zur(schluessel);
        Tippe(Tastencodes.Enter);
        Assert.True(_feld.Stand.Vorschau);

        Klicke(Zielart.Bearbeiten);

        Assert.Equal(["editor /daten/" + schluessel], _welt.Getan);
    }

    [Theory]
    [InlineData("rechts")]
    [InlineData("links")]
    [InlineData("enter")]
    [InlineData("klick")]
    public void Im_Zahnrad_wechselt_Oeffnen_die_Wahl_und_fuehrt_zurueck(string weg)
    {
        Aussen();
        Zur(Gruss);
        Tippe(F2);
        Menuepunkt(Menuewahl.Oeffnen);
        Assert.Equal("Öffnen ‹ außen ›", _welt.Menuebild!.Gewaehlt.Text);

        switch (weg)
        {
            case "rechts":
                Tippe(Tastencodes.Rechts);
                break;
            case "links":
                Tippe(Tastencodes.Links);
                break;
            case "enter":
                Tippe(Tastencodes.Enter);
                break;
            default:
                var index = _welt.Menuebild.Punkte.ToList().FindIndex(p => p.Wahl == Menuewahl.Oeffnen);
                var feld = Mass.Menueplaetze(_welt.Menuebild).Single(p => p.Index == index).Feld;
                _feld.Klick(feld.X + 5, feld.Y + (feld.Hoehe / 2.0));
                break;
        }

        Assert.Equal("Öffnen ‹ im Feld ›", _welt.Menuebild!.Gewaehlt.Text);
        Assert.Null(_welt.Wahl);
        Menuepunkt(Menuewahl.Bearbeiten);
        Tippe(Tastencodes.Enter);
        Assert.True(_feld.Stand.Editor);
    }

    [Fact]
    public void Den_Punkt_Oeffnen_gibt_es_nur_wo_der_Editor_geht()
    {
        Starte();
        Zur(Verweis);

        Tippe(F2);

        Assert.DoesNotContain(_welt.Menuebild!.Punkte, p => p.Wahl == Menuewahl.Oeffnen);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Neu_fragt_aussen_zuerst_den_Titel_und_legt_erst_nach_Anlegen_an(bool ablauf)
    {
        Aussen();

        if (ablauf)
        {
            Zur("aktion:neuer-ablauf");
            Tippe(Tastencodes.Enter);
        }
        else
        {
            ZuBausteinen();
            Tippe(Tastencodes.Einfg);
        }

        Assert.True(_feld.Stand.Titel);
        Assert.Empty(_welt.Getan);

        Tippe(TasteX, Tastencodes.Enter);

        var angelegt = ablauf ? "lege Ablauf an x bei" : "lege an x bei";
        Assert.Collection(_welt.Getan,
            g => Assert.StartsWith(angelegt, g, StringComparison.Ordinal),
            g => Assert.Equal("editor /daten/" + (ablauf ? NeuerLauf : Neu), g));
        Assert.Equal([ablauf ? _welt.Ablaufvorlage : string.Empty], _welt.Angelegt);
        Assert.False(_feld.Stand.Offen);
        Warte(500);
        Assert.Null(Gemerkt);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Abbrechen_im_Titelblatt_eines_neuen_Eintrags_legt_nichts_an_und_zeigt_das_Raster(bool mitTaste)
    {
        Aussen();
        Zur(Gruss);
        Tippe(Tastencodes.Einfg, TasteX);

        if (mitTaste)
        {
            Tippe(Tastencodes.Esc);
        }
        else
        {
            Klicke(Zielart.Zurueck);
        }

        Assert.True(_feld.Stand.Offen);
        Assert.False(_feld.Stand.Titel);
        Assert.False(_feld.Stand.Menue);
        Assert.Empty(_welt.Getan);
        Warte(500);
        Assert.Null(Gemerkt);
    }

    [Fact]
    public void Scheitert_der_Start_nach_dem_Anlegen_steht_der_Eintrag_gewaehlt_mit_dem_Grund()
    {
        _welt.Editorfehler = true;
        Aussen();
        ZuBausteinen();

        Tippe(Tastencodes.Einfg, Tastencodes.Enter);

        Assert.True(_feld.Stand.Offen);
        Assert.StartsWith("Angelegt. Das Programm zum Öffnen startet nicht", _welt.Meldung, StringComparison.Ordinal);
        Assert.Single(_welt.Angelegt);
    }

    [Fact]
    public void Scheitert_das_Anlegen_bleibt_das_Titelblatt_mit_dem_Grund()
    {
        _welt.Ablagefehler = "Die Sammlung lässt sich nicht ändern.";
        Aussen();
        ZuBausteinen();

        Tippe(Tastencodes.Einfg, TasteX, Tastencodes.Enter);

        Assert.True(_feld.Stand.Titel);
        Assert.Equal("x", _welt.Titelbild!.Entwurf.Titel.Text);
        Assert.Equal(_welt.Ablagefehler, _welt.Titelbild.Hinweis);
    }

    [Fact]
    public void Ein_Titel_fuer_einen_neuen_Eintrag_steht_nach_dem_Neustart_wieder_im_Titelblatt()
    {
        _welt.GemerkterEntwurf = new Entwurf(Titelziel.NeuerBaustein, null, "") { Titel = Editierpuffer.Am("x") };

        Aussen();

        Assert.True(_feld.Stand.Titel);
        Assert.Equal("x", _welt.Titelbild!.Entwurf.Titel.Text);
    }

    [Fact]
    public void Ist_inzwischen_im_Feld_gewaehlt_oeffnet_Anlegen_den_Editor()
    {
        _welt.GemerkterEntwurf = new Entwurf(Titelziel.NeuerBaustein, null, "") { Titel = Editierpuffer.Am("x") };
        _welt.Texte[Neu] = Ergebnis<string>.Gut("");
        Starte();

        Tippe(Tastencodes.Enter);

        Assert.True(_feld.Stand.Editor);
        Assert.Equal(Neu, Blatt.Entwurf.Bezug);
    }

    [Fact]
    public void Ein_vorhandener_Entwurf_geht_auch_aussen_vor_und_Verweise_gehen_aussen_auf()
    {
        _welt.GemerkterEntwurf = Gehalten(zurueckgestellt: true);
        Aussen();

        Zur(Zwei);
        Tippe(F2, TasteE);

        Assert.Equal("Grußx", Text);
        Assert.Empty(_welt.Getan);
        Tippe(F3);
        Zur(Verweis);
        Tippe(F2, TasteE);
        Assert.Equal("Grußx", Text); // auch ein Verweis zeigt zuerst den Entwurf
        Assert.Empty(_welt.Getan);
    }
}
