using EmojiFeld.Anwendung;
using EmojiFeld.Dienst;
using EmojiFeld.Kern;
using EmojiFeld.Kern.Bausteine;
using EmojiFeld.Zeichnen;
using SkiaSharp;

namespace EmojiFeld.Tests;

/// <summary>Vorschau, Zahnrad und Tastenbild: was sie zeigen und wo man sie trifft.</summary>
public sealed class BausteinBlattTests : IDisposable
{
    private static readonly SKColor Warnfarbe = new(0xF5, 0xB9, 0x1E);
    private static readonly Farbschema Farben = Farbschema.Dunkel;
    private static readonly Optionen Vorgabe = Zeichenvorgaben.Neu();
    private static readonly Feldmass Mass = Vorgabe.Mass();

    private readonly Feldzeichner _zeichner = Feldzeichner.Aus(Mass, Vorgabe.EmojiSchriftPfad).Wert!;

    public void Dispose() => _zeichner.Dispose();

    // ---- Vorschau ----

    private static Vorschau Zeigt(string text, Einfuegeart art, Ziel ziel, params string[] zeilen) =>
        new(new Baustein("datei:a", "Auftrag", "", Herkunft.Datei), text, art, ziel, zeilen, 10);

    public static TheoryData<Einfuegeart, Zieltyp, string, bool> Warnfaelle() => new()
    {
        { Einfuegeart.Automatisch, Zieltyp.Unbekannt, "a\nb", true },
        { Einfuegeart.Automatisch, Zieltyp.Anderes, "a\nb", true },
        { Einfuegeart.Direkt, Zieltyp.Terminal, "a\nb", true },
        { Einfuegeart.Automatisch, Zieltyp.Terminal, "a\nb", false },
        { Einfuegeart.WieEingefuegt, Zieltyp.Unbekannt, "a\nb", false },
        { Einfuegeart.EineZeile, Zieltyp.Unbekannt, "a\nb", false },
        { Einfuegeart.Direkt, Zieltyp.Unbekannt, "ab", false },
    };

    [Theory]
    [MemberData(nameof(Warnfaelle))]
    public void Vor_der_Shell_warnt_die_Vorschau_sichtbar(Einfuegeart art, Zieltyp ziel, string text, bool warnt)
    {
        var bild = _zeichner.ZeichneBlatt(Zeigt(text, art, new Ziel(ziel, "x"), "a", "b"), 1);

        Assert.Equal(warnt, Kommt(bild, Mass.Warnzeile, Warnfarbe));
    }

    [Theory]
    [InlineData('W')]
    [InlineData('漢')]
    [InlineData('\t')]
    public void Der_gezeigte_Text_malt_nie_ueber_Knoepfe_Art_oder_Warnung(char zeichen)
    {
        var lang = Enumerable.Repeat(new string(zeichen, 400), 60).ToArray();
        var leer = _zeichner.ZeichneBlatt(Zeigt("a\nb", Einfuegeart.Direkt, Ziel.Unbekannt, ""), 1);

        var voll = _zeichner.ZeichneBlatt(Zeigt("a\nb", Einfuegeart.Direkt, Ziel.Unbekannt, lang), 1);

        Assert.Equal(Ohne(leer, Mass.Textfeld), Ohne(voll, Mass.Textfeld));
    }

    [Fact]
    public void Umbrochene_Zeilen_verlieren_nichts_und_passen_in_die_Breite()
    {
        var spalten = _zeichner.Umbreche(new string('x', 1000))[0].Length;
        var text = string.Join(' ', Enumerable.Range(0, 200).Select(i => new string('a', (i % 17) + 1)));

        var zeilen = _zeichner.Umbreche(text + "\n\nende");

        Assert.InRange(spalten, 20, 80);
        Assert.All(zeilen, z => Assert.InRange(z.Length, 0, spalten));
        Assert.Equal(text + "ende", string.Concat(zeilen));
    }

    [Fact]
    public void Tabulatoren_fuellen_bis_zur_naechsten_Vierergrenze_und_Leerzeilen_bleiben()
    {
        var zeilen = _zeichner.Umbreche("\ta\n12\tb\n\n");

        Assert.Equal(["    a", "12  b", "", ""], zeilen);
    }

