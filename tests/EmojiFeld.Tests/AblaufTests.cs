using EmojiFeld.Kern.Ablaeufe;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Tests;

/// <summary>Das Format der „.ablauf“-Dateien: was gilt, was den ganzen Ablauf ungültig macht.</summary>
public sealed class AblaufleserTests
{
    private static Ablauf Gelesen(string inhalt)
    {
        var ergebnis = Ablaufleser.Lies(inhalt);
        Assert.True(ergebnis.Ok, ergebnis.Fehler);
        return ergebnis.Wert;
    }

    [Fact]
    public void Jede_Anweisung_wird_gelesen()
    {
        var ablauf = Gelesen("""
            # eine Notiz
            wiederhole 3
            stopp esc

              text "a \"b\" {datum} "
            takt 40
            text "langsam"
            taste strg+umschalt+s
            taste links 3
            taste RUECKTASTE
            pause 500
            takt 0
            text ""
            """);

        Assert.Equal((3, Stoppart.Esc), (ablauf.Runden, ablauf.Stopp));
        Assert.Equal(
            [
                new Textschritt("a \\\"b\\\" {datum} ", 0), // wörtlich vom ersten bis zum letzten Anführungszeichen
                new Textschritt("langsam", 40),
                new Tastenschritt(new(true, true, false, "s"), 1),
                new Tastenschritt(new(false, false, false, "links"), 3),
                new Tastenschritt(new(false, false, false, "rücktaste"), 1),
                new Pausenschritt(500),
                new Textschritt(string.Empty, 0),
            ],
            ablauf.Schritte);
    }

    [Fact]
    public void Ohne_Angaben_laeuft_er_einmal_und_jede_Taste_stoppt()
    {
        var ablauf = Gelesen("text \"x\"");

        Assert.Equal((1, Stoppart.Taste), (ablauf.Runden, ablauf.Stopp));
        Assert.Equal(Ablauf.Endlos, Gelesen("wiederhole endlos\ntext \"x\"").Runden);
    }

    [Theory]
    [InlineData("alt+strg+x", true, false, true, "x")]
    [InlineData("umschalt+alt+f12", false, true, true, "f12")]
    [InlineData("strg++", true, false, false, "+")]
    [InlineData(",", false, false, false, ",")]
    [InlineData("Ö", false, false, false, "ö")]
    public void Tastennamen_heissen_wie_in_den_Belegungen(string name, bool strg, bool umschalt, bool alt, string taste)
    {
        var schritt = Assert.IsType<Tastenschritt>(Assert.Single(Gelesen("taste " + name).Schritte));

        Assert.Equal(new Ablauftaste(strg, umschalt, alt, taste), schritt.Taste);
    }

    // Eine Zeile, die nicht verstanden wird, macht den ganzen Ablauf ungültig; die Meldung nennt sie.
    [Theory]
    [InlineData("springe", "unbekannte Anweisung")]
    [InlineData("klick links", "klick")]
    [InlineData("taste entr", "unbekannte Taste")]
    [InlineData("taste meta+l", "Meta-Taste")]
    [InlineData("taste meta", "Meta-Taste")]
    [InlineData("taste strg+meta+l", "Meta-Taste")]
    [InlineData("taste strg+", "unbekannte Taste")]
    [InlineData("taste a 0", "taste NAME")]
    [InlineData("taste a 1001", "taste NAME")]
    [InlineData("taste a b c", "taste NAME")]
    [InlineData("taste", "taste NAME")]
    [InlineData("text ohne", "Anführungszeichen")]
    [InlineData("text \"offen", "Anführungszeichen")]
    [InlineData("text \"a\" # danach", "Anführungszeichen")]
    [InlineData("text \"a\tb\"", "taste tab")]
    [InlineData("text \"a\u001bb\"", "Steuerzeichen")]
    [InlineData("text \"a\rb\"", "Steuerzeichen")]
    [InlineData("text \"a\u2028b\"", "Steuerzeichen")]
    [InlineData("text \"a\u202eb\"", "Steuerzeichen")]
    [InlineData("# Notiz \u0007", "Steuerzeichen")]
    [InlineData("pause -1", "pause")]
    [InlineData("pause 600001", "pause")]
    [InlineData("pause 1,5", "pause")]
    [InlineData("takt 5001", "takt")]
    [InlineData("wiederhole 0", "wiederhole")]
    [InlineData("stopp nie", "stopp")]
    public void Eine_falsche_Zeile_macht_alles_ungueltig(string zeile, string grund)
    {
        var ergebnis = Ablaufleser.Lies("text \"davor\"\n" + zeile + "\ntext \"danach\"", ersteZeile: 7);

        Assert.False(ergebnis.Ok);
        Assert.StartsWith("Zeile 8: ", ergebnis.Fehler);
        if (!zeile.StartsWith("wiederhole", StringComparison.Ordinal) && !zeile.StartsWith("stopp", StringComparison.Ordinal))
        {
            Assert.Contains(grund, ergebnis.Fehler);
        }
    }

