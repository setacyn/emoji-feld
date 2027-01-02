using EmojiFeld.Anwendung;
using EmojiFeld.Kern;
using EmojiFeld.Kern.Ablaeufe;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Tests;

/// <summary>
/// Abläufe an den Ports, allein mit Attrappen: Freigabe, Start, Stoppwege, Anzeige, Zahnrad und „einsetzen“.
/// Keine Wayland-Verbindung, keine Uhr außer der eingesetzten.
/// </summary>
public sealed class AblaufAnwendungTests
{
    private const int TasteG = 34;
    private const int TasteA = 30;
    private const string Kate = "org.kde.kate";
    private const string Schluessel = "ablauf:probe.ablauf";

    private static readonly Feldmass Mass = new(40, new Rastermass(8, 4)) { Knoepfe = true };

    private readonly Attrappe _welt = new() { Mass = Mass, Vorschauzeilen = 20 };
    private readonly Uhr _uhr = new();
    private Feldsteuerung _feld;
    private Ablauf _ablauf;

    public AblaufAnwendungTests()
    {
        _ablauf = Lege("text \"a\"\ntaste tab\ntext \"b\"");
        _welt.Aktuell = new Ziel(Zieltyp.Anderes, Kate) { Fenster = "eins" };
        _feld = Baue();
    }

    private Feldsteuerung Baue(
        int nachTaste = 150, int hoechstensMinuten = 10, Ablaufansicht ansicht = Ablaufansicht.Liste)
    {
        var einstellungen = new Feldeinstellungen(
            Mass.Raster, 5, 3, TimeSpan.FromMilliseconds(400), TimeSpan.FromMilliseconds(40), Tastencodes.Punkt,
            Tippmodus.Suchen)
        {
            Bausteine = true,
            Ablaeufe = true,
            AblaufNachTaste = TimeSpan.FromMilliseconds(nachTaste),
            AblaufHoechstdauer = TimeSpan.FromMinutes(hoechstensMinuten),
            AblaufAnsicht = ansicht,
        };
        var feld = new Feldsteuerung(_welt.Ausgaenge(), einstellungen, Mass, _uhr);
        Assert.True(feld.Starte().Ok);
        return feld;
    }

    // Legt den Ablauf „probe“ auf G ab, so wie das Verzeichnis ihn läse.
    private Ablauf Lege(string inhalt, Angaben? angaben = null)
    {
        var ablauf = Ablaufleser.Lies(inhalt).Wert!;
        var baustein = new Baustein(Schluessel, "Probe", "", Herkunft.Ablauf) { Angaben = angaben ?? Angaben.Keine };
        _welt.Schritte[Schluessel] = Ergebnis<Ablauf>.Gut(ablauf);
        _welt.Bestand = new Bausteinbestand(
            new Dictionary<string, Baustein> { [Schluessel] = baustein },
            new Belegungstafel([KeyValuePair.Create(Kuerzel.Aus("g")!.Value, Schluessel)]));
        _ablauf = ablauf;
        return ablauf;
    }

    private void Freigegeben(string programm = Kate) => _welt.Freigegeben.Add((Schluessel, _ablauf.Abdruck, programm));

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

    private void Strg(int code)
    {
        _feld.Taste(1, Tastencodes.StrgLinks, gedrueckt: true);
        Tippe(code);
        _feld.Taste(2, Tastencodes.StrgLinks, gedrueckt: false);
    }

    private void Vor(int millisekunden)
    {
        _uhr.Vor(millisekunden);
        _feld.Takt();
    }

    // Läuft in Schritten der gemeldeten Wartezeit; so wartet auch die Dienstschleife.
    private void Laufe(int hoechstens = 10_000)
    {
        _feld.Takt();

        for (var runden = 0; _feld.Stand.Ablauf && runden < hoechstens; runden++)
        {
            Vor((int)Math.Ceiling(_feld.Wartezeit!.Value.TotalMilliseconds));
        }
    }

    private List<string> Gesendet() =>
        _welt.Ablauf.Where(a => a.StartsWith("text ", StringComparison.Ordinal)
            || a.StartsWith("druecke ", StringComparison.Ordinal)).ToList();

    private void Starte()
    {
        Freigegeben();
        Offen();
        Strg(TasteG);
        Assert.True(_feld.Stand.Ablauf);
    }

