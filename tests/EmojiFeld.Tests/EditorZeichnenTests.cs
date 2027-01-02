using EmojiFeld.Anwendung;
using EmojiFeld.Dienst;
using EmojiFeld.Kern;
using EmojiFeld.Kern.Bausteine;
using EmojiFeld.Zeichnen;
using SkiaSharp;

namespace EmojiFeld.Tests;

/// <summary>Der Editor gezeichnet: Umbruch mit Stellen, was er je Tastendruck misst, Flächen und Bild.</summary>
public sealed class EditorZeichnenTests : IDisposable
{
    private static readonly SKColor Warnfarbe = new(0xF5, 0xB9, 0x1E);
    private static readonly Farbschema Farben = Farbschema.Dunkel;
    private static readonly Optionen Vorgabe = Zeichenvorgaben.Neu();
    private static readonly Feldmass Mass = Vorgabe.Mass();

    private readonly Feldzeichner _zeichner = Feldzeichner.Aus(Mass, Vorgabe.EmojiSchriftPfad).Wert!;

    public void Dispose() => _zeichner.Dispose();

    // Zehn Punkte je Zeichen.
    private static float Fest(string stueck) => stueck.Length * 10;

    private static List<string> Zeilen(Editorumbruch umbruch, string text, float platz = 100) =>
        umbruch.Setze(text, platz).Select(z => text[z.Anfang..z.Ende]).ToList();

    // ---- Umbruch ----

    [Theory]
    [InlineData("eins zwei drei", "eins zwei |drei")]
    [InlineData("kurz", "kurz")]
    [InlineData("", "")]
    [InlineData("a\n\nb", "a||b")]
    [InlineData("ein\n", "ein|")]
    [InlineData("abcdefghijklmnopqrstuvwxy", "abcdefghij|klmnopqrst|uvwxy")]
    [InlineData("a bcdefghijklm", "a bcdefghi|jklm")] // ein Leerzeichen in der vorderen Hälfte trennt nicht
    [InlineData("\tabcdefgh", "\tabcdef|gh")] // der Tabulator belegt vier Spalten
    [InlineData("ab\tcdefgh i", "ab\tcdefgh |i")]
    public void Umbrochen_wird_am_Leerzeichen_sonst_zwischen_zwei_Zeichen(string text, string zeilen)
    {
        Assert.Equal(zeilen.Split('|'), Zeilen(new Editorumbruch(Fest), text));
    }

    [Theory]
    [InlineData(10)]
    [InlineData(35)]
    [InlineData(100)]
    [InlineData(1000)]
    public void Bei_jeder_Breite_bleibt_jedes_Zeichen_in_genau_einer_Zeile_und_keine_ist_zu_breit(int platz)
    {
        var text = "Ein Satz  mit\tTab\n\n    eingerückt 👨‍👩‍👧👨‍👩‍👧👨‍👩‍👧 é é\nwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwww\n ";
        var zeilen = new Editorumbruch(Fest).Setze(text, platz);
        var zusammen = string.Concat(zeilen.Select(z => text[z.Anfang..z.Ende] + (z.Letzte ? "\n" : "")));

        Assert.Equal(text + "\n", zusammen);
        // Zu breit ist höchstens ein Zeichen, das allein nicht passt, oder das eine Leerzeichen am Umbruch.
        Assert.All(zeilen, z =>
        {
            var stueck = text[z.Anfang..z.Ende];
            var ohne = stueck.EndsWith(' ') ? stueck[..^1] : stueck;
            Assert.True(
                System.Globalization.StringInfo.ParseCombiningCharacters(ohne).Length <= 1
                || Fest(Editorumbruch.Anzeige(ohne)) <= platz,
                $"zu breit: „{stueck}“");
        });
        // Eine Familie bleibt ganz.
        Assert.All(zeilen, z => Assert.False(z.Anfang < text.Length && char.IsLowSurrogate(text[z.Anfang])));
        Assert.All(zeilen, z => Assert.False(z.Anfang < text.Length && text[z.Anfang] == '\u200D'));
    }

