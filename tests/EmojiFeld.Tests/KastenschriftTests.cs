using System.Text;
using EmojiFeld.Zeichnen;
using SkiaSharp;
using SkiaSharp.HarfBuzz;

namespace EmojiFeld.Tests;

/// <summary>
/// Unter Windows bleibt die Tinte von Ideogrammen und Hangul-Silben ungemessen. Dafür muss gelten, was die Messung
/// sonst zeigte.
/// </summary>
public sealed class KastenschriftTests
{
    // Die größte einstellbare Schrift in der kleinen Größe, in der eingehegt gesetzt wird: dort ragt am meisten über.
    private const float Grad = 32 * 0.88f;

    // Geprüft wird jedes solche Zeichen, das die Schriften dieses Rechners kennen, in der Schrift, die gewählt würde.
    [Fact]
    public void Jedes_Zeichen_der_Kastenschrift_malt_etwas_und_bleibt_in_seinem_Vorschub()
    {
        using var satz = new Textsatz(Schriftbild.Festschrift(), eingehegt: true);
        var verstoesse = new List<string>();
        var geprueft = 0;

        foreach (var (art, zeichen) in NachSchrift(satz))
        {
            geprueft += zeichen.Count;
            verstoesse.AddRange(Verstoesse(art, zeichen));
        }

        // Schon der Grundblock der Ideogramme hat über 20 000: weniger hieße, es wurde fast nichts geprüft.
        Assert.True(geprueft > 15_000, $"nur {geprueft} Zeichen geprüft");
        Assert.True(verstoesse.Count == 0,
            $"{verstoesse.Count} von {geprueft}: {string.Join("; ", verstoesse.Take(10))}");
    }

    [Fact]
    public void Ohne_Angabe_bleibt_die_Tinte_von_Ideogrammen_genau_unter_Windows_ungemessen()
    {
        using var satz = new Textsatz(Schriftbild.Festschrift(), eingehegt: true);

        satz.Breite("\u4E2D\u56FD", 12);
        var gesetzt = satz.Tintenmessungen;
        satz.MaltNichts(new Rune('\u4E2D'));

        Assert.Equal(OperatingSystem.IsWindows(), gesetzt == 0);
        Assert.Equal(OperatingSystem.IsWindows(), satz.Tintenmessungen == gesetzt);
    }

    [Fact]
    public void Fuer_Ideogramme_wird_keine_Tinte_gemessen_fuer_ein_Satzzeichen_daneben_doch()
    {
        using var satz = new Textsatz(Schriftbild.Festschrift(), eingehegt: true, kastenAnnahme: true);

        satz.Breite("\u4E2D\u56FD\uD55C\uAE00\U00020B9F", 12);
        Assert.False(satz.MaltNichts(new Rune('\u4E2D')));
        Assert.Equal(0, satz.Tintenmessungen);

        // Davor ein Ersatzpaar: die Zuordnung der Glyphen zu den Zeichen darf nicht verrutschen.
        satz.Breite("\U00020B9F\u4E2D\u3001\uAD6D", 12);
        Assert.Equal(1, satz.Tintenmessungen);

        Assert.False(satz.MaltNichts(new Rune('\u3001')));
        Assert.Equal(2, satz.Tintenmessungen);
    }

