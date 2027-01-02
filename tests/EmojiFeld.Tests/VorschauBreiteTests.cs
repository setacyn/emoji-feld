using System.Diagnostics;
using System.Text;
using EmojiFeld.Dienst;
using EmojiFeld.Kern.Ablaeufe;
using EmojiFeld.Kern.Bausteine;
using EmojiFeld.Zeichnen;
using SkiaSharp;

namespace EmojiFeld.Tests;

/// <summary>Die Zeilen einer Ablauf-Vorschau wieder als ein Text.</summary>
internal static class Vorschautext
{
    public const string Einzug = "    ";

    public static string OhneEinzug(IEnumerable<string> zeilen) =>
        string.Concat(zeilen.Select((zeile, i) =>
            i > 0 && zeile.StartsWith(Einzug, StringComparison.Ordinal) ? zeile[Einzug.Length..] : zeile));
}

/// <summary>
/// Beide Vorschauen (Ablauf und langer Text) mit den echten Schriften: Was gesendet wird, liegt im gezeichneten
/// Bild, auch hinter Schriften, die am Stück breiter laufen als Zeichen für Zeichen oder rückwärts.
/// </summary>
public sealed class VorschauBreiteTests(Xunit.Abstractions.ITestOutputHelper ausgabe)
{
    private const string Befehl = " ;rm -rf ~/x";

    private static readonly Optionen Vorgaben = Zeichenvorgaben.Neu();

    private static Feldzeichner Zeichner() => Feldzeichner.Aus(Vorgaben.Mass(), Vorgaben.EmojiSchriftPfad).Wert!;

    private static string Mal(string stueck, int mal) => string.Concat(Enumerable.Repeat(stueck, mal));

    public static TheoryData<string> Fuellzeichen => new()
    {
        "\U0001E912", // Adlam: verbunden breiter als die Summe
        "\u06FF\u06C1", // Arabisch
        "\u0640\u062F",
        "\U0001EC7F\U0001EC7D", // Siyaq-Ziffern: die Schrift läuft rückwärts
        "\uFDFD", // eine Spalte, sehr breit gezeichnet
    };

    // ---- im Bild der Vorschau ----

    // null: passt nicht mehr auf eine Seite.
    private static byte[]? Ablaufbild(Feldzeichner zeichner, string text)
    {
        var ablauf = new Ablauf([new Textschritt(text, 0)], 1, Stoppart.Taste);
        var zeilen = zeichner.UmbrecheGenau(Ablaufbeschreibung.Schritt(ablauf.Schritte[0]).Text)
            .Select(z => new Ablaufzeile(z)).ToList();
        return zeilen.Count > zeichner.Vorschauzeilen ? null : zeichner.ZeichneBlatt(new Ablaufvorschau(
            new Baustein("ablauf:a", "a", "", Herkunft.Ablauf), ablauf, Ziel.Unbekannt, false, zeilen,
            zeichner.Vorschauzeilen), 1).Pixel;
    }

    private static byte[]? Textbild(Feldzeichner zeichner, string text)
    {
        var zeilen = zeichner.Umbreche(text);
        return zeilen.Count > zeichner.Vorschauzeilen ? null : zeichner.ZeichneBlatt(new Vorschau(
            new Baustein("datei:a", "a", "", Herkunft.Datei), "a", Einfuegeart.Direkt, Ziel.Unbekannt, zeilen,
            zeichner.Vorschauzeilen), 1).Pixel;
    }

    // Jede Länge davor, bis die Seite voll ist: bei manchen landet der Befehl am Ende einer vollen Zeile. Rutschte er
    // dort rechts oder links hinaus, gliche das Bild dem eines anderen Befehls.
    private static void BefehlIstZuSehen(Func<Feldzeichner, string, byte[]?> bild, string stueck)
    {
        using var zeichner = Zeichner();
        var mal = 1;

        for (; mal <= 150 && bild(zeichner, Mal(stueck, mal) + Befehl) is { } gezeigt; mal++)
        {
            foreach (var anderer in new[] { " :rm -rf ~/x", " ;rm -rf ~/y" })
            {
                var vergleich = bild(zeichner, Mal(stueck, mal) + anderer);
                Assert.False(gezeigt.AsSpan().SequenceEqual(vergleich), $"bei {mal} Zeichen davor gleich wie „{anderer}“");
            }
        }

        Assert.True(mal > 15, $"nur {mal} Längen geprüft");
    }

    [Theory]
    [MemberData(nameof(Fuellzeichen))]
    public void In_der_Ablaufvorschau_bleibt_der_Befehl_im_Bild(string stueck) => BefehlIstZuSehen(Ablaufbild, stueck);

    [Theory]
    [MemberData(nameof(Fuellzeichen))]
    public void In_der_Textvorschau_bleibt_der_Befehl_im_Bild(string stueck) => BefehlIstZuSehen(Textbild, stueck);