    [Theory]
    [InlineData("a\tb", "a   b")]
    [InlineData("\t\t", "        ")]
    [InlineData("abcd\te", "abcd    e")]
    [InlineData("漢\tx", "漢  x")] // zwei Spalten breit
    public void Tabulatoren_ruecken_an_die_naechste_Spalte(string stueck, string gezeigt)
    {
        Assert.Equal(gezeigt, Editorumbruch.Anzeige(stueck));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Bei_64_KiB_misst_ein_Tastendruck_nur_die_geaenderte_Zeile(bool mitLangerZeile)
    {
        var messungen = 0;
        var umbruch = new Editorumbruch(stueck =>
        {
            messungen++;
            return Fest(stueck);
        });
        var zeilen = Enumerable.Range(0, 1000).Select(i => $"Zeile {i:0000} " + new string('a', 50)).ToList();
        zeilen.Add(mitLangerZeile ? new string('b', 3000) : "ende");
        var text = string.Join('\n', zeilen);
        Assert.InRange(text.Length, 60_000, 66_000);

        umbruch.Setze(text, 400);
        var erstmals = messungen;
        messungen = 0;
        umbruch.Setze(text, 400); // nichts geändert
        Assert.Equal(0, messungen);

        umbruch.Setze(text.Insert(text.IndexOf("Zeile 0500", StringComparison.Ordinal), "x"), 400);

        Assert.True(erstmals >= 1000, $"erstmals {erstmals}");
        Assert.InRange(messungen, 1, 10); // zwei bis drei sichtbare Zeilen und höchstens ein neues Zeichen
    }

    [Fact]
    public void Eine_andere_Breite_bricht_neu_um()
    {
        var umbruch = new Editorumbruch(Fest);

        Assert.Equal(["aaaa ", "bbbb"], Zeilen(umbruch, "aaaa bbbb", 50));
        Assert.Equal(["aaaa bbbb"], Zeilen(umbruch, "aaaa bbbb", 100));
    }

    [Fact]
    public void Viele_Zeichen_ohne_Breite_haeufen_sich_nicht_in_einer_Zeile()
    {
        var zeilen = new Editorumbruch(_ => 0).Setze(new string('a', 1000), 10);

        Assert.Equal(256, zeilen[0].Ende);
        Assert.Equal(4, zeilen.Count);
    }

    // ---- Stellen ----

    private static Textbild Bild(string text, float platz = 100, int sichtbar = 3) =>
        new(text, new Editorumbruch(Fest).Setze(text, platz), Fest, sichtbar, 20);

    [Fact]
    public void Jede_Stelle_hat_ihre_Zeile_und_ihren_Ort_und_umgekehrt()
    {
        var bild = Bild("eins zwei drei\nvier");

        Assert.Equal(3, bild.Zeilen);
        Assert.Equal([0, 10, 15], Enumerable.Range(0, 3).Select(bild.Anfang));
        Assert.Equal([9, 14, 19], Enumerable.Range(0, 3).Select(bild.Ende)); // die umbrochene endet vor dem Leerzeichen
        Assert.Equal([0, 0, 1, 1, 2, 2], new[] { 0, 9, 10, 14, 15, 19 }.Select(bild.ZeileVon));
        Assert.Equal((30d, 0d), (bild.X(3), bild.X(10)));
        Assert.Equal((0, 3, 4, 9), (bild.Stelle(0, -5), bild.Stelle(0, 31), bild.Stelle(0, 36), bild.Stelle(0, 500)));
        Assert.Equal(19, bild.Stelle(2, 500));
    }

    [Theory]
    [InlineData(0, -100, 0, 0)] // darüber: die erste Zeile
    [InlineData(36, 5, 0, 3)]
    [InlineData(36, 25, 0, 13)]
    [InlineData(36, 5, 1, 13)] // gerollt
    [InlineData(36, -5, 2, 13)] // über dem Feld: die Zeile vor der ersten gezeigten
    [InlineData(36, 500, 0, 18)] // darunter: die letzte Zeile
    public void Ein_Punkt_im_Feld_meint_die_naechste_Stelle(double x, double y, int erste, int stelle)
    {
        Assert.Equal(stelle, Bild("eins zwei drei\nvier").Treffer(x, y, erste));
    }

    [Fact]
    public void Der_Zeichner_bricht_fuer_das_Textfeld_um_und_zeigt_so_viele_Zeilen_wie_passen()
    {
        var bild = _zeichner.Setze(new string('a', 500) + "\nb");

        Assert.True(bild.Zeilen > 3);
        Assert.InRange(bild.Sichtbar, 8, 20);
        Assert.True(bild.X(bild.Ende(0)) <= Mass.Editorfeld.Breite);
    }

    // ---- Flächen ----

    private static Editorblatt Blatt(
        string text = "Text", Editorfrage frage = Editorfrage.Keine, Herkunft art = Herkunft.Datei,
        bool imTitel = false, string titel = "Titel")
    {
        var entwurf = new Entwurf(Titelziel.Bearbeiten, "x", titel)
        {
            Titel = Editierpuffer.Am(titel),
            Inhalt = new(art, text),
            ImTitel = imTitel,
        };
        return new Editorblatt(entwurf) { Frage = frage, Sammlung = "Eigene" };
    }

    public static TheoryData<int, int, int, Editorfrage> Massfaelle()
    {
        var faelle = new TheoryData<int, int, int, Editorfrage>();

        foreach (var (spalten, zeilen, zelle) in new[] { (10, 6, 44), (4, 2, 44), (8, 4, 44), (4, 4, 24), (30, 20, 128) })
        {
            foreach (var frage in Enum.GetValues<Editorfrage>())
            {
                faelle.Add(spalten, zeilen, zelle, frage);
            }
        }

        return faelle;
    }

    [Theory]
    [MemberData(nameof(Massfaelle))]
    public void Jede_Flaeche_ist_erreichbar_liegt_im_Bild_und_ueberdeckt_keine_andere(
        int spalten, int zeilen, int zelle, Editorfrage frage)
    {
        var mass = new Feldmass(zelle, new Rastermass(spalten, zeilen)) { Knoepfe = true };
        var blatt = Blatt(frage: frage);
        var plaetze = mass.Blattplaetze(blatt).ToList();

        // Ohne Rückfrage kommen „Einfügen“, das Häkchen und „Später“ dazu; „Speichern und öffnen?“ hat nur zwei Antworten.
        var anzahl = frage switch { Editorfrage.Keine => 10, Editorfrage.Oeffnen => 7, _ => 8 };
        Assert.Equal(anzahl, plaetze.Count);
        Assert.All(plaetze, platz =>
        {
            var feld = platz.Feld;
            Assert.True(feld is { Breite: > 0, Hoehe: > 0, X: >= 0, Y: >= 0 }, $"{platz.Art}: {feld}");
            Assert.True(feld.X + feld.Breite <= mass.Breite && feld.Y + feld.Hoehe <= mass.Hoehe, $"{platz.Art}: {feld}");
            Assert.Equal(platz, mass.Blatttreffer(feld.X + (feld.Breite / 2.0), feld.Y + (feld.Hoehe / 2.0), blatt));
        });
        Assert.All(plaetze, a => Assert.All(plaetze.Where(b => b != a), b => Assert.False(
            a.Feld.X < b.Feld.X + b.Feld.Breite && b.Feld.X < a.Feld.X + a.Feld.Breite
            && a.Feld.Y < b.Feld.Y + b.Feld.Hoehe && b.Feld.Y < a.Feld.Y + a.Feld.Hoehe,
            $"{a.Art} überdeckt {b.Art}")));
        // Titel- und Textfeld liegen unter der Zieh-Zone, sonst zöge ein Markieren das Feld.
        Assert.True(mass.Titelfeld.Y >= mass.Kopfhoehe && mass.Editorfeld.Y >= mass.Kopfhoehe);
    }

    // ---- Bild ----

    private static bool Ist(Feldbild bild, int x, int y, SKColor farbe)
    {
        var ab = ((y * bild.Breite) + x) * 4;
        return bild.Pixel[ab] == farbe.Blue && bild.Pixel[ab + 1] == farbe.Green && bild.Pixel[ab + 2] == farbe.Red;
    }

    private static int Anzahl(Feldbild bild, Rechteck feld, SKColor farbe) => Enumerable.Range(feld.Y, feld.Hoehe)
        .Sum(y => Enumerable.Range(feld.X, feld.Breite).Count(x => Ist(bild, x, y, farbe)));

    private static bool Kommt(Feldbild bild, Rechteck feld, SKColor farbe) => Anzahl(bild, feld, farbe) > 0;

    private static IEnumerable<byte> Ausschnitt(Feldbild bild, Rechteck feld) => Enumerable.Range(feld.Y, feld.Hoehe)
        .SelectMany(y => bild.Pixel.Skip(((y * bild.Breite) + feld.X) * 4).Take(feld.Breite * 4));

    // Die zwei Zeilen unter dem Kopf.
    private static Rechteck Stand => new(0, Mass.Vorschaukopf.Y + Mass.Vorschaukopf.Hoehe, Mass.Breite, Mass.Suchzeile);

    private static Rechteck Kopf => new(0, Mass.Vorschaukopf.Y, Mass.Breite / 2, Mass.Vorschaukopf.Hoehe);

    private Feldbild Male(Editorblatt blatt) => _zeichner.ZeichneBlatt(blatt, 1);

    [Theory]
    [InlineData(Editorfrage.Verwerfen, null)]
    [InlineData(Editorfrage.Konflikt, "Die Datei wurde außen geändert.")]
    [InlineData(Editorfrage.Keine, "Kopieren geht im Editor noch nicht")]
    public void Rueckfragen_und_Hinweise_stehen_in_Warnfarbe_statt_des_Stands(Editorfrage frage, string? hinweis)
    {
        var ohne = Male(Blatt());
        var mit = Male(Blatt(frage: frage) with { Hinweis = hinweis });

        Assert.False(Kommt(ohne, Stand, Warnfarbe));
        Assert.True(Kommt(ohne, Stand, Farben.Gedaempft));
        Assert.True(Kommt(mit, Stand, Warnfarbe));
    }

    [Fact]
    public void Ungespeichert_steht_im_Kopf_sobald_etwas_geaendert_ist_und_bei_einem_neuen_Eintrag_immer()
    {
        var blatt = Blatt();
        var geaendert = blatt with
        {
            Entwurf = blatt.Entwurf with
            {
                Inhalt = blatt.Entwurf.Inhalt! with { Puffer = Editierpuffer.Am("anders") },
            },
        };
        var neu = blatt with { Entwurf = blatt.Entwurf with { Ziel = Titelziel.NeuerBaustein } };

        Assert.False(Kommt(Male(blatt), Kopf, Warnfarbe));
        Assert.True(Kommt(Male(geaendert), Kopf, Warnfarbe));
        Assert.True(Kommt(Male(neu), Kopf, Warnfarbe));
    }

    [Fact]
    public void Markierung_und_Cursor_stehen_nur_im_Feld_in_dem_geschrieben_wird()
    {
        var blatt = Blatt("WWWW");
        var markiert = blatt with
        {
            Entwurf = blatt.Entwurf with
            {
                Titel = Editierpuffer.Markiert("Titel"),
                Inhalt = blatt.Entwurf.Inhalt! with
                {
                    Puffer = Editierpuffer.Am("WWWW").Wende(new(Pufferbefehl.Alles)),
                },
            },
        };

        var imText = Male(markiert);
        var imTitel = Male(markiert with { Entwurf = markiert.Entwurf with { ImTitel = true } });

        Assert.True(Kommt(imText, Mass.Editorfeld, Farben.Markierung));
        Assert.False(Kommt(imText, Mass.Titelfeld, Farben.Markierung));
        Assert.True(Kommt(imTitel, Mass.Titelfeld, Farben.Markierung));
        Assert.False(Kommt(imTitel, Mass.Editorfeld, Farben.Markierung));
    }

    [Fact]
    public void Ein_langer_Text_bleibt_in_seinem_Feld_und_wird_mit_Balken_gerollt()
    {
        var kurz = Male(Blatt("x"));
        var lang = Male(Blatt(string.Join('\n', Enumerable.Repeat(new string('W', 300), 40))));
        var feld = Mass.Editorfeld;
        var balken = new Rechteck(feld.X + feld.Breite - 5, feld.Y, 4, feld.Hoehe);
        var darunter = new Rechteck(0, feld.Y + feld.Hoehe, Mass.Breite, Mass.Hoehe - feld.Y - feld.Hoehe);
        var daneben = new Rechteck(0, feld.Y, feld.X, feld.Hoehe);

        Assert.False(Kommt(kurz, balken, Farben.Linie));
        Assert.True(Kommt(lang, balken, Farben.Linie));
        Assert.Equal(Anzahl(kurz, darunter, Farben.Schrift), Anzahl(lang, darunter, Farben.Schrift));
        Assert.False(Kommt(lang, daneben, Farben.Schrift));
    }

    [Fact]
    public void Gezeigt_wird_die_Zeile_mit_dem_Cursor_wer_rollt_sieht_etwas_anderes()
    {
        var blatt = Blatt(string.Join('\n', Enumerable.Range(1, 60).Select(i => $"Zeile {i}")));

        var amEnde = Male(blatt);
        var gerollt = Male(blatt with { FolgtCursor = false, ErsteZeile = 0 });
        var zurueck = Male(blatt with { FolgtCursor = true, ErsteZeile = 0 });

        Assert.NotEqual(amEnde.Pixel, gerollt.Pixel);
        Assert.Equal(amEnde.Pixel, zurueck.Pixel);
    }

    [Theory]
    [InlineData(Herkunft.Datei)]
    [InlineData(Herkunft.Ablauf)]
    [InlineData(Herkunft.Vorlage)]
    [InlineData(Herkunft.Text)]
    public void Der_Kopf_nennt_die_Art_und_ein_fester_Titel_steht_gedaempft(Herkunft art)
    {
        var bild = Male(Blatt(art: art));
        var datei = Male(Blatt());
        var fest = art is Herkunft.Vorlage or Herkunft.Text;

        Assert.Equal(art == Herkunft.Datei, Ausschnitt(bild, Kopf).SequenceEqual(Ausschnitt(datei, Kopf)));
        Assert.Equal(!fest, Ausschnitt(bild, Mass.Titelfeld).SequenceEqual(Ausschnitt(datei, Mass.Titelfeld)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Auch_bei_4_mal_2_und_jeder_Skalierung_wird_gezeichnet(int skalierung)
    {
        _zeichner.Mass = new Feldmass(44, new Rastermass(4, 2)) { Knoepfe = true };

        foreach (var frage in Enum.GetValues<Editorfrage>())
        {
            var bild = _zeichner.ZeichneBlatt(Blatt("zwei\nZeilen", frage), skalierung);

            Assert.Equal(bild.Breite * skalierung * bild.Hoehe * skalierung * 4, bild.Pixel.Length);
        }
    }
}
