using EmojiFeld.Anwendung;
using EmojiFeld.Dienst;
using EmojiFeld.Kern.Ablaeufe;
using EmojiFeld.Kern.Bausteine;
using EmojiFeld.Zeichnen;

namespace EmojiFeld.Tests;

/// <summary>Die Vorschau eines Ablaufs mit den echten Schriften: was gezeigt wird, ist auch zu lesen.</summary>
public sealed class AblaufZeichnenTests(Xunit.Abstractions.ITestOutputHelper ausgabe)
{
    // Ein Zeichen, eine Spalte, aber vielfach so breit gezeichnet.
    private const string Breit = "\uFDFD";

    private static readonly Optionen Vorgaben = Zeichenvorgaben.Neu();

    private static Feldzeichner Zeichner() => Feldzeichner.Aus(Vorgaben.Mass(), Vorgaben.EmojiSchriftPfad).Wert!;

    private static Feldbild Bild(Feldzeichner zeichner, string text)
    {
        var ablauf = new Ablauf([new Textschritt(text, 0)], 1, Stoppart.Taste);
        var zeilen = zeichner.UmbrecheGenau(Ablaufbeschreibung.Schritt(ablauf.Schritte[0]).Text)
            .Select(z => new Ablaufzeile(z)).ToList();
        return zeichner.ZeichneBlatt(new Ablaufvorschau(
            new Baustein("ablauf:a", "a", "", Herkunft.Ablauf), ablauf, Ziel.Unbekannt, false, zeilen,
            zeichner.Vorschauzeilen), 1);
    }

    // Sonst ließe sich hinter breiten Zeichen ein Befehl verstecken, den man nie sieht und doch freigibt.
    [Fact]
    public void Hinter_sehr_breiten_Zeichen_bleibt_nichts_ausserhalb_der_Vorschau()
    {
        using var zeichner = Zeichner();
        const string Dahinter = " ; weg";
        var spalten = zeichner.Umbreche(new string('x', 500))[0].Length;
        static string Davor(int breite) => "echo " + string.Concat(Enumerable.Repeat(Breit, breite));
        var anzahl = 12;

        // Wie breit das Zeichen gemalt wird, hängt an der Schrift: mehr davon, solange es noch in eine Zeile passt.
        while (zeichner.UmbrecheGenau(Davor(anzahl) + Dahinter).Count == 1 && (Davor(anzahl + 1) + Dahinter).Length <= spalten)
        {
            anzahl++;
        }

        var davor = Davor(anzahl);
        var zeilen = zeichner.UmbrecheGenau(davor + Dahinter);

        Assert.True((davor + Dahinter).Length <= spalten, $"nach Spalten keine Zeile mehr: {spalten} Spalten");
        Assert.True(zeilen.Count > 1, $"nach Spalten gezählt wäre es eine Zeile: {anzahl} Zeichen, {spalten} Spalten");
        Assert.Equal(davor + " ; weg", Vorschautext.OhneEinzug(zeilen));
        Assert.NotEqual(Bild(zeichner, davor + " ; weg").Pixel, Bild(zeichner, davor + " ; ich").Pixel);
    }

    [Fact]
    public void Ein_Ablauf_an_der_Obergrenze_ist_rasch_umbrochen()
    {
        using var zeichner = Zeichner();
        var text = string.Concat(Enumerable.Repeat("Zeile mit ä € 🚀 👨‍👩‍👧 " + Breit + " und weiter. ", 1000));
        var uhr = System.Diagnostics.Stopwatch.StartNew();

        var zeilen = zeichner.UmbrecheGenau(text);

        ausgabe.WriteLine($"{text.Length} Zeichen in {zeilen.Count} Zeilen: {uhr.ElapsedMilliseconds} ms");
        Assert.Equal(text, Vorschautext.OhneEinzug(zeilen));
        Assert.True(uhr.Elapsed < Zusammenbau.Haengefrist, $"{uhr.ElapsedMilliseconds} ms");
    }

    [Fact]
    public void Die_Laufanzeige_ist_ein_Balken_in_der_Breite_des_Feldes_auch_mit_Zoom()
    {
        using var zeichner = Zeichner();
        var anzeige = new Laufanzeige("● läuft · " + new string('x', 200) + " · Runde 1", "Taste = Stopp");
        var mass = Vorgaben.Mass();

        var bild = zeichner.ZeichneLauf(anzeige, 2);
        zeichner.Mass = mass with { Zoom = 150 };
        var gross = zeichner.ZeichneLauf(anzeige, 1);

        Assert.Equal((mass.Breite, mass.Fusszeile + (2 * mass.Rand)), (bild.Breite, bild.Hoehe));
        Assert.Equal(bild.Breite * 2 * bild.Hoehe * 2 * 4, bild.Pixel.Length);
        Assert.Equal((zeichner.Mass.Aussen.Breite, 66, 150), (gross.Breite, gross.Hoehe, gross.Zoom));
    }
}
