using EmojiFeld.Anwendung;
using EmojiFeld.Kern;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Tests;

/// <summary>Ansicht „Bausteine“, Zahnrad, Belegen, Tastenbild und Knöpfe an den Ports.</summary>
public sealed class BausteinOberflaecheTests
{
    private const int TasteE = 18;
    private const int TasteG = 34;
    private const int TasteH = 35;
    private const int TasteK = 37;
    private const int TasteC = 46;
    private const int F2 = Tastencodes.F2;

    private static readonly Feldmass Mass = new(40, Beispiele.Klein) { Knoepfe = true };

    private readonly Attrappe _welt = new();
    private readonly Uhr _uhr = new();
    private readonly Feldsteuerung _feld;

    public BausteinOberflaecheTests()
    {
        _welt.Beschriftung[TasteG] = "g";
        _welt.Beschriftung[TasteH] = "h";
        _welt.Beschriftung[TasteK] = "k";
        _welt.Beschriftung[TasteC] = "c";
        _welt.Belegung[TasteE] = "e";
        Bestand();
        _feld = Baue();
    }

    private Feldsteuerung Baue(Kuerzelmodus kuerzel = Kuerzelmodus.Alle, bool bausteine = true)
    {
        var einstellungen = new Feldeinstellungen(
            Beispiele.Klein, 5, 3, TimeSpan.FromMilliseconds(400), TimeSpan.FromMilliseconds(40), Tastencodes.Punkt,
            Tippmodus.Suchen)
        {
            Kuerzel = kuerzel,
            Bausteine = bausteine,
        };
        var feld = new Feldsteuerung(_welt.Ausgaenge(), einstellungen, Mass with { Knoepfe = bausteine }, _uhr);
        Assert.True(feld.Starte().Ok);
        return feld;
    }

