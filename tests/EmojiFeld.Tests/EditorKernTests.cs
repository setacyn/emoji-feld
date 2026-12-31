using EmojiFeld.Kern;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Tests;

/// <summary>Der Editor im Kern: mehrzeiliger Puffer mit Rückgängig, Tasten, Text ersetzen in einer Sammlung.</summary>
public sealed class EditorKernTests
{
    private const int TasteA = 30;
    private static readonly Haltung Strg = new(false, true, false, false);
    private static readonly Haltung Umschalt = new(true, false, false, false);
    private static readonly Haltung StrgUmschalt = new(true, true, false, false);

    private static Editierpuffer Wende(Editierpuffer puffer, params Pufferschritt[] schritte) =>
        schritte.Aggregate(puffer, (p, s) => p.Wende(s));

    private static Pufferschritt Schritt(Pufferbefehl befehl, bool wortweise = false, bool markierend = false) =>
        new(befehl) { Wortweise = wortweise, Markierend = markierend };

    private static Pufferschritt Ein(string text) => new(Pufferbefehl.Einfuegen) { Text = text };

    private static Editierpuffer Getippt(Editierpuffer puffer, string text) =>
        Wende(puffer, [.. text.Select(z => Ein(z.ToString()))]);

    private static Pufferschritt Zurueck => Schritt(Pufferbefehl.Rueckgaengig);

    private static Pufferschritt Vor => Schritt(Pufferbefehl.Wiederholen);

    // „|“ steht für den Cursor, „[…]“ für die Markierung.
    private static string Gezeigt(Editierpuffer puffer)
    {
        var (von, bis) = puffer.Markierung;
        return von == bis
            ? puffer.Text.Insert(puffer.Cursor, "|")
            : puffer.Text.Insert(bis, "]").Insert(von, "[");
    }

    // ---- Rückgängig ----

    [Fact]
    public void Ein_getipptes_Wort_geht_in_einem_Schritt_zurueck_und_wieder_vor()
    {
        var puffer = Getippt(Editierpuffer.Am(""), "ein Satz hier");

        var ohne = puffer.Wende(Zurueck);
        var zweimal = ohne.Wende(Zurueck);

        Assert.Equal("ein Satz |", Gezeigt(ohne));
        Assert.Equal("ein |", Gezeigt(zweimal));
        Assert.Equal("ein Satz |", Gezeigt(zweimal.Wende(Vor)));
        Assert.Equal("ein Satz hier|", Gezeigt(zweimal.Wende(Vor).Wende(Vor)));
        Assert.Equal("|", Gezeigt(zweimal.Wende(Zurueck)));
    }

    [Fact]
    public void Ein_Umbruch_und_eine_Bewegung_beginnen_einen_neuen_Schritt()
    {
        var puffer = Getippt(Editierpuffer.Am(""), "ab\ncd");
        puffer = puffer.Wende(Schritt(Pufferbefehl.Anfang));
        puffer = Getippt(puffer, "x");

        var zurueck = puffer.Wende(Zurueck);
        Assert.Equal("|ab\ncd", Gezeigt(zurueck));
        Assert.Equal("ab\n|", Gezeigt(zurueck.Wende(Zurueck)));
        Assert.Equal("ab|", Gezeigt(zurueck.Wende(Zurueck).Wende(Zurueck)));
    }

    [Theory]
    [InlineData(Pufferbefehl.LoescheZurueck, "abcdef|")]
    [InlineData(Pufferbefehl.LoescheVor, "|abcdef")]
    public void Loeschungen_hintereinander_nimmt_ein_Schritt_zurueck(Pufferbefehl befehl, string danach)
    {
        var anfang = Editierpuffer.Am("abcdef");
        anfang = befehl == Pufferbefehl.LoescheVor ? anfang.Wende(Schritt(Pufferbefehl.Anfang)) : anfang;
        var geloescht = Wende(anfang, Schritt(befehl), Schritt(befehl), Schritt(befehl));

        var zurueck = geloescht.Wende(Zurueck);

        Assert.Equal(danach, Gezeigt(zurueck));
        Assert.False(zurueck.KannZurueck);
    }

