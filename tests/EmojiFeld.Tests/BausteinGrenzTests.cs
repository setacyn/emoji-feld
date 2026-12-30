using System.Globalization;
using System.Text;
using EmojiFeld.Kern.Bausteine;
using EmojiFeld.Wayland;

namespace EmojiFeld.Tests;

/// <summary>Die Grenzen von Textprüfung, Sammlungsmarken, Platzhaltern, Cursor und Stückelung.</summary>
public sealed class BausteinGrenzTests
{
    private const char Esc = (char)0x1B;
    private const char Csi = (char)0x9B;
    private const string KlammerAuf = "\u001b[200~";
    private const string KlammerZu = "\u001b[201~";

    private static readonly Ziel Terminal = new(Zieltyp.Terminal, "org.kde.konsole");

    // ---- Textprüfung: nichts darf aus den Einfüge-Klammern ausbrechen ----

    // Die Bereiche stehen hier als Zahlen, so wie sie zugesagt sind: C0 ohne Tabulator und Umbruch, DEL und C1.
    public static TheoryData<int> Verbotene() =>
        [.. Enumerable.Range(0, 0x20).Where(c => c is not (0x09 or 0x0A)), .. Enumerable.Range(0x7F, 0x21)];

    [Theory]
    [MemberData(nameof(Verbotene))]
    public void Jedes_Steuerzeichen_wird_auch_mitten_im_Text_abgelehnt(int zeichen)
    {
        var ergebnis = Textpruefung.Pruefe($"vorher{(char)zeichen}[201~\nrm -rf x");

        Assert.False(ergebnis.Ok);
    }

    [Theory]
    [InlineData("a[201~b")] // ohne ESC ist es nur Text
    [InlineData("\\e[201~ und \\x1b[201~")]
    [InlineData("␛[201~")] // das Sinnbild für ESC, nicht ESC selbst
    public void Was_nur_wie_eine_Klammer_aussieht_bleibt_zwischen_den_Klammern(string text)
    {
        Assert.True(Textpruefung.Pruefe(text).Ok);

        var plan = Einfuegen.Plane(text, Einfuegeart.WieEingefuegt, Terminal);

        Assert.Equal(KlammerAuf + text + KlammerZu, plan.Text);
        Assert.Equal(2, plan.Text.Count(c => c is Esc or Csi));
    }

    // Ein einzelnes „\r“ führt in einer Shell die Zeile aus; nur das Paar „\r\n“ wird angeglichen.
    [Theory]
    [InlineData("rm -rf x\r")]
    [InlineData("a\rb")]
    [InlineData("a\r\r\nb")]
    [InlineData("a\n\rb")]
    public void Ein_Wagenruecklauf_allein_ueberlebt_das_Angleichen_nicht(string roh)
    {
        Assert.False(Textpruefung.Pruefe(Textpruefung.Normalisiert(roh)).Ok);
    }

    [Theory]
    [InlineData(65_536, true)]
    [InlineData(65_537, false)]
    public void Die_Groesse_zaehlt_in_Byte_nicht_in_Zeichen(int byteZahl, bool erlaubt)
    {
        var text = new string('€', byteZahl / 3) + new string('a', byteZahl % 3);
        Assert.Equal(byteZahl, Encoding.UTF8.GetByteCount(text));

        Assert.Equal(erlaubt, Textpruefung.Pruefe(text).Ok);
    }

    // ---- Sammlungsmarken ----

    [Theory]
    [InlineData("===Name")]
    [InlineData("== = Name")]
    [InlineData(" === Name")]
    [InlineData("=== ")]
    [InlineData("===  \t ")]
    [InlineData("==== Name")]
    public void Ohne_genau_diese_Form_ist_eine_Zeile_keine_Marke(string zeile)
    {
        var teile = Sammlung.Lies(zeile + "\ntext\n");

        Assert.Equal(new Sammlungsteil(null, zeile + "\ntext"), Assert.Single(teile));
    }

