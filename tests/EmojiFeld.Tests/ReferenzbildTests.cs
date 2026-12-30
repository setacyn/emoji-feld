using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using EmojiFeld.Anwendung;
using EmojiFeld.Dienst;
using EmojiFeld.Kern;
using EmojiFeld.Zeichnen;
using SkiaSharp;

namespace EmojiFeld.Tests;

/// <summary>
/// Das Feld sieht ohne neue Funktionen aus wie in Fassung 0.3.2: fester Inhalt, feste Farben, Skalierung 2,
/// Bildpunkt für Bildpunkt. Die Bilder hängen an den installierten Schriften; mit anderen wird der Test
/// übersprungen. Neu aufnehmen (nur bei gewollter Änderung am Aussehen): EMOJI_FELD_REFERENZ=aufnehmen.
/// </summary>
public sealed class ReferenzbildTests
{
    private const string Schriftpfad = "/usr/share/fonts/truetype/noto/NotoColorEmoji.ttf";

    private static readonly string[] Gesichter =
        ("😀 😃 😄 😁 😆 😅 😂 🙂 🙃 😉 😊 😇 🥰 😍 🤩 😘 😗 😚 😙 😋 😛 😜 🤪 😝 🤑 🤗 🤭 🤫 🤔 🤐 🤨 😐 😑 😶 😏 😒 🙄 😬 🤥 😌 " +
         "😔 😪 🤤 😴 😷 🤒 🤕 🤢 🤮 🤧 🥵 🥶 🥴 😵 🤯 🤠 🥳 😎 🤓 🧐 😕 😟 🙁 😮 😯 😲 😳 🥺 😦 😧 😨 😰 😥 😢 😭 😱 😖 😣 😞").Split(' ');

    private static readonly string[] Toene = ["👍", "👍🏻", "👍🏼", "👍🏽", "👍🏾", "👍🏿"];
    private static readonly string[] Zeichen = ["€", "→", "←", "Ω", "∑", "≈", "✓", "✗", "©", "…", "„", "“"];
    private static readonly string[] Kaomoji = ["¯\\_(ツ)_/¯", "(╯°□°)╯︵ ┻━┻", "(⌐■_■)", "ʕ•ᴥ•ʔ", "(◕‿◕)", "( ͡° ͜ʖ ͡°)", "ಠ_ಠ"];

    [ReferenzFact]
    public void Das_Feld_sieht_aus_wie_in_0_3_2()
    {
        var aufnehmen = Environment.GetEnvironmentVariable("EMOJI_FELD_REFERENZ") == "aufnehmen";

        // Ansicht „Bausteine“ und Knöpfe aus: genau das Feld der Fassung 0.3.2.
        foreach (var (name, bild) in Bilder(new Optionen { Bausteine = false }))
        {
            var datei = Path.Combine(Ordner(), name + ".png");

            if (aufnehmen)
            {
                Directory.CreateDirectory(Ordner());
                File.WriteAllBytes(datei, AlsPng(bild));
                continue;
            }

            Assert.True(File.Exists(datei), $"Referenzbild fehlt: {name}");
            var erwartet = Punkte(File.ReadAllBytes(datei));
            var ist = Punkte(AlsPng(bild));
            Assert.Equal(erwartet.Length, ist.Length);
            var anders = 0;

            for (var i = 0; i < ist.Length; i += 4)
            {
                if (!ist.AsSpan(i, 4).SequenceEqual(erwartet.AsSpan(i, 4)))
                {
                    anders++;
                }
            }

            if (anders > 0)
            {
                var abweichung = Path.Combine(Path.GetTempPath(), $"emoji-feld-{name}.ist.png");
                File.WriteAllBytes(abweichung, AlsPng(bild));
                Assert.Fail($"{name}: {anders} Bildpunkte weichen ab, das Bild liegt unter {abweichung}");
            }
        }

        if (aufnehmen)
        {
            File.WriteAllText(Path.Combine(Ordner(), "schriften.txt"), Fingerabdruck());
            Assert.Fail("Referenzbilder neu aufgenommen, verglichen wurde nichts: ohne EMOJI_FELD_REFERENZ erneut laufen lassen.");
        }
    }

