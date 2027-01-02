using EmojiFeld.Anwendung;
using EmojiFeld.Dienst;
using EmojiFeld.Kern;
using EmojiFeld.Kern.Bausteine;
using EmojiFeld.Zeichnen;
using SkiaSharp;

namespace EmojiFeld.Tests;

/// <summary>Das Titelblatt: wo man es trifft und was es zeigt.</summary>
public sealed class TitelblattTests : IDisposable
{
    private static readonly SKColor Warnfarbe = new(0xF5, 0xB9, 0x1E);
    private static readonly Farbschema Farben = Farbschema.Dunkel;
    private static readonly Optionen Vorgabe = Zeichenvorgaben.Neu();
    private static readonly Feldmass Mass = Vorgabe.Mass();

    private readonly Feldzeichner _zeichner = Feldzeichner.Aus(Mass, Vorgabe.EmojiSchriftPfad).Wert!;

    public void Dispose() => _zeichner.Dispose();

    private static Titelblatt Blatt(string titel, Titelziel ziel = Titelziel.NeuerBaustein) =>
        new(new Entwurf(ziel, null, titel));

    private static Titelblatt Mit(Titelblatt blatt, Pufferbefehl befehl) => blatt with
    {
        Entwurf = blatt.Entwurf with { Titel = blatt.Entwurf.Titel.Wende(new(befehl)) },
    };

    private static bool Ist(Feldbild bild, int x, int y, SKColor farbe)
    {
        var ab = ((y * bild.Breite) + x) * 4;
        return bild.Pixel[ab] == farbe.Blue && bild.Pixel[ab + 1] == farbe.Green && bild.Pixel[ab + 2] == farbe.Red;
    }

    private static bool Kommt(Feldbild bild, Rechteck feld, SKColor farbe) =>
        Enumerable.Range(feld.Y, feld.Hoehe).Any(y => Enumerable.Range(feld.X, feld.Breite).Any(x => Ist(bild, x, y, farbe)));

    // Alles außerhalb des Ausschnitts.
    private static byte[] Ohne(Feldbild bild, Rechteck feld)
    {
        var pixel = bild.Pixel.ToArray();

        foreach (var y in Enumerable.Range(feld.Y, feld.Hoehe))
        {
            Array.Clear(pixel, ((y * bild.Breite) + feld.X) * 4, feld.Breite * 4);
        }

        return pixel;
    }

    [Theory]
    [InlineData(10, 6, 44)]
    [InlineData(4, 2, 44)]
    [InlineData(4, 4, 24)]
    [InlineData(30, 20, 128)]
    public void Jede_Flaeche_ist_erreichbar_liegt_im_Bild_und_das_Titelfeld_unter_der_Zieh_Zone(
        int spalten, int zeilen, int zelle)
    {
        var mass = new Feldmass(zelle, new Rastermass(spalten, zeilen)) { Knoepfe = true };
        var blatt = Blatt("x");
        var plaetze = mass.Blattplaetze(blatt).ToList();

        Assert.Equal(
            [Zielart.Schliessen, Zielart.Einfuegen, Zielart.Titelfeld, Zielart.Einsetzen, Zielart.Zurueck],
            plaetze.Select(p => p.Art));
        Assert.All(plaetze, platz =>
        {
            var feld = platz.Feld;
            Assert.True(feld is { Breite: > 0, Hoehe: > 0, X: >= 0, Y: >= 0 }, $"{platz.Art}: {feld}");
            Assert.True(feld.X + feld.Breite <= mass.Breite && feld.Y + feld.Hoehe <= mass.Hoehe, $"{platz.Art}: {feld}");
            Assert.Equal(platz, mass.Blatttreffer(feld.X + (feld.Breite / 2.0), feld.Y + (feld.Hoehe / 2.0), blatt));
        });
        Assert.True(mass.Titelfeld.Y >= mass.Kopfhoehe);
    }

    [Theory]
    [InlineData(Titelziel.NeuerBaustein)]
    [InlineData(Titelziel.NeuerAblauf)]
    [InlineData(Titelziel.Umbenennen)]
    public void Der_markierte_Titel_ist_hinterlegt_und_der_Cursor_steht_am_Ende(Titelziel ziel)
    {
        var markiert = _zeichner.ZeichneBlatt(Blatt("WWWW", ziel), 1);
        var frei = _zeichner.ZeichneBlatt(Mit(Blatt("WWWW", ziel), Pufferbefehl.Ende), 1);
        var feld = Mass.Titelfeld;

        Assert.True(Kommt(markiert, feld, Farben.Markierung));
        Assert.False(Kommt(frei, feld, Farben.Markierung));
        Assert.True(Kommt(frei, feld, Farben.Schrift));
    }

