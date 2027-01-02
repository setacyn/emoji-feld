using EmojiFeld.Kern;
using EmojiFeld.Kern.Ablaeufe;

namespace EmojiFeld.Tests;

/// <summary>
/// Der Ablauf als Liste im Kern: welche Zeile was ist, was die Liste am Text ändert (je Aktion eine kleine
/// Ersetzung), der Wert als eigenes Stück des Puffers und was die Tasten in der Liste bedeuten.
/// </summary>
public sealed class ListeKernTests
{
    private static IReadOnlyList<Listenzeile> Lies(string text) => Ablaufliste.Lies(text);

    private static Editierpuffer Am(string text, int zeile = 0) =>
        Editierpuffer.Am(text).Setze(Lies(text)[zeile].Ende);

    private static Listenzeile Zeile(Editierpuffer puffer, int nummer) => Lies(puffer.Text)[nummer];

    // ---- Welche Zeile was ist ----

    [Fact]
    public void Jede_Art_hat_ihren_Wert_und_nur_Schritte_sind_nummeriert()
    {
        const string Text = "# Notiz dazu\nwiederhole 2\nstopp esc\ntakt 40\ntext \"Viele \"Grüße\"\"\ntaste links 3\npause 200";

        var zeilen = Lies(Text);

        Assert.Equal(
            [
                (Zeilenart.Notiz, "Notiz dazu", null), (Zeilenart.Wiederholen, "2", null), (Zeilenart.Stopp, "esc", null),
                (Zeilenart.Takt, "40", null), (Zeilenart.Text, "Viele \"Grüße\"", 1), (Zeilenart.Taste, "links 3", 2),
                (Zeilenart.Pause, "200", (int?)3),
            ],
            zeilen.Select(z => (z.Art, z.Wert(Text), z.Schritt)));
        Assert.All(zeilen, z => Assert.Null(z.Fehler));
        Assert.Equal(
            ["Notiz", "Wiederholen", "Stopp", "Takt", "Schritt 1", "Schritt 2", "Schritt 3"],
            zeilen.Select(z => z.Name));
    }

    [Fact]
    public void Leerzeilen_zeigt_die_Liste_nicht_und_Stellen_zaehlen_im_ganzen_Text()
    {
        const string Text = "\n  pause 1\n   \t\n\ttaste  tab \n";

        var zeilen = Lies(Text);

        Assert.Equal([1, 3], zeilen.Select(z => z.Nummer));
        Assert.Equal(["  pause 1", "\ttaste  tab "], zeilen.Select(z => Text[z.Anfang..z.Ende]));
        Assert.Equal(["pause", "taste"], zeilen.Select(z => Text[z.WortAnfang..z.WortEnde]));
        Assert.Equal(["1", "tab "], zeilen.Select(z => z.Wert(Text))); // am Ende getippter Leerraum bleibt im Wert
        Assert.Equal([1, 2], zeilen.Select(z => z.Schritt!.Value));
    }

    [Theory]
    [InlineData("text ohne Anführung")]
    [InlineData("text \"offen")]
    [InlineData("text \"a\" # danach")]
    [InlineData("text\"a\"")]
    [InlineData("text")]
    [InlineData("klick 1")]
    [InlineData("tippe \"a\"")]
    [InlineData("text\u00a0\"a\"")]
    [InlineData("pause\u00a0")] // dahinter ließe sich nichts anfügen, ohne dass es ein anderes Wort würde
    [InlineData("text \"a\u202Eb\"")]
    [InlineData("pause 1\u0007")]
    [InlineData("\u2028")]
    public void Was_nicht_verstanden_wird_ist_gesperrt_und_zeigt_die_ganze_Zeile(string zeile)
    {
        var gelesen = Assert.Single(Lies(zeile));

        Assert.Equal((Zeilenart.Gesperrt, zeile), (gelesen.Art, gelesen.Wert(zeile)));
        Assert.False(gelesen.Aenderbar);
        Assert.NotNull(gelesen.Fehler);
    }

