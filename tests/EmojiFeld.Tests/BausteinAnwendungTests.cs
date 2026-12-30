using EmojiFeld.Anwendung;
using EmojiFeld.Kern;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Tests;

/// <summary>Strg-Tasten, Vorschau und Einsetzen der Bausteine an den Ports.</summary>
public sealed class BausteinAnwendungTests
{
    private const int TasteG = 34;
    private const int TasteA = 30;
    private const string Lang = "Zeile eins\nZeile zwei";

    private static readonly Feldmass Mass = new(40, Beispiele.Klein);

    private readonly Attrappe _welt = new();
    private readonly Uhr _uhr = new();
    private Feldsteuerung _feld;

    public BausteinAnwendungTests()
    {
        Belege(("links", "←"), ("g", Lang));
        _feld = Baue();
    }

    private Feldsteuerung Baue(Kuerzelmodus kuerzel = Kuerzelmodus.Alle, bool nachLangemSchliessen = true)
    {
        var einstellungen = new Feldeinstellungen(
            Beispiele.Klein, 5, 3, TimeSpan.FromMilliseconds(400), TimeSpan.FromMilliseconds(40), Tastencodes.Punkt,
            Tippmodus.Suchen)
        {
            Kuerzel = kuerzel,
            NachLangemSchliessen = nachLangemSchliessen,
        };
        var feld = new Feldsteuerung(_welt.Ausgaenge(), einstellungen, Mass, _uhr);
        Assert.True(feld.Starte().Ok);
        return feld;
    }

    // Je Taste ein Baustein mit diesem Text.
    private void Belege(params (string Taste, string Text)[] tasten)
    {
        Belege(Angaben.Keine, Herkunft.Datei, tasten);
    }