    [Fact]
    public void Ein_Hinweis_erscheint_in_Warnfarbe_und_die_Sammlung_steht_ueber_dem_Feld()
    {
        var ohne = _zeichner.ZeichneBlatt(Blatt("x"), 1);
        var mit = _zeichner.ZeichneBlatt(
            Blatt("x") with { Hinweis = "Den Namen gibt es schon.", Sammlung = "Eigene" }, 1);
        var unten = new Rechteck(0, Mass.Titelfeld.Y + Mass.Titelfeld.Hoehe, Mass.Breite, 60);
        var oben = new Rechteck(0, Mass.Vorschaukopf.Y + Mass.Vorschaukopf.Hoehe, Mass.Breite / 2, 20);

        Assert.False(Kommt(ohne, unten, Warnfarbe));
        Assert.True(Kommt(mit, unten, Warnfarbe));
        Assert.False(Kommt(ohne, oben, Farben.Gedaempft));
        Assert.True(Kommt(mit, oben, Farben.Gedaempft));
    }

    // Ein Umbenennen-Blatt, in dem schon etwas Neues steht.
    private static Titelblatt Umbenennung(string bisher, string? sammlung) => new(
        new Entwurf(Titelziel.Umbenennen, null, bisher) { Titel = Editierpuffer.Markiert("neu") })
    {
        Sammlung = sammlung,
    };

    // Die Zeile unter der Überschrift.
    private static Rechteck Unterzeile =>
        new(0, Mass.Vorschaukopf.Y + Mass.Vorschaukopf.Hoehe, Mass.Breite, Mass.Suchzeile);

    [Theory]
    [InlineData("Eigene")]
    [InlineData(null)]
    public void Beim_Umbenennen_nennt_das_Blatt_den_bisherigen_Namen(string? sammlung)
    {
        var blatt = Umbenennung("Gruß", sammlung);
        var gruss = _zeichner.ZeichneBlatt(blatt, 1);
        var lang = _zeichner.ZeichneBlatt(Umbenennung(new string('W', 300), sammlung), 1);
        var getippt = _zeichner.ZeichneBlatt(Mit(blatt, Pufferbefehl.LoescheZurueck), 1);

        Assert.True(Kommt(gruss, Unterzeile, Farben.Gedaempft));
        Assert.NotEqual(gruss.Pixel, lang.Pixel);
        Assert.Equal(Ohne(gruss, Unterzeile), Ohne(lang, Unterzeile)); // auch lang bleibt er in seiner Zeile
        Assert.Equal(Ohne(gruss, Mass.Titelfeld), Ohne(getippt, Mass.Titelfeld)); // das Getippte steht nur im Feld
    }

    [Fact]
    public void Eine_lange_Sammlung_schiebt_den_bisherigen_Namen_nicht_aus_der_Zeile()
    {
        var sammlung = new string('W', 200);

        var gruss = _zeichner.ZeichneBlatt(Umbenennung("Gruß", sammlung), 1);
        var abschied = _zeichner.ZeichneBlatt(Umbenennung("Abschied", sammlung), 1);

        Assert.NotEqual(gruss.Pixel, abschied.Pixel);
    }

    [Theory]
    [InlineData('W')]
    [InlineData('漢')]
    public void Ein_langer_Titel_bleibt_in_seinem_Feld_und_der_Cursor_sichtbar(char zeichen)
    {
        var leer = _zeichner.ZeichneBlatt(Mit(Blatt(""), Pufferbefehl.Ende), 1);
        var lang = Mit(Blatt(new string(zeichen, 200)), Pufferbefehl.Ende);

        var voll = _zeichner.ZeichneBlatt(lang, 1);

        var feld = Mass.Titelfeld;
        Assert.Equal(Ohne(leer, feld), Ohne(voll, feld));
        var rechts = feld with { X = feld.X + feld.Breite - 8, Breite = 6 };
        Assert.True(Kommt(voll, rechts, Farben.Schrift)); // der Cursor am rechten Rand
    }

    [Fact]
    public void Ein_Klick_meint_die_naechste_Stelle_zwischen_zwei_Zeichen()
    {
        var blatt = Blatt("abc");
        var links = Mass.Titelfeld.X;

        Assert.Equal(0, _zeichner.Schreibstelle(blatt.Entwurf.Titel, links));
        Assert.Equal(3, _zeichner.Schreibstelle(blatt.Entwurf.Titel, links + Mass.Titelfeld.Breite));
        var stellen = Enumerable.Range(links, 60).Select(x => _zeichner.Schreibstelle(blatt.Entwurf.Titel, x)).ToList();
        Assert.Equal([0, 1, 2, 3], stellen.Distinct());
        Assert.Equal(stellen.Order(), stellen);
        Assert.Equal(0, _zeichner.Schreibstelle(Blatt("").Entwurf.Titel, links + 100));
    }

    [Fact]
    public void In_einem_geschobenen_Titel_trifft_der_Klick_was_dort_zu_sehen_ist()
    {
        var text = new string('a', 100) + new string('b', 100);
        var amEnde = Mit(Blatt(text), Pufferbefehl.Ende);

        var links = _zeichner.Schreibstelle(amEnde.Entwurf.Titel, Mass.Titelfeld.X + 6);
        var rechts = _zeichner.Schreibstelle(amEnde.Entwurf.Titel, Mass.Titelfeld.X + Mass.Titelfeld.Breite - 6);

        Assert.InRange(links, 101, 199); // der Anfang ist hinausgeschoben
        Assert.Equal(200, rechts);
    }
}