    // Je Umlauf höchstens ein Schritt: „text a“ und „taste tab“ brauchen zwei.
    private void BisNachTab()
    {
        _feld.Takt();
        _feld.Takt();
        Assert.Equal(["text a", "druecke tab"], Gesendet());
    }

    private void Bausteine()
    {
        Offen();

        for (var i = 0; _feld.Stand.Ansicht != "Bausteine"; i++)
        {
            Assert.True(i < 6, "die Ansicht „Bausteine“ fehlt");
            Strg(Tastencodes.Tab);
        }
    }

    [Fact]
    public void Ohne_Freigabe_erscheint_die_Vorschau_mit_allen_Schritten_und_nichts_geht_hinaus()
    {
        Offen();

        Strg(TasteG);
        _feld.Takt();

        var vorschau = Assert.IsType<Ablaufvorschau>(_welt.Blattbild);
        Assert.Equal(4, vorschau.Zeilen.Count); // Stoppart und drei Schritte
        Assert.True(_feld.Stand.Vorschau);
        Assert.False(_feld.Stand.Ablauf);
        Assert.Empty(Gesendet());
        Assert.Empty(_welt.Freigegeben);
    }

    [Fact]
    public void Enter_bestaetigt_erst_nach_einer_halben_Sekunde_und_die_ausloesende_Taste_nie()
    {
        Offen();
        Strg(TasteG);

        _uhr.Vor(499);
        Tippe(Tastencodes.Enter);
        _uhr.Vor(2000);
        Strg(TasteG);
        _feld.Takt();
        Assert.Empty(Gesendet());
        Assert.True(_feld.Stand.Vorschau);

        Tippe(Tastencodes.Enter);
        Laufe();

        Assert.Equal(["text a", "druecke tab", "text b"], Gesendet());
        Assert.Equal((Schluessel, _ablauf.Abdruck, Kate), Assert.Single(_welt.Freigegeben));
    }

    [Fact]
    public void Erst_wenn_das_Ende_der_Liste_zu_sehen_war_laesst_sich_freigeben()
    {
        _welt.Vorschauzeilen = 3;
        Lege(string.Join('\n', Enumerable.Range(0, 9).Select(i => $"text \"{i}\"")));
        Offen();
        Strg(TasteG);
        _uhr.Vor(600);

        Tippe(Tastencodes.Enter);
        KlickeKnopf(Zielart.Einsetzen);
        Assert.True(_feld.Stand.Vorschau);
        Tippe(Tastencodes.Ende, Tastencodes.Pos1, Tastencodes.Enter); // gesehen bleibt gesehen
        Laufe();

        Assert.Equal(9, Gesendet().Count);
    }

    private void KlickeKnopf(Zielart art)
    {
        var platz = _welt.Mass.Blattplaetze(_welt.Blattbild!).Single(p => p.Art == art).Feld;
        _feld.Klick(platz.X + (platz.Breite / 2), platz.Y + (platz.Hoehe / 2));
    }

    [Fact]
    public void Der_Knopf_gibt_frei_Zurueck_und_Esc_nicht()
    {
        Offen();
        Strg(TasteG);
        _uhr.Vor(600);
        KlickeKnopf(Zielart.Zurueck);
        Strg(TasteG);
        _uhr.Vor(600);
        Tippe(Tastencodes.Esc);
        Assert.Empty(_welt.Freigegeben);

        Strg(TasteG);
        _uhr.Vor(600);
        KlickeKnopf(Zielart.Einsetzen);
        Laufe();

        Assert.Single(_welt.Freigegeben);
        Assert.Equal(3, Gesendet().Count);
    }

    [Theory]
    [InlineData(Zieltyp.Anderes, "org.kde.kwrite")]
    [InlineData(Zieltyp.Terminal, Kate)] // das Terminal im selben Programm
    public void Ein_anderes_Programm_fragt_neu(Zieltyp typ, string kennung)
    {
        Freigegeben();
        _welt.Aktuell = new Ziel(typ, kennung) { Fenster = "eins" };
        Offen();

        Strg(TasteG);
        _feld.Takt();

        Assert.True(_feld.Stand.Vorschau);
        Assert.Empty(Gesendet());
    }

