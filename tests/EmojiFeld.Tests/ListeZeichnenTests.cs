using EmojiFeld.Anwendung;
using EmojiFeld.Dienst;
using EmojiFeld.Kern;
using EmojiFeld.Kern.Ablaeufe;
using EmojiFeld.Kern.Bausteine;
using EmojiFeld.Zeichnen;
using SkiaSharp;

namespace EmojiFeld.Tests;

/// <summary>Die Liste gezeichnet: bei jeder Größe erreichbar und lesbar, mindestens drei Zeilen zu sehen.</summary>
public sealed class ListeZeichnenTests
{
    private static readonly Optionen Vorgabe = Zeichenvorgaben.Neu();
    private static readonly SKColor Warnfarbe = new(0xF5, 0xB9, 0x1E);
    private static readonly Farbschema Farben = Farbschema.Dunkel;

    // Alle Arten, eine gesperrte und eine falsche Zeile.
    private const string Lauf = "# Notiz\nwiederhole 2\nstopp esc\ntakt 40\ntext \"Viele Grüße\"\ntaste enter\n"
        + "pause 500\nklick 1\npause x";

    public static TheoryData<int, int, int> Groessen() => new()
    {
        { 4, 2, 100 }, { 4, 2, 70 }, { 4, 2, 200 }, { 6, 3, 100 }, { 7, 4, 100 }, { 8, 4, 150 }, { 10, 6, 100 },
        { 16, 8, 100 }, { 30, 20, 200 },
    };

    private static Feldmass Mass(int spalten, int zeilen, int zoom = 100) =>
        Vorgabe.Mass() with { Raster = new(spalten, zeilen), Zoom = zoom };

    private static Feldzeichner Zeichner(Feldmass mass) => Feldzeichner.Aus(mass, Vorgabe.EmojiSchriftPfad).Wert!;

    private static Editorblatt Blatt(
        string text = Lauf, int zeile = 4, bool imWert = false, Editorfrage frage = Editorfrage.Keine,
        Ablaufansicht ansicht = Ablaufansicht.Liste)
    {
        var zeilen = Ablaufliste.Lies(text);
        var puffer = Editierpuffer.Am(text).Setze(zeilen.Count > zeile ? zeilen[zeile].Ende : text.Length);

        if (imWert)
        {
            puffer = puffer.Setze(zeilen[zeile].WertEnde);
        }

        var entwurf = new Entwurf(Titelziel.Bearbeiten, "x", "Titel")
        {
            Inhalt = new(Herkunft.Ablauf, "") { Puffer = puffer, Stand = "s" },
            Ansicht = ansicht,
            ImWert = imWert,
        };
        return new Editorblatt(entwurf) { Frage = frage, Sammlung = "Eigene" };
    }

    private static bool Ueberdeckt(Rechteck a, Rechteck b) =>
        a.X < b.X + b.Breite && b.X < a.X + a.Breite && a.Y < b.Y + b.Hoehe && b.Y < a.Y + a.Hoehe;

    private static bool Darin(Rechteck innen, Rechteck aussen) => innen.X >= aussen.X && innen.Y >= aussen.Y
        && innen.X + innen.Breite <= aussen.X + aussen.Breite && innen.Y + innen.Hoehe <= aussen.Y + aussen.Hoehe;