    [Theory]
    [InlineData("pause ", Zeilenart.Pause, "")]
    [InlineData("pause", Zeilenart.Pause, "")]
    [InlineData("pause abc", Zeilenart.Pause, "abc")]
    [InlineData("taste blub", Zeilenart.Taste, "blub")]
    [InlineData("takt 9999", Zeilenart.Takt, "9999")]
    [InlineData("stopp nie", Zeilenart.Stopp, "nie")]
    [InlineData("wiederhole 0", Zeilenart.Wiederholen, "0")]
    [InlineData("text \"a\tb\"", Zeilenart.Text, "a\tb")]
    public void Ein_ungueltiger_Wert_laesst_die_Zeile_bearbeitbar(string zeile, Zeilenart art, string wert)
    {
        var gelesen = Assert.Single(Lies(zeile));

        Assert.Equal((art, wert), (gelesen.Art, gelesen.Wert(zeile)));
        Assert.True(gelesen.Aenderbar);
        Assert.NotNull(gelesen.Fehler);
    }

    // Jede Zeile, die der Leser nimmt, kann die Liste ändern; was sie sperrt, nimmt auch er nicht.
    [Fact]
    public void Die_Liste_sperrt_nur_was_auch_der_Leser_ablehnt()
    {
        string[] worte = ["text", "TEXT", "taste", "Pause", "takt", "wiederhole", "stopp", "klick", "#", "sag", ""];
        string[] reste = ["", " ", " 5", " enter", " \"a\"", " \"a", " esc", "\t7", " a b", "\"x\"", "\u00a05"];
        string[] raender = ["", "  ", "\t", "\u00a0"];
        var geprueft = 0;

        foreach (var wort in worte)
        {
            foreach (var rest in reste)
            {
                foreach (var rand in raender)
                {
                    var zeile = rand + wort + rest + rand;
                    var gelesen = Lies(zeile);
                    var gilt = Ablaufleser.Lies(zeile + "\ntext \"x\"").Ok;
                    geprueft++;

                    if (zeile.Trim().Length == 0)
                    {
                        Assert.Empty(gelesen);
                        continue;
                    }

                    var art = Assert.Single(gelesen).Art;
                    Assert.False(gilt && art == Zeilenart.Gesperrt, $"„{zeile}“ gilt, ist aber gesperrt");
                    Assert.Equal(gilt, gelesen[0].Fehler is null);
                }
            }
        }

        Assert.Equal(worte.Length * reste.Length * raender.Length, geprueft);
    }

    [Fact]
    public void Ein_wiederhole_hinter_einem_Schritt_traegt_seinen_Fehler_an_seiner_Zeile()
    {
        var zeilen = Lies("pause 1\nwiederhole 2\npause x");

        Assert.Equal(
            [null, "„wiederhole“ steht einmal und vor dem ersten Schritt", "pause MILLISEKUNDEN (0 bis 600000)"],
            zeilen.Select(z => z.Fehler));
    }

    [Theory]
    [InlineData("pause 1\npause x", "Schritt 2: pause MILLISEKUNDEN (0 bis 600000)")]
    [InlineData("takt x\npause 1", "Takt: takt MILLISEKUNDEN (0 bis 5000)")]
    [InlineData("pause 1\n\nklick", "Unbekannte Zeile: „klick“ kann diese Version noch nicht")]
    [InlineData("pause 1\n# a\u0007", "Unbekannte Zeile: Steuerzeichen")]
    [InlineData("pause 1", "✓ 1 Schritt")]
    [InlineData("# nur eine Notiz", "Noch keine Schritte.")]
    public void Die_Pruefzeile_der_Liste_nennt_die_Zeile_wie_man_sie_sieht_und_nie_ihren_Inhalt(
        string text, string zeile)
    {
        var bild = Listenbild.Von(Editierpuffer.Am(text), aufPlus: false, imWert: false);

        Assert.Equal(zeile, bild.Pruefung(text).Zeile);
        Assert.Equal(Ablaufpruefung.Von(text).Gilt, bild.Pruefung(text).Gilt);
    }

    [Theory]
    [InlineData("# a\npause 1\n\npause 2", 0, 0)] // der Cursor in der Notiz
    [InlineData("# a\npause 1\n\npause 2", 12, 2)] // in der Leerzeile: die nächste sichtbare
    [InlineData("pause 1\n\n", 9, 0)] // dahinter: die letzte
    [InlineData("\n\n", 1, 0)] // ohne Zeilen: „＋ Schritt“
    public void Gewaehlt_ist_die_Zeile_mit_dem_Cursor(string text, int cursor, int gewaehlt)
    {
        var bild = Listenbild.Von(Editierpuffer.Am(text).Setze(cursor), aufPlus: false, imWert: true);

        Assert.Equal(gewaehlt, bild.Gewaehlt);
        Assert.Equal(bild.Zeilen.Count > 0, bild.ImWert);
    }