    [Fact]
    public void Ein_geaenderter_Ablauf_fragt_neu_und_sofort_gilt_nicht()
    {
        Freigegeben();
        Lege("text \"a\"\ntaste tab\ntext \"c\"", new Angaben { Sofort = true });
        _welt.Freigegeben.Add((Schluessel, "alter Abdruck", Kate));
        Offen();

        Strg(TasteG);

        Assert.True(_feld.Stand.Vorschau);
    }

    [Fact]
    public void Ist_das_Programm_unbekannt_fragt_jeder_Start_und_nichts_wird_gemerkt()
    {
        _welt.Aktuell = Ziel.Unbekannt;
        Freigegeben();
        _welt.Freigegeben.Clear();
        Offen();
        Strg(TasteG);
        _uhr.Vor(600);
        Tippe(Tastencodes.Enter);
        Laufe();

        Assert.Equal(3, Gesendet().Count);
        Assert.Empty(_welt.Freigegeben);
        Offen();
        Strg(TasteG);
        Assert.True(_feld.Stand.Vorschau);
    }

    [Fact]
    public void Wechselt_das_Ziel_unter_der_Vorschau_wird_neu_gezeigt_statt_gestartet()
    {
        Offen();
        Strg(TasteG);
        _uhr.Vor(600);
        _welt.Aktuell = new Ziel(Zieltyp.Anderes, "org.kde.kwrite") { Fenster = "zwei" };

        Tippe(Tastencodes.Enter);
        _feld.Takt();

        Assert.True(_feld.Stand.Vorschau);
        Assert.Empty(Gesendet());
        Assert.Empty(_welt.Freigegeben);
    }

    [Fact]
    public void Freigegeben_laeuft_er_sofort_mit_Anzeige_und_endet_ohne_Meldung()
    {
        Lege("text \"a\"\npause 100\ntext \"b\"");

        Starte();
        _feld.Takt();
        Assert.Equal(new Laufanzeige("● läuft · Probe · Runde 1", "Taste = Stopp"), _welt.Laufbild);
        Assert.NotNull(_welt.Sichtbar);
        Assert.False(_feld.Stand.Offen);
        Assert.True(_feld.Stand.Griff); // der Wachhund wacht
        Laufe();

        Assert.Null(_welt.Sichtbar);
        Offen();
        Assert.False(_feld.Stand.Meldung);
    }

    [Theory]
    [InlineData(TasteA)]
    [InlineData(Tastencodes.UmschaltLinks)]
    [InlineData(Tastencodes.StrgLinks)]
    public void Eine_neue_Taste_stoppt_und_Druck_wie_Loslassen_bleiben_hier(int code)
    {
        Starte();
        BisNachTab();
        _welt.Weitergereicht.Clear();

        Tippe(code);
        Vor(1000);

        Assert.False(_feld.Stand.Ablauf);
        Assert.Empty(_welt.Weitergereicht);
        Assert.Equal(["text a", "druecke tab"], Gesendet());
        Assert.Null(_welt.Sichtbar);
    }

    [Fact]
    public void Mit_stopp_esc_geht_die_Taste_ins_Programm_und_Esc_bleibt_hier()
    {
        Lege("stopp esc\ntext \"a\"\npause 1000\ntext \"b\"");
        Starte();
        _feld.Takt();
        _welt.Weitergereicht.Clear();

        Tippe(TasteA);
        Assert.True(_feld.Stand.Ablauf);
        Tippe(Tastencodes.Esc);

        Assert.False(_feld.Stand.Ablauf);
        Assert.Equal([(TasteA, true), (TasteA, false)], _welt.Weitergereicht);
    }

    [Fact]
    public void Gehaltene_Tasten_halten_den_Start_auf_und_nach_zwei_Sekunden_ist_Schluss()
    {
        _welt.TastenGehalten = true;
        Starte();
        Vor(1999);
        Assert.True(_feld.Stand.Ablauf);
        Assert.Empty(Gesendet());

        Vor(1);

        Assert.False(_feld.Stand.Ablauf);
        Assert.Contains("Tasten noch gedrückt", _welt.Laufbild!.Links);
    }

    [Fact]
    public void Eine_Taste_die_die_Tastatur_nicht_hat_laesst_den_ganzen_Ablauf_aus()
    {
        _welt.Fehlend.Add("tab");
        Starte();

        _feld.Takt();

        Assert.False(_feld.Stand.Ablauf);
        Assert.Empty(Gesendet());
        Assert.Contains("gibt es auf dieser Tastatur nicht", _welt.Laufbild!.Links);
    }