    [Theory]
    [MemberData(nameof(Groessen))]
    public void Bei_jeder_Groesse_sind_alle_Teile_erreichbar_und_drei_Zeilen_zu_sehen(int spalten, int zeilen, int zoom)
    {
        var mass = Mass(spalten, zeilen, zoom);
        var feld = new Rechteck(0, 0, mass.Breite, mass.Hoehe);
        var liste = mass.Textflaeche(ablauf: true);
        var blatt = Blatt();
        var bild = blatt.Entwurf.Liste();

        Assert.True(mass.Listenzeilen >= 3, $"nur {mass.Listenzeilen} Zeilen");
        var reihen = mass.Listenreihen(blatt, bild).ToList();
        Assert.Equal(Math.Min(bild.Eintraege, mass.Listenzeilen), reihen.Count);
        Assert.All(reihen, r => Assert.True(Darin(r.Feld, liste), $"Zeile {r.Index}: {r.Feld} nicht in {liste}"));
        Assert.Contains(bild.Gewaehlt, reihen.Select(r => r.Index));

        var plaetze = mass.Blattplaetze(blatt).ToList();
        Assert.All(plaetze, p => Assert.True(
            p.Feld is { Breite: > 0, Hoehe: > 0 } && Darin(p.Feld, feld), $"{p.Art}: {p.Feld}"));
        // Die Teile einer Zeile liegen auf ihr; untereinander und mit allem anderen überdeckt sich nichts.
        var ohneZeilen = plaetze.Where(p => p.Art != Zielart.Listenzeile).ToList();
        Assert.All(ohneZeilen, a => Assert.All(ohneZeilen.Where(b => b != a),
            b => Assert.False(Ueberdeckt(a.Feld, b.Feld), $"{a.Art} überdeckt {b.Art}")));
        foreach (var art in new[]
                 {
                     Zielart.Zeilenart, Zielart.ZeileHoch, Zielart.ZeileRunter, Zielart.ZeileLoeschen, Zielart.Ansichtswahl,
                     Zielart.Wertfeld, Zielart.Listenzeile, Zielart.Pruefung,
                 })
        {
            Assert.Contains(plaetze, p => p.Art == art);
        }

        // Ein Wert braucht Platz für ein paar Zeichen.
        Assert.All(Ablaufliste.Lies(Lauf), z => Assert.True(
            mass.Wertfeld(z.Art, bild.Schritte).Breite >= 35, $"{z.Art}: {mass.Wertfeld(z.Art, bild.Schritte).Breite}"));
    }

    [Theory]
    [MemberData(nameof(Groessen))]
    public void Keine_Beschriftung_wird_abgeschnitten(int spalten, int zeilen, int zoom)
    {
        var mass = Mass(spalten, zeilen, zoom);
        using var satz = new Textsatz();
        var klein = Vorgabe.Schriftgroesse * 0.88f;

        foreach (var alsListe in new[] { true, false })
        {
            Assert.Contains(Editorzeichner.Ansichtsnamen(alsListe),
                w => satz.Breite(w, Vorgabe.Schriftgroesse) <= mass.Ansichtsfeld.Breite - 4);
        }

        var reihe = mass.Listenreihen(Blatt(), Blatt().Entwurf.Liste()).First().Feld;

        // Die kürzeste Fassung der Standzeile passt neben Ansicht und Häkchen, bei jeder Zeile und auf „＋ Schritt“.
        var standbreite = mass.Ansichtsfeld.X - mass.Standzeile.X - 8;
        var viele = Blatt(text: string.Join('\n', Enumerable.Repeat("pause 1", 500)), zeile: 499).Entwurf.Liste();
        var bilder = Enumerable.Range(0, Ablaufliste.Lies(Lauf).Count)
            .Select(i => Blatt(zeile: i).Entwurf.Liste())
            .Append(viele)
            .Append(viele with { Gewaehlt = viele.Zeilen.Count });
        Assert.All(bilder, b => Assert.True(
            satz.Breite(Ablauflistenzeichner.Standnamen(b, "Abläufe")[^1], klein) <= standbreite,
            Ablauflistenzeichner.Standnamen(b, "Abläufe")[^1]));

        foreach (var art in Enum.GetValues<Zeilenart>())
        {
            var platz = mass.Teile(reihe, art, 1).Art.Breite + 2;
            Assert.Contains(Ablauflistenzeichner.Artnamen(art), n => satz.Breite($"‹ {n} ›", klein) <= platz);
        }

        Assert.True(satz.Breite("ms", klein) <= mass.Teile(reihe, Zeilenart.Pause, 1).Einheit.Breite);

        // Auch die dreistellige Nummer hat in ihrer Spalte Platz.
        foreach (var schritte in new[] { 9, 10, 99, 100, 500 })
        {
            var nummer = mass.Teile(reihe, Zeilenart.Text, schritte).Nummer;
            Assert.True(satz.Breite(schritte.ToString(System.Globalization.CultureInfo.InvariantCulture), klein)
                <= nummer.Breite, $"{schritte}: {nummer.Breite}");
        }
    }