    /// <summary>Welche Schriften die Bilder prägen.</summary>
    internal static string Fingerabdruck()
    {
        var zeilen = new SortedSet<string>(StringComparer.Ordinal);

        if (File.Exists(Schriftpfad))
        {
            zeilen.Add("emoji " + Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(Schriftpfad))));
        }

        using var grund = SKTypeface.FromFamilyName("Noto Sans") ?? SKTypeface.Default;
        zeilen.Add($"grund {grund.FamilyName} {grund.GlyphCount}");
        var texte = Zeichen.Concat(Kaomoji).Append("Zum Suchen tippen Start Emojis Symbole Kaomoji ⇧⏎ Strg+⏎ Favorit Hautton");

        foreach (var rune in string.Concat(texte).EnumerateRunes())
        {
            using var probe = new SKFont(grund, 12);

            if (!probe.ContainsGlyph(rune.Value) && SKFontManager.Default.MatchCharacter(rune.Value) is { } ersatz)
            {
                zeilen.Add($"ersatz {ersatz.FamilyName} {ersatz.GlyphCount}");
                ersatz.Dispose();
            }
        }

        return new StringBuilder().AppendJoin('\n', zeilen).Append('\n').ToString();
    }

    internal static string Ordner([CallerFilePath] string hier = "") => Path.Combine(Path.GetDirectoryName(hier)!, "Referenz");

    private static IEnumerable<(string Name, Feldbild Bild)> Bilder(Optionen optionen)
    {
        var mass = optionen.Mass();
        using var zeichner = Feldzeichner.Aus(
            mass, Schriftpfad, optionen.Aussehen(Farbschema.Dunkel, _ => { })).Wert!;
        var katalog = Katalog();
        var verlauf = new[] { "🚀", "✅", "🎉", "☕", "🌍", "💡", "📌", "👍", "👍", "✅", "👍", "☕", "¯\\_(ツ)_/¯", "€", "😀" }
            .Aggregate(Verlauf.Leer, (v, z) => v.Benutzt(z))
            .Hefte("⭐").Hefte("👍").Hefte("🔥").MitTon("👍", "👍🏽");
        var auswahl = Auswahl.Oeffne(Ansichtenbau.Baue(katalog, verlauf, mass.Raster, 20, 500, haeufigZeilen: 0), mass.Raster);
        var treffer = katalog.Alle.Where(e => e.Name.StartsWith("Gesicht 1", StringComparison.Ordinal)).ToList();
        var suche = new Ansicht(Ansichtsart.Suche, [new Abschnitt("Treffer", "🔍", treffer, mass.Raster.Spalten)]);
        var daumen = katalog.Finde("👍")!;
        var fassungen = Toene.Select(z => daumen with { Zeichen = z, Basis = "👍", Toene = [] }).ToList();
        var toene = new Ansicht(Ansichtsart.Toene, [new Abschnitt("Hautton: Daumen", "✋", fassungen, mass.Raster.Spalten)]);

        (string, Auswahl)[] staende =
        [
            ("start", auswahl),
            ("emojis-gerollt", auswahl.ZeigeAnsicht(1).Waehle(75)),
            ("symbole", auswahl.ZeigeAnsicht(2).Waehle(3)),
            ("kaomoji", auswahl.ZeigeAnsicht(3).Waehle(1)),
            ("suche", auswahl.MitSonder(suche, "gesicht 1", 2)),
            ("suche-leer", auswahl.MitSonder(new Ansicht(Ansichtsart.Suche, []), "xyz")),
            ("hautton", auswahl.MitSonder(toene, index: 3)),
        ];

        return staende.Select(s => (s.Item1, zeichner.Zeichne(s.Item2, verlauf, 2))).ToList();
    }

    // Eigener Katalog: unabhängig von der Unicode-Liste und den Sprachdaten des Systems.
    private static Katalog Katalog()
    {
        var gesichter = Gesichter.Select((z, i) => new Emoji(z, $"Gesicht {i}")).ToList();
        var dinge = new[] { "👍", "👎", "🚀", "🎯", "🎉", "✅", "☕", "🌍", "💡", "📌", "⭐", "🔥", "🧀" }
            .Select(z => new Emoji(z, "Ding " + z) { Toene = z == "👍" ? Toene : [] })
            .ToList();
        var zeichen = Zeichen.Select(z => new Emoji(z, "Zeichen " + z) { Schrift = true }).ToList();
        var kaomoji = Kaomoji.Select((z, i) => new Emoji(z, $"Textgesicht {i}") { Schrift = true }).ToList();

        return new Katalog(
            [new Kategorie("Gesichter", "😀", gesichter), new Kategorie("Dinge", "🚀", dinge)],
            [new Kategorie("Zeichen", "€", zeichen)],
            [new Kategorie("Textgesichter", "😀", kaomoji)]);
    }

    private static byte[] AlsPng(Feldbild feld)
    {
        var info = new SKImageInfo(
            feld.Breite * feld.Skalierung, feld.Hoehe * feld.Skalierung, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var bild = SKImage.FromPixelCopy(info, feld.Pixel);
        using var png = bild.Encode(SKEncodedImageFormat.Png, 100);
        return png.ToArray();
    }

    private static byte[] Punkte(byte[] png)
    {
        using var bild = SKBitmap.Decode(png);
        return bild.Bytes;
    }
}

/// <summary>Nur mit denselben Schriften wie bei der Aufnahme; sonst wären alle Bildpunkte verschieden.</summary>
internal sealed class ReferenzFactAttribute : FactAttribute
{
    public ReferenzFactAttribute()
    {
        var datei = Path.Combine(ReferenzbildTests.Ordner(), "schriften.txt");

        if (Environment.GetEnvironmentVariable("EMOJI_FELD_REFERENZ") != "aufnehmen"
            && (!File.Exists(datei) || File.ReadAllText(datei) != ReferenzbildTests.Fingerabdruck()))
        {
            Skip = "Andere Schriften als bei der Aufnahme der Referenzbilder";
        }
    }
}