    // Die Belegung wechselt mitten im Lauf: die Taste still auszulassen, hieße den Rest ins Falsche schreiben.
    [Fact]
    public void Fehlt_eine_Taste_erst_mitten_im_Lauf_endet_er_dort()
    {
        Lege("text \"a\"\ntaste tab\ntext \"b\"");
        Starte();
        _feld.Takt();

        _welt.Fehlend.Add("tab");
        Laufe();

        Assert.False(_feld.Stand.Ablauf);
        Assert.Equal(["text a"], Gesendet());
        Assert.Contains("gibt es auf dieser Tastatur nicht", _welt.Laufbild!.Links);
    }

    [Fact]
    public void Nach_einem_unerwarteten_Fehler_steht_der_Grund_beim_naechsten_Oeffnen_da()
    {
        Lege("text \"a\"\npause 100\ntext \"b\"");
        Starte();
        _feld.Takt();

        _feld.Abbrechen();
        Vor(600); // die Sperre nach jedem Abbruch
        Offen();

        Assert.Equal("Ablauf beendet: unerwarteter Fehler", _welt.Meldung);
    }

    [Fact]
    public void Ein_anderes_Fenster_unter_der_Vorschau_zeigt_sie_neu_auch_beim_selben_Programm()
    {
        Offen();
        Strg(TasteG);
        var zuerst = Assert.IsType<Ablaufvorschau>(_welt.Blattbild);
        _uhr.Vor(600);
        _welt.Aktuell = new Ziel(Zieltyp.Anderes, Kate) { Fenster = "zwei" };

        Tippe(Tastencodes.Enter);
        _feld.Takt();

        var danach = Assert.IsType<Ablaufvorschau>(_welt.Blattbild);
        Assert.NotSame(zuerst, danach);
        Assert.Equal("zwei", danach.Ziel.Fenster);
        Assert.False(_feld.Stand.Ablauf);
        Assert.Empty(Gesendet());
        Assert.Empty(_welt.Freigegeben);
    }

    // Der Druck hält an, nicht erst das Loslassen: auf der Laufanzeige wird nicht gezogen.
    [Fact]
    public void Ein_Druck_der_Maus_haelt_den_Lauf_an_und_gilt_sonst_nicht()
    {
        Lege("text \"a\"\npause 100\ntext \"b\"");
        Assert.False(_feld.DruckStoppt());
        Starte();
        _feld.Takt();

        Assert.True(_feld.DruckStoppt());

        Vor(1000);
        Assert.False(_feld.Stand.Ablauf);
        Assert.False(_feld.DruckStoppt());
        Assert.Equal(["text a"], Gesendet());
    }

    [Fact]
    public void Ein_anderes_Fenster_stoppt_auch_beim_selben_Programm()
    {
        Lege("text \"a\"\npause 100\ntext \"b\"");
        Starte();
        _feld.Takt();

        _welt.Aktuell = new Ziel(Zieltyp.Anderes, Kate) { Fenster = "zwei" };
        Vor(50);

        Assert.False(_feld.Stand.Ablauf);
        Assert.Equal(["text a"], Gesendet());
        Assert.Contains("anderes Fenster", _welt.Laufbild!.Links);
    }

    [Theory]
    [InlineData("zurueck", "anderes Feld")]
    [InlineData("kennwort", null)]
    [InlineData("weg", null)]
    public void Ein_Wechsel_waehrend_der_Pause_stoppt(string wechsel, string? angezeigt)
    {
        Lege("text \"a\"\npause 500\ntext \"b\"");
        Starte();
        Laufe(hoechstens: 1);

        switch (wechsel)
        {
            case "zurueck":
                _feld.FeldGeaendert();
                break;
            case "kennwort":
                _feld.Inhaltstyp(passwort: true);
                break;
            default:
                _feld.TextfeldDeaktiviert();
                break;
        }

        Vor(1000);
        Assert.False(_feld.Stand.Ablauf);
        Assert.Equal(["text a"], Gesendet());
        Assert.Equal(angezeigt is null, _welt.Sichtbar is null);
    }