    private void Belege(Angaben angaben, Herkunft herkunft, params (string Taste, string Text)[] tasten)
    {
        var bausteine = tasten.ToDictionary(
            t => "datei:" + t.Taste,
            t => new Baustein("datei:" + t.Taste, t.Taste, "", herkunft) { Angaben = angaben });

        foreach (var (taste, text) in tasten)
        {
            _welt.Texte["datei:" + taste] = Ergebnis<string>.Gut(text);
        }

        _welt.Bestand = new Bausteinbestand(
            bausteine,
            new Belegungstafel(tasten.Select(t => KeyValuePair.Create(Kuerzel.Aus(t.Taste)!.Value, "datei:" + t.Taste))));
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

    private void Strg(params int[] codes)
    {
        _feld.Taste(1, Tastencodes.StrgLinks, gedrueckt: true);
        Tippe(codes);
        _feld.Taste(2, Tastencodes.StrgLinks, gedrueckt: false);
    }

    private IEnumerable<(int Code, bool Gedrueckt)> AnsProgramm() =>
        _welt.Weitergereicht.Where(t => t.Code != Tastencodes.StrgLinks);

    [Fact]
    public void Strg_und_belegte_Taste_setzt_ein_die_Taste_erreicht_das_Programm_nicht_und_das_Feld_bleibt()
    {
        Offen();

        Strg(Tastencodes.Links, Tastencodes.Links);

        Assert.Equal(["←", "←"], _welt.Eingesetzt);
        Assert.Empty(AnsProgramm());
        Assert.True(_feld.Stand.Offen);
        Assert.Empty(_welt.Verlauf.Zuletzt); // Bausteine zählen nicht zu „Zuletzt“
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Bei_geschlossenem_Feld_geht_Strg_Pfeil_ins_Programm(bool nachEsc)
    {
        _feld.TextfeldAktiviert();

        if (nachEsc)
        {
            _feld.Umschalten();
            Tippe(Tastencodes.Esc);
        }

        Strg(Tastencodes.Links);

        Assert.Empty(_welt.Eingesetzt);
        if (nachEsc)
        {
            Assert.Equal([(Tastencodes.Links, true), (Tastencodes.Links, false)], AnsProgramm());
        }
    }

    [Theory]
    [InlineData(Tastencodes.Rechts, false)] // unbelegt
    [InlineData(Tastencodes.Links, true)] // Strg+Umschalt+Pfeil ist nicht belegt
    public void Unbelegtes_schliesst_das_Feld_und_geht_ins_Programm(int code, bool umschalt)
    {
        Offen();

        if (umschalt)
        {
            _feld.Taste(1, Tastencodes.UmschaltLinks, gedrueckt: true);
        }

        Strg(code);

        Assert.False(_feld.Stand.Offen);
        Assert.Empty(_welt.Eingesetzt);
        Assert.Contains((code, true), _welt.Weitergereicht);
    }

    [Theory]
    [InlineData(Kuerzelmodus.OhnePfeile, new[] { "…", "G" })]
    [InlineData(Kuerzelmodus.Aus, new string[0])]
    public void Kuerzel_lassen_sich_ohne_Pfeile_oder_ganz_abschalten(Kuerzelmodus modus, string[] eingesetzt)
    {
        _welt.Beschriftung[Tastencodes.Punkt] = ".";
        Belege(("links", "←"), (".", "…"), ("g", "G"));
        _feld = Baue(modus);
        Offen();

        Strg(Tastencodes.Punkt);
        Strg(TasteG);
        Strg(Tastencodes.Links);

        Assert.Equal(eingesetzt, _welt.Eingesetzt);
        Assert.False(_feld.Stand.Offen);
        Assert.Contains((Tastencodes.Links, true), _welt.Weitergereicht);
    }

    [Fact]
    public void Ein_langer_Text_zeigt_erst_die_Vorschau_der_zweite_Druck_setzt_ein_und_schliesst()
    {
        Offen();

        Strg(TasteG);

        Assert.True(_feld.Stand.Vorschau);
        Assert.Empty(_welt.Eingesetzt);
        Assert.Equal(["Zeile eins", "Zeile zwei"], _welt.Vorschaubild!.Zeilen);

        Strg(TasteG);

        Assert.Equal([Lang], _welt.Eingesetzt);
        Assert.False(_feld.Stand.Offen);
        Assert.Empty(AnsProgramm());
    }

    [Fact]
    public void Enter_bestaetigt_die_Vorschau()
    {
        Offen();

        Strg(TasteG);
        Tippe(Tastencodes.Enter);

        Assert.Equal([Lang], _welt.Eingesetzt);
        Assert.False(_feld.Stand.Offen);
    }

    [Fact]
    public void Esc_geht_von_der_Vorschau_zurueck_ohne_einzusetzen()
    {
        Offen();

        Strg(TasteG);
        Tippe(Tastencodes.Esc);

        Assert.True(_feld.Stand.Offen);
        Assert.False(_feld.Stand.Vorschau);
        Assert.Null(_welt.Vorschaubild);
        Assert.Empty(_welt.Eingesetzt);
        Assert.Empty(AnsProgramm());
    }

    [Theory]
    [InlineData(Danach.Standard, true, false)]
    [InlineData(Danach.Standard, false, true)]
    [InlineData(Danach.Offen, true, true)]
    [InlineData(Danach.Zu, false, false)]
    public void Nach_langem_Text_entscheidet_die_Angabe_am_Baustein_vor_der_Einstellung(
        Danach danach, bool nachLangemSchliessen, bool offen)
    {
        Belege(new Angaben { Danach = danach, Sofort = true }, Herkunft.Datei, ("g", Lang));
        _feld = Baue(nachLangemSchliessen: nachLangemSchliessen);
        Offen();

        Strg(TasteG);

        Assert.Equal([Lang], _welt.Eingesetzt); // sofort: ohne Vorschau
        Assert.Equal(offen, _feld.Stand.Offen);
    }

    [Theory]
    [InlineData(Danach.Standard, true)]
    [InlineData(Danach.Zu, false)]
    public void Ein_kurzer_Text_laesst_das_Feld_offen_ausser_der_Baustein_will_es_zu(Danach danach, bool offen)
    {
        Belege(new Angaben { Danach = danach }, Herkunft.Datei, ("g", "Viele Grüße"));
        Offen();

        Strg(TasteG);

        Assert.Equal(["Viele Grüße"], _welt.Eingesetzt);
        Assert.Equal(offen, _feld.Stand.Offen);
    }

    [Fact]
    public void In_der_Vorschau_wechseln_die_Pfeile_die_Art_und_im_Terminal_wird_geklammert()
    {
        _welt.Aktuell = new Ziel(Zieltyp.Terminal, "org.kde.konsole");
        Offen();
        Strg(TasteG);
        Assert.Equal(Einfuegeart.WieEingefuegt, _welt.Vorschaubild!.Wirksam);

        Tippe(Tastencodes.Links); // „eine Zeile“
        Tippe(Tastencodes.Enter);
        Offen();
        Strg(TasteG);
        Tippe(Tastencodes.Enter);

        Assert.Equal(["Zeile eins Zeile zwei", "\e[200~" + Lang + "\e[201~"], _welt.Eingesetzt);
    }

    [Fact]
    public void Ohne_erkanntes_Ziel_bleibt_automatisch_bei_direkt()
    {
        _welt.Aktuell = Ziel.Unbekannt;
        Offen();

        Strg(TasteG);

        Assert.Equal((Zieltyp.Unbekannt, Einfuegeart.Direkt), (_welt.Vorschaubild!.Ziel.Typ, _welt.Vorschaubild.Wirksam));
        Assert.True(_welt.Vorschaubild.WarntVorShell);
    }

    [Fact]
    public void Die_Knoepfe_der_Vorschau_wirken_mit_der_Maus()
    {
        var plaetze = Mass.Vorschauplaetze().ToDictionary(p => p.Art, p => p.Feld);
        void Klicke(Zielart art) => _feld.Klick(plaetze[art].X + 2, plaetze[art].Y + 2);

        Offen();
        Strg(TasteG);
        Klicke(Zielart.Art);
        Assert.Equal(Einfuegeart.Direkt, _welt.Vorschaubild!.Art);
        Klicke(Zielart.Zurueck);
        Assert.False(_feld.Stand.Vorschau);

        Strg(TasteG);
        Klicke(Zielart.Einsetzen);
        Assert.Equal([Lang], _welt.Eingesetzt);
    }

    [Fact]
    public void Rad_und_Pfeile_rollen_den_Text_der_Vorschau()
    {
        Belege(("g", "1\n2\n3\n4\n5\n6\n7\n8"));
        Offen();
        Strg(TasteG);

        _feld.Rollen(1); // zwei Zeilen je Raste
        Tippe(Tastencodes.Runter);
        Assert.Equal(3, _welt.Vorschaubild!.ErsteZeile);
        Tippe(Tastencodes.Ende);
        Assert.Equal(5, _welt.Vorschaubild!.ErsteZeile);
        Tippe(Tastencodes.Pos1);
        Assert.Equal(0, _welt.Vorschaubild!.ErsteZeile);
    }

    [Fact]
    public void Ein_Buchstabe_verlaesst_die_Vorschau_und_sucht()
    {
        _welt.Belegung[TasteA] = "z";
        Offen();
        Strg(TasteG);

        Tippe(TasteA);

        Assert.False(_feld.Stand.Vorschau);
        Assert.Equal("Suche", _feld.Stand.Ansicht);
    }

    [Fact]
    public void Ein_anderer_Baustein_ersetzt_die_Vorschau()
    {
        Offen();
        Strg(TasteG);

        Strg(Tastencodes.Links);

        Assert.Equal(["←"], _welt.Eingesetzt);
        Assert.False(_feld.Stand.Vorschau);
        Assert.Null(_welt.Vorschaubild); // das Raster ist wieder zu sehen
    }

    [Fact]
    public void Ein_nicht_lesbarer_Baustein_meldet_sich_in_der_Fusszeile_und_nichts_kommt_an()
    {
        _welt.Texte["datei:g"] = Ergebnis<string>.Schlecht("Die Datei ist kein UTF-8-Text.");
        Offen();

        Strg(TasteG);

        Assert.Empty(_welt.Eingesetzt);
        Assert.Equal("Die Datei ist kein UTF-8-Text.", _welt.Meldung);
        Assert.True(_feld.Stand is { Offen: true, Meldung: true });

        Tippe(Tastencodes.Rechts);
        Assert.Null(_welt.Meldung);
    }

    [Fact]
    public void Ein_Hinweis_des_Bestands_steht_beim_Oeffnen_in_der_Fusszeile()
    {
        _welt.Bestand = _welt.Bestand with { Hinweis = "bausteine.json ist beschädigt." };

        Offen();

        Assert.Equal("bausteine.json ist beschädigt.", _welt.Meldung);
    }

    [Fact]
    public void Platzhalter_wirken_in_Vorlagen_in_Dateien_nur_auf_Wunsch()
    {
        Belege(Angaben.Keine, Herkunft.Vorlage, ("g", "{datum}"));
        _feld = Baue();
        Offen();
        Strg(TasteG);

        Belege(("g", "{datum}"));
        _feld.Umschalten();
        _feld.Umschalten();
        Strg(TasteG);

        Belege(new Angaben { Platzhalter = true }, Herkunft.Datei, ("g", "KW {kw}"));
        _feld.Umschalten();
        _feld.Umschalten();
        Strg(TasteG);

        Assert.Equal(["29.12.2026", "{datum}", "KW 53"], _welt.Eingesetzt);
    }

    [Fact]
    public void Der_Cursor_wandert_mit_kurz_geloesten_Zusatztasten_zurueck()
    {
        Belege(new Angaben { Platzhalter = true }, Herkunft.Datei, ("g", "({cursor}x)"));
        Offen();
        _feld.Modifikatoren(new Modifikatoren(4, 0, 2, 0));
        _welt.Ablauf.Clear();

        _feld.Taste(7, TasteG, gedrueckt: true);

        Assert.Equal(
            [
                "text (x)", "maske 0", $"taste {Tastencodes.Links} ab", $"taste {Tastencodes.Links} auf",
                $"taste {Tastencodes.Links} ab", $"taste {Tastencodes.Links} auf", "maske 4",
            ],
            _welt.Ablauf);
    }

    // Ohne Griff kommt das Loslassen nie an: was beim Fensterwechsel gehalten war, gilt danach nicht mehr.
    [Fact]
    public void Nach_einem_Fensterwechsel_gilt_keine_Zusatztaste_mehr_als_gehalten()
    {
        Belege(new Angaben { Platzhalter = true }, Herkunft.Datei, ("g", "({cursor}x)"));
        Offen();
        _feld.Modifikatoren(new Modifikatoren(8, 4, 2, 1)); // Alt gehalten, Feststellen, zweite Belegung
        _feld.TextfeldDeaktiviert();
        _feld.TextfeldAktiviert();
        _welt.Ablauf.Clear();

        Offen();
        Assert.Equal(Einsetzausgang.Eingesetzt, _feld.Einsetzen("g"));

        Assert.Equal(new Modifikatoren(0, 0, 2, 1), _welt.Modifikator);
        Assert.All(_welt.Ablauf.Where(a => a.StartsWith("maske ", StringComparison.Ordinal)),
            a => Assert.Equal("maske 0", a));
    }

    // Ohne Griff ist der Stand unbekannt (oder veraltet): ihn zu schreiben, schaltete die Feststelltaste um.
    [Fact]
    public void Ohne_Tastengriff_fasst_das_Zurueckgehen_die_Sperrtasten_nicht_an()
    {
        Belege(new Angaben { Platzhalter = true }, Herkunft.Datei, ("g", "x{cursor}y"));
        _feld.TextfeldAktiviert();

        Assert.Equal(Einsetzausgang.Eingesetzt, _feld.Einsetzen("g"));

        Assert.Equal(["text xy", $"taste {Tastencodes.Links} ab", $"taste {Tastencodes.Links} auf"], _welt.Ablauf);
    }

    [Fact]
    public void Ein_einzelnes_Zeichen_wiederholt_sich_beim_Halten_ein_langer_Text_nicht()
    {
        Offen();
        _feld.Taste(1, Tastencodes.StrgLinks, gedrueckt: true);

        _feld.Taste(1, Tastencodes.Links, gedrueckt: true);
        Warte(400);
        Warte(40);
        Assert.Equal(["←", "←", "←"], _welt.Eingesetzt);

        // Strg losgelassen: es hört auf, auch wenn der Pfeil noch gehalten ist.
        _feld.Taste(1, Tastencodes.StrgLinks, gedrueckt: false);
        Warte(40);
        Assert.Equal(3, _welt.Eingesetzt.Count);
        Assert.Null(_feld.Wartezeit);

        _feld.Taste(2, Tastencodes.Links, gedrueckt: false);
        _feld.Taste(1, Tastencodes.StrgLinks, gedrueckt: true);
        _feld.Taste(1, TasteG, gedrueckt: true);
        Warte(1000);
        Assert.True(_feld.Stand.Vorschau); // gehalten ist nicht zweimal gedrückt
        Assert.Equal(3, _welt.Eingesetzt.Count);
    }

    [Fact]
    public void Nach_einem_unerwarteten_Fehler_ist_das_Feld_zu_und_laesst_sich_wieder_oeffnen()
    {
        Offen();
        Strg(TasteG);
        var zeichnungen = _welt.Zeichnungen;

        _feld.Abbrechen();

        Assert.False(_feld.Stand.Offen);
        Assert.Null(_welt.Sichtbar);
        Assert.Null(_feld.Wartezeit); // nichts wird vorgezeichnet
        Assert.Equal(zeichnungen, _welt.Zeichnungen);
        Assert.Equal(Umschaltergebnis.Geoeffnet, _feld.Umschalten());
        Assert.False(_feld.Stand.Vorschau);
    }

    private void Warte(int millisekunden)
    {
        _uhr.Vor(millisekunden);
        _feld.Takt();
    }
}