    [Theory]
    [InlineData("text \"a\"\nwiederhole 2", "vor dem ersten Schritt")]
    [InlineData("text \"a\"\nstopp esc", "vor dem ersten Schritt")]
    [InlineData("wiederhole 2\nwiederhole 3\ntext \"a\"", "einmal")]
    [InlineData("stopp esc\nstopp taste\ntext \"a\"", "einmal")]
    [InlineData("wiederhole 0\ntext \"a\"", "wiederhole ANZAHL")]
    [InlineData("stopp nie\ntext \"a\"", "stopp taste oder")]
    [InlineData("# nur Notizen\ntakt 5\n", "Noch keine Schritte")]
    [InlineData("", "Noch keine Schritte")]
    public void Kopfzeilen_stehen_einmal_und_vorn_und_ohne_Schritt_gibt_es_keinen_Ablauf(string inhalt, string grund)
    {
        Assert.Contains(grund, Ablaufleser.Lies(inhalt).Fehler);
    }

    [Fact]
    public void Mehr_als_500_Schritte_oder_64_KiB_gehen_nicht()
    {
        var voll = string.Join('\n', Enumerable.Repeat("pause 1", Ablaufleser.HoechstensSchritte));

        Assert.Equal(500, Gelesen(voll).Schritte.Count);
        Assert.Equal("Zeile 501: mehr als 500 Schritte", Ablaufleser.Lies(voll + "\npause 1").Fehler);
        Assert.True(Ablaufleser.Lies($"text \"{new string('x', 65529)}\"").Ok);
        Assert.Contains("64 KiB", Ablaufleser.Lies($"text \"{new string('x', 65530)}\"").Fehler);
    }

    // Die Freigabe hängt am Abdruck: alles, was wirkt, ändert ihn; eine Notiz nicht.
    [Fact]
    public void Der_Abdruck_folgt_allem_was_wirkt_und_sonst_nichts()
    {
        const string Grund = "text \"a\"\ntaste tab\npause 5";
        var abdruck = Gelesen(Grund).Abdruck;

        Assert.Equal(abdruck, Gelesen("# Notiz\n\n  " + Grund + "\n# ende").Abdruck);
        Assert.All(
            new[]
            {
                "text \"b\"\ntaste tab\npause 5",
                "text \"a \"\ntaste tab\npause 5",
                "takt 1\n" + Grund,
                "wiederhole 2\n" + Grund,
                "wiederhole endlos\n" + Grund,
                "stopp esc\n" + Grund,
                "text \"a\"\ntaste tab 2\npause 5",
                "text \"a\"\ntaste umschalt+tab\npause 5",
                "text \"a\"\ntaste tab\npause 6",
                "taste tab\ntext \"a\"\npause 5",
            },
            anders => Assert.NotEqual(abdruck, Gelesen(anders).Abdruck));
    }

    // Ein Text kann nicht wie der folgende Schritt aussehen.
    [Fact]
    public void Ein_Text_tarnt_sich_nicht_als_Schritt()
    {
        var einer = new Ablauf([new Textschritt("a|P5", 0)], 1, Stoppart.Taste);
        var zwei = new Ablauf([new Textschritt("a", 0), new Pausenschritt(5)], 1, Stoppart.Taste);

        Assert.NotEqual(einer.Abdruck, zwei.Abdruck);
    }

