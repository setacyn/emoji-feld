using EmojiFeld.Anwendung;
using EmojiFeld.Dienst;
using EmojiFeld.Kern;
using EmojiFeld.Kern.Bausteine;
using EmojiFeld.Zeichnen;
using SkiaSharp;

namespace EmojiFeld.Tests;

/// <summary>Häkchen, „Später“, Hilfe, Prüfzeile und Hinweiszeile gezeichnet: erreichbar, lesbar, drei Zeilen Text.</summary>
public sealed class EntwurfZeichnenTests
{
    private static readonly Optionen Vorgabe = Zeichenvorgaben.Neu();
    private static readonly SKColor Warnfarbe = new(0xF5, 0xB9, 0x1E);
    private static readonly Farbschema Farben = Farbschema.Dunkel;
    private const string Lauf = "text \"a\"\ntaste enter\npause 500\ntext \"b\"\ntaste tab\ntext \"c\"";

    private static Feldmass Mass(int spalten, int zeilen, int zoom = 100) =>
        Vorgabe.Mass() with { Raster = new(spalten, zeilen), Zoom = zoom };

    private static Feldzeichner Zeichner(Feldmass mass) => Feldzeichner.Aus(mass, Vorgabe.EmojiSchriftPfad).Wert!;

    private static Editorblatt Blatt(
        Herkunft art, Editorfrage frage = Editorfrage.Keine, string text = Lauf, bool extern_ = false, bool neu = false)
    {
        var entwurf = new Entwurf(neu ? Titelziel.NeuerAblauf : Titelziel.Bearbeiten, "x", "Titel")
        {
            Inhalt = new(art, "") { Puffer = Editierpuffer.Am(text), Stand = "s" },
        };
        return new Editorblatt(entwurf) { Frage = frage, Extern = extern_, Sammlung = "Eigene" };
    }

    public static TheoryData<int, int, int> Groessen() => new()
    {
        { 4, 2, 100 }, { 4, 2, 70 }, { 4, 2, 200 }, { 6, 3, 100 }, { 8, 4, 100 }, { 8, 4, 150 }, { 10, 6, 100 },
        { 16, 8, 100 }, { 30, 20, 200 },
    };

    [Theory]
    [MemberData(nameof(Groessen))]
    public void Alle_Bedienelemente_sind_erreichbar_und_mindestens_drei_Textzeilen_zu_sehen(
        int spalten, int zeilen, int zoom)
    {
        var mass = Mass(spalten, zeilen, zoom);
        using var zeichner = Zeichner(mass);

        foreach (var art in new[] { Herkunft.Datei, Herkunft.Ablauf })
        {
            foreach (var frage in Enum.GetValues<Editorfrage>())
            {
                var blatt = Blatt(art, frage);
                var plaetze = mass.Blattplaetze(blatt).ToList();

                Assert.All(plaetze, p => Assert.True(
                    p.Feld is { Breite: > 0, Hoehe: > 0, X: >= 0, Y: >= 0 } && p.Feld.X + p.Feld.Breite <= mass.Breite
                    && p.Feld.Y + p.Feld.Hoehe <= mass.Hoehe, $"{art} {frage} {p.Art}: {p.Feld}"));
                Assert.All(plaetze, a => Assert.All(plaetze.Where(b => b != a), b => Assert.False(
                    Ueberdeckt(a.Feld, b.Feld), $"{art} {frage}: {a.Art} überdeckt {b.Art}")));
            }

            var text = Lauf + "\n" + Lauf;
            Assert.True(zeichner.Setze(text, art == Herkunft.Ablauf).Sichtbar >= 3, $"{art}: weniger als drei Zeilen");
        }

        // Hilfe und Prüfzeile liegen zwischen Text und Knöpfen und überdecken nichts.
        var knoepfe = mass.Knopfzeile;
        var fuss = new List<Rechteck> { mass.Textflaeche(ablauf: true), mass.Pruefzeile };
        fuss.AddRange(mass.Hilfefeld is { } hilfe ? [hilfe] : []);
        Assert.All(fuss, a => Assert.All(fuss.Where(b => b != a).Append(knoepfe), b => Assert.False(Ueberdeckt(a, b))));
        // Gezeichnet wird in der Größe, die auf dem Bildschirm liegt.
        var bild = zeichner.ZeichneBlatt(Blatt(Herkunft.Ablauf), 1);
        Assert.Equal((mass.Aussen.Breite, mass.Aussen.Hoehe), (bild.Breite, bild.Hoehe));
    }