    [Fact]
    public void Plus_ist_ein_Eintrag_hinter_den_Zeilen_und_in_Gesperrtem_wird_nicht_geschrieben()
    {
        var plus = Listenbild.Von(Editierpuffer.Am("pause 1"), aufPlus: true, imWert: true);
        var gesperrt = Listenbild.Von(Editierpuffer.Am("klick"), aufPlus: false, imWert: true);

        Assert.Equal((1, 2, null, false), (plus.Gewaehlt, plus.Eintraege, plus.Zeile, plus.ImWert));
        Assert.False(gesperrt.ImWert);
    }

    [Fact]
    public void Begonnen_wird_bei_der_ersten_Anweisung_gewaehlt_ist_der_erste_Schritt()
    {
        var bild = Listenbild.Von(Editierpuffer.Am("# a\n# b\ntakt 1\npause 1"), aufPlus: false, imWert: false);

        Assert.Equal((2, 3), (bild.ErsteAnweisung, bild.ErsterSchritt()));
    }

    // ---- Der Wert als eigenes Stück ----

    private static Editierpuffer Im(Editierpuffer puffer, Pufferbefehl befehl, bool wortweise = false, string? text = null)
    {
        var zeile = Listenbild.Von(puffer, aufPlus: false, imWert: true).Zeile!;
        return Listenbearbeitung.Schreibe(puffer, zeile, new(befehl) { Wortweise = wortweise, Text = text });
    }

    [Fact]
    public void Im_Wert_verlassen_Cursor_und_Loeschen_das_Stueck_zwischen_den_Anfuehrungszeichen_nie()
    {
        var puffer = Am("pause 1\ntext \"eins zwei\"\npause 2", 1);
        var wert = Zeile(puffer, 1);
        puffer = puffer.Setze(wert.WertEnde);

        Assert.Equal(puffer.Text, Im(puffer, Pufferbefehl.LoescheVor).Text);
        Assert.Equal(wert.WertEnde, Im(puffer, Pufferbefehl.Rechts).Cursor);
        Assert.Equal(wert.WertAnfang, Im(puffer, Pufferbefehl.Anfang).Cursor);
        Assert.Equal(puffer.Text, Im(Im(puffer, Pufferbefehl.Anfang), Pufferbefehl.LoescheZurueck).Text);
        Assert.Equal(wert.WertAnfang, Im(Im(puffer, Pufferbefehl.Anfang), Pufferbefehl.Links, wortweise: true).Cursor);

        var ohneWort = Im(puffer, Pufferbefehl.LoescheZurueck, wortweise: true);
        Assert.Equal("pause 1\ntext \"eins \"\npause 2", ohneWort.Text);
        Assert.Equal(puffer.Text, ohneWort.Wende(new(Pufferbefehl.Rueckgaengig)).Text);

        var alles = Im(puffer, Pufferbefehl.Alles);
        Assert.Equal((wert.WertAnfang, wert.WertEnde), alles.Markierung);
        Assert.Equal("pause 1\ntext \"x\"\npause 2", Im(alles, Pufferbefehl.Einfuegen, text: "x").Text);
    }

    [Fact]
    public void Beginnt_ein_Wert_mit_einem_kombinierenden_Zeichen_bleibt_das_Anfuehrungszeichen_heil()
    {
        var text = "text \"\u0301a\"";
        var zeile = Lies(text)[0];
        var puffer = Editierpuffer.Am(text).Setze(zeile.WertAnfang, markierend: false, zeile.WertAnfang, zeile.WertEnde);

        Assert.Equal(zeile.WertAnfang, puffer.Cursor);
        Assert.Equal(text, Listenbearbeitung.Schreibe(puffer, zeile, new(Pufferbefehl.LoescheZurueck)).Text);
        Assert.Equal(
            "text \"x\u0301a\"",
            Listenbearbeitung.Schreibe(puffer, zeile, new(Pufferbefehl.Einfuegen) { Text = "x" }).Text);
        Assert.Equal("text \"a\"", Listenbearbeitung.Schreibe(puffer, zeile, new(Pufferbefehl.LoescheVor)).Text);
    }