    [Theory]
    [InlineData("", 1)]
    [InlineData("\n", 1)]
    [InlineData("=== A", 1)]
    [InlineData("=== A\n=== B", 2)]
    [InlineData("=== A\n\n=== B\n\n=== C\n", 3)]
    public void Leere_Dateien_und_Bloecke_ergeben_leere_Texte(string inhalt, int anzahl)
    {
        var teile = Sammlung.Lies(inhalt);

        Assert.Equal(anzahl, teile.Count);
        Assert.All(teile, t => Assert.Equal(string.Empty, t.Text));
    }

    [Theory]
    [InlineData("=== A\nx\n\n=== B\ny\n", "x")]
    [InlineData("=== A\nx\n=== B\ny\n", "x")]
    [InlineData("=== A\nx\n\n\n=== B\ny\n", "x\n")]
    [InlineData("=== A\nx\n  \n=== B\ny\n", "x\n  ")] // Leerzeichen sind Inhalt, keine Leerzeile
    [InlineData("=== A\n\nx\n\n=== B\ny\n", "\nx")]
    public void Vor_der_naechsten_Marke_faellt_genau_eine_Leerzeile_weg(string inhalt, string text)
    {
        Assert.Equal(text, Sammlung.Lies(inhalt)[0].Text);
    }

    // Alle Texte bis sechs Zeichen aus den Zeichen, die die Marken ausmachen: was maskiert abgelegt wird,
    // kommt wörtlich zurück, mitten in der Sammlung wie an ihrem Ende, und ergibt nie eine zweite Marke.
    [Fact]
    public void Maskiert_abgelegt_kommt_jeder_Text_woertlich_zurueck()
    {
        var texte = Alle("= \\\nx", laenge: 6).Concat(["=== a", "\\=== a", "\\\\=== a", "a\n=== b\n\n", "\n=== "]);

        var falsch = texte.Where(t => !KommtZurueck(t)).Take(5).ToList();

        Assert.Empty(falsch);
    }

    private static bool KommtZurueck(string text)
    {
        var block = "=== n\n" + Sammlung.Maskiert(text) + "\n";
        var amEnde = Sammlung.Lies(block);
        var mitten = Sammlung.Lies(block + "\n=== m\n");
        return amEnde is [var allein] && allein.Text == text && mitten.Count == 2 && mitten[0].Text == text;
    }

    private static IEnumerable<string> Alle(string zeichen, int laenge)
    {
        IEnumerable<string> stufe = [string.Empty];
        var alle = stufe;

        for (var i = 0; i < laenge; i++)
        {
            stufe = stufe.SelectMany(anfang => zeichen, (anfang, z) => anfang + z).ToList();
            alle = alle.Concat(stufe);
        }

        return alle;
    }

    // ---- Platzhalter ----

    [Theory]
    [InlineData(2026, 12, 31, "53")]
    [InlineData(2027, 1, 3, "53")] // Sonntag: noch die letzte Woche des Vorjahres
    [InlineData(2027, 1, 4, "1")]
    [InlineData(2024, 12, 30, "1")] // Montag: schon die erste Woche des Folgejahres
    public void Die_Kalenderwoche_folgt_ISO_ueber_den_Jahreswechsel(int jahr, int monat, int tag, string woche)
    {
        var jetzt = new DateTimeOffset(jahr, monat, tag, 0, 0, 0, TimeSpan.Zero);

        Assert.Equal(woche, Platzhalter.Setze("{kw}", jetzt));
    }

    [Fact]
    public void Datum_und_Uhrzeit_sind_Ortszeit_mit_fuehrenden_Nullen()
    {
        var jetzt = new DateTimeOffset(2027, 1, 5, 0, 7, 59, TimeSpan.FromHours(1));

        var text = Platzhalter.Setze("{datum}|{datum-iso}|{uhrzeit}|{Datum}|{datum }|{datum}", jetzt);

        Assert.Equal("05.01.2027|2027-01-05|00:07|{Datum}|{datum }|05.01.2027", text);
    }

    // ---- {cursor} ----