    // Ohne Textfeld lässt sich am Cursor nichts zeigen: die Meldung kommt beim nächsten Öffnen.
    [Fact]
    public void Nach_Feldverlust_steht_die_Meldung_beim_naechsten_Oeffnen_genau_einmal()
    {
        Lege("text \"a\"\npause 500\ntext \"b\"");
        Starte();
        _feld.Takt();
        _feld.TextfeldDeaktiviert();

        _uhr.Vor(500); // gleich nach einem Stopp startet nichts, auch Win+. nicht
        Offen();
        Assert.True(_feld.Stand.Meldung);
        Assert.Contains("Textfeld weg", _welt.Meldung);
        Tippe(Tastencodes.Esc);
        _feld.Umschalten();
        Assert.False(_feld.Stand.Meldung);
    }

    // Nach Tab neues Feld; gegriffen wird erst, wenn seine Art feststeht.
    [Fact]
    public void Nach_Tab_in_ein_neues_Feld_wird_neu_gegriffen_nie_in_ein_Kennwortfeld()
    {
        Starte();
        BisNachTab();
        var griffe = _welt.Griffe;

        _feld.TextfeldDeaktiviert();
        _feld.TextfeldAktiviert();
        Assert.Equal(griffe, _welt.Griffe);
        _feld.Inhaltstyp(passwort: false);
        Assert.Equal(griffe + 1, _welt.Griffe);
        Laufe();

        Assert.Equal(["text a", "druecke tab", "text b"], Gesendet());
    }

    [Fact]
    public void Fuehrt_Tab_in_ein_Kennwortfeld_wird_weder_gegriffen_noch_gesendet()
    {
        Starte();
        BisNachTab();
        var griffe = _welt.Griffe;

        _feld.TextfeldDeaktiviert();
        _feld.TextfeldAktiviert();
        _feld.Inhaltstyp(passwort: true);
        Vor(1000);

        Assert.Equal(griffe, _welt.Griffe);
        Assert.Equal(["text a", "druecke tab"], Gesendet());
        Assert.False(_feld.Stand.Ablauf);
    }

    [Theory]
    [InlineData("klick")]
    [InlineData("rechtsklick")]
    [InlineData("umschalten")]
    [InlineData("stopp")]
    [InlineData("abbrechen")]
    public void Klick_Kurzbefehl_stopp_und_ein_Fehler_halten_an(string weg)
    {
        Lege("text \"a\"\npause 100\ntext \"b\"");
        Starte();
        _feld.Takt();

        switch (weg)
        {
            case "klick":
                _feld.Klick(5, 5);
                break;
            case "rechtsklick":
                _feld.Rechtsklick(5, 5);
                break;
            case "umschalten":
                Assert.Equal(Umschaltergebnis.Gestoppt, _feld.Umschalten());
                break;
            case "stopp":
                Assert.True(_feld.Stoppe());
                break;
            default:
                _feld.Abbrechen();
                break;
        }

        Vor(1000);
        Assert.False(_feld.Stand.Ablauf);
        Assert.False(_feld.Stand.Offen);
        Assert.False(_feld.Stoppe());
        Assert.Equal(["text a"], Gesendet());
        Assert.Null(_welt.Sichtbar);
    }

    [Fact]
    public void Einsetzen_startet_Freigegebenes_haelt_Laufendes_an_und_ist_danach_kurz_gesperrt()
    {
        Freigegeben();
        _feld.TextfeldAktiviert();

        Assert.Equal(Einsetzausgang.Laeuft, _feld.Einsetzen("probe"));
        Assert.Equal(Einsetzausgang.Gestoppt, _feld.Einsetzen("probe"));
        _uhr.Vor(499);
        Assert.Equal(Einsetzausgang.Verworfen, _feld.Einsetzen(Schluessel));
        Assert.Equal(Umschaltergebnis.Gestoppt, _feld.Umschalten()); // auch Win+. startet nicht gleich
        _uhr.Vor(1);
        Assert.Equal(Einsetzausgang.Laeuft, _feld.Einsetzen(Schluessel));
    }

    [Fact]
    public void Nach_einem_Stopp_durch_die_Taste_startet_eine_halbe_Sekunde_nichts()
    {
        Starte();
        Tippe(TasteA);

        Assert.Equal(Einsetzausgang.Verworfen, _feld.Einsetzen("Probe"));
        _uhr.Vor(500);
        Assert.Equal(Einsetzausgang.Laeuft, _feld.Einsetzen("Probe"));
    }