    [Fact]
    public void Die_Beschreibung_hebt_Enter_Strg_Alt_endlos_und_das_Terminal_hervor()
    {
        var ablauf = Gelesen(
            "wiederhole endlos\nstopp esc\ntakt 40\ntext \"a\u200Bb\"\ntaste tab 2\ntaste enter\ntaste strg+s\ntaste alt+f4\ntaste g\npause 1500");

        var zeilen = Ablaufbeschreibung.Von(ablauf, new Ziel(Zieltyp.Terminal, "konsole"), TimeSpan.Zero);

        Assert.Equal(
            [
                ("⚠ Wiederholt endlos, ohne Zeitgrenze", true),
                ("⚠ Stoppt nur mit Esc; andere Tasten gehen ins Programm", true),
                ("⚠ Terminal: Enter führt Befehle aus", true),
                (" 1  tippe „a‹U+200B›b“ (40 ms je Zeichen)", false), // Unsichtbares wird benannt
                (" 2  Tab × 2", false),
                (" 3  ⚠ Enter", true),
                (" 4  ⚠ Strg+S", true),
                (" 5  ⚠ Alt+F4", true),
                (" 6  Taste „g“", false),
                (" 7  warte 1,5 s", false),
            ],
            zeilen.Select(z => (z.Text, z.Wichtig)));
    }

    [Theory]
    [InlineData("wiederhole 3\ntext \"x\"", 10, "Wiederholt 3 Mal, höchstens 10 min")]
    [InlineData("wiederhole 3\ntext \"x\"", 0, "Wiederholt 3 Mal")]
    [InlineData("wiederhole endlos\ntext \"x\"", 5, "⚠ Wiederholt endlos, höchstens 5 min")]
    public void Die_Beschreibung_nennt_Wiederholung_und_Zeitgrenze(string inhalt, int minuten, string erste)
    {
        var zeilen = Ablaufbeschreibung.Von(Gelesen(inhalt), Ziel.Unbekannt, TimeSpan.FromMinutes(minuten));

        Assert.Equal(erste, zeilen[0].Text);
        Assert.Contains(zeilen, z => z.Text.StartsWith("Programm unbekannt", StringComparison.Ordinal) && z.Wichtig);
    }

    [Fact]
    public void Die_Vorschau_merkt_sich_dass_das_Ende_zu_sehen_war()
    {
        var zeilen = Enumerable.Range(0, 10).Select(i => new Ablaufzeile($"{i}")).ToList();
        var vorschau = new Ablaufvorschau(
            new Baustein("ablauf:a", "a", "", Herkunft.Ablauf), Gelesen("text \"x\""), Ziel.Unbekannt, false, zeilen, 4);

        Assert.False(vorschau.EndeGesehen);
        Assert.False(vorschau.Rolle(5).EndeGesehen);
        var unten = vorschau.Rolle(100);
        Assert.Equal((6, true), (unten.ErsteZeile, unten.EndeGesehen));
        Assert.Equal((0, true), (unten.Rolle(-100).ErsteZeile, unten.Rolle(-100).EndeGesehen));
    }
}

/// <summary>Die Zustandsmaschine mit vorgegebener Zeit: Start, Ruhe, Takt, Runden, Stoppgründe.</summary>
public sealed class AblaufmaschineTests
{
    private static readonly Umgebung Gut = new(Scharf: true, TastenFrei: true, Feld: true, GleichesZiel: true);

    private static TimeSpan Ms(int ms) => TimeSpan.FromMilliseconds(ms);

    private static Ablaufmaschine Maschine(
        string inhalt, int nachTaste = 150, int hoechstensMs = 0, bool zielBekannt = true) =>
        new(Ablaufleser.Lies(inhalt).Wert!, new(Ms(nachTaste), Ms(hoechstensMs)), zielBekannt, TimeSpan.Zero);

    // Läuft Millisekunde für Millisekunde nach Wartezeit und hält fest, wann was hinausgeht.
    private static List<(int Zeit, string Was)> Laufe(Ablaufmaschine maschine, int bis = 100_000)
    {
        var folge = new List<(int, string)>();
        var jetzt = 0;

        for (var runden = 0; jetzt <= bis && maschine.Ende is null; runden++)
        {
            Assert.True(runden < 10_000, "die Maschine dreht leer");
            var handlung = maschine.Weiter(Ms(jetzt), Gut);

            if (handlung is not null)
            {
                folge.Add((jetzt, handlung is Schreibe s ? s.Text : ((Druecke)handlung).Taste.ToString()));
            }

            if (maschine.Wartezeit(Ms(jetzt)) is { } warten)
            {
                jetzt += (int)Math.Ceiling(warten.TotalMilliseconds);
            }
        }

        return folge;
    }

    [Fact]
    public void Nach_jeder_Taste_ruht_er_und_Text_am_Stueck_geht_sofort()
    {
        var maschine = Maschine("text \"a\"\ntaste tab 2\ntext \"b\"\npause 300\ntext \"c\"");

        var folge = Laufe(maschine);

        Assert.Equal([(0, "a"), (0, "tab"), (150, "tab"), (300, "b"), (600, "c")], folge);
        Assert.Equal(Stoppgrund.Fertig, maschine.Ende);
    }