    [Theory]
    [InlineData("pause", "pause 5")]
    [InlineData("  taste", "  taste 5")]
    [InlineData("pause ", "pause 5")]
    [InlineData("pause\t", "pause\t5")]
    [InlineData("#", "#5")]
    public void Steht_nach_dem_Wort_nichts_kommt_vor_das_erste_Zeichen_ein_Zwischenraum(string zeile, string dann)
    {
        var puffer = Am(zeile);

        var neu = Im(puffer, Pufferbefehl.Einfuegen, text: "5");

        Assert.Equal((dann, dann.Length), (neu.Text, neu.Cursor));
        Assert.Equal("5", Lies(neu.Text)[0].Wert(neu.Text));
    }

    [Fact]
    public void Getipptes_Leerzeichen_in_einem_leeren_Wert_laesst_sich_wieder_loeschen()
    {
        var puffer = Im(Am("pause "), Pufferbefehl.Einfuegen, text: " ");

        Assert.Equal("pause  ", puffer.Text);
        Assert.Equal("pause ", Im(puffer, Pufferbefehl.LoescheZurueck).Text);
    }

    [Fact]
    public void Getippte_Buchstaben_eines_Worts_nimmt_ein_Schritt_zurueck()
    {
        var puffer = Am("text \"\"").Setze(6);

        foreach (var zeichen in "hallo")
        {
            puffer = Im(puffer, Pufferbefehl.Einfuegen, text: zeichen.ToString());
        }

        Assert.Equal("text \"hallo\"", puffer.Text);
        Assert.Equal("text \"\"", puffer.Wende(new(Pufferbefehl.Rueckgaengig)).Text);
    }

    // ---- Neu, Löschen, Schieben ----

    [Theory]
    [InlineData("pause 1\npause 2", 0, "pause 1\ntext \"\"\npause 2")]
    [InlineData("pause 1\npause 2", 1, "pause 1\npause 2\ntext \"\"")]
    [InlineData("pause 1\n\npause 2\n\n", -1, "pause 1\n\npause 2\ntext \"\"\n\n")] // am Ende: hinter der letzten Zeile
    [InlineData("", -1, "text \"\"")]
    [InlineData("\n", -1, "\n\ntext \"\"")]
    [InlineData("  klick", 0, "  klick\ntext \"\"")]
    public void Ein_neuer_Schritt_steht_hinter_der_Zeile_und_ist_gewaehlt(string text, int nach, string dann)
    {
        var zeilen = Lies(text);

        var neu = Listenbearbeitung.Neu(Editierpuffer.Am(text), zeilen, nach < 0 ? null : zeilen[nach]);

        Assert.Equal(dann, neu.Text);
        var gewaehlt = Listenbild.Von(neu, aufPlus: false, imWert: false).Zeile!;
        Assert.Equal((Zeilenart.Text, ""), (gewaehlt.Art, gewaehlt.Wert(neu.Text)));
        Assert.Equal(text, neu.Wende(new(Pufferbefehl.Rueckgaengig)).Text);
    }

    [Theory]
    [InlineData("pause 1\npause 2\npause 3", 0, "pause 2\npause 3")]
    [InlineData("pause 1\npause 2\npause 3", 1, "pause 1\npause 3")]
    [InlineData("pause 1\npause 2\npause 3", 2, "pause 1\npause 2")]
    [InlineData("pause 1", 0, "")]
    [InlineData("pause 1\n\npause 2", 1, "pause 1\n")]
    [InlineData("\npause 1\n\npause 2", 0, "\n\npause 2")]
    public void Loeschen_nimmt_nur_die_Zeile_samt_ihrem_Umbruch(string text, int zeile, string dann)
    {
        var puffer = Am(text, zeile);

        var neu = Listenbearbeitung.Loesche(puffer, Zeile(puffer, zeile));

        Assert.Equal(dann, neu.Text);
        Assert.Equal(text, neu.Wende(new(Pufferbefehl.Rueckgaengig)).Text);
    }

