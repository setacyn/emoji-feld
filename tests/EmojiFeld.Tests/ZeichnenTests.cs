using EmojiFeld.Anwendung;
using EmojiFeld.Daten;
using EmojiFeld.Dienst;
using EmojiFeld.Kern;
using EmojiFeld.Kern.Bausteine;
using EmojiFeld.Zeichnen;
using SkiaSharp;

namespace EmojiFeld.Tests;

/// <summary>
/// Zeichnen mit der echten Farbschrift. Mit EMOJI_FELD_BILD=&lt;datei.png&gt; bleiben die Bilder erhalten:
/// die Datei selbst (Start) und daneben .suche, .symbole, .kaomoji, .bausteine und .vorschau.
/// Die Bilder des README (docs/) sind Start, .suche und .bausteine.
/// </summary>
public sealed class ZeichnenTests(Xunit.Abstractions.ITestOutputHelper ausgabe)
{
    // Vorgaben wie im Programm. Wo Schrift und Liste nicht an ihrem Linux-Ort liegen (Messlauf unter Windows),
    // nennen EMOJI_FELD_SCHRIFT und EMOJI_FELD_LISTE andere Dateien.
    private static Optionen Vorgaben()
    {
        var optionen = new Optionen();
        optionen.EmojiSchriftPfad = Umgebung("EMOJI_FELD_SCHRIFT") ?? optionen.EmojiSchriftPfad;
        optionen.EmojiTestPfad = Umgebung("EMOJI_FELD_LISTE") ?? optionen.EmojiTestPfad;
        return optionen;
    }

    private static string? Umgebung(string name) =>
        Environment.GetEnvironmentVariable(name) is { Length: > 0 } wert ? wert : null;

    private static Feldzeichner Zeichner(Optionen optionen) =>
        Feldzeichner.Aus(optionen.Mass(), optionen.EmojiSchriftPfad).Wert!;

    [Fact]
    public void Die_Schrift_setzt_Verbindungen_und_Flaggen_als_ein_Zeichen()
    {
        using var zeichner = Zeichner(Vorgaben());

        Assert.True(zeichner.KannDarstellen("😀"));
        Assert.True(zeichner.KannDarstellen("👨‍👩‍👧"));
        Assert.True(zeichner.KannDarstellen("🇩🇪"));
        Assert.True(zeichner.KannDarstellen("1️⃣"));
        Assert.False(zeichner.KannDarstellen("😀‍🚗")); // erfundene Verbindung
        Assert.False(zeichner.KannDarstellen(char.ConvertFromUtf32(0x1FAFF))); // nicht belegt
    }

    [Fact]
    public void Senke_und_Suche_werden_farbig_gezeichnet()
    {
        var optionen = Vorgaben();
        using var zeichner = Zeichner(optionen);
        var katalog = new Emojikatalog(optionen.EmojiTestPfad).Lade().Wert!.Nur(zeichner.KannDarstellen);
        var verlauf = Beispielverlauf();
        var mass = optionen.Mass();
        var auswahl = Auswahl.Oeffne(Ansichtenbau.Baue(katalog, verlauf, mass.Raster, 20, 500, haeufigZeilen: 0), mass.Raster);
        var treffer = new Suchindex(katalog).Finde("herz", verlauf, 100);
        var suche = auswahl.MitSonder(
            new Ansicht(Ansichtsart.Suche, [new Abschnitt("Treffer", "🔍", treffer, mass.Raster.Spalten)]), "herz");

        var bild = zeichner.Zeichne(auswahl, verlauf, 2);

        Assert.True(katalog.Emojis.Sum(k => k.Emojis.Count) > 1800);
        Assert.True(treffer.Count > 20, "die Suche „herz“ findet zu wenig");
        Assert.Equal("rotes Herz", new Suchindex(katalog).Finde("herz", Verlauf.Leer, 5)[0].Name);
        Assert.Equal("👍", new Suchindex(katalog).Finde("daumen", Verlauf.Leer, 5)[0].Zeichen);
        var index = new Suchindex(katalog);
        var uhr = System.Diagnostics.Stopwatch.StartNew();
        for (var i = 0; i < 20; i++)
        {
            index.Finde("herz", verlauf, 100);
        }

        var suchen = uhr.Elapsed.TotalMilliseconds / 20;
        uhr.Restart();
        for (var i = 0; i < 20; i++)
        {
            zeichner.Zeichne(suche.Waehle(i), verlauf, 2);
        }

        ausgabe.WriteLine($"je Tastendruck: suchen {suchen:F1} ms, zeichnen (Skalierung 2) {uhr.Elapsed.TotalMilliseconds / 20:F1} ms");
        Assert.Equal((mass.Breite, mass.Hoehe, mass.Breite * mass.Hoehe * 16), (bild.Breite, bild.Hoehe, bild.Pixel.Length));
        Assert.True(Farbige(bild.Pixel) > 3000, "keine Farb-Emojis im Bild");
        var rand = ((bild.Hoehe * bild.Skalierung / 2 * bild.Breite * bild.Skalierung) + 4) * 4;
        Assert.InRange(bild.Pixel[rand + 2], 0x18, 0x28); // Rot des dunklen Grundes (BGRA, vormultipliziert)
        Assert.Equal(0xFF, bild.Pixel[rand + 3]); // deckend
    }