    [Fact]
    public void Rueckgaengig_stellt_die_ersetzte_Markierung_wieder_her_und_Neues_verwirft_das_Wiederholen()
    {
        var alles = Editierpuffer.Am("eins\nzwei").Wende(Schritt(Pufferbefehl.Alles));
        var ersetzt = alles.Wende(Ein("x"));

        var zurueck = ersetzt.Wende(Zurueck);

        Assert.Equal("[eins\nzwei]", Gezeigt(zurueck));
        Assert.True(zurueck.KannVor);
        var anders = zurueck.Wende(Ein("y"));
        Assert.False(anders.KannVor);
        Assert.Equal("y|", Gezeigt(anders));
        Assert.Same(anders, anders.Wende(Vor));
    }

    [Fact]
    public void Ohne_Aenderung_gibt_es_nichts_zurueckzunehmen()
    {
        var puffer = Editierpuffer.Am("a");

        var gleich = Wende(puffer, Schritt(Pufferbefehl.LoescheVor), Ein(string.Empty), Zurueck);

        Assert.Equal((false, false, "a"), (gleich.KannZurueck, gleich.KannVor, gleich.Text));
    }

    [Fact]
    public void Gemerkt_bleiben_hoechstens_500_Schritte()
    {
        var puffer = Editierpuffer.Am("");

        for (var i = 0; i < 600; i++)
        {
            puffer = puffer.Wende(Ein("\n")); // jeder Umbruch ist ein eigener Schritt
        }

        for (var i = 0; i < 700; i++)
        {
            puffer = puffer.Wende(Zurueck);
        }

        Assert.Equal(100, puffer.Text.Length);
    }

    // ---- Mehrere Zeilen, Wörter, Markieren ----

    [Fact]
    public void Wortschritte_gehen_ueber_Zeilen_hinweg()
    {
        var puffer = Editierpuffer.Am("eins zwei\n  drei");

        puffer = puffer.Wende(Schritt(Pufferbefehl.Links, wortweise: true));
        Assert.Equal("eins zwei\n  |drei", Gezeigt(puffer));
        puffer = puffer.Wende(Schritt(Pufferbefehl.Links, wortweise: true));
        Assert.Equal("eins |zwei\n  drei", Gezeigt(puffer));
        puffer = puffer.Wende(Schritt(Pufferbefehl.Rechts, wortweise: true));
        Assert.Equal("eins zwei\n  |drei", Gezeigt(puffer));
    }

    [Theory]
    [InlineData("ein zwei_3 x", 5, "ein [zwei_3] x")]
    [InlineData("ein zwei", 3, "ein[ ]zwei")]
    [InlineData("a!?b", 1, "a[!?]b")]
    [InlineData("eins\nzwei", 4, "[eins]\nzwei")] // am Zeilenende: das Wort davor
    [InlineData("eins\n\nzwei", 5, "eins\n|\nzwei")] // eine leere Zeile hat kein Wort
    [InlineData("ab", 2, "[ab]")]
    [InlineData("", 0, "|")]
    [InlineData("a  \n b", 1, "a[  ]\n b")]
    [InlineData("x 👨‍👩‍👧 y", 4, "x [👨‍👩‍👧] y")]
    public void Ein_Doppelklick_markiert_das_Wort_an_der_Stelle(string text, int stelle, string gezeigt)
    {
        Assert.Equal(gezeigt, Gezeigt(Editierpuffer.Am(text).MarkiereWort(stelle)));
    }

    [Fact]
    public void Setzen_mit_Umschalt_markiert_vom_Anker_und_rastet_auf_ganze_Zeichen()
    {
        var puffer = Editierpuffer.Am("ab👨‍👩‍👧cd").Setze(1).Setze(5, markierend: true);

        Assert.Equal("a[b]👨‍👩‍👧cd", Gezeigt(puffer));
        Assert.Equal("|ab👨‍👩‍👧cd", Gezeigt(puffer.Setze(-4)));
        Assert.Equal("ab👨‍👩‍👧cd|", Gezeigt(puffer.Setze(99)));
    }

    [Fact]
    public void Ein_langer_Text_mit_viel_Leerraum_bleibt_beim_Wortschritt_schnell()
    {
        var puffer = Editierpuffer.Am("a" + new string(' ', 30_000) + "b" + new string('c', 30_000));
        var uhr = System.Diagnostics.Stopwatch.StartNew();

        puffer = Wende(puffer, Schritt(Pufferbefehl.Links, wortweise: true), Schritt(Pufferbefehl.Links, wortweise: true));

        Assert.Equal(0, puffer.Cursor);
        Assert.True(uhr.Elapsed < TimeSpan.FromSeconds(1), $"{uhr.Elapsed}");
    }