    // Auch mit großer Schrift liegt nichts außerhalb der Zeile, und gezeichnet wird ohne Fehler.
    [Theory]
    [InlineData(8, 4, 2)]
    [InlineData(16, 4, 2)]
    [InlineData(32, 4, 2)]
    [InlineData(32, 10, 6)]
    public void Bei_jeder_Schriftgroesse_bleiben_die_Teile_in_ihrer_Zeile(int schriftgroesse, int spalten, int zeilen)
    {
        var optionen = Zeichenvorgaben.Neu();
        optionen.Schriftgroesse = schriftgroesse;
        var mass = optionen.Mass() with { Raster = new(spalten, zeilen) };
        using var zeichner = Feldzeichner.Aus(
            mass, optionen.EmojiSchriftPfad, optionen.Aussehen(Farbschema.Dunkel, _ => { })).Wert!;
        var reihe = new Rechteck(0, 0, mass.Textflaeche(ablauf: true).Breite - 6, mass.Listenzeilenhoehe);

        foreach (var art in Enum.GetValues<Zeilenart>())
        {
            var teile = mass.Teile(reihe, art, 500);
            Assert.All(
                new[] { teile.Nummer, teile.Art, teile.Hoch, teile.Runter, teile.Loeschen },
                t => Assert.True(Darin(t, reihe) && t.Breite > 0, $"{art}: {t} nicht in {reihe}"));
            Assert.True(teile.Wert.Breite >= 0);
        }

        foreach (var imWert in new[] { false, true })
        {
            var bild = zeichner.ZeichneBlatt(Blatt(imWert: imWert), 1);
            Assert.Equal(bild.Breite * bild.Hoehe * 4, bild.Pixel.Length);
        }
    }

    [Theory]
    [InlineData(4, 2, 200)]
    [InlineData(10, 6, 100)]
    public void Alle_Zustaende_werden_gezeichnet(int spalten, int zeilen, int zoom)
    {
        var mass = Mass(spalten, zeilen, zoom);
        using var zeichner = Zeichner(mass);
        var bilder = new List<Feldbild>();

        foreach (var (zeile, imWert) in new[] { (4, false), (4, true), (7, false), (9, false), (1, true) })
        {
            var bild = zeichner.ZeichneBlatt(Blatt(zeile: zeile, imWert: imWert), 2);
            Assert.Equal(bild.Breite * bild.Hoehe * 16, bild.Pixel.Length);
            bilder.Add(bild);
        }

        foreach (var frage in Enum.GetValues<Editorfrage>())
        {
            zeichner.ZeichneBlatt(Blatt(frage: frage), 1);
        }

        zeichner.ZeichneBlatt(Blatt(text: string.Empty, zeile: 0), 1);
        // Jeder Zustand sieht anders aus: Zeile, Wert, gesperrt, „＋“ und eine andere Zeile im Wert.
        Assert.Equal(5, bilder.Select(b => Convert.ToHexString(b.Pixel)).Distinct().Count());
    }

    [Theory]
    [InlineData(4, 2)]
    [InlineData(10, 6)]
    public void Die_gewaehlte_Zeile_ist_gefuellt_und_falsche_Zeilen_stehen_in_Warnfarbe(int spalten, int zeilen)
    {
        var mass = Mass(spalten, zeilen);
        using var zeichner = Zeichner(mass);
        // Gezählt werden Punkte in genau der Farbe: dünne Striche haben je nach Schrift keinen, Vollblöcke immer.
        var blatt = Blatt(text: "pause 1\npause \u2588\u2588\u2588", zeile: 0);
        var reihen = mass.Listenreihen(blatt, blatt.Entwurf.Liste()).ToList();

        var bild = zeichner.ZeichneBlatt(blatt, 1);

        Assert.True(Zaehle(bild, reihen[0].Feld, Farben.Markierung) > 100);
        Assert.Equal(0, Zaehle(bild, reihen[1].Feld, Farben.Markierung));
        Assert.Equal(0, Zaehle(bild, reihen[0].Feld, Warnfarbe));
        Assert.True(Zaehle(bild, reihen[1].Feld, Warnfarbe) > 0);
        Assert.True(Zaehle(bild, mass.Pruefzeile, Warnfarbe) > 0);

        var gut = zeichner.ZeichneBlatt(Blatt(text: "pause 1\npause 2", zeile: 0), 1);
        Assert.Equal(0, Zaehle(gut, mass.Pruefzeile, Warnfarbe));
    }