    // „Gruß“ liegt auf G, „Konzept“ ist frei, dazu eine Vorlage und eine Texttaste auf H.
    private void Bestand()
    {
        var gruss = new Baustein("datei:gruss", "Gruß", "", Herkunft.Datei) { Zeilen = 1, Auszug = "Viele Grüße" };
        var konzept = new Baustein("datei:konzept", "Konzept", "Prompts", Herkunft.Datei) { Zeilen = 1, Auszug = "Erst" };
        var vorlage = new Baustein("vorlage:datum", "Datum", "Datum und Zeit", Herkunft.Vorlage) { Zeilen = 1 };
        var text = new Baustein("taste:h", "Strg+h", "Tasten", Herkunft.Text) { Auszug = "H!" };
        _welt.Bestand = new Bausteinbestand(
            new[] { gruss, konzept, vorlage, text }.ToDictionary(b => b.Schluessel),
            new Belegungstafel(
            [
                KeyValuePair.Create(new Kuerzel("g", false), "datei:gruss"),
                KeyValuePair.Create(new Kuerzel("h", false), "taste:h"),
            ]));
        _welt.Texte["datei:gruss"] = Ergebnis<string>.Gut("Viele Grüße");
        _welt.Texte["datei:konzept"] = Ergebnis<string>.Gut("Erst Konzept");
        _welt.Texte["vorlage:datum"] = Ergebnis<string>.Gut("{datum}");
        _welt.Texte["taste:h"] = Ergebnis<string>.Gut("H!");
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

    private void Warte(int millisekunden)
    {
        _uhr.Vor(millisekunden);
        _feld.Takt();
    }

    private void Klicke(Zielart art, int index = 0)
    {
        var plaetze = _welt.Blattbild is { } blatt ? Mass.Blattplaetze(blatt) : Mass.Ordne(_welt.Rasterbild!);
        var feld = plaetze.First(p => p.Art == art && p.Index == index).Feld;
        _feld.Klick(feld.X + (feld.Breite / 2.0), feld.Y + (feld.Hoehe / 2.0));
    }

    // Start ist leer, also öffnet „Emojis“; drei Ansichten weiter liegt „Bausteine“.
    private void ZurAnsichtBausteine()
    {
        Offen();
        Strg(Tastencodes.Tab, Tastencodes.Tab, Tastencodes.Tab);
        Assert.Equal("Bausteine", _feld.Stand.Ansicht);
    }

    private void Waehle(string schluessel)
    {
        ZurAnsichtBausteine();

        for (var i = 0; _welt.Rasterbild!.Gewaehlt!.Schluessel != schluessel; i++)
        {
            Assert.True(i < 20, schluessel + " steht nicht in der Liste");
            Tippe(Tastencodes.Runter);
        }
    }

    private void Menuepunkt(Menuewahl wahl)
    {
        for (var i = 0; _welt.Menuebild!.Gewaehlt.Wahl != wahl; i++)
        {
            Assert.True(i < 10, wahl + " fehlt im Menü");
            Tippe(Tastencodes.Runter);
        }
    }

    [Fact]
    public void Die_Ansicht_Bausteine_zeigt_Belegtes_Gruppen_Vorlagen_und_die_Aktionen()
    {
        ZurAnsichtBausteine();

        var abschnitte = _welt.Rasterbild!.Aktuell.Abschnitte;

        Assert.Equal(["Belegt", "Eigene", "Prompts", "Vorlagen", ""], abschnitte.Select(a => a.Titel));
        Assert.Equal(["datei:gruss", "taste:h"], abschnitte[0].Eintraege.Select(e => e.Schluessel));
        Assert.Equal(new Kuerzel("g", false), Assert.IsType<Baustein>(abschnitte[0].Eintraege[0]).Taste);
        Assert.Equal([Aktion.Neu, Aktion.Ordner], abschnitte[^1].Eintraege);
        Assert.All(abschnitte, a => Assert.Equal(1, a.Spalten));
    }

    [Theory]
    [InlineData("Prompts", new[] { "Prompts", "Vorlagen" }, new[] { "datei:eigener", "vorlage:prompt" })]
    [InlineData("Anderes", new[] { "Anderes", "Prompts", "Vorlagen" }, new[] { "vorlage:prompt" })]
    public void Mitgelieferte_Prompts_stehen_als_Gruppe_bei_den_eigenen_und_nicht_unter_Vorlagen(
        string eigeneGruppe, string[] titel, string[] unterPrompts)
    {
        // Die Vorlagen kommen wie im Verzeichnis zuerst; das Eigene steht in der Gruppe trotzdem vorn.
        Baustein[] bausteine =
        [
            new("vorlage:datum", "Datum", "Datum und Zeit", Herkunft.Vorlage),
            new("vorlage:prompt", "Erst Konzept", "Prompts", Herkunft.Vorlage),
            new("datei:eigener", "Eigener", eigeneGruppe, Herkunft.Datei),
        ];
        var bestand = new Bausteinbestand(bausteine.ToDictionary(b => b.Schluessel), Belegungstafel.Leer);

        var abschnitte = Bausteinansicht.Baue(bestand, Kuerzelmodus.Alle).Abschnitte;

        Assert.Equal([.. titel, ""], abschnitte.Select(a => a.Titel));
        Assert.Equal(unterPrompts, abschnitte.Single(a => a.Titel == "Prompts").Eintraege.Select(e => e.Schluessel));
        Assert.Equal(["vorlage:datum"],
            abschnitte.Single(a => a.Titel == "Vorlagen").Eintraege.Select(e => e.Schluessel));
    }

    [Fact]
    public void Enter_auf_einem_Baustein_setzt_ihn_ein_und_zaehlt_ihn_nicht()
    {
        Waehle("datei:konzept");

        Tippe(Tastencodes.Enter);

        Assert.Equal(["Erst Konzept"], _welt.Eingesetzt);
        Assert.True(_feld.Stand.Offen);
        Assert.Empty(_welt.Verlauf.Zuletzt);
    }

    [Theory]
    [InlineData("konz", true)]
    [InlineData("prom", true)] // die Gruppe zählt
    [InlineData("zept", false)] // mitten im Wort: hinten
    public void Die_Suche_findet_Bausteine_nach_Name_und_Gruppe(string suche, bool vorn)
    {
        Offen();
        var code = 200; // Tastencodes ohne eigene Bedeutung

        foreach (var zeichen in suche)
        {
            _welt.Belegung[++code] = zeichen.ToString();
            Tippe(code);
        }

        var abschnitte = _welt.Rasterbild!.Aktuell.Abschnitte;
        var bausteine = Assert.Single(abschnitte, a => a.Titel == "Bausteine");
        Assert.Equal("datei:konzept", Assert.Single(bausteine.Eintraege).Schluessel);
        Assert.Equal(vorn ? 0 : abschnitte.Count - 1, abschnitte.ToList().IndexOf(bausteine));
    }

    [Fact]
    public void Ein_angehefteter_Baustein_steht_beim_naechsten_Oeffnen_unter_Favoriten()
    {
        Waehle("datei:konzept");

        Strg(Tastencodes.Enter);
        Tippe(Tastencodes.Esc);
        _feld.Umschalten();

        Assert.Equal(["datei:konzept"], _welt.Verlauf.Favoriten);
        var abschnitt = _welt.Rasterbild!.Ansichten[0].Abschnitte[0];
        Assert.Equal(("Favoriten: Bausteine", "datei:konzept"), (abschnitt.Titel, abschnitt.Eintraege[0].Schluessel));
    }

    [Fact]
    public void F2_oeffnet_das_Zahnrad_mit_allen_Punkten_Esc_und_F2_schliessen_es()
    {
        Waehle("datei:gruss");

        Tippe(F2);

        Assert.True(_feld.Stand.Menue);
        Assert.Equal(
            [
                Menuewahl.TasteLegen, Menuewahl.TasteLoesen, Menuewahl.Bearbeiten, Menuewahl.Umbenennen,
                Menuewahl.Vorschau, Menuewahl.Oeffnen, Menuewahl.Art, Menuewahl.Sofort, Menuewahl.Danach, Menuewahl.Favorit,
            ],
            _welt.Menuebild!.Punkte.Select(p => p.Wahl));
        Tippe(F2);
        Assert.False(_feld.Stand.Menue);
        Tippe(F2, Tastencodes.Esc);
        Assert.False(_feld.Stand.Menue);
        Assert.True(_feld.Stand.Offen);
        Assert.All(_welt.Weitergereicht, t => Assert.Equal(Tastencodes.StrgLinks, t.Code));
    }

    [Fact]
    public void Ein_Emoji_hat_im_Zahnrad_nur_Belegen_und_Favorit()
    {
        Offen();

        Tippe(F2);

        Assert.Equal([Menuewahl.TasteLegen, Menuewahl.Favorit], _welt.Menuebild!.Punkte.Select(p => p.Wahl));
        Menuepunkt(Menuewahl.Favorit);
        Tippe(Tastencodes.Enter);
        Assert.Equal(["e0"], _welt.Verlauf.Favoriten);
        Assert.Equal("Favorit: an", _welt.Menuebild!.Gewaehlt.Text);
    }

    [Fact]
    public void Art_Ohne_Vorschau_und_Danach_wechseln_mit_Pfeilen_und_werden_gespeichert()
    {
        Waehle("datei:konzept");
        Tippe(F2);

        Menuepunkt(Menuewahl.Art);
        Tippe(Tastencodes.Rechts);
        Menuepunkt(Menuewahl.Sofort);
        Tippe(Tastencodes.Enter);
        Menuepunkt(Menuewahl.Danach);
        Tippe(Tastencodes.Links);

        Assert.Equal(
            [
                "stelle datei:konzept Direkt False Standard",
                "stelle datei:konzept Automatisch True Standard",
                "stelle datei:konzept Automatisch False Offen",
            ],
            _welt.Getan);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Eine_freie_Taste_wird_beim_Belegen_sofort_gespeichert_mit_oder_ohne_Strg(bool mitStrg)
    {
        Waehle("datei:konzept");
        Tippe(F2, Tastencodes.Enter);
        Assert.True(_feld.Stand.Tastenbild);
        Assert.Equal(Tastenbildmodus.Belegen, _welt.Tastenbild!.Modus);

        if (mitStrg)
        {
            Strg(TasteK);
        }
        else
        {
            Tippe(TasteK);
        }

        Assert.Equal(["belege k datei:konzept"], _welt.Getan);
        Assert.False(_feld.Stand.Tastenbild);
        Assert.Equal("Strg+k gehört jetzt „Konzept“.", _welt.Meldung);
        Assert.Empty(_welt.Eingesetzt);
    }

    [Fact]
    public void Eine_vergebene_Taste_fragt_nach_Esc_aendert_nichts_Enter_ersetzt()
    {
        Waehle("datei:konzept");
        Tippe(F2, Tastencodes.Enter);

        Tippe(TasteG);
        Assert.Equal("Strg+g gehört „Gruß“. Trotzdem belegen?", _welt.Tastenbild!.Frage!.Text);
        Tippe(Tastencodes.Esc);
        Assert.Null(_welt.Tastenbild!.Frage);
        Assert.Empty(_welt.Getan);

        Tippe(TasteG, Tastencodes.Enter);
        Assert.Equal(["belege g datei:konzept"], _welt.Getan);
    }

    [Fact]
    public void Ein_Programmkuerzel_fragt_nach_eine_Taste_des_Feldes_geht_nicht()
    {
        Waehle("datei:konzept");
        Tippe(F2, Tastencodes.Enter);

        Tippe(Tastencodes.Tab);
        Assert.Equal("Strg+tab gehört dem Feld.", _welt.Tastenbild!.Hinweis);
        Tippe(TasteC);
        Assert.Contains("brauchen Programme selbst", _welt.Tastenbild!.Frage!.Text);
        Klicke(Zielart.Zurueck, 1); // Nein
        Tippe(Tastencodes.Esc);

        Assert.False(_feld.Stand.Tastenbild);
        Assert.Empty(_welt.Getan);
    }

    [Fact]
    public void Entf_loest_alle_Tasten_des_Eintrags()
    {
        Waehle("datei:gruss");

        Tippe(F2, Tastencodes.Entf);

        Assert.Equal(["loese g"], _welt.Getan);
        Assert.Equal("Strg+g ist wieder frei.", _welt.Meldung);
    }

    [Fact]
    public void E_im_Zahnrad_oeffnet_den_Editor_und_das_Feld_schliesst()
    {
        _welt.NurAussen["datei:gruss"] = Aussengrund.Steuerzeichen; // der fremde Editor
        Waehle("datei:gruss");

        Tippe(F2, TasteE);

        Assert.Equal(["editor /daten/datei:gruss"], _welt.Getan);
        Assert.False(_feld.Stand.Offen);
    }

    [Fact]
    public void Scheitert_das_Speichern_steht_der_Grund_in_der_Fusszeile()
    {
        _welt.Ablagefehler = "bausteine.json ist beschädigt: nichts gespeichert.";
        Waehle("datei:gruss");

        Tippe(F2, Tastencodes.Entf);

        Assert.Equal(_welt.Ablagefehler, _welt.Meldung);
        Assert.False(_feld.Stand.Menue);
    }

    [Fact]
    public void Einfg_legt_einen_Baustein_an_und_zeigt_sein_Zahnrad_mit_Bearbeiten()
    {
        var neu = new Baustein("datei:neu", "Neuer Baustein", "Eigene", Herkunft.Datei);
        _welt.NachDemSchreiben = b => b with
        {
            Bausteine = b.Bausteine.Values.Append(neu).ToDictionary(x => x.Schluessel),
        };
        Waehle("datei:konzept");

        Tippe(Tastencodes.Einfg);
        Assert.Empty(_welt.Getan); // erst der Editor
        Mit(Tastencodes.StrgLinks, Tastencodes.Enter);

        Assert.Equal(["lege an Neuer Baustein bei datei:konzept"], _welt.Getan);
        Assert.Null(_welt.Blattbild);
        Assert.Equal("datei:neu", _welt.Rasterbild!.Gewaehlt!.Schluessel);
    }

    [Fact]
    public void In_der_Suche_wird_das_Getippte_zum_Namen_und_Umschalt_Einfg_oeffnet_den_Ordner()
    {
        Offen();
        _welt.Belegung[101] = "x";
        Tippe(101, Tastencodes.Einfg);
        Assert.Empty(_welt.Getan);
        Mit(Tastencodes.StrgLinks, Tastencodes.Enter);
        Assert.Equal("lege an x bei -", _welt.Getan[^1]);

        _feld.Umschalten();
        _feld.Umschalten();
        Tippe(101);
        Mit(Tastencodes.UmschaltLinks, Tastencodes.Einfg);

        Assert.Equal("ordner /daten", _welt.Getan[^1]);
        Assert.False(_feld.Stand.Offen);
    }

    [Theory]
    [InlineData(Kuerzelmodus.Aus, true, F2)]
    [InlineData(Kuerzelmodus.Alle, false, F2)]
    [InlineData(Kuerzelmodus.Alle, true, Tastencodes.Einfg)] // in „Emojis“ gibt es kein Anlegen
    [InlineData(Kuerzelmodus.Alle, true, Tastencodes.Entf)]
    public void Funktionstasten_gehen_ins_Programm_wo_es_die_Funktion_nicht_gibt(
        Kuerzelmodus kuerzel, bool bausteine, int code)
    {
        var feld = Baue(kuerzel, bausteine);
        feld.TextfeldAktiviert();
        feld.Umschalten();

        feld.Taste(1, code, gedrueckt: true);

        Assert.False(feld.Stand.Offen);
        Assert.Equal((code, true), _welt.Weitergereicht[^1]);
    }

    [Fact]
    public void Ohne_Bausteine_gibt_es_weder_Ansicht_noch_Knoepfe()
    {
        var feld = Baue(bausteine: false);
        feld.TextfeldAktiviert();
        feld.Umschalten();

        Assert.Equal(4, _welt.Rasterbild!.Ansichten.Count);
        Assert.DoesNotContain((Mass with { Knoepfe = false }).Ordne(_welt.Rasterbild), p => p.Art
            is Zielart.Schliessen or Zielart.Favorit or Zielart.Zahnrad or Zielart.Tasten);
    }

    [Fact]
    public void Strg_gehalten_zeigt_nach_300_ms_das_Tastenbild_und_Loslassen_blendet_es_aus()
    {
        Offen();
        _feld.Taste(1, Tastencodes.StrgLinks, gedrueckt: true);
        Warte(299);
        Assert.False(_feld.Stand.Tastenbild);

        Warte(1);

        Assert.True(_feld.Stand.Tastenbild);
        var g = Assert.Single(_welt.Tastenbild!.Kappen, k => k.Zeichen == "g");
        Assert.Equal("Gruß", g.Name);
        Assert.Equal("G Gruß · H H!", _welt.Tastenbild.Legende);
        _feld.Taste(2, Tastencodes.StrgLinks, gedrueckt: false);
        Assert.False(_feld.Stand.Tastenbild);
        Assert.True(_feld.Stand.Offen);
    }

    [Fact]
    public void Ein_schnelles_Strg_und_Taste_zeigt_das_Tastenbild_nie()
    {
        Offen();
        _feld.Taste(1, Tastencodes.StrgLinks, gedrueckt: true);
        Warte(100);

        Tippe(TasteG);
        Warte(1000);

        Assert.False(_feld.Stand.Tastenbild);
        Assert.Equal(["Viele Grüße"], _welt.Eingesetzt);
    }

    [Fact]
    public void Der_Knopf_haelt_das_Tastenbild_offen_eine_Kappe_setzt_ein_Loesen_loest()
    {
        Offen();
        Klicke(Zielart.Tasten);
        Assert.True(_feld.Stand.Tastenbild);

        Klicke(Zielart.Kappe, TasteG);
        Assert.Equal(["Viele Grüße"], _welt.Eingesetzt);
        Assert.False(_feld.Stand.Tastenbild);

        Klicke(Zielart.Tasten);
        Klicke(Zielart.Loesen);
        Klicke(Zielart.Kappe, TasteH);
        Assert.Equal(["loese h"], _welt.Getan);
        Assert.True(_feld.Stand.Tastenbild);
        Tippe(Tastencodes.Esc);
        Assert.False(_feld.Stand.Tastenbild);
    }

    [Fact]
    public void Die_Knoepfe_schliessen_heften_an_und_oeffnen_das_Zahnrad()
    {
        Offen();

        Klicke(Zielart.Favorit);
        Assert.Equal(["e0"], _welt.Verlauf.Favoriten);
        Klicke(Zielart.Zahnrad, -1);
        Assert.True(_feld.Stand.Menue);
        Klicke(Zielart.Punkt, 0);
        Assert.Equal(Tastenbildmodus.Belegen, _welt.Tastenbild!.Modus);
        Klicke(Zielart.Zurueck);
        Klicke(Zielart.Schliessen);
        Assert.False(_feld.Stand.Offen);
    }

    [Fact]
    public void Das_Zahnrad_in_der_Zeile_gehoert_zu_seinem_Eintrag()
    {
        ZurAnsichtBausteine();
        Tippe(Tastencodes.Runter); // das kleine Raster zeigt eine Zeile; jetzt die zweite
        var platz = Mass.Ordne(_welt.Rasterbild!).First(p => p.Art == Zielart.Zahnrad && p.Index == 1);

        _feld.Klick(platz.Feld.X + 2, platz.Feld.Y + 2);

        Assert.Equal("taste:h", _welt.Menuebild!.Eintrag.Schluessel);
        Assert.Empty(_welt.Eingesetzt);
    }

    [Fact]
    public void Ein_Klick_auf_das_Dreieck_oeffnet_die_Hauttoene()
    {
        Offen();
        var feld = Mass.Ordne(_welt.Rasterbild!).First(p => p.Art == Zielart.Eintrag && p.Index == 1).Feld;

        _feld.Klick(feld.X + feld.Breite - 3, feld.Y + feld.Hoehe - 3);

        Assert.Equal("Toene", _feld.Stand.Ansicht);
        Assert.Empty(_welt.Eingesetzt);
    }

    [Fact]
    public void Ein_Vorschau_Knopf_oeffnet_den_Editor()
    {
        _welt.Texte["datei:konzept"] = Ergebnis<string>.Gut("a\nb");
        _welt.NurAussen["datei:konzept"] = Aussengrund.ZuGross; // der fremde Editor
        Waehle("datei:konzept");
        Tippe(Tastencodes.Enter);

        Klicke(Zielart.Bearbeiten);

        Assert.Equal(["editor /daten/datei:konzept"], _welt.Getan);
    }
}