    [Fact]
    public void Takt_haelt_den_Abstand_je_sichtbarem_Zeichen()
    {
        var folge = Laufe(Maschine("takt 50\ntext \"ab👨‍👩‍👧é\""));

        Assert.Equal([(0, "a"), (50, "b"), (100, "👨‍👩‍👧"), (150, "é")], folge);
    }

    [Fact]
    public void Runden_beginnen_fruehestens_hundert_Millisekunden_auseinander()
    {
        var maschine = Maschine("wiederhole 4\ntext \"x\"");

        var folge = Laufe(maschine);

        Assert.Equal([0, 100, 200, 300], folge.Select(f => f.Zeit));
        Assert.Equal((4, Stoppgrund.Fertig), (maschine.Runde, maschine.Ende));
    }

    // Erst alle Tasten oben, höchstens zwei Sekunden; ohne Stopp-Weg nie.
    [Theory]
    [InlineData(true, false, Stoppgrund.TastenGehalten)]
    [InlineData(false, true, Stoppgrund.KeinStoppweg)]
    public void Ohne_freie_Tasten_und_Stoppweg_geht_nichts_hinaus(bool scharf, bool frei, Stoppgrund grund)
    {
        var maschine = Maschine("text \"a\"");
        var warten = Gut with { Scharf = scharf, TastenFrei = frei };

        Assert.Null(maschine.Weiter(Ms(0), warten));
        Assert.Equal(Ms(2000), maschine.Wartezeit(Ms(0)));
        Assert.Null(maschine.Weiter(Ms(1999), warten));
        Assert.Null(maschine.Ende);
        Assert.Null(maschine.Weiter(Ms(2000), warten));
        Assert.Equal(grund, maschine.Ende);
        Assert.Null(maschine.Wartezeit(Ms(2000)));
    }

    [Fact]
    public void Nach_dem_Start_stoppt_eine_gehaltene_Taste_nicht_mehr()
    {
        var maschine = Maschine("text \"a\"\npause 10\ntext \"b\"");
        maschine.Weiter(Ms(0), Gut);
        maschine.Weiter(Ms(0), Gut with { TastenFrei = false });

        Assert.IsType<Schreibe>(maschine.Weiter(Ms(10), Gut with { TastenFrei = false }));
    }

    [Theory]
    [InlineData("text \"a\"", false, true)]
    [InlineData("text \"a\"", true, true)]
    [InlineData("stopp esc\ntext \"a\"", false, false)]
    [InlineData("stopp esc\ntext \"a\"", true, true)]
    public void Eine_Taste_von_Hand_stoppt_je_nach_Stoppart(string inhalt, bool esc, bool stoppt)
    {
        var maschine = Maschine(inhalt);

        Assert.Equal(stoppt, maschine.NimmTaste(esc));
        Assert.Equal(stoppt ? Stoppgrund.Taste : null, maschine.Ende);
        Assert.False(stoppt && maschine.NimmTaste(esc)); // danach gehört jede Taste dem Programm
    }

    [Theory]
    [InlineData(false, true, true, Stoppgrund.Textfeld)]
    [InlineData(true, false, true, Stoppgrund.KeinStoppweg)]
    [InlineData(true, true, false, Stoppgrund.Fensterwechsel)]
    public void Vor_jedem_Schritt_muessen_Feld_Stoppweg_und_Fenster_stimmen(
        bool feld, bool scharf, bool gleich, Stoppgrund grund)
    {
        var maschine = Maschine("text \"a\"\npause 100\ntext \"b\"");
        maschine.Weiter(Ms(0), Gut);
        maschine.Weiter(Ms(0), Gut);

        var handlung = maschine.Weiter(Ms(50), Gut with { Feld = feld, Scharf = scharf, GleichesZiel = gleich });

        Assert.Null(handlung);
        Assert.Equal(grund, maschine.Ende);
    }

    [Theory]
    [InlineData(1000, Stoppgrund.Hoechstdauer)]
    [InlineData(0, null)]
    public void Die_Hoechstdauer_beendet_auch_mitten_in_einer_Pause(int hoechstens, Stoppgrund? grund)
    {
        var maschine = Maschine("wiederhole endlos\ntext \"a\"\npause 600000", hoechstensMs: hoechstens);
        maschine.Weiter(Ms(0), Gut);
        maschine.Weiter(Ms(0), Gut);

        Assert.Equal(Ms(hoechstens > 0 ? hoechstens : 600_000), maschine.Wartezeit(Ms(0)));
        maschine.Weiter(Ms(1000), Gut);

        Assert.Equal(grund, maschine.Ende);
    }