    // Ein Wert so lang wie erlaubt: gezeichnet und angeklickt ohne quadratisches Messen.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Ein_Wert_von_60_000_Zeichen_wird_in_Bruchteilen_einer_Sekunde_gezeichnet(bool imWert)
    {
        var mass = Mass(10, 6);
        using var zeichner = Zeichner(mass);
        var text = "text \"" + string.Concat(Enumerable.Repeat("wort 𝕏é ", 6000)) + "\"";
        var blatt = Blatt(text: text, zeile: 0, imWert: imWert);
        var wert = Ablaufliste.Lies(text)[0].Wert(text);
        var uhr = System.Diagnostics.Stopwatch.StartNew();

        zeichner.ZeichneBlatt(blatt, 1);
        var stelle = zeichner.Wertstelle(wert, zeichner.Wertbreite(wert, wert.Length) - 30);

        Assert.True(uhr.Elapsed < TimeSpan.FromSeconds(1.5), $"{uhr.Elapsed}");
        Assert.InRange(stelle, wert.Length - 10, wert.Length);
    }

    // In Stücken gemessen steht jede Stelle, wo sie am Stück stünde, auch hinter Grenzen der Stücke und fremder Schrift.
    [Fact]
    public void Lange_Werte_messen_wie_am_Stueck()
    {
        using var zeichner = Zeichner(Mass(10, 6));
        using var satz = new Textsatz(Schriftbild.Festschrift(), eingehegt: true);
        var wert = string.Concat(Enumerable.Repeat("abc ä€ 𝕏 漢 é ", 30));
        var grenzen = System.Globalization.StringInfo.ParseCombiningCharacters(wert).Append(wert.Length);

        Assert.All(grenzen, stelle => Assert.Equal(
            satz.Breite(wert[..stelle], Vorgabe.Schriftgroesse * 0.88f), zeichner.Wertbreite(wert, stelle), 0.5));
    }

    [Fact]
    public void Viele_tausend_Zeilen_werden_rasch_gezeichnet()
    {
        using var zeichner = Zeichner(Mass(10, 6));
        var text = string.Join('\n', Enumerable.Repeat("pause 1", 8000));
        var blatt = Blatt(text: text, zeile: 7999);
        var uhr = System.Diagnostics.Stopwatch.StartNew();

        zeichner.ZeichneBlatt(blatt, 1);

        Assert.True(uhr.Elapsed < TimeSpan.FromSeconds(1.5), $"{uhr.Elapsed}");
    }

    [Theory]
    [InlineData("abc", 0, 0)]
    [InlineData("abc", 1000, 3)]
    [InlineData("", 10, 0)]
    [InlineData("a\u0301b", 1000, 3)] // nie mitten in einem Zeichen
    public void Ein_Klick_im_Wert_trifft_die_naechste_Zeichengrenze(string wert, double x, int stelle)
    {
        using var zeichner = Zeichner(Mass(10, 6));

        Assert.Equal(stelle, zeichner.Wertstelle(wert, x));
    }

    [Theory]
    [InlineData(0, 0, 100, 50, 0)] // passt: nicht geschoben
    [InlineData(0, 80, 100, 50, 30)] // der Cursor rechts hinaus
    [InlineData(40, 30, 100, 50, 30)] // links hinaus
    [InlineData(20, 45, 100, 50, 20)] // bleibt, wie er war
    [InlineData(60, 70, 70, 50, 20)] // kürzer geworden: rechts steht nichts leer
    public void Der_Wert_ist_nur_so_weit_geschoben_wie_noetig(
        double bisher, double cursor, double gesamt, int breite, double dann)
    {
        Assert.Equal(dann, Feldmass.Wertversatz(bisher, cursor, gesamt, breite));
    }