    // Aus der Anwendung selbst, nicht von Hand zusammengesetzt: so haben die Bilder dieselben Reiter,
    // Abschnitte und Knöpfe wie das Programm.
    [Fact]
    public void Die_Anwendung_zeichnet_Start_Suche_und_jede_Ansicht()
    {
        var optionen = Vorgaben();
        using var zeichner = Zeichner(optionen);
        var welt = new Attrappe { Skalierung = 2, Bestand = Beispielbausteine() };
        welt.Speichere(Beispielverlauf());
        (int Code, string Zeichen)[] herz = [(35, "h"), (18, "e"), (19, "r"), (44, "z")];

        foreach (var (code, zeichen) in herz)
        {
            welt.Belegung[code] = zeichen;
        }

        var feld = new Feldsteuerung(
            welt.Ausgaenge() with { Zeichner = zeichner, Katalog = new Emojikatalog(optionen.EmojiTestPfad) },
            optionen.Einstellungen(), optionen.Mass(), new Uhr());
        Assert.True(feld.Starte().Ok);
        feld.TextfeldAktiviert();
        feld.Umschalten();
        var bilder = new List<Feldbild>();
        var stamm = Umgebung("EMOJI_FELD_BILD") is { } ziel ? Path.ChangeExtension(ziel, null) : null;

        void Tippe(int code)
        {
            feld.Taste(1, code, gedrueckt: true);
            feld.Taste(2, code, gedrueckt: false);
        }

        void NaechsteAnsicht()
        {
            feld.Taste(1, Tastencodes.StrgLinks, gedrueckt: true);
            Tippe(Tastencodes.Tab);
            feld.Taste(2, Tastencodes.StrgLinks, gedrueckt: false);
        }

        // Jedes Bild gleich speichern: mit fremder Schrift bleibt das Startbild auch dann erhalten, wenn eine
        // spätere Ansicht scheitert.
        void Halte(string endung, Ansichtsart ansicht)
        {
            Assert.Equal(ansicht.ToString(), feld.Stand.Ansicht);
            bilder.Add(welt.Sichtbar!);

            if (stamm is not null)
            {
                Speichere(welt.Sichtbar!, stamm + endung + ".png");
            }
        }

        Halte(string.Empty, Ansichtsart.Senke);
        Array.ForEach(herz, taste => Tippe(taste.Code));
        Halte(".suche", Ansichtsart.Suche);
        NaechsteAnsicht(); // Emojis, ohne Bild
        NaechsteAnsicht();
        Halte(".symbole", Ansichtsart.Symbole);
        NaechsteAnsicht();
        Halte(".kaomoji", Ansichtsart.Kaomoji);
        NaechsteAnsicht();
        Halte(".bausteine", Ansichtsart.Bausteine);

        var mass = optionen.Mass();
        Assert.All(bilder, b => Assert.Equal(mass.Breite * mass.Hoehe * 16, b.Pixel.Length));
    }