    // ---- Tasten im Editor ----

    private static Deutung Deute(
        int code, Haltung haltung = default, string? beschriftung = null, bool imTitel = false, bool rueckfrage = false,
        string zeichen = "") => Schreibtasten.Deute(
            code,
            new Schreiblage(haltung, Tastencodes.Punkt)
            {
                Beschriftung = beschriftung,
                ImEditor = true,
                ImTitel = imTitel,
                Rueckfrage = rueckfrage,
            },
            zeichen);

    [Fact]
    public void Im_Editor_wird_keine_Taste_je_durchgereicht_oder_nur_gehalten()
    {
        var geprueft = 0;

        for (var maske = 0; maske < 32; maske++)
        {
            var haltung = new Haltung((maske & 1) != 0, (maske & 2) != 0, (maske & 4) != 0, (maske & 8) != 0)
            {
                AltGr = (maske & 16) != 0,
            };

            for (var code = 0; code < 768; code++)
            {
                foreach (var (imTitel, rueckfrage) in new[] { (false, false), (true, false), (false, true), (true, true) })
                {
                    foreach (var (beschriftung, zeichen) in new (string?, string)[]
                             {
                                 (null, ""), ("s", "s"), ("v", "v"), ("z", "z"), ("e", ""), ("b", "\u0001"),
                             })
                    {
                        var deutung = Deute(code, haltung, beschriftung, imTitel, rueckfrage, zeichen);

                        Assert.True(
                            deutung.Befehl is not (Tastenbefehl.Durchreichen or Tastenbefehl.Haltetaste
                                or Tastenbefehl.Baustein or Tastenbefehl.Schreiben or Tastenbefehl.Bewegen),
                            $"Code {code}, {haltung}: {deutung.Befehl}");
                        geprueft++;
                    }
                }
            }
        }

        Assert.Equal(32 * 768 * 4 * 6, geprueft);
    }

    [Theory]
    [InlineData(Tastencodes.Enter, false)]
    [InlineData(Tastencodes.ZiffernblockEnter, false)]
    [InlineData(Tastencodes.Enter, true)] // auch mit Umschalt
    public void Enter_bricht_im_Text_um_und_Strg_Enter_speichert(int code, bool umschalt)
    {
        var haltung = umschalt ? Umschalt : default;

        Assert.Equal("\n", Deute(code, haltung).Schritt!.Value.Text);
        Assert.Equal(Tastenbefehl.FeldWechsel, Deute(code, haltung, imTitel: true).Befehl);
        Assert.Equal(Tastenbefehl.Speichern, Deute(code, Strg).Befehl);
        Assert.Equal(Tastenbefehl.Speichern, Deute(code, Strg, imTitel: true).Befehl);
    }

    [Theory]
    [InlineData(false, false, Tastenbefehl.Puffer)]
    [InlineData(false, true, Tastenbefehl.FeldWechsel)]
    [InlineData(true, false, Tastenbefehl.FeldWechsel)]
    [InlineData(true, true, Tastenbefehl.Verschlucken)]
    public void Tab_schreibt_im_Text_einen_Tabulator_und_wechselt_sonst_das_Feld(
        bool imTitel, bool umschalt, Tastenbefehl befehl)
    {
        var deutung = Deute(Tastencodes.Tab, umschalt ? Umschalt : default, imTitel: imTitel);

        Assert.Equal(befehl, deutung.Befehl);
        Assert.Equal(befehl == Tastenbefehl.Puffer ? "\t" : null, deutung.Schritt?.Text);
    }