    // Schmal hat ein Hinweis zwei kurze Zeilen; die Taste, die weiterführt, darf dabei nicht abfallen.
    [Theory]
    [InlineData(Editorhinweise.Gesperrt, "Strg+L")]
    [InlineData(Editorhinweise.ErstOeffnen, "Enter")]
    [InlineData(Editorhinweise.ErstAnlegen, "Enter")]
    [InlineData(Editorhinweise.ErstInDenWert, "Enter")]
    [InlineData(Editorhinweise.RueckLoescht, "Entf")]
    [InlineData(Editorhinweise.Geloescht, "Strg+Z")]
    [InlineData(Editorhinweise.MehrAlsEineZeile, "Zeile")]
    [InlineData(Editorhinweise.MitTabulator, "Tabulator")]
    [InlineData(Editorhinweise.Unlesbar, "Zeichen")]
    [InlineData(Editorhinweise.ZuLang, "64 KiB")]
    public void Jeder_Hinweis_hat_eine_Fassung_die_auch_schmal_ganz_dasteht(string hinweis, string bleibt)
    {
        var mass = Mass(4, 2);
        using var schrift = new Schriftbild(Vorgabe.Aussehen(Farbschema.Dunkel, _ => { }));
        var breite = mass.Ansichtsfeld.X - mass.Standzeile.X - 8;

        var passt = Editorhinweise.Fassungen(hinweis).FirstOrDefault(f => schrift.Zeilenzahl(f, breite) <= 2);

        Assert.NotNull(passt);
        Assert.Contains(bleibt, passt, StringComparison.Ordinal);
    }

    [Fact]
    public void Schmal_steht_die_kurze_Fassung_eines_Hinweises_da_breit_die_lange()
    {
        var (lang, kurz) = (Editorhinweise.Gesperrt, "Nur als Text: Strg+L");

        byte[] Bild(Feldmass mass, string hinweis)
        {
            using var zeichner = Zeichner(mass);
            return [.. zeichner.ZeichneBlatt(Blatt() with { Hinweis = hinweis }, 1).Pixel];
        }

        Assert.Equal(Bild(Mass(4, 2), kurz), Bild(Mass(4, 2), lang));
        Assert.NotEqual(Bild(Mass(10, 6), kurz), Bild(Mass(10, 6), lang));
    }

    [Fact]
    public void Im_Wert_verspricht_der_Knopf_Verwerfen_kein_Esc()
    {
        var mass = Mass(10, 6);
        using var zeichner = Zeichner(mass);
        var knopf = mass.Editorplaetze(Blatt()).Single(p => p.Art == Zielart.Zurueck).Feld;
        Assert.All(
            Editorzeichner.Beschriftungen(Zielart.Zurueck, Editorfrage.Keine, neu: false, imWert: true)!,
            w => Assert.DoesNotContain("Esc", w, StringComparison.Ordinal));

        byte[] Ausschnitt(bool imWert)
        {
            var bild = zeichner.ZeichneBlatt(Blatt(imWert: imWert), 1);
            return [.. Enumerable.Range(knopf.Y, knopf.Hoehe).SelectMany(
                y => bild.Pixel.Skip(((y * bild.Breite) + knopf.X) * 4).Take(knopf.Breite * 4))];
        }

        Assert.NotEqual(Ausschnitt(imWert: false), Ausschnitt(imWert: true));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Jede_Fassung_des_Ansichtsknopfs_nennt_wohin_er_fuehrt(bool alsListe)
    {
        Assert.All(Editorzeichner.Ansichtsnamen(alsListe), name => Assert.Matches("^(als |→)", name));
    }

    private static int Zaehle(Feldbild bild, Rechteck feld, SKColor farbe)
    {
        var treffer = 0;

        for (var y = feld.Y; y < feld.Y + feld.Hoehe; y++)
        {
            for (var x = feld.X; x < feld.X + feld.Breite; x++)
            {
                var ab = ((y * bild.Breite) + x) * 4;
                treffer += bild.Pixel[ab] == farbe.Blue && bild.Pixel[ab + 1] == farbe.Green
                    && bild.Pixel[ab + 2] == farbe.Red ? 1 : 0;
            }
        }

        return treffer;
    }
}