    [Fact]
    public void Einsetzen_ohne_Freigabe_oeffnet_nur_die_Vorschau()
    {
        _feld.TextfeldAktiviert();

        Assert.Equal(Einsetzausgang.Vorschau, _feld.Einsetzen("Probe"));
        _uhr.Vor(600);
        Assert.Equal(Einsetzausgang.Vorschau, _feld.Einsetzen("Probe")); // bestätigt nicht

        Assert.True(_feld.Stand.Offen);
        Assert.False(_feld.Stand.Ablauf);
        Assert.Empty(Gesendet());
    }

    [Fact]
    public void Einsetzen_sagt_warum_nichts_geschieht()
    {
        Assert.Equal(Einsetzausgang.KeinTextfeld, _feld.Einsetzen("Probe"));
        _feld.TextfeldAktiviert();
        _feld.Inhaltstyp(passwort: true);
        Assert.Equal(Einsetzausgang.Passwortfeld, _feld.Einsetzen("Probe"));
        _feld.Inhaltstyp(passwort: false);
        Assert.Equal(Einsetzausgang.Unbekannt, _feld.Einsetzen("gibt es nicht"));

        _welt.Schritte[Schluessel] = Ergebnis<Ablauf>.Schlecht("Zeile 2: unbekannte Anweisung");
        Assert.Equal(Einsetzausgang.Unlesbar, _feld.Einsetzen("Probe"));

        var zwei = _welt.Bestand.Bausteine.Values.Single() with { Schluessel = "ablauf:b.ablauf" };
        _welt.Bestand = new Bausteinbestand(
            new Dictionary<string, Baustein>(_welt.Bestand.Bausteine) { [zwei.Schluessel] = zwei }, Belegungstafel.Leer);
        Assert.Equal(Einsetzausgang.Mehrdeutig, _feld.Einsetzen("Probe"));
        Assert.Empty(Gesendet());
    }

    [Fact]
    public void Einsetzen_eines_Textbausteins_wirkt_wie_seine_Taste()
    {
        var kurz = new Baustein("datei:k", "Kurz", "", Herkunft.Datei);
        var lang = new Baustein("datei:l", "Lang", "", Herkunft.Datei);
        _welt.Texte["datei:k"] = Ergebnis<string>.Gut("hallo");
        _welt.Texte["datei:l"] = Ergebnis<string>.Gut("zwei\nZeilen");
        _welt.Bestand = new Bausteinbestand(
            new[] { kurz, lang }.ToDictionary(b => b.Schluessel), Belegungstafel.Leer);
        _feld.TextfeldAktiviert();

        Assert.Equal(Einsetzausgang.Eingesetzt, _feld.Einsetzen("Kurz"));
        Assert.False(_feld.Stand.Offen);
        Assert.Equal(Einsetzausgang.Vorschau, _feld.Einsetzen("Lang"));
        Assert.Equal(["hallo"], _welt.Eingesetzt);
        Assert.Equal(Einsetzausgang.Eingesetzt, _feld.Einsetzen("Lang")); // wie der zweite Druck der Taste
        Assert.Equal(["hallo", "zwei\nZeilen"], _welt.Eingesetzt);
    }

    // Andere Zusagen des Adapters gelten, ohne dass der Lauf sie kennt.
    [Fact]
    public void Eine_laengere_Mindestruhe_wird_eingehalten_und_ohne_Stoppweg_endet_der_Lauf()
    {
        _welt.Mindestruhe = TimeSpan.FromMilliseconds(400);
        Starte();
        BisNachTab();

        Vor(399);
        Assert.Equal(2, Gesendet().Count);
        _welt.Steht = false;
        Vor(1);

        Assert.False(_feld.Stand.Ablauf);
        Assert.Equal(2, Gesendet().Count);
        Assert.Contains("kein Stopp-Weg", _welt.Laufbild!.Links);
    }