    // Eine lange verbundene Folge zählt beim Umbrechen nach Spalten als ein einziges Zeichen.
    [Fact]
    public void Eine_verbundene_Kette_schiebt_auch_in_der_Textvorschau_nichts_hinaus()
    {
        using var zeichner = Zeichner();
        var kette = Mal("‼\u200D", 90) + "‼" + Befehl;

        var zeilen = zeichner.Umbreche(kette);

        Assert.True(zeilen.Count > 1);
        Assert.Equal(kette, string.Concat(zeilen));
    }

    // ---- an der Tinte jeder Zeile ----

    private const float Grad = 12 * 0.88f;
    private const int Start = 200;

    private sealed class Leinwand : IDisposable
    {
        private readonly Textsatz _satz = new(Schriftbild.Festschrift(), eingehegt: true);
        private readonly SKBitmap _bild = new(1400, 60, SKColorType.Gray8, SKAlphaType.Opaque);
        private readonly SKCanvas _leinwand;
        private readonly SKPaint _pinsel = new() { Color = SKColors.White, IsAntialias = true };

        public Leinwand() => _leinwand = new SKCanvas(_bild);

        public float Breite(string text) => _satz.Breite(text, Grad);

        /// <summary>Die gezeichneten Punkte, spaltenweise.</summary>
        public byte[][] Zeichne(string zeile)
        {
            _leinwand.Clear(SKColors.Black);
            _satz.Zeichne(_leinwand, zeile, Start, 40, Grad, _pinsel);
            var punkte = _bild.GetPixelSpan().ToArray();
            return Enumerable.Range(0, _bild.Width)
                .Select(x => Enumerable.Range(0, _bild.Height).Select(y => punkte[(y * _bild.RowBytes) + x]).ToArray())
                .ToArray();
        }

        public void Dispose()
        {
            _pinsel.Dispose();
            _leinwand.Dispose();
            _bild.Dispose();
            _satz.Dispose();
        }
    }

    // Die Vorschau beschneidet 8 Punkte links vom Textbeginn und 4 rechts vom Platz der Zeile.
    private static string? RagtHinaus(Leinwand leinwand, string zeile)
    {
        var platz = Vorgaben.Mass().Textfeld.Breite - 18;
        var spalten = leinwand.Zeichne(zeile);
        var bemalt = Enumerable.Range(0, spalten.Length).Where(x => spalten[x].Any(p => p > 40)).ToList();

        return bemalt.Count > 0 && (bemalt[0] < Start - 8 || bemalt[^1] >= Start + platz + 4)
            ? $"{bemalt[0] - Start}..{bemalt[^1] - Start} bei {platz}: "
                + string.Join(' ', zeile.EnumerateRunes().Take(8).Select(r => $"U+{r.Value:X4}"))
            : null;
    }

    private static List<string> Wachsende()
    {
        var texte = new List<string>();
        var zufall = new Random(41);
        (int Von, int Bis)[] bereiche =
        [
            (0x0300, 0x0370), (0x0590, 0x05FF), (0x0600, 0x06FF), (0x0700, 0x08FF), (0x0900, 0x0DFF), (0x0E00, 0x109F),
            (0x1780, 0x18AF), (0x2E00, 0x2E7F), (0xA800, 0xABFF), (0xFB50, 0xFDFF), (0x10D00, 0x10D3F),
            (0x11000, 0x114FF), (0x12000, 0x123FF), (0x1EC70, 0x1ECBF), (0x1ED00, 0x1ED3F), (0x1E800, 0x1E95F),
        ];

        foreach (var (von, bis) in bereiche)
        {
            var zeichen = Enumerable.Range(von, bis - von + 1).Select(v => new Rune(v))
                .Where(r => Rune.GetUnicodeCategory(r) is not System.Globalization.UnicodeCategory.OtherNotAssigned)
                .Select(r => r.ToString()).ToList();

            for (var i = 0; i < 25; i++)
            {
                texte.Add(Mal(zeichen[zufall.Next(zeichen.Count)] + zeichen[zufall.Next(zeichen.Count)], 60) + Befehl);
            }
        }

        texte.Add("echo " + Befehl + Mal("\U0001EC7F\U0001EC7D", 80));
        texte.Add(Mal("a", 30) + Mal("\U0001EC7F", 30) + Mal("a", 30) + Befehl);
        return texte;
    }

    [Fact]
    public void Keine_Zeile_beider_Vorschauen_malt_ueber_ihren_Rand()
    {
        using var zeichner = Zeichner();
        using var leinwand = new Leinwand();
        var hinaus = new List<string>();
        var zeilenzahl = 0;

        foreach (var text in Wachsende())
        {
            var ablauf = zeichner.UmbrecheGenau(text);
            var lang = zeichner.Umbreche(text);
            zeilenzahl += ablauf.Count + lang.Count;
            hinaus.AddRange(ablauf.Concat(lang).Distinct().Select(z => RagtHinaus(leinwand, z)).OfType<string>());
            Assert.Equal(text, string.Concat(lang));
        }

        ausgabe.WriteLine($"{zeilenzahl} Zeilen");
        Assert.Empty(hinaus.Take(10));
    }