    [Fact]
    public void Die_Vorschau_bricht_um_und_zeichnet_Text_Art_Warnung_und_Knoepfe()
    {
        using var zeichner = Zeichner(Vorgaben());
        const string Code = "public static int Summe(IEnumerable<int> werte)\n{\n\treturn werte.Aggregate(0, (summe, wert) => summe + wert); // und noch ein langer Kommentar dahinter\n}";

        var zeilen = zeichner.Umbreche(Code);
        var spalten = zeichner.Umbreche(new string('x', 500))[0].Length; // ohne Leerzeichen: volle Breite
        var vorschau = new Vorschau(
            new Baustein("datei:a", "Summe", "", Herkunft.Datei), Code, Einfuegeart.Automatisch,
            new Ziel(Zieltyp.Anderes, "org.kde.kate"), zeilen, zeichner.Vorschauzeilen);
        var bild = zeichner.ZeichneBlatt(vorschau, 2);

        Assert.InRange(spalten, 40, 80);
        Assert.Equal("public static int Summe(IEnumerable<int> werte)", zeilen[0]);
        Assert.StartsWith("    return ", zeilen[2]); // Tabulator als vier Leerzeichen
        Assert.True(zeilen.Count > 4, "die lange Zeile wird nicht umbrochen");
        Assert.Equal(Code.Replace("\t", "    ").Replace("\n", string.Empty), string.Concat(zeilen));
        Assert.True(zeichner.Vorschauzeilen >= 10);
        // Ohne Leerzeichen wird hart geteilt; ostasiatische Zeichen zählen doppelt.
        Assert.Equal(2, zeichner.Umbreche(new string('x', spalten + 1)).Count);
        Assert.Equal(2, zeichner.Umbreche(new string('漢', (spalten / 2) + 2)).Count);
        Assert.Equal((bild.Breite * bild.Hoehe * 16, 0xFF), (bild.Pixel.Length, bild.Pixel[(bild.Breite * 4 * bild.Hoehe) + 3]));
        Assert.NotEqual(zeichner.ZeichneBlatt(vorschau.AndereArt(2), 2).Pixel, bild.Pixel);

        if (Environment.GetEnvironmentVariable("EMOJI_FELD_BILD") is { Length: > 0 } ziel)
        {
            Speichere(bild, Path.ChangeExtension(ziel, null) + ".vorschau.png");
        }
    }

    // Neutraler Inhalt für Verlauf und Bausteine: die Bilder stehen im README.
    private static Verlauf Beispielverlauf() =>
        new[] { "🚀", "✅", "🎉", "☕", "🌍", "💡", "📌", "👍", "👍", "✅", "👍", "☕", "¯\\_(ツ)_/¯", "€", "😀" }
            .Aggregate(Verlauf.Leer, (v, z) => v.Benutzt(z))
            .Hefte("⭐").Hefte("👍").Hefte("🔥").MitTon("👍", "👍🏽");

    private static Bausteinbestand Beispielbausteine()
    {
        Baustein[] bausteine =
        [
            new("datei:konzept", "Erst ein Konzept", "Prompts", Herkunft.Datei) { Zeilen = 3, Auszug = "Erst ein Konzept." },
            new("datei:kurz", "Kurz zusammenfassen", "Prompts", Herkunft.Datei) { Zeilen = 2, Auszug = "Fasse kurz zusammen." },
            new("datei:review", "Review-Auftrag", "Prompts", Herkunft.Datei) { Zeilen = 6, Auszug = "Bitte prüfe den Stand." },
            new("datei:gruss", "Viele Grüße", "Grüße", Herkunft.Datei) { Zeilen = 1, Auszug = "Viele Grüße" },
            new("vorlage:datum", "Datum", "Datum und Zeit", Herkunft.Vorlage) { Zeilen = 1, Auszug = "{datum}" },
        ];

        return new Bausteinbestand(
            bausteine.ToDictionary(b => b.Schluessel),
            new Belegungstafel(
            [
                KeyValuePair.Create(new Kuerzel("g", false), "datei:gruss"),
                KeyValuePair.Create(new Kuerzel("h", true), "vorlage:datum"),
                KeyValuePair.Create(new Kuerzel("r", false), "datei:review"),
            ]));
    }

    // Gelb der Gesichter: viel Rot und Grün, wenig Blau (Pixel liegen als BGRA).
    private static int Farbige(byte[] pixel) =>
        Enumerable.Range(0, pixel.Length / 4).Count(i => pixel[4 * i] < 120 && pixel[(4 * i) + 1] > 160 && pixel[(4 * i) + 2] > 200);

    private static void Speichere(Feldbild feld, string ziel)
    {
        var info = new SKImageInfo(
            feld.Breite * feld.Skalierung, feld.Hoehe * feld.Skalierung, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var bild = SKImage.FromPixelCopy(info, feld.Pixel);
        using var png = bild.Encode(SKEncodedImageFormat.Png, 100);
        using var datei = File.Create(ziel);
        png.SaveTo(datei);
    }
}