    private static bool Ueberdeckt(Rechteck a, Rechteck b) =>
        a.X < b.X + b.Breite && b.X < a.X + a.Breite && a.Y < b.Y + b.Hoehe && b.Y < a.Y + a.Hoehe;

    [Theory]
    [InlineData(4, 2)]
    [InlineData(6, 3)]
    [InlineData(8, 4)]
    [InlineData(10, 6)]
    [InlineData(16, 8)]
    public void Keine_Beschriftung_eines_Knopfs_wird_abgeschnitten(int spalten, int zeilen)
    {
        var mass = Mass(spalten, zeilen);
        using var satz = new Textsatz();

        foreach (var frage in Enum.GetValues<Editorfrage>())
        {
            foreach (var neu in new[] { false, true })
            {
                foreach (var platz in mass.Blattplaetze(Blatt(Herkunft.Datei, frage, neu: neu)))
                {
                    if (Editorzeichner.Beschriftungen(platz.Art, frage, neu) is { } wege)
                    {
                        Assert.True(wege.Any(w => satz.Breite(w, Vorgabe.Schriftgroesse) <= platz.Feld.Breite - 4),
                            $"{spalten}×{zeilen} {frage} {platz.Art}: {wege[^1]} passt nicht in {platz.Feld.Breite}");
                    }
                }
            }
        }
    }