    [Theory]
    [InlineData("pause 1\n\npause 22", 0, 1, "pause 22\n\npause 1")]
    [InlineData("pause 1\n\npause 22", 1, 0, "pause 22\n\npause 1")]
    [InlineData("  pause 1\nklick ?\n\ttext \"a\"", 2, 1, "  pause 1\n\ttext \"a\"\nklick ?")] // an Gesperrtem vorbei
    public void Schieben_tauscht_nur_die_zwei_Zeilen_und_die_Wahl_geht_mit(
        string text, int zeile, int nachbar, string dann)
    {
        var zeilen = Lies(text);
        var puffer = Editierpuffer.Am(text).Setze(zeilen[zeile].Anfang + 2).Setze(zeilen[zeile].Anfang + 4, true);

        var neu = Listenbearbeitung.Tausche(puffer, zeilen[zeile], zeilen[nachbar]);

        Assert.Equal(dann, neu.Text);
        var jetzt = Lies(neu.Text)[nachbar];
        Assert.Equal((jetzt.Anfang + 4, jetzt.Anfang + 2), (neu.Cursor, neu.Anker));
        var zurueck = neu.Wende(new(Pufferbefehl.Rueckgaengig));
        Assert.Equal((text, puffer.Cursor, puffer.Anker), (zurueck.Text, zurueck.Cursor, zurueck.Anker));
        var wieder = zurueck.Wende(new(Pufferbefehl.Wiederholen));
        Assert.Equal((neu.Text, neu.Cursor, neu.Anker), (wieder.Text, wieder.Cursor, wieder.Anker));
    }

    // ---- Art wechseln ----

    private static (Editierpuffer, Artgedaechtnis) Wechsle(
        Editierpuffer puffer, int zeile, Artgedaechtnis? gemerkt = null, int richtung = 1) =>
        Listenbearbeitung.WechsleArt(puffer, Lies(puffer.Text), Zeile(puffer, zeile), richtung, gemerkt);

    [Fact]
    public void Die_Arten_kommen_im_Ring_mit_ihren_Vorgaben()
    {
        var puffer = Am("text \"\"");
        Artgedaechtnis? gemerkt = null;
        var texte = new List<string>();

        for (var i = 0; i < 6; i++)
        {
            (puffer, gemerkt) = Wechsle(puffer, 0, gemerkt);
            texte.Add(puffer.Text);
        }

        Assert.Equal(["taste enter", "pause 500", "takt 40", "wiederhole 2", "stopp esc", "text \"\""], texte);
    }

    [Fact]
    public void Rueckwaerts_geht_der_Ring_andersherum()
    {
        var (puffer, _) = Wechsle(Am("text \"\""), 0, richtung: -1);

        Assert.Equal("stopp esc", puffer.Text);
    }

    [Theory]
    [InlineData("pause 1\ntakt 40", 1, "text \"\"")] // hinter einem Schritt weder „wiederhole“ noch „stopp“
    [InlineData("wiederhole 3\ntakt 40\npause 1", 1, "stopp esc")] // „wiederhole“ gibt es schon
    [InlineData("stopp taste\ntakt 40", 1, "wiederhole 2")]
    [InlineData("takt 40\nwiederhole 3\nstopp taste", 0, "text \"\"")]
    [InlineData("takt 40\npause 1\nwiederhole 3", 0, "stopp esc")] // Schritte dahinter stören nicht
    public void Wiederholen_und_Stopp_nur_vor_dem_ersten_Schritt_und_nur_einmal(string text, int zeile, string dann)
    {
        var (puffer, _) = Wechsle(Am(text, zeile), zeile);

        Assert.Equal(dann, Lies(puffer.Text)[zeile] is var z ? puffer.Text[z.Anfang..z.Ende] : null);
    }

    [Fact]
    public void Ein_Artwechsel_hin_und_zurueck_bringt_jeden_Wert_wieder()
    {
        var puffer = Am("text \"Viele Grüße\"");

        var (taste, gemerkt) = Wechsle(puffer, 0);
        var geschrieben = Im(Im(taste, Pufferbefehl.Alles), Pufferbefehl.Einfuegen, text: "strg+s");
        var (pause, dann) = Wechsle(geschrieben, 0, gemerkt);
        var (zurueck, weiter) = Wechsle(pause, 0, dann, richtung: -1);
        var (text, _) = Wechsle(zurueck, 0, weiter, richtung: -1);

        Assert.Equal("taste strg+s", zurueck.Text);
        Assert.Equal("text \"Viele Grüße\"", text.Text);
    }

    [Fact]
    public void Leerraum_hinter_einem_Text_steht_nach_allen_Arten_wieder_genau_dort()
    {
        var puffer = Am("  text \"a\"   ");
        Artgedaechtnis? gemerkt = null;

        for (var i = 0; i < 6; i++)
        {
            (puffer, gemerkt) = Wechsle(puffer, 0, gemerkt);
            Assert.EndsWith("   ", puffer.Text);
        }

        Assert.Equal("  text \"a\"   ", puffer.Text);
    }