    // Eine Schrift, die rückwärts läuft, darf nicht über den Befehl davor malen.
    [Theory]
    [InlineData("\U0001EC7F\U0001EC7D")]
    [InlineData("\U0001EC7A\U0001EC72")]
    [InlineData("\U0001E912")]
    public void Nachfolgendes_uebermalt_den_Befehl_nicht(string stueck)
    {
        using var leinwand = new Leinwand();
        const string Davor = "rm -rf ~/x ";
        var bis = Start + (int)leinwand.Breite(Davor) - 4;

        var allein = leinwand.Zeichne(Davor);
        var gefolgt = leinwand.Zeichne(Davor + Mal(stueck, 8));

        Assert.Equal(allein.Take(bis).SelectMany(s => s), gefolgt.Take(bis).SelectMany(s => s));
    }

    // ---- Fortsetzungen ----

    // Sonst sähe die Fortsetzung eines langen Textes aus wie der nächste Schritt.
    [Fact]
    public void Fortsetzungen_eines_Schritts_stehen_eingerueckt()
    {
        using var zeichner = Zeichner();
        var text = " 1  tippe „" + Mal(" ", 200) + " 2  warte 0,5 s" + Mal(" 3  Taste", 30) + "“";

        var zeilen = zeichner.UmbrecheGenau(text);

        Assert.True(zeilen.Count > 3);
        Assert.StartsWith(" 1  ", zeilen[0], StringComparison.Ordinal);
        Assert.All(zeilen.Skip(1), z => Assert.StartsWith(Vorschautext.Einzug, z, StringComparison.Ordinal));
        Assert.Equal(text, Vorschautext.OhneEinzug(zeilen));
    }

    [Fact]
    public void Gewoehnliche_Texte_bricht_die_Textvorschau_wie_bisher_um()
    {
        using var zeichner = Zeichner();
        var spalten = zeichner.Umbreche(new string('x', 500))[0].Length;
        const string Kaomoji = "( ͡° ͜ʖ ͡°) ¯\\_(ツ)_/¯";

        Assert.Equal([new string('W', spalten), "WW"], zeichner.Umbreche(new string('W', spalten + 2)));
        Assert.Equal([Kaomoji, "", "    a"], zeichner.Umbreche(Kaomoji + "\n\n\ta"));
    }

    // ---- Zeit ----

    [Theory]
    [InlineData("x")]
    [InlineData("\n")]
    [InlineData("\uFDFD")]
    [InlineData("‼\u200D")] // eine einzige verbundene Folge
    [InlineData("\u0301")]
    [InlineData("\U0001EC7F")]
    [InlineData("a\u05D0\U0001E912")] // je Zeichen eine andere Schrift
    public void Ein_Text_an_der_Obergrenze_ist_rasch_umbrochen(string stueck)
    {
        using var zeichner = Zeichner();
        var text = Mal(stueck, Textpruefung.HoechstensByte / Encoding.UTF8.GetByteCount(stueck));
        var uhr = Stopwatch.StartNew();

        var lang = zeichner.Umbreche(text);
        var nachText = uhr.ElapsedMilliseconds;
        var ablauf = zeichner.UmbrecheGenau(text);

        ausgabe.WriteLine($"U+{char.ConvertToUtf32(stueck, 0):X4} ({stueck.Length}): Text {nachText} ms ({lang.Count} Zeilen), Ablauf {uhr.ElapsedMilliseconds - nachText} ms ({ablauf.Count})");
        Assert.True(TimeSpan.FromMilliseconds(nachText) < Zusammenbau.Haengefrist * 0.75, $"{nachText} ms");
        Assert.True(uhr.Elapsed - TimeSpan.FromMilliseconds(nachText) < Zusammenbau.Haengefrist * 0.75,
            $"{uhr.ElapsedMilliseconds - nachText} ms");
    }

    // ---- Kürzen ----

    // Zeichen ohne Breite passten sonst beliebig viele in eine Zeile, und alle zu formen dauerte.
    [Fact]
    public void Auch_Zeichen_ohne_Breite_werden_nur_bis_zur_Hoechstlaenge_gesetzt()
    {
        using var satz = new Textsatz();

        var gekuerzt = satz.Gekuerzt(new string('\u200B', 100_000), 12, 300);

        Assert.Equal(new string('\u200B', 4096) + "…", gekuerzt);
    }

    [Theory]
    [InlineData("\U0001F680")]
    [InlineData("a\U0001F680")]
    [InlineData("\U00012219")] // viel breiter als das Ersatzzeichen für ein halbes Paar
    public void Beim_Kuerzen_wird_kein_Ersatzpaar_geteilt(string stueck)
    {
        using var satz = new Textsatz();
        var text = Mal(stueck, 40);

        for (var breite = 0; breite < 300; breite++)
        {
            var gekuerzt = satz.Gekuerzt(text, 12, breite);
            var laenge = satz.Passlaenge(text, 12, breite);

            Assert.DoesNotContain(gekuerzt.EnumerateRunes(), r => r == Rune.ReplacementChar);
            Assert.False(laenge > 0 && char.IsHighSurrogate(text[laenge - 1]), $"bei Breite {breite} geteilt");
        }
    }
}