    [Fact]
    public void Ohne_Stoppweg_beginnt_kein_Lauf()
    {
        _welt.Steht = false;
        Starte();

        Vor(1999);
        Vor(1);

        Assert.False(_feld.Stand.Ablauf);
        Assert.Empty(Gesendet());
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(0, true)]
    public void Die_Hoechstdauer_aus_der_Einstellung_beendet_den_Lauf(int minuten, bool laeuft)
    {
        Lege("wiederhole endlos\ntext \"a\"\npause 1000");
        var feld = Baue(hoechstensMinuten: minuten);
        Freigegeben();
        feld.TextfeldAktiviert();
        Assert.Equal(Einsetzausgang.Laeuft, feld.Einsetzen("Probe"));
        feld.Takt();

        _uhr.Vor(60_000);
        feld.Takt();

        Assert.Equal(laeuft, feld.Stand.Ablauf);
    }

    [Fact]
    public void Die_Meldung_am_Cursor_geht_von_selbst_und_ein_Oeffnen_davor_bleibt_offen()
    {
        Lege("text \"a\"\npause 500\ntext \"b\"");
        Starte();
        _feld.Takt();
        _feld.FeldGeaendert();
        Assert.NotNull(_welt.Sichtbar);
        Assert.Equal(TimeSpan.FromMilliseconds(2500), _feld.Wartezeit);
        Vor(2500);
        Assert.Null(_welt.Sichtbar);

        _uhr.Vor(500);
        Strg(TasteG);
        _feld.Takt();
        _feld.FeldGeaendert();
        _uhr.Vor(500);
        Assert.Equal(Umschaltergebnis.Geoeffnet, _feld.Umschalten());
        Vor(3000);

        Assert.NotNull(_welt.Sichtbar);
    }

    [Fact]
    public void Einsetzen_nimmt_eine_stehende_Meldung_mit()
    {
        Lege("text \"a\"\npause 500\ntext \"b\"");
        var kurz = new Baustein("datei:k", "Kurz", "", Herkunft.Datei);
        _welt.Texte["datei:k"] = Ergebnis<string>.Gut("hallo");
        Starte();
        _welt.Bestand = new Bausteinbestand(
            new Dictionary<string, Baustein>(_welt.Bestand.Bausteine) { [kurz.Schluessel] = kurz }, _welt.Bestand.Tasten);
        _feld.Takt();
        _feld.FeldGeaendert();
        _uhr.Vor(500);
        Assert.NotNull(_welt.Sichtbar);

        Assert.Equal(Einsetzausgang.Eingesetzt, _feld.Einsetzen("Kurz"));

        Assert.Null(_welt.Sichtbar);
    }

    // ---- Zahnrad und „Neuer Ablauf“ ----

    private void Waehle(Menuewahl wahl)
    {
        for (var i = 0; _welt.Menuebild!.Gewaehlt.Wahl != wahl; i++)
        {
            Assert.True(i < 10, wahl + " fehlt im Menü");
            Tippe(Tastencodes.Runter);
        }

        Tippe(Tastencodes.Enter);
    }

    private void Zahnrad()
    {
        Bausteine(); // der erste Eintrag dort ist der belegte Ablauf
        Tippe(Tastencodes.F2);
        Assert.NotNull(_welt.Menuebild);
    }

    [Fact]
    public void Das_Zahnrad_eines_Ablaufs_zeigt_seine_Punkte()
    {
        Zahnrad();
        Assert.Equal(
            [Menuewahl.TasteLegen, Menuewahl.TasteLoesen, Menuewahl.Vorschau, Menuewahl.Bearbeiten, Menuewahl.Umbenennen,
                Menuewahl.Oeffnen, Menuewahl.Stopp, Menuewahl.Favorit],
            _welt.Menuebild!.Punkte.Select(p => p.Wahl));
        Tippe(Tastencodes.Esc);
        Tippe(Tastencodes.Esc);
        Freigegeben("irgendwo");

        Zahnrad();

        Assert.Contains(_welt.Menuebild!.Punkte, p => p.Wahl == Menuewahl.FreigabeEntziehen);
        Waehle(Menuewahl.FreigabeEntziehen);
        Assert.Empty(_welt.Freigegeben);
        Assert.DoesNotContain(_welt.Menuebild!.Punkte, p => p.Wahl == Menuewahl.FreigabeEntziehen);
    }

    [Fact]
    public void Ansehen_zeigt_auch_Freigegebenes_und_Starten_laeuft()
    {
        Freigegeben();
        Zahnrad();

        Waehle(Menuewahl.Vorschau);
        Assert.True(Assert.IsType<Ablaufvorschau>(_welt.Blattbild).Freigegeben);
        Tippe(Tastencodes.F2); // von der Vorschau zurück ins Zahnrad
        Waehle(Menuewahl.Vorschau);
        _uhr.Vor(600);
        Tippe(Tastencodes.Enter);
        Laufe();

        Assert.Equal(3, Gesendet().Count);
    }