    [Theory]
    [InlineData("{cursor}abc", "abc", 3)]
    [InlineData("abc{cursor}", "abc", 0)]
    [InlineData("a{cursor}\nb\n", "a\nb\n", 3)] // jeder Umbruch ist ein Schritt
    [InlineData("a{cursor}\tb", "a\tb", 2)]
    [InlineData("[{cursor}👨‍👩‍👧é]", "[👨‍👩‍👧é]", 3)] // Verbindungen zählen einmal
    [InlineData("{cursor}{cursor}x{cursor}", "x", 1)]
    public void Der_Cursor_zaehlt_die_Schritte_hinter_der_ersten_Marke(string vorlage, string erwartet, int schritte)
    {
        var text = Platzhalter.Setze(vorlage, default);

        var plan = Einfuegen.Plane(text, Einfuegeart.Direkt, Ziel.Unbekannt);

        Assert.Equal((erwartet, schritte), (plan.Text, plan.CursorZurueck));
    }

    [Fact]
    public void In_einer_Zeile_zaehlen_die_Schritte_am_zusammengezogenen_Text()
    {
        var text = Platzhalter.Setze("foo(\n    {cursor}\n)", default);

        var plan = Einfuegen.Plane(text, Einfuegeart.EineZeile, Ziel.Unbekannt);

        Assert.Equal(("foo(  )", 2), (plan.Text, plan.CursorZurueck));
    }

    [Theory]
    [InlineData(500, 500)]
    [InlineData(501, 0)]
    public void Hinter_der_Grenze_bleibt_der_Cursor_am_Ende(int dahinter, int schritte)
    {
        var text = Platzhalter.Setze("{cursor}" + new string('x', dahinter), default);

        var plan = Einfuegen.Plane(text, Einfuegeart.Direkt, Ziel.Unbekannt);

        Assert.Equal((dahinter, schritte), (plan.Text.Length, plan.CursorZurueck));
    }

    // ---- Stückelung ----

    // ASCII, Umlaut, Euro, Emoji, Familie, Flagge, Tonwahl, Kombinationszeichen und die Einfüge-Klammern.
    private const string Gemischt = "abü€😀👨‍👩‍👧‍👦🇩🇪👍🏽é\n\t" + KlammerAuf + "x" + KlammerZu;

    public static TheoryData<int> Stueckgroessen() => [.. Enumerable.Range(4, 40), 100, 3000];

    [Theory]
    [MemberData(nameof(Stueckgroessen))]
    public void Stuecke_ergeben_den_Text_bleiben_klein_und_trennen_kein_Zeichen(int hoechstensByte)
    {
        var text = string.Concat(Enumerable.Repeat(Gemischt, 5));
        var grenzen = StringInfo.ParseCombiningCharacters(text).Append(text.Length).ToHashSet();

        var stuecke = Stueckelung.Teile(text, hoechstensByte).ToList();

        Assert.Equal(text, string.Concat(stuecke));
        Assert.All(stuecke, s => Assert.InRange(Encoding.UTF8.GetByteCount(s), 1, hoechstensByte));
        Assert.All(stuecke, s => Assert.False(char.IsLowSurrogate(s[0]) || char.IsHighSurrogate(s[^1])));

        // Getrennt wird mitten in einer Verbindung nur, wenn sie allein in kein Stück passt.
        Assert.All(Schnitte(stuecke).Where(stelle => !grenzen.Contains(stelle)), stelle =>
            Assert.True(Encoding.UTF8.GetByteCount(ZeichenUm(text, stelle)) > hoechstensByte));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(3000, 1)]
    [InlineData(3001, 2)]
    [InlineData(65_536, 22)]
    public void Erst_ueber_3000_Byte_entsteht_ein_zweites_Stueck(int byteZahl, int anzahl)
    {
        Assert.Equal(anzahl, Stueckelung.Teile(new string('a', byteZahl)).Count());
    }

    private static IEnumerable<int> Schnitte(IReadOnlyList<string> stuecke)
    {
        var stelle = 0;
        return stuecke.Take(stuecke.Count - 1).Select(s => stelle += s.Length).ToList();
    }

    private static string ZeichenUm(string text, int stelle)
    {
        var anfaenge = StringInfo.ParseCombiningCharacters(text);
        var von = anfaenge.Last(a => a <= stelle);
        return text.Substring(von, StringInfo.GetNextTextElementLength(text.AsSpan(von)));
    }
}