    // Was der Wechsel selbst hingeschrieben hat und niemand änderte, ist kein Wert der Zeile.
    [Fact]
    public void Eine_unberuehrte_Vorgabe_wird_nicht_gemerkt()
    {
        var (taste, gemerkt) = Wechsle(Am("pause 7 "), 0, richtung: -1);
        var zeile = Lies(taste.Text)[0];
        Assert.Equal("taste enter ", taste.Text);
        Assert.True(Listenbearbeitung.IstVorgabe(gemerkt, zeile, taste.Text));
        Assert.False(Listenbearbeitung.IstVorgabe(null, zeile, taste.Text));
        Assert.False(Listenbearbeitung.IstVorgabe(gemerkt with { Zeile = 1 }, zeile, taste.Text));

        var (_, dann) = Wechsle(taste, 0, gemerkt);

        Assert.Equal((false, "7"), (dann.Werte.ContainsKey(Zeilenart.Taste), dann.Werte[Zeilenart.Pause]));
    }

    [Fact]
    public void Gemerktes_gilt_nur_fuer_seine_Zeile()
    {
        var (puffer, gemerkt) = Wechsle(Am("text \"a\"\ntext \"b\""), 0);

        var (danach, neu) = Wechsle(puffer.Setze(puffer.Text.Length), 1, gemerkt);
        var (zurueck, _) = Wechsle(danach, 1, neu, richtung: -1);

        Assert.Equal("taste enter\ntext \"b\"", zurueck.Text);
    }

    [Theory]
    [InlineData("  text   \"a\"  ", "  taste   enter  ")]
    [InlineData("\tPause\t7", "\ttakt\t40")]
    [InlineData("pause 5 \t", "takt 40 \t")]
    [InlineData("pause  ", "takt 40 ")]
    public void Einrueckung_Zwischenraum_und_was_dahintersteht_bleiben(string zeile, string dann)
    {
        var (puffer, _) = Wechsle(Am(zeile), 0);

        Assert.Equal(dann, puffer.Text);
    }

    [Fact]
    public void Der_Wechsel_ist_ein_eigener_Schritt_zum_Zuruecknehmen()
    {
        var puffer = Im(Am("text \"a\"").Setze(7), Pufferbefehl.Einfuegen, text: "b");

        var (neu, _) = Wechsle(puffer, 0);

        Assert.Equal("text \"ab\"", neu.Wende(new(Pufferbefehl.Rueckgaengig)).Text);
    }

    [Fact]
    public void Eingefuegt_wird_in_den_Wert_als_eigener_Schritt()
    {
        var puffer = Am("pause\ntext \"ab\"", 1);
        var zeile = Zeile(puffer, 1);
        var markiert = puffer.Setze(zeile.WertAnfang).Setze(zeile.WertAnfang + 1, markierend: true);

        var neu = Listenbearbeitung.FuegeEin(markiert, zeile, "xyz");
        var leer = Listenbearbeitung.FuegeEin(Am("pause"), Lies("pause")[0], "5");

        Assert.Equal("pause\ntext \"xyzb\"", neu.Text);
        Assert.Equal(neu.Cursor, zeile.WertAnfang + 3);
        Assert.Equal(puffer.Text, neu.Wende(new(Pufferbefehl.Rueckgaengig)).Text);
        Assert.Equal("pause 5", leer.Text);
    }

    // ---- Tasten ----

    private static readonly Haltung Strg = new(false, true, false, false);
    private static readonly Haltung Umschalt = new(true, false, false, false);

    private static Deutung Deute(
        Listenlage liste, int code, Haltung haltung = default, string? beschriftung = null, string zeichen = "",
        bool imTitel = false) => Schreibtasten.Deute(
            code,
            new Schreiblage(haltung, Tastencodes.Punkt)
            {
                Beschriftung = beschriftung,
                ImEditor = true,
                ImTitel = imTitel,
                Liste = liste,
            },
            zeichen);