    [Theory]
    [InlineData(Tastencodes.Hoch, Bewegung.Hoch)]
    [InlineData(Tastencodes.Runter, Bewegung.Runter)]
    [InlineData(Tastencodes.BildHoch, Bewegung.SeiteHoch)]
    [InlineData(Tastencodes.BildRunter, Bewegung.SeiteRunter)]
    public void Auf_Ab_und_Bild_bewegen_im_Text_nach_Zeilen_mit_Umschalt_markierend(int code, Bewegung bewegung)
    {
        var ohne = Deute(code);
        var mit = Deute(code, Umschalt);

        Assert.Equal((Tastenbefehl.Zeile, bewegung, false), (ohne.Befehl, ohne.Bewegung, ohne.Markierend));
        Assert.Equal((Tastenbefehl.Zeile, bewegung, true), (mit.Befehl, mit.Bewegung, mit.Markierend));
        Assert.Equal(Tastenbefehl.Verschlucken, Deute(code, imTitel: true).Befehl);
    }

    [Theory]
    [InlineData("s", false, Tastenbefehl.Speichern)]
    [InlineData("v", false, Tastenbefehl.ZwischenablageEinfuegen)]
    [InlineData("c", false, Tastenbefehl.Zwischenablage)]
    [InlineData("x", false, Tastenbefehl.Zwischenablage)]
    [InlineData("e", false, Tastenbefehl.ExternOeffnen)]
    [InlineData("s", true, Tastenbefehl.Speichern)]
    public void Die_Strg_Kuerzel_des_Editors(string beschriftung, bool umschalt, Tastenbefehl befehl)
    {
        Assert.Equal(befehl, Deute(TasteA, umschalt ? StrgUmschalt : Strg, beschriftung).Befehl);
    }

    [Theory]
    [InlineData("z", false, Pufferbefehl.Rueckgaengig)]
    [InlineData("z", true, Pufferbefehl.Wiederholen)]
    [InlineData("y", false, Pufferbefehl.Wiederholen)]
    [InlineData("a", false, Pufferbefehl.Alles)]
    public void Strg_Z_nimmt_zurueck_und_Strg_Y_wiederholt(string beschriftung, bool umschalt, Pufferbefehl befehl)
    {
        Assert.Equal(befehl, Deute(TasteA, umschalt ? StrgUmschalt : Strg, beschriftung).Schritt!.Value.Befehl);
    }

    [Theory]
    [InlineData(59)] // F1
    [InlineData(Tastencodes.F2)]
    [InlineData(Tastencodes.Einfg)]
    public void Funktionstasten_tun_im_Editor_nichts(int code)
    {
        Assert.Equal(Tastenbefehl.Verschlucken, Deute(code).Befehl);
    }

    [Theory]
    [InlineData(Tastencodes.Esc, false, null, Tastenbefehl.BlattZurueck)]
    [InlineData(Tastencodes.Enter, true, null, Tastenbefehl.Speichern)]
    [InlineData(TasteA, true, "s", Tastenbefehl.Speichern)]
    [InlineData(Tastencodes.Entf, true, null, Tastenbefehl.Verwerfen)]
    [InlineData(Tastencodes.Entf, false, null, Tastenbefehl.Verschlucken)]
    [InlineData(Tastencodes.Enter, false, null, Tastenbefehl.Verschlucken)]
    [InlineData(TasteA, false, "a", Tastenbefehl.Verschlucken)]
    [InlineData(TasteA, true, "z", Tastenbefehl.Verschlucken)]
    public void Bei_einer_Rueckfrage_zaehlen_nur_ihre_Antworten(
        int code, bool strg, string? beschriftung, Tastenbefehl befehl)
    {
        var deutung = Deute(code, strg ? Strg : default, beschriftung, rueckfrage: true, zeichen: beschriftung ?? "");

        Assert.Equal(befehl, deutung.Befehl);
    }

    // ---- Text in einer Sammlung ersetzen: außerhalb des Körpers bleibt alles ----

    private static readonly string[] Texte =
    [
        "", "x", "zwei\nZeilen", "\n", "Ende mit Umbruch\n", "vorn\n\nLeerzeile", "a\n\n",
        "=== keine Marke\n\\=== auch nicht\n\\\\=== und nicht", "    eingerückt\n\t{[(<>)]}\nÄ ö ß \u00a0👨‍👩‍👧 é",
    ];

    public static TheoryData<bool, string, bool, bool> Dateien()
    {
        var faelle = new TheoryData<bool, string, bool, bool>();

        foreach (var kennung in new[] { false, true })
        {
            foreach (var umbruch in new[] { "\n", "\r\n" })
            {
                foreach (var endumbruch in new[] { false, true })
                {
                    foreach (var leerzeile in new[] { false, true })
                    {
                        faelle.Add(kennung, umbruch, endumbruch, leerzeile);
                    }
                }
            }
        }

        return faelle;
    }