    [Fact]
    public void Nach_einer_Taste_darf_das_Feld_kurz_fehlen_und_die_Ruhe_zaehlt_ab_der_letzten_Meldung()
    {
        var maschine = Maschine("taste tab\ntext \"b\"");
        maschine.Weiter(Ms(0), Gut);

        maschine.FeldVerloren(Ms(5));
        maschine.FeldNeu(Ms(10));
        maschine.FeldGemeldet(Ms(40));
        maschine.FeldGeaendert(Ms(90));

        Assert.Null(maschine.Ende);
        Assert.Null(maschine.Weiter(Ms(239), Gut));
        Assert.IsType<Schreibe>(maschine.Weiter(Ms(240), Gut));
    }

    [Fact]
    public void Meldet_das_Programm_ueber_eine_Sekunde_Aenderungen_endet_der_Lauf()
    {
        var maschine = Maschine("taste tab\ntext \"b\"");
        maschine.Weiter(Ms(0), Gut);

        for (var zeit = 100; zeit <= 800; zeit += 100)
        {
            maschine.FeldGeaendert(Ms(zeit));
        }

        Assert.Null(maschine.Ende);
        maschine.FeldGeaendert(Ms(900));
        Assert.Equal(Stoppgrund.Unruhe, maschine.Ende);
    }

    // Ausserhalb der Ruhezeit ist jede Meldung eines anderen Felds das Ende.
    [Theory]
    [InlineData("zurueck", Stoppgrund.Feldwechsel)]
    [InlineData("neu", Stoppgrund.Feldwechsel)]
    [InlineData("weg", Stoppgrund.Textfeld)]
    [InlineData("kennwort", Stoppgrund.Kennwortfeld)]
    public void Ausserhalb_der_Ruhezeit_stoppt_der_Feldwechsel(string meldung, Stoppgrund grund)
    {
        var maschine = Maschine("taste a\ntext \"a\"\npause 5000\ntext \"b\"");
        maschine.Weiter(Ms(0), Gut);
        maschine.Weiter(Ms(150), Gut);

        Melde(maschine, meldung, Ms(400));

        Assert.Equal(grund, maschine.Ende);
    }

    // Ohne Fensterliste ist „selbes Fenster“ nicht prüfbar, jeder Verlust zählt.
    [Theory]
    [InlineData("neu", Stoppgrund.Feldwechsel)]
    [InlineData("weg", Stoppgrund.Textfeld)]
    [InlineData("kennwort", Stoppgrund.Kennwortfeld)]
    public void Ohne_bekanntes_Ziel_stoppt_auch_in_der_Ruhezeit_jeder_Verlust(string meldung, Stoppgrund grund)
    {
        var maschine = Maschine("taste tab\ntext \"b\"", zielBekannt: false);
        maschine.Weiter(Ms(0), Gut);

        Melde(maschine, meldung, Ms(5));

        Assert.Equal(grund, maschine.Ende);
    }

    // Enter schickt das Formular ab, das Fenster geht zu: der Lauf war fertig, nicht abgebrochen.
    [Theory]
    [InlineData("weg", true)]
    [InlineData("weg", false)]
    [InlineData("kennwort", true)]
    public void Was_nach_dem_letzten_Schritt_geschieht_ist_kein_Abbruch(string meldung, bool zielBekannt)
    {
        var maschine = Maschine("taste enter", zielBekannt: zielBekannt);
        maschine.Weiter(Ms(0), Gut);

        Melde(maschine, meldung, Ms(5));
        maschine.Weiter(Ms(400), Gut with { Feld = false, Scharf = false });

        Assert.Equal(Stoppgrund.Fertig, maschine.Ende);
    }

    private static void Melde(Ablaufmaschine maschine, string meldung, TimeSpan jetzt)
    {
        switch (meldung)
        {
            case "zurueck":
                maschine.FeldGeaendert(jetzt);
                break;
            case "neu":
                maschine.FeldNeu(jetzt);
                break;
            case "weg":
                maschine.FeldVerloren(jetzt);
                break;
            default:
                maschine.Kennwortfeld();
                break;
        }
    }
}