    [Fact]
    public void Die_Hilfe_steht_bei_Ablaeufen_wo_Platz_ist_und_weicht_vor_der_Pruefzeile()
    {
        Assert.NotNull(Mass(10, 6).Hilfefeld);
        Assert.NotNull(Mass(8, 4).Hilfefeld);
        Assert.Null(Mass(4, 2).Hilfefeld);
        Assert.Null(Mass(6, 3).Hilfefeld);
        Assert.Equal(Mass(10, 6).Editorfeld, Mass(10, 6).Textflaeche(ablauf: false));
        Assert.True(Mass(10, 6).Textflaeche(ablauf: true).Hoehe < Mass(10, 6).Editorfeld.Hoehe);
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

    [Theory]
    [InlineData(4, 2)]
    [InlineData(10, 6)]
    public void Das_Haekchen_zeigt_angehakt_und_nicht_angehakt(int spalten, int zeilen)
    {
        var mass = Mass(spalten, zeilen);
        using var zeichner = Zeichner(mass);

        var leer = zeichner.ZeichneBlatt(Blatt(Herkunft.Datei), 1);
        var an = zeichner.ZeichneBlatt(Blatt(Herkunft.Datei, extern_: true), 1);

        Assert.Equal(0, Zaehle(leer, mass.Haekchenfeld, Farben.Markierung));
        Assert.True(Zaehle(an, mass.Haekchenfeld, Farben.Markierung) > 20);
        // In der Rückfrage gibt es keines.
        var frage = zeichner.ZeichneBlatt(Blatt(Herkunft.Datei, Editorfrage.Oeffnen, extern_: true), 1);
        Assert.Equal(0, Zaehle(frage, mass.Haekchenfeld, Farben.Markierung));
    }

    [Theory]
    [InlineData(4, 2)]
    [InlineData(10, 6)]
    public void Die_Pruefzeile_warnt_nur_wenn_der_Ablauf_nicht_verstanden_wird(int spalten, int zeilen)
    {
        var mass = Mass(spalten, zeilen);
        using var zeichner = Zeichner(mass);

        var gut = zeichner.ZeichneBlatt(Blatt(Herkunft.Ablauf), 1);
        var falsch = zeichner.ZeichneBlatt(Blatt(Herkunft.Ablauf, text: "text \"a\"\nfalsch"), 1);

        Assert.Equal(0, Zaehle(gut, mass.Pruefzeile, Warnfarbe));
        Assert.True(Zaehle(falsch, mass.Pruefzeile, Warnfarbe) > 0);
    }

    [Theory]
    [InlineData(4, 2)]
    [InlineData(8, 4)]
    [InlineData(10, 6)]
    public void Die_Hinweiszeile_steht_links_in_der_Fusszeile_und_laesst_die_Knoepfe_stehen(int spalten, int zeilen)
    {
        var mass = Mass(spalten, zeilen);
        using var zeichner = Zeichner(mass);
        var auswahl = Auswahl.Oeffne(
            [new Ansicht(Ansichtsart.Senke, [new Abschnitt("Zuletzt", "🕘", [new Emoji("😀", "Gesicht")], spalten)])],
            mass.Raster);

        var ohne = zeichner.Zeichne(auswahl, Verlauf.Leer, 1);
        var mit = zeichner.Zeichne(auswahl, Verlauf.Leer, 1, null, new string('W', 80));

        // Schmal ist die Marke nur ein dünnes „✎“: geglättet trifft kein Punkt die Warnfarbe genau.
        Assert.Equal(0, Gelbliche(ohne, mass.Entwurfsfeld));
        Assert.True(Gelbliche(mit, mass.Entwurfsfeld) > 0);
        var knoepfe = mass.Fussknoepfe().ToList();
        Assert.All(knoepfe, k => Assert.False(Ueberdeckt(k.Feld, mass.Entwurfsfeld)));
        Assert.All(knoepfe, k => Assert.Equal(
            Zaehle(ohne, k.Feld, Farben.Mulde), Zaehle(mit, k.Feld, Farben.Mulde)));
    }

    private static int Gelbliche(Feldbild bild, Rechteck feld) =>
        Ausschnitt(bild, feld).Chunk(4).Count(p => p[2] - p[0] > 60);

    public static TheoryData<int, int, bool, string> Fusszeilen() => new()
    {
        { 8, 4, true, "emoji" }, { 10, 6, true, "emoji" }, { 16, 8, true, "emoji" }, { 10, 6, false, "emoji" },
        { 10, 6, true, "baustein" }, { 10, 6, true, "fehlt" },
    };

    // Name, erste Zeile bzw. Grund stehen Bildpunkt für Bildpunkt wie ohne Entwurf da, nur neben der Marke.
    [Theory]
    [MemberData(nameof(Fusszeilen))]
    public void Mit_Entwurf_bleibt_die_Fusszeile_wie_ohne_und_rueckt_neben_die_Marke(
        int spalten, int zeilen, bool mitKnoepfen, string was)
    {
        var mass = Mass(spalten, zeilen) with { Knoepfe = mitKnoepfen };
        using var zeichner = Zeichner(mass);
        IEintrag eintrag = was == "emoji"
            ? new Emoji("😀", "Gesicht")
            : new Baustein("datei:a", "Name", "Eigene", Herkunft.Datei)
            {
                Zeilen = 1,
                Auszug = "Bis bald",
                Grund = was == "fehlt" ? "Datei fehlt" : null,
            };
        var auswahl = Auswahl.Oeffne(
            [new Ansicht(Ansichtsart.Senke, [new Abschnitt("Zuletzt", "🕘", [eintrag], 1)])], mass.Raster);

        var ohne = zeichner.Zeichne(auswahl, Verlauf.Leer, 1);
        var mit = zeichner.Zeichne(auswahl, Verlauf.Leer, 1, null, "Titel");

        var marke = mass.Entwurfsfeld;
        var name = new Rechteck(mass.Fuss.X, mass.Fuss.Y, 90, mass.Fuss.Hoehe);
        var daneben = name with { X = mass.Namensfeld(nebenMarke: true).X };
        Assert.Equal(marke.X + marke.Breite, daneben.X);
        Assert.True(Zaehle(ohne, name, Farben.Schrift) > 0);
        Assert.Equal(Ausschnitt(ohne, name), Ausschnitt(mit, daneben));
        Assert.True(Zaehle(mit, marke, Warnfarbe) > 0);
        Assert.Equal(0, Zaehle(mit, mass.Namensfeld(nebenMarke: true), Warnfarbe));
    }

    private static IEnumerable<byte> Ausschnitt(Feldbild bild, Rechteck feld) => Enumerable.Range(feld.Y, feld.Hoehe)
        .SelectMany(y => bild.Pixel.Skip(((y * bild.Breite) + feld.X) * 4).Take(feld.Breite * 4));

    [Theory]
    [InlineData(4, 2, 22)]
    [InlineData(8, 4, 40)]
    [InlineData(10, 6, 80)]
    [InlineData(16, 8, 140)]
    public void Die_Marke_waechst_nur_mit_dem_Platz_und_traegt_erst_dann_ein_Wort(int spalten, int zeilen, int breite)
    {
        Assert.Equal(breite, Mass(spalten, zeilen).Entwurfsfeld.Breite);
    }

    // Über alle Größen: die Marke liegt links in der Fußzeile, überdeckt keinen Knopf und nicht die Stelle, an der im
    // Editor „Später“ steht (sonst öffnete ein Doppelklick dort gleich wieder), und der Name behält Platz.
    [Theory]
    [InlineData(24)]
    [InlineData(44)]
    [InlineData(128)]
    public void Die_Marke_ueberdeckt_bei_keiner_Groesse_etwas(int zelle)
    {
        for (var spalten = 4; spalten <= Groessenregeln.HoechsteSpalten; spalten++)
        {
            var mass = Vorgabe.Mass() with { Zelle = zelle, Raster = new(spalten, 6), Knoepfe = true };
            var marke = mass.Entwurfsfeld;
            var spaeter = mass.Blattplaetze(Blatt(Herkunft.Datei)).Single(p => p.Art == Zielart.Spaeter).Feld;
            var erste = mass.Fussknoepfe().Min(p => p.Feld.X);

            Assert.True(marke.X == mass.Fuss.X && marke.X + marke.Breite <= erste, $"{spalten}: {marke}");
            Assert.False(Ueberdeckt(marke, spaeter), $"{spalten}: {marke} / Später {spaeter}");
            Assert.True(erste - mass.Namensfeld(nebenMarke: true).X >= 14, $"{spalten}: kein Platz für den Namen");
        }
    }

    [Theory]
    [InlineData(8, 4)]
    [InlineData(10, 6)]
    [InlineData(16, 8)]
    public void Beim_Konflikt_stehen_die_Tasten_der_Antworten_unter_dem_Grund(int spalten, int zeilen)
    {
        var mass = Mass(spalten, zeilen);
        using var zeichner = Zeichner(mass);
        var stand = mass.Standzeile;
        var oben = stand with { Hoehe = stand.Hoehe / 2 };
        var unten = oben with { Y = oben.Y + oben.Hoehe };
        Feldbild Male(string grund) =>
            zeichner.ZeichneBlatt(Blatt(Herkunft.Datei, Editorfrage.Konflikt) with { Hinweis = grund }, 1);

        var geaendert = Male("Die Datei wurde außen geändert: nichts gespeichert.");
        var weg = Male("Diesen Eintrag gibt es nicht mehr.");

        Assert.True(Zaehle(geaendert, unten, Warnfarbe) > 0);
        Assert.Equal(Ausschnitt(geaendert, unten), Ausschnitt(weg, unten));
        Assert.NotEqual(Ausschnitt(geaendert, oben), Ausschnitt(weg, oben));
    }

    // Schmal braucht der Grund beide Zeilen: er wird nicht zugunsten der Tasten gekürzt.
    [Fact]
    public void Schmal_behaelt_der_Grund_des_Konflikts_beide_Zeilen()
    {
        var mass = Mass(6, 3);
        using var zeichner = Zeichner(mass);
        var stand = mass.Standzeile;
        var unten = stand with { Y = stand.Y + (stand.Hoehe / 2), Hoehe = stand.Hoehe / 2 };
        Feldbild Male(string grund) =>
            zeichner.ZeichneBlatt(Blatt(Herkunft.Datei, Editorfrage.Konflikt) with { Hinweis = grund }, 1);

        var lang = Male("Die Datei wurde außen geändert: nichts gespeichert.");
        var kurz = Male("Diesen Eintrag gibt es nicht mehr."); // passt in eine Zeile: darunter die Tasten

        Assert.True(Zaehle(lang, unten, Warnfarbe) > 0);
        Assert.NotEqual(Ausschnitt(kurz, unten), Ausschnitt(lang, unten));
    }
}