    [Theory]
    [MemberData(nameof(Dateien))]
    public void Ersetzt_wird_nur_der_Koerper_und_gelesen_genau_der_neue_Text(
        bool kennung, string umbruch, bool endumbruch, bool leerzeile)
    {
        // Notiz, drei Teile; nach dem ersten steht eine Trennzeile, nach dem zweiten keine.
        string[] koerper = ["alt eins", "alt zwei" + (leerzeile ? "\n" : ""), "alt drei" + (leerzeile ? "\n" : "")];
        string Block(int i) => "=== t" + i + umbruch;
        var rumpf = koerper.Select(k => k.Replace("\n", umbruch)).ToArray();
        var kopf = (kennung ? "\uFEFF" : "") + "Notiz" + umbruch;
        string[] davor =
        [
            kopf + Block(0), kopf + Block(0) + rumpf[0] + umbruch + umbruch + Block(1),
            kopf + Block(0) + rumpf[0] + umbruch + umbruch + Block(1) + rumpf[1] + umbruch + Block(2),
        ];
        string[] danach =
        [
            umbruch + Block(1) + rumpf[1] + umbruch + Block(2) + rumpf[2] + (endumbruch ? umbruch : ""),
            Block(2) + rumpf[2] + (endumbruch ? umbruch : ""),
            "",
        ];
        var datei = davor[2] + rumpf[2] + (endumbruch ? umbruch : "");
        var vorher = Sammlung.Lies(Textpruefung.Normalisiert(datei));

        for (var teil = 0; teil < 3; teil++)
        {
            foreach (var text in Texte)
            {
                var neu = Sammlung.Ersetze(datei, teil, text);
                var fall = $"Teil {teil}, Text „{text}“: „{neu}“";

                Assert.NotNull(neu);
                var gelesen = Sammlung.Lies(Textpruefung.Normalisiert(neu));
                Assert.Equal(vorher.Select((t, i) => i == teil ? t with { Text = text } : t), gelesen);
                Assert.True(neu.StartsWith(davor[teil], StringComparison.Ordinal), fall);
                Assert.True(neu.EndsWith(danach[teil], StringComparison.Ordinal), fall);
                Assert.True(umbruch == "\n" || neu.Split('\n')[..^1].All(z => z.EndsWith('\r')), fall);

                if (teil == 2 && text.Length > 0)
                {
                    Assert.True(neu.EndsWith('\n') == (datei.EndsWith('\n') || text.EndsWith('\n')), fall);
                }
            }
        }
    }

    [Theory]
    [InlineData("alt", "neu", "neu")]
    [InlineData("alt\n", "neu", "neu\n")]
    [InlineData("\uFEFFalt\r\nzwei\r\n", "a\nb", "\uFEFFa\r\nb\r\n")]
    [InlineData("alt\r\nzwei", "a\n", "a\r\n\r\n")]
    [InlineData("alt\n", "", "\n")]
    [InlineData("alt", "", "")]
    [InlineData("", "neu", "neu")]
    public void Ohne_Marke_ist_die_Datei_der_Text_und_Kennung_und_Endumbruch_bleiben(
        string datei, string text, string erwartet)
    {
        var neu = Sammlung.Ersetze(datei, 0, text);

        Assert.Equal(erwartet, neu);
        Assert.Equal(text, Sammlung.Lies(Textpruefung.Normalisiert(neu!))[0].Text);
    }

    [Fact]
    public void Ein_leerer_Teil_bekommt_seinen_Text_hinter_die_Marke()
    {
        Assert.Equal("=== a\nx\n=== b\n", Sammlung.Ersetze("=== a\n=== b\n", 0, "x"));
        Assert.Equal("=== a\nx", Sammlung.Ersetze("=== a", 0, "x"));
        Assert.Equal("=== a\nx\n", Sammlung.Ersetze("=== a\n", 0, "x"));
        Assert.Null(Sammlung.Ersetze("=== a\n", 1, "x"));
        Assert.Null(Sammlung.Ersetze("ohne", 1, "x"));
    }