    // Die Abkürzung darf am Ergebnis nichts ändern. Heikel sind Läufe, in denen hinter ausgelassenen Glyphen eine
    // überstehende folgt: ihr Kasten gehört an ihre Stelle. Darum steht hinter Ideogrammen und Silben jedes Zeichen aus
    // den Blöcken, die dieselben Schriften mitbringen; groß gesetzt ragt schon ein kleiner Überhang über das Erlaubte.
    [Fact]
    public void Mit_und_ohne_Abkuerzung_sind_Breiten_und_leere_Zeichen_gleich()
    {
        using var kurz = new Textsatz(Schriftbild.Festschrift(), eingehegt: true, kastenAnnahme: true);
        using var voll = new Textsatz(Schriftbild.Festschrift(), eingehegt: true, kastenAnnahme: false);
        string[] gemischt =
        [
            "中\uFDFD한\uFDFD\uFDFD国 a\uFDFD", "中\u0301葛\U000E0100国\u20E3字\uFE00한\u0300x",
            "中שלום中 한مرحبا한", "中中" + new string('\u0316', 30) + "한" + new string('\u030D', 30),
        ];
        (int Von, int Bis)[] bloecke =
            [(0x2500, 0x257F), (0x2E00, 0x2E4F), (0x3000, 0x30FF), (0xFE30, 0xFE4F), (0xFF00, 0xFFEF)];
        var dahinter = bloecke.SelectMany(b => Enumerable.Range(b.Von, b.Bis - b.Von + 1)).Select(w => (char)w);
        var texte = gemischt.Concat(dahinter.Select(zeichen => "中国한" + zeichen)).ToList();
        var unterschiede = new List<string>();

        foreach (var text in texte)
        {
            foreach (var grad in (float[])[Grad, 400])
            {
                var (mit, ohne) = (kurz.Breite(text, grad), voll.Breite(text, grad));

                if (mit != ohne)
                {
                    unterschiede.Add($"{Codepunkte(text)} bei {grad}: {mit} statt {ohne}");
                }
            }
        }

        unterschiede.AddRange(texte.SelectMany(text => text.EnumerateRunes()).Distinct()
            .Where(rune => kurz.MaltNichts(rune) != voll.MaltNichts(rune))
            .Select(rune => $"U+{rune.Value:X4}: „malt nichts“ verschieden"));

        Assert.True(unterschiede.Count == 0,
            $"{unterschiede.Count}: {string.Join("; ", unterschiede.Take(10))}");
        Assert.True(kurz.Tintenmessungen < voll.Tintenmessungen, "es wurde nichts abgekürzt");
    }

    private static string Codepunkte(string text) =>
        string.Join(' ', text.EnumerateRunes().Select(rune => $"{rune.Value:X4}"));

    // Akzent und Variantenwähler: was am Zeichen hängt, kann überstehen. Und unter den
    // Kompatibilitäts-Ideogrammen gibt es leere Glyphen.
    [Theory]
    [InlineData("\u4E2D\u0301")]
    [InlineData("\u4E2D\uFE00")]
    [InlineData("\u845B\U000E0100")]
    [InlineData("\uFACF")]
    [InlineData("\U0002F803")]
    public void Was_die_Annahme_nicht_deckt_wird_gemessen(string text)
    {
        using var satz = new Textsatz(Schriftbild.Festschrift(), eingehegt: true, kastenAnnahme: true);

        satz.Breite(text, 12);

        Assert.True(satz.Tintenmessungen > 0);
    }

    private static Dictionary<SKTypeface, List<Rune>> NachSchrift(Textsatz satz)
    {
        var zeichen = new Dictionary<SKTypeface, List<Rune>>();

        for (var wert = 0; wert <= 0x3FFFF; wert++)
        {
            if (!Textsatz.IstOstasiatisch(wert) || !Rune.IsValid(wert)
                || Rune.GetUnicodeCategory(new Rune(wert)) is not System.Globalization.UnicodeCategory.OtherLetter)
            {
                continue;
            }

            var rune = new Rune(wert);
            var art = satz.Passend(rune);
            using var probe = new SKFont(art, Grad);

            if (Textsatz.IstKastenschrift(rune, probe))
            {
                if (!zeichen.TryGetValue(art, out var liste))
                {
                    zeichen[art] = liste = [];
                }

                liste.Add(rune);
            }
        }

        return zeichen;
    }

    // Wie das Gehege misst: geformt, und der Kasten jeder Glyphe an ihrer Stelle.
    private static IEnumerable<string> Verstoesse(SKTypeface art, List<Rune> zeichen)
    {
        using var schrift = new SKFont(art, Grad) { Edging = SKFontEdging.Antialias, Subpixel = true };
        using var former = new SKShaper(art);
        var geformt = zeichen.ConvertAll(rune => former.Shape(rune.ToString(), schrift));
        var glyphen = geformt.SelectMany(g => g.Codepoints, (_, glyphe) => (ushort)glyphe).ToArray();
        var kaesten = new SKRect[glyphen.Length];
        schrift.GetGlyphWidths(glyphen, [], kaesten);
        var naechster = 0;

        for (var i = 0; i < zeichen.Count; i++)
        {
            foreach (var punkt in geformt[i].Points)
            {
                var kasten = kaesten[naechster++];
                var (links, rechts) = (punkt.X + kasten.Left, punkt.X + kasten.Right);

                if (kasten.IsEmpty || links < -Textsatz.Ueberhang
                    || rechts > geformt[i].Width + Textsatz.Ueberhang)
                {
                    yield return $"U+{zeichen[i].Value:X4} in {art.FamilyName}: Tinte {links:F1} bis {rechts:F1}, "
                        + $"Vorschub {geformt[i].Width:F1}";
                }
            }
        }
    }
}