    // ---- Zahnrad ----

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(6)]
    public void Im_Zahnrad_ist_genau_der_gewaehlte_Punkt_hinterlegt(int gewaehlt)
    {
        var menue = Menue.Fuer(new Baustein("datei:a", "A", "", Herkunft.Datei), belegt: false, favorit: false) with
        {
            Index = gewaehlt,
        };

        var bild = _zeichner.ZeichneBlatt(menue, 1);

        Assert.Equal(
            menue.Punkte.Select((_, i) => i == gewaehlt),
            Mass.Menueplaetze(menue).Select(p => Ist(bild, p.Feld.X + 2, p.Feld.Y + (p.Feld.Hoehe / 2), Farben.Markierung)));
    }

    // ---- Tastenbild ----

    private static Tastenbild Bild(Tastenbildmodus modus)
    {
        var bestand = new Bausteinbestand(
            new Dictionary<string, Baustein> { ["datei:a"] = new("datei:a", "Anrede", "", Herkunft.Datei) },
            new Belegungstafel([KeyValuePair.Create(new Kuerzel("g", false), "datei:a")]));
        var namen = new Dictionary<int, string> { [34] = "g", [35] = "h" };
        return Tastenbild.Baue(bestand, Kuerzelmodus.Alle, code => namen.GetValueOrDefault(code, ""), modus);
    }

    [Fact]
    public void Nur_belegte_Kappen_sind_hervorgehoben()
    {
        var tastenbild = Bild(Tastenbildmodus.Zeigen);

        var bild = _zeichner.ZeichneBlatt(tastenbild, 1);

        var hervor = Mass.Tastenplaetze(tastenbild).Where(p => p.Art == Zielart.Kappe)
            .Where(p => Ist(bild, p.Feld.X + 4, p.Feld.Y + 3, Farben.Markierung))
            .Select(p => p.Index);
        Assert.Equal([34], hervor);
    }

    [Fact]
    public void Ja_und_Nein_stehen_nur_bei_einer_Rueckfrage()
    {
        var ohne = Bild(Tastenbildmodus.Belegen);
        var mit = ohne with { Frage = new Rueckfrage(new Kuerzel("c", false), "Trotzdem belegen?") };

        var (bildOhne, bildMit) = (_zeichner.ZeichneBlatt(ohne, 1), _zeichner.ZeichneBlatt(mit, 1));

        Assert.False(Kommt(bildOhne, Mass.Knopfzeile, Farben.Markierung));
        Assert.True(Kommt(bildMit, Mass.Knopfzeile, Farben.Markierung));
    }

    // ---- Treffer und Grenzmaße ----

    // Jede Fläche liegt im Bild, und ihre Mitte trifft sie selbst: nichts verdeckt einen Knopf.
    [Theory]
    [InlineData(10, 6, 44)]
    [InlineData(4, 2, 44)]
    [InlineData(4, 4, 24)]
    [InlineData(30, 20, 128)]
    public void Jede_Flaeche_eines_Blatts_ist_erreichbar_und_liegt_im_Bild(int spalten, int zeilen, int zelle)
    {
        var mass = new Feldmass(zelle, new Rastermass(spalten, zeilen)) { Knoepfe = true };
        var menue = Menue.Fuer(new Baustein("datei:a", "A", "", Herkunft.Datei), belegt: true, favorit: true);
        var frage = Bild(Tastenbildmodus.Belegen) with { Frage = new Rueckfrage(new Kuerzel("c", false), "?") };
        Blatt[] blaetter = [Zeigt("a\nb", Einfuegeart.Direkt, Ziel.Unbekannt, "a"), menue, Bild(Tastenbildmodus.Zeigen), frage];

        Assert.All(blaetter, blatt => Assert.All(mass.Blattplaetze(blatt), platz =>
        {
            var feld = platz.Feld;
            Assert.True(feld is { Breite: > 0, Hoehe: > 0, X: >= 0, Y: >= 0 }, $"{platz.Art}: {feld}");
            Assert.True(feld.X + feld.Breite <= mass.Breite && feld.Y + feld.Hoehe <= mass.Hoehe, $"{platz.Art}: {feld}");
            Assert.Equal(platz, mass.Blatttreffer(feld.X + (feld.Breite / 2.0), feld.Y + (feld.Hoehe / 2.0), blatt));
        }));
    }

    // Alles, was ein Blatt je zu sehen bekommen kann, wird in beiden Skalierungen ohne Fehler gezeichnet.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Auch_ungewoehnliche_Inhalte_ergeben_ein_Bild_in_voller_Groesse(int skalierung)
    {
        var baustein = new Baustein("datei:a", "漢字 👨‍👩‍👧 " + new string('n', 200), "", Herkunft.Verweis);
        Blatt[] blaetter =
        [
            Zeigt("a", Einfuegeart.Automatisch, new Ziel(Zieltyp.Terminal), "😀\u200d", "\u0301", "") with { ErsteZeile = 99 },
            Menue.Fuer(baustein, belegt: true, favorit: false) with { Index = 99 },
            Menue.Fuer(new Emoji("😀", "Gesicht"), belegt: false, favorit: false),
            Menue.Fuer(new Emoji("€", "Euro") { Schrift = true }, belegt: false, favorit: false),
            Bild(Tastenbildmodus.Loesen),
            Bild(Tastenbildmodus.Belegen) with { Eintrag = baustein, Hinweis = new string('h', 300) },
            Bild(Tastenbildmodus.Zeigen) with { Legende = string.Join(" · ", Enumerable.Repeat("G Gruß", 80)) },
        ];

        Assert.All(blaetter, blatt => Assert.Equal(
            Mass.Breite * Mass.Hoehe * 4 * skalierung * skalierung,
            _zeichner.ZeichneBlatt(blatt, skalierung).Pixel.Length));
    }

    // ---- Die Zeile eines Bausteins in der Liste ----

    private static readonly Baustein Zeile = new("datei:a", "Anrede", "G", Herkunft.Datei) { Zeilen = 1 };

    private static Auswahl Liste(Baustein baustein) => Auswahl.Oeffne(
        [new Ansicht(Ansichtsart.Bausteine, [new Abschnitt("G", "📁", [baustein], 1)])], Mass.Raster);

    private static Rechteck Flaeche(Auswahl liste, Zielart art) =>
        Mass.Ordne(liste).First(p => p.Art == art && p.Index == 0).Feld;

    public static TheoryData<string, Baustein, bool> Merkmale() => new()
    {
        { "Taste", Zeile with { Taste = new Kuerzel("g", true) }, false },
        { "fehlt", Zeile with { Grund = "Datei fehlt" }, false },
        { "Verweis", Zeile with { Herkunft = Herkunft.Verweis }, false },
        { "Umfang", Zeile with { Zeilen = 42 }, false },
        { "Favorit", Zeile, true }, // auch der Stern unten wechselt
    };

    [Theory]
    [MemberData(nameof(Merkmale))]
    public void Jedes_Merkmal_eines_Bausteins_ist_in_seiner_Zeile_zu_sehen(string merkmal, Baustein baustein, bool favorit)
    {
        var (ohne, mit) = (Liste(Zeile), Liste(baustein));
        var verlauf = favorit ? Verlauf.Leer.Hefte(Zeile.Schluessel) : Verlauf.Leer;
        var zeile = Flaeche(ohne, Zielart.Eintrag);

        var (vorher, nachher) = (_zeichner.Zeichne(ohne, Verlauf.Leer, 1), _zeichner.Zeichne(mit, verlauf, 1));

        Assert.False(Ausschnitt(vorher, zeile).SequenceEqual(Ausschnitt(nachher, zeile)), merkmal);
    }

    [Fact]
    public void Ein_langer_Name_ueberschreibt_weder_Taste_noch_Zahnrad()
    {
        var mitTaste = Zeile with { Taste = new Kuerzel("g", false) };
        var (kurz, lang) = (Liste(mitTaste), Liste(mitTaste with { Name = new string('W', 120) }));
        var zeile = Flaeche(kurz, Zielart.Eintrag);
        var rechts = zeile with { X = zeile.X + (zeile.Breite * 2 / 3), Breite = zeile.Breite - (zeile.Breite * 2 / 3) };

        var (vorher, nachher) = (_zeichner.Zeichne(kurz, Verlauf.Leer, 1), _zeichner.Zeichne(lang, Verlauf.Leer, 1));

        Assert.Equal(Ausschnitt(vorher, rechts), Ausschnitt(nachher, rechts));
        Assert.Equal(
            Ausschnitt(vorher, Flaeche(kurz, Zielart.Zahnrad)), Ausschnitt(nachher, Flaeche(lang, Zielart.Zahnrad)));
    }

    private static byte[] Ausschnitt(Feldbild bild, Rechteck feld) => Enumerable.Range(feld.Y, feld.Hoehe)
        .SelectMany(y => bild.Pixel.Skip(((y * bild.Breite) + feld.X) * 4).Take(feld.Breite * 4))
        .ToArray();

    private static bool Ist(Feldbild bild, int x, int y, SKColor farbe)
    {
        var ab = ((y * bild.Breite) + x) * 4;
        return bild.Pixel[ab] == farbe.Blue && bild.Pixel[ab + 1] == farbe.Green && bild.Pixel[ab + 2] == farbe.Red;
    }

    // Kommt die Farbe im Ausschnitt vor, auch als deutlicher Anteil einer geglätteten Kante?
    private static bool Kommt(Feldbild bild, Rechteck feld, SKColor farbe) =>
        Enumerable.Range(feld.Y, feld.Hoehe).Any(y => Enumerable.Range(feld.X, feld.Breite).Any(x => Ist(bild, x, y, farbe)));

    // Das Bild mit geschwärztem Ausschnitt.
    private static byte[] Ohne(Feldbild bild, Rechteck feld)
    {
        var pixel = bild.Pixel.ToArray();

        foreach (var y in Enumerable.Range(feld.Y, feld.Hoehe))
        {
            Array.Clear(pixel, ((y * bild.Breite) + feld.X) * 4, feld.Breite * 4);
        }

        return pixel;
    }
}