    [Theory]
    [InlineData("a\n=== b", true)]
    [InlineData("=== ", false)]
    [InlineData("\\=== x", false)]
    [InlineData(" === x", false)]
    public void Eine_Markenzeile_wird_erkannt(string text, bool marke)
    {
        Assert.Equal(marke, Sammlung.EnthaeltMarke(text));
    }

    // ---- Zufällige Folgen, mit festem Startwert ----

    private static readonly string[] Stuecke =
        ["a", "b", " ", "\n", "\t", "=== ", "\\", "ä", "👨‍👩‍👧", "é", "_", "!", ""];

    private static string Zufall(Random wuerfel, int hoechstens) => string.Concat(
        Enumerable.Range(0, wuerfel.Next(hoechstens)).Select(_ => Stuecke[wuerfel.Next(Stuecke.Length)]));

    [Fact]
    public void Jede_zufaellige_Folge_laesst_sich_ganz_zuruecknehmen_und_wiederholen()
    {
        var wuerfel = new Random(20261231);
        var befehle = Enum.GetValues<Pufferbefehl>()
            .Where(b => b is not (Pufferbefehl.Rueckgaengig or Pufferbefehl.Wiederholen))
            .ToArray();

        for (var lauf = 0; lauf < 200; lauf++)
        {
            var anfang = Editierpuffer.Am(Zufall(wuerfel, 20));
            var puffer = anfang;

            for (var i = 0; i < 60; i++)
            {
                puffer = wuerfel.Next(8) == 0
                    ? puffer.Setze(wuerfel.Next(puffer.Text.Length + 1), wuerfel.Next(2) == 0)
                    : puffer.Wende(new(befehle[wuerfel.Next(befehle.Length)])
                    {
                        Text = Zufall(wuerfel, 3),
                        Wortweise = wuerfel.Next(4) == 0,
                        Markierend = wuerfel.Next(4) == 0,
                    });

                Assert.InRange(puffer.Cursor, 0, puffer.Text.Length);
                Assert.InRange(puffer.Anker, 0, puffer.Text.Length);
            }

            var zurueck = puffer;

            while (zurueck.KannZurueck)
            {
                zurueck = zurueck.Wende(Zurueck);
            }

            Assert.Equal(anfang.Text, zurueck.Text);

            while (zurueck.KannVor)
            {
                zurueck = zurueck.Wende(Vor);
            }

            Assert.Equal(puffer.Text, zurueck.Text);
        }
    }

    [Fact]
    public void In_zufaelligen_Sammlungen_aendert_Ersetzen_immer_nur_den_einen_Teil()
    {
        var wuerfel = new Random(31122026);
        var geprueft = 0;

        for (var lauf = 0; lauf < 3000; lauf++)
        {
            var umbruch = wuerfel.Next(2) == 0 ? "\n" : "\r\n";
            var zeilen = Enumerable.Range(0, wuerfel.Next(1, 9)).Select(i => wuerfel.Next(3) == 0
                ? "=== t" + i
                : Zufall(wuerfel, 3).Replace("\n", "", StringComparison.Ordinal));
            var datei = string.Join(umbruch, zeilen) + (wuerfel.Next(2) == 0 ? umbruch : "");
            var vorher = Sammlung.Lies(Textpruefung.Normalisiert(datei));
            var teil = wuerfel.Next(vorher.Count);
            var text = Zufall(wuerfel, 8);

            // Ohne Marke wird eine Markenzeile abgelehnt, ehe ersetzt wird.
            if (vorher[0].Name is null && Sammlung.EnthaeltMarke(text))
            {
                continue;
            }

            var neu = Sammlung.Ersetze(datei, teil, text);

            Assert.Equal(
                vorher.Select((t, i) => i == teil ? t with { Text = text } : t),
                Sammlung.Lies(Textpruefung.Normalisiert(neu!)));
            geprueft++;
        }

        Assert.True(geprueft > 2000);
    }

    // ---- Entwurf, Rollen, Auswahl ----