    // Die Tabelle der Bedienung: je Taste, was sie bei gewählter Zeile und was sie im Wert tut.
    public static TheoryData<int, string, Tastenbefehl, Tastenbefehl> Tasten() => new()
    {
        { Tastencodes.Hoch, "", Tastenbefehl.ListeWaehlen, Tastenbefehl.ListeWaehlen },
        { Tastencodes.Runter, "", Tastenbefehl.ListeWaehlen, Tastenbefehl.ListeWaehlen },
        { Tastencodes.BildHoch, "", Tastenbefehl.ListeWaehlen, Tastenbefehl.ListeWaehlen },
        { Tastencodes.BildRunter, "", Tastenbefehl.ListeWaehlen, Tastenbefehl.ListeWaehlen },
        { Tastencodes.Pos1, "", Tastenbefehl.ListeWaehlen, Tastenbefehl.Puffer },
        { Tastencodes.Ende, "", Tastenbefehl.ListeWaehlen, Tastenbefehl.Puffer },
        { Tastencodes.Links, "", Tastenbefehl.ArtWechseln, Tastenbefehl.Puffer },
        { Tastencodes.Rechts, "", Tastenbefehl.ArtWechseln, Tastenbefehl.Puffer },
        { Tastencodes.Enter, "", Tastenbefehl.ListeOeffnen, Tastenbefehl.ListeSchliessen },
        { Tastencodes.ZiffernblockEnter, "", Tastenbefehl.ListeOeffnen, Tastenbefehl.ListeSchliessen },
        { Tastencodes.Tab, "", Tastenbefehl.ListeOeffnen, Tastenbefehl.ListeSchliessen },
        { Tastencodes.Esc, "", Tastenbefehl.BlattZurueck, Tastenbefehl.ListeSchliessen },
        { Tastencodes.Einfg, "", Tastenbefehl.ZeileNeu, Tastenbefehl.Verschlucken },
        { Tastencodes.Entf, "", Tastenbefehl.ZeileLoeschen, Tastenbefehl.Puffer },
        { Tastencodes.Ruecktaste, "", Tastenbefehl.ListeRuecktaste, Tastenbefehl.Puffer },
        { Tastencodes.F3, "", Tastenbefehl.Spaeter, Tastenbefehl.Spaeter },
        { Tastencodes.F8, "", Tastenbefehl.ZumFehler, Tastenbefehl.ZumFehler },
        { 30, "a", Tastenbefehl.ListeZeichen, Tastenbefehl.Puffer },
        { Tastencodes.Leertaste, " ", Tastenbefehl.ListeZeichen, Tastenbefehl.Puffer },
        { Tastencodes.F2, "", Tastenbefehl.Verschlucken, Tastenbefehl.Verschlucken },
    };

    [Theory]
    [MemberData(nameof(Tasten))]
    public void In_der_Liste_bedeutet_jede_Taste_bei_Zeile_und_Wert_was_die_Tabelle_sagt(
        int code, string zeichen, Tastenbefehl zeile, Tastenbefehl wert)
    {
        Assert.Equal(zeile, Deute(Listenlage.Zeile, code, zeichen: zeichen).Befehl);
        Assert.Equal(wert, Deute(Listenlage.Wert, code, zeichen: zeichen).Befehl);
    }

    [Fact]
    public void Mit_Strg_wird_geschoben_und_Strg_L_wechselt_ueberall_die_Ansicht()
    {
        foreach (var lage in new[] { Listenlage.Zeile, Listenlage.Wert })
        {
            Assert.Equal(
                (Tastenbefehl.ZeileSchieben, Bewegung.Hoch),
                (Deute(lage, Tastencodes.Hoch, Strg).Befehl, Deute(lage, Tastencodes.Hoch, Strg).Bewegung));
            Assert.Equal(Bewegung.Runter, Deute(lage, Tastencodes.Runter, Strg).Bewegung);
            Assert.Equal(Tastenbefehl.Speichern, Deute(lage, Tastencodes.Enter, Strg).Befehl);
            Assert.Equal(Tastenbefehl.Speichern, Deute(lage, 31, Strg, "s").Befehl);
            Assert.Equal(Tastenbefehl.ExternOeffnen, Deute(lage, 18, Strg, "e").Befehl);
            Assert.Equal(Tastenbefehl.ZwischenablageEinfuegen, Deute(lage, 47, Strg, "v").Befehl);
            Assert.Equal(Pufferbefehl.Rueckgaengig, Deute(lage, 44, Strg, "z").Schritt!.Value.Befehl);
            Assert.Equal(Pufferbefehl.Wiederholen, Deute(lage, 21, Strg, "y").Schritt!.Value.Befehl);
        }

        foreach (var lage in new[] { Listenlage.Text, Listenlage.Zeile, Listenlage.Wert })
        {
            Assert.Equal(Tastenbefehl.AnsichtWechseln, Deute(lage, 38, Strg, "l").Befehl);
            Assert.Equal(Tastenbefehl.AnsichtWechseln, Deute(lage, 38, Strg, "l", imTitel: true).Befehl);
        }

        Assert.Equal(Tastenbefehl.Verschlucken, Deute(Listenlage.Keine, 38, Strg, "l").Befehl);
        Assert.Equal(Tastenbefehl.Verschlucken, Deute(Listenlage.Zeile, 30, Strg, "a").Befehl);
        Assert.Equal(Pufferbefehl.Alles, Deute(Listenlage.Wert, 30, Strg, "a").Schritt!.Value.Befehl);
        Assert.True(Deute(Listenlage.Wert, Tastencodes.Links, Strg).Schritt!.Value.Wortweise);
        Assert.Equal(Tastenbefehl.Verschlucken, Deute(Listenlage.Zeile, Tastencodes.Links, Strg).Befehl);
    }