    [Theory]
    [InlineData(null, "Stopp ‹ jede Taste ›", Stoppart.Esc)]
    [InlineData(Stoppart.Taste, "Stopp ‹ jede Taste ›", Stoppart.Esc)]
    [InlineData(Stoppart.Esc, "Stopp ‹ nur Esc ›", Stoppart.Taste)]
    public void Die_Stoppart_laesst_sich_am_Zahnrad_umstellen(Stoppart? vorher, string gezeigt, Stoppart neu)
    {
        Lege("text \"a\"", new Angaben { Stopp = vorher });
        Zahnrad();
        var text = _welt.Menuebild!.Punkte.Single(p => p.Wahl == Menuewahl.Stopp).Text;

        Waehle(Menuewahl.Stopp);

        Assert.Equal(gezeigt, text);
        Assert.Equal([$"stelle ablauf:probe.ablauf Automatisch False Standard {neu}"], _welt.Getan);
    }

    // Die Stoppart vom Zahnrad gilt beim Lauf und zählt zur Freigabe.
    [Fact]
    public void Die_Stoppart_aus_den_Angaben_geht_der_Datei_vor_und_verlangt_eigene_Freigabe()
    {
        Freigegeben();
        var ablauf = Lege("text \"a\"\npause 100\ntext \"b\"", new Angaben { Stopp = Stoppart.Esc });
        Freigegeben(); // nur der Stand der Datei
        Offen();
        Strg(TasteG);
        var vorschau = Assert.IsType<Ablaufvorschau>(_welt.Blattbild);
        Assert.Equal(Stoppart.Esc, vorschau.Ablauf.Stopp);
        _uhr.Vor(600);
        Tippe(Tastencodes.Enter);
        _feld.Takt();

        Tippe(TasteA);

        Assert.True(_feld.Stand.Ablauf);
        Assert.Contains((Schluessel, (ablauf with { Stopp = Stoppart.Esc }).Abdruck, Kate), _welt.Freigegeben);
        Assert.Equal("Esc = Stopp", _welt.Laufbild!.Rechts);
    }

    [Fact]
    public void Ein_fehlerhafter_Ablauf_meldet_seine_Zeile_und_sendet_nichts()
    {
        _welt.Schritte[Schluessel] = Ergebnis<Ablauf>.Schlecht("Zeile 3: unbekannte Taste");
        Offen();

        Strg(TasteG);
        _feld.Takt();

        Assert.Equal("Zeile 3: unbekannte Taste", _welt.Meldung);
        Assert.False(_feld.Stand.Ablauf);
        Assert.Empty(Gesendet());
    }

    [Fact]
    public void Neuer_Ablauf_in_der_Liste_oeffnet_den_Editor_mit_der_Vorlage_und_legt_erst_beim_Speichern_an()
    {
        _feld = Baue(ansicht: Ablaufansicht.Text); // die ausführliche Vorlage gibt es in der Text-Ansicht
        Bausteine();
        var eintraege = _welt.Rasterbild!.Aktuell;
        Assert.Equal(
            [Aktion.Neu, Aktion.NeuerAblauf, Aktion.Ordner],
            eintraege.Abschnitte[^1].Eintraege.Cast<Aktion>());
        while (_welt.Rasterbild!.Gewaehlt is not Aktion)
        {
            Tippe(Tastencodes.Tab);
        }

        Tippe(Tastencodes.Rechts, Tastencodes.Enter);
        Assert.Empty(_welt.Getan); // erst der Editor
        Assert.Equal(_welt.Ablaufvorlage, _welt.Editorbild!.Entwurf.Inhalt!.Puffer.Text);
        _feld.Taste(1, Tastencodes.StrgLinks, gedrueckt: true);
        Tippe(Tastencodes.Enter);
        _feld.Taste(2, Tastencodes.StrgLinks, gedrueckt: false);

        Assert.StartsWith("lege Ablauf an Neuer Ablauf", Assert.Single(_welt.Getan));
        Assert.Equal([_welt.Ablaufvorlage], _welt.Angelegt);
    }
}