    [Theory]
    [InlineData(0, true, 0, 0)]
    [InlineData(0, true, 5, 3)] // der Cursor unter dem Fenster zieht es mit
    [InlineData(7, true, 2, 2)] // darüber ebenso
    [InlineData(3, true, 4, 3)]
    [InlineData(99, false, 0, 7)] // gerollt wird nie über das Ende
    [InlineData(2, false, 9, 2)] // und wer rollt, sieht, was er will
    public void Die_oberste_Zeile_folgt_dem_Cursor_nur_wenn_sie_soll(
        int erste, bool folgt, int cursorzeile, int erwartet)
    {
        var blatt = new Editorblatt(new Entwurf(Titelziel.Bearbeiten, "x", "x"))
        {
            ErsteZeile = erste,
            FolgtCursor = folgt,
        };

        Assert.Equal(erwartet, blatt.Erste(cursorzeile, sichtbar: 3, zeilen: 10));
    }

    [Fact]
    public void Ein_Editorentwurf_gilt_mit_geaendertem_Titel_oder_Text_als_behaltenswert()
    {
        var entwurf = new Entwurf(Titelziel.Bearbeiten, "datei:a", "A") { Inhalt = new(Herkunft.Datei, "alt") };
        var text = entwurf.Inhalt!.Puffer.Wende(Ein("!"));

        Assert.False(entwurf.Geaendert);
        Assert.True((entwurf with { Inhalt = entwurf.Inhalt with { Puffer = text } }).Geaendert);
        Assert.True((entwurf with { Titel = entwurf.Titel.Wende(Ein("B")) }).Geaendert);
        Assert.False((entwurf with { Inhalt = entwurf.Inhalt with { Puffer = text.Wende(Zurueck) } }).Geaendert);
        Assert.Equal((Herkunft.Vorlage, true), (new Schreibtext(Herkunft.Vorlage, "").Art, new Schreibtext(Herkunft.Vorlage, "").TitelFest));
        Assert.True(new Schreibtext(Herkunft.Text, "").TitelFest);
        Assert.False(new Schreibtext(Herkunft.Ablauf, "").TitelFest);
    }

    [Fact]
    public void Ein_Eintrag_wird_in_der_gezeigten_Ansicht_gewaehlt_sonst_unter_Bausteine()
    {
        var a = new Baustein("datei:a", "a", "G", Herkunft.Datei);
        var b = new Baustein("datei:b", "b", "G", Herkunft.Datei);
        var bestand = new Bausteinbestand(new[] { a, b }.ToDictionary(x => x.Schluessel), Belegungstafel.Leer);
        var ansichten = Ansichtenbau.Baue(
            Beispiele.Katalog(), Verlauf.Leer, Beispiele.Klein, 3, 5, 0, weitere: Bausteinansicht.Baue(bestand, Kuerzelmodus.Alle));
        var offen = Auswahl.Oeffne(ansichten, Beispiele.Klein);

        var gewaehlt = offen.WaehleEintrag("datei:b");

        Assert.Equal((Ansichtsart.Bausteine, "datei:b"), (gewaehlt.Aktuell.Art, gewaehlt.Gewaehlt!.Schluessel));
        Assert.Equal("datei:a", gewaehlt.WaehleEintrag("datei:a").Gewaehlt!.Schluessel);
        Assert.Same(offen, offen.WaehleEintrag("datei:fehlt"));
    }

    [Theory]
    [InlineData(Aussengrund.Verweis, "Verweis")]
    [InlineData(Aussengrund.ZuGross, "zu groß")]
    [InlineData(Aussengrund.KeinUtf8, "kein UTF-8")]
    [InlineData(Aussengrund.Steuerzeichen, "Steuerzeichen")]
    public void Geht_ein_Text_nach_aussen_sagt_das_Zahnrad_warum(Aussengrund grund, string kurz)
    {
        var baustein = new Baustein("datei:a", "A", "", Herkunft.Datei);
        var ablauf = new Baustein("ablauf:a", "A", "", Herkunft.Ablauf);
        string Punkt(Menue menue) => menue.Punkte.Single(p => p.Wahl == Menuewahl.Bearbeiten).Text;

        Assert.Equal($"Text bearbeiten ↗ {kurz}   (E)", Punkt(Menue.Fuer(baustein, false, false, null, grund)));
        Assert.Equal($"Text bearbeiten ↗ {kurz}   (E)",
            Punkt(Menue.Fuer(ablauf, false, false, new Ablaufpunkte(Stoppart.Taste, false), grund)));
        Assert.Equal("Text bearbeiten   (E)", Punkt(Menue.Fuer(baustein, false, false)));
        Assert.False(string.IsNullOrEmpty(grund.Satz()));
    }
}