    [Fact]
    public void Umschalt_Tab_fuehrt_von_der_Zeile_in_den_Titel_und_aus_dem_Wert_zur_Zeile()
    {
        Assert.Equal(Tastenbefehl.FeldWechsel, Deute(Listenlage.Zeile, Tastencodes.Tab, Umschalt).Befehl);
        Assert.Equal(Tastenbefehl.ListeSchliessen, Deute(Listenlage.Wert, Tastencodes.Tab, Umschalt).Befehl);
        Assert.True(Deute(Listenlage.Wert, Tastencodes.Links, Umschalt).Schritt!.Value.Markierend);
    }

    [Fact]
    public void Im_Titel_gelten_die_Tasten_des_Titels()
    {
        Assert.Equal(Tastenbefehl.FeldWechsel, Deute(Listenlage.Zeile, Tastencodes.Enter, imTitel: true).Befehl);
        Assert.Equal(Tastenbefehl.FeldWechsel, Deute(Listenlage.Zeile, Tastencodes.Tab, imTitel: true).Befehl);
        Assert.Equal(Tastenbefehl.Verschlucken, Deute(Listenlage.Zeile, Tastencodes.Runter, imTitel: true).Befehl);
        Assert.Equal(Tastenbefehl.Puffer, Deute(Listenlage.Zeile, Tastencodes.Entf, imTitel: true).Befehl);
    }

    [Fact]
    public void Keine_Taste_wird_in_irgendeinem_Zustand_der_Liste_durchgereicht()
    {
        var geprueft = 0;
        var zustaende =
            from lage in Enum.GetValues<Listenlage>()
            from imTitel in new[] { false, true }
            from rueckfrage in new[] { false, true }
            from folge in new[] { false, true }
            select (lage, imTitel, rueckfrage, folge);

        foreach (var (lage, imTitel, rueckfrage, folge) in zustaende.ToList())
        {
            for (var maske = 0; maske < 32; maske++)
            {
                var haltung = new Haltung((maske & 1) != 0, (maske & 2) != 0, (maske & 4) != 0, (maske & 8) != 0)
                {
                    AltGr = (maske & 16) != 0,
                };

                for (var code = 0; code < 256; code++)
                {
                    foreach (var (beschriftung, zeichen) in new (string?, string)[]
                             {
                                 (null, ""), ("l", "l"), ("a", "a"), ("v", ""), ("b", "\u0001"),
                             })
                    {
                        var deutung = Schreibtasten.Deute(
                            code,
                            new Schreiblage(haltung, Tastencodes.Punkt)
                            {
                                Beschriftung = beschriftung,
                                ImEditor = true,
                                ImTitel = imTitel,
                                Rueckfrage = rueckfrage,
                                Folge = folge,
                                Liste = lage,
                            },
                            zeichen);

                        Assert.True(
                            deutung.Befehl is not (Tastenbefehl.Durchreichen or Tastenbefehl.Haltetaste
                                or Tastenbefehl.Baustein or Tastenbefehl.Schreiben or Tastenbefehl.Bewegen),
                            $"{lage} Code {code}, {haltung}: {deutung.Befehl}");
                        geprueft++;
                    }
                }
            }
        }

        Assert.Equal(4 * 8 * 32 * 256 * 5, geprueft);
    }
}
