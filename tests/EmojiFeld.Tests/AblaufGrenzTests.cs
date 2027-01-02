using System.Text;
using EmojiFeld.Daten;
using EmojiFeld.Dienst;
using EmojiFeld.Kern;
using EmojiFeld.Kern.Ablaeufe;
using EmojiFeld.Kern.Bausteine;
using EmojiFeld.Zeichnen;
using SkiaSharp;
using SkiaSharp.HarfBuzz;

namespace EmojiFeld.Tests;

/// <summary>
/// Abläufe an den Grenzen: beschädigte und übergroße Dateien, eine Freigabendatei in jedem Zustand und eine
/// Vorschau, die auch bei ungewöhnlichen Zeichen alles zeigt. Keine Datei darf den Dienst zu Fall bringen.
/// </summary>
public sealed class AblaufGrenzTests : IDisposable
{
    private const UnixFileMode Lesen = UnixFileMode.UserRead | UnixFileMode.UserExecute;
    private const UnixFileMode Alles = Lesen | UnixFileMode.UserWrite;

    private readonly string _ordner = Directory.CreateTempSubdirectory("ef-ablauf-").FullName;
    private readonly List<string> _warnungen = [];

    public void Dispose()
    {
        // Ein Fall nimmt Rechte weg: zurückgeben, sonst bleibt der Ordner liegen. Den Fall gibt es nur mit Modi.
        if (!OperatingSystem.IsWindows())
        {
            foreach (var ordner in Directory.EnumerateDirectories(_ordner, "*", SearchOption.AllDirectories))
            {
                File.SetUnixFileMode(ordner, Alles);
            }
        }

        Directory.Delete(_ordner, recursive: true);
    }

    private string Daten => Path.Combine(_ordner, "daten");

    private string Freigaben => Path.Combine(_ordner, "state", "freigaben.json");

    private void Schreibe(string relativ, string inhalt)
    {
        var pfad = Path.Combine(Daten, "bausteine", relativ);
        Directory.CreateDirectory(Path.GetDirectoryName(pfad)!);
        File.WriteAllText(pfad, inhalt);
    }

    private Bausteinverzeichnis Verzeichnis() => new(Daten, pfad => pfad, _warnungen.Add, mitAblaeufen: true);

    // ---- Liste und Fußzeile ----

    [Theory]
    [InlineData("text \"kurz\"", "tippe „kurz“")]
    [InlineData("pause 1500\ntext \"x\"", "warte 1,5 s")]
    [InlineData("taste strg+s", "⚠ Strg+S")]
    public void Der_Auszug_eines_Ablaufs_ist_sein_erster_Schritt(string inhalt, string auszug)
    {
        Schreibe("a.ablauf", inhalt);

        var baustein = Verzeichnis().Lies().Finde("ablauf:a.ablauf")!;

        Assert.Equal(auszug, baustein.Auszug);
    }

    [Fact]
    public void Der_Auszug_eines_langen_ersten_Schritts_ist_gekuerzt_wie_bei_Texten()
    {
        Schreibe("a.ablauf", $"text \"{new string('x', 20_000)}\"");

        var baustein = Verzeichnis().Lies().Finde("ablauf:a.ablauf")!;

        Assert.InRange(baustein.Auszug.Length, 1, 81);
    }

    // ---- Keine Datei bringt das Lesen zu Fall ----

    private static readonly string[] Zeilen =
        ["=== a", "=== b", "=== ", "===", " === c", "\\=== d", "", "text \"x\"", "springe"];

    // Marken, Beinahe-Marken und Umbrüche am Ende in jeder Folge: Teile und Zeilennummern müssen zusammenpassen.
    [Fact]
    public void Jede_Folge_aus_Marken_und_Zeilen_laesst_sich_lesen()
    {
        var folgen = new List<string> { string.Empty };

        for (var laenge = 1; laenge <= 3; laenge++)
        {
            folgen.AddRange(folgen.Where(f => f.Split('\u0001').Length == laenge - 1 || (laenge == 1 && f.Length == 0))
                .SelectMany(f => Zeilen.Select(z => laenge == 1 ? z + "\u0001" : f + z + "\u0001"))
                .ToList());
        }

        var nummer = 0;

        foreach (var folge in folgen.Distinct())
        {
            var mit = folge.Replace('\u0001', '\n');
            Schreibe($"f{nummer++}.ablauf", mit);
            Schreibe($"f{nummer++}.ablauf", mit.TrimEnd('\n'));
        }

        var verzeichnis = Verzeichnis();
        var bestand = verzeichnis.Lies();

        var ablaeufe = bestand.Bausteine.Values.Where(b => b.Herkunft == Herkunft.Ablauf).ToList();
        Assert.True(ablaeufe.Count >= nummer);
        Assert.All(ablaeufe, b =>
        {
            var gelesen = verzeichnis.LiesAblauf(b);
            Assert.Equal(b.Grund, gelesen.Ok ? null : gelesen.Fehler);
        });
    }

    // Die Meldung nennt die Zeile, nie ihren Inhalt: in einem Ablauf steht, was niemand im Protokoll lesen soll.
    [Fact]
    public void Zufaellige_Zeilen_werden_abgelehnt_ohne_Absturz_und_ohne_ihren_Inhalt_zu_nennen()
    {
        const string Geheim = "Zq7Geheim";
        string[] teile =
        [
            "text ", "taste ", "pause ", "takt ", "wiederhole ", "stopp ", "klick ", "\"", " ", "\t", "+", "strg+",
            "meta+", "-1", "0", "99999999999", "=== ", "#", "\u0000", "\r", "\u202e", "\ud83d\ude00", "é", Geheim,
        ];
        var zufall = new Random(4711);

        for (var lauf = 0; lauf < 20_000; lauf++)
        {
            var inhalt = string.Join('\n', Enumerable.Range(0, zufall.Next(1, 4)).Select(_ =>
                string.Concat(Enumerable.Range(0, zufall.Next(0, 6)).Select(_ => teile[zufall.Next(teile.Length)]))));

            var ergebnis = Ablaufleser.Lies(inhalt);

            if (!ergebnis.Ok)
            {
                Assert.DoesNotContain(Geheim, ergebnis.Fehler, StringComparison.OrdinalIgnoreCase);
            }
        }
    }

    [Theory]
    [InlineData(new byte[] { 0x74, 0x65, 0x78, 0x74, 0x20, 0x22, 0xFF, 0x22 }, "UTF-8")]
    [InlineData(new byte[0], "Noch keine Schritte")]
    public void Eine_Datei_ohne_lesbaren_Ablauf_steht_mit_ihrem_Grund_in_der_Liste(byte[] inhalt, string grund)
    {
        Directory.CreateDirectory(Path.Combine(Daten, "bausteine"));
        File.WriteAllBytes(Path.Combine(Daten, "bausteine", "a.ablauf"), inhalt);
        var verzeichnis = Verzeichnis();

        var baustein = verzeichnis.Lies().Finde("ablauf:a.ablauf")!;

        Assert.Contains(grund, baustein.Grund, StringComparison.Ordinal);
        Assert.Contains(grund, verzeichnis.LiesAblauf(baustein).Fehler, StringComparison.Ordinal);
    }

    [Fact]
    public void Wird_die_Datei_nach_dem_Auflisten_unlesbar_nennt_der_Start_den_Grund()
    {
        Schreibe("a.ablauf", "text \"a\"");
        var verzeichnis = Verzeichnis();
        var baustein = verzeichnis.Lies().Finde("ablauf:a.ablauf")!;
        File.WriteAllBytes(Path.Combine(Daten, "bausteine", "a.ablauf"), [0xFF, 0xFE, 0x00]);

        var gelesen = verzeichnis.LiesAblauf(baustein);

        Assert.False(gelesen.Ok);
        Assert.Contains("UTF-8", gelesen.Fehler, StringComparison.Ordinal);
    }

    [Fact]
    public void Verschwindet_die_Marke_nach_dem_Auflisten_laeuft_nichts_anderes_an_ihrer_Stelle()
    {
        Schreibe("a.ablauf", "=== Eins\ntext \"1\"\n=== Zwei\ntext \"2\"\n");
        var verzeichnis = Verzeichnis();
        var zwei = verzeichnis.Lies().Finde("ablauf:a.ablauf#Zwei")!;

        Schreibe("a.ablauf", "=== Eins\ntext \"1\"\n=== Drei\ntext \"3\"\n");

        Assert.Contains("nicht mehr", verzeichnis.LiesAblauf(zwei).Fehler, StringComparison.Ordinal);
    }

    // ---- Freigaben ----

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("""{ "fassung": "1" }""")]
    [InlineData("""{ "freigaben": {} }""")]
    [InlineData("""{ "freigaben": null }""")]
    [InlineData("""{ "freigaben": [ null, {}, { "ablauf": "ablauf:a" } ] }""")]
    [InlineData("""{ "freigaben": [ { "ablauf": null, "inhalt": null, "programm": null } ] }""")]
    public void Keine_Form_der_Freigabendatei_gibt_frei_oder_wirft(string inhalt)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Freigaben)!);
        File.WriteAllText(Freigaben, inhalt);
        var freigaben = new FreigabenDatei(Freigaben, _warnungen.Add);

        var gilt = freigaben.Gilt("ablauf:a", "abc", "kate");
        freigaben.Entziehe("ablauf:b");

        Assert.False(gilt);
    }

    [LinuxFact(Braucht.Rechtebits)]
    public void Eine_unlesbare_Freigabendatei_gibt_nichts_frei_und_bleibt_wie_sie_ist()
    {
        new FreigabenDatei(Freigaben, _warnungen.Add).Erteile("ablauf:a", "abc", "kate");
        var vorher = File.ReadAllText(Freigaben);
        File.SetUnixFileMode(Freigaben, UnixFileMode.None);
        var freigaben = new FreigabenDatei(Freigaben, _warnungen.Add);

        var gilt = freigaben.Gilt("ablauf:a", "abc", "kate");
        freigaben.Erteile("ablauf:b", "abc", "kate");
        freigaben.Entziehe("ablauf:a");
        File.SetUnixFileMode(Freigaben, UnixFileMode.UserRead | UnixFileMode.UserWrite);

        Assert.False(gilt);
        Assert.Equal(vorher, File.ReadAllText(Freigaben));
        Assert.Contains(_warnungen, w => w.Contains("nicht lesbar", StringComparison.Ordinal));
    }

    [LinuxFact(Braucht.Rechtebits)]
    public void Laesst_sich_die_Freigabe_nicht_speichern_warnt_es_nur()
    {
        var ordner = Directory.CreateDirectory(Path.GetDirectoryName(Freigaben)!).FullName;
        var freigaben = new FreigabenDatei(Freigaben, _warnungen.Add);
        new FreigabenDatei(Freigaben, _warnungen.Add).Erteile("ablauf:a", "abc", "kate");
        File.SetUnixFileMode(ordner, Lesen);

        freigaben.Erteile("ablauf:b", "abc", "kate");

        Assert.False(freigaben.Gilt("ablauf:b", "abc", "kate"));
        Assert.True(freigaben.Gilt("ablauf:a", "abc", "kate"));
        Assert.Contains(_warnungen, w => w.StartsWith("Freigaben nicht speicherbar", StringComparison.Ordinal));
    }

    [LinuxFact(Braucht.Rechtebits)]
    public void Laesst_sich_Beschaedigtes_nicht_beiseitelegen_wird_es_nicht_ueberschrieben()
    {
        var ordner = Directory.CreateDirectory(Path.GetDirectoryName(Freigaben)!).FullName;
        File.WriteAllText(Freigaben, "{ kaputt");
        File.SetUnixFileMode(ordner, Lesen);
        var freigaben = new FreigabenDatei(Freigaben, _warnungen.Add);

        freigaben.Erteile("ablauf:a", "abc", "kate");

        Assert.Equal("{ kaputt", File.ReadAllText(Freigaben));
        Assert.Contains(_warnungen, w => w.Contains("nicht beiseitelegen", StringComparison.Ordinal));
    }

    // ---- Neuer Ablauf ----

    private (Bausteinverzeichnis Verzeichnis, Bausteinablage Ablage) Beide()
    {
        var verzeichnis = Verzeichnis();
        verzeichnis.Lies();
        return (verzeichnis, new Bausteinablage(verzeichnis, _warnungen.Add));
    }

    [Fact]
    public void Ist_die_eigene_Ablaufdatei_ohne_Marke_bleibt_sie_und_es_entsteht_die_zweite()
    {
        Schreibe("Abläufe.ablauf", "text \"mein\"\n");

        var neu = Beide().Ablage.LegeAnAblauf("Neu", null);

        Assert.Equal("ablauf:Abläufe 2.ablauf#Neu", neu.Wert);
        Assert.Equal("text \"mein\"\n", File.ReadAllText(Path.Combine(Daten, "bausteine", "Abläufe.ablauf")));
    }

    [Fact]
    public void Sind_alle_eigenen_Ablaufdateien_ohne_Marke_nennt_es_den_Grund()
    {
        Schreibe("Abläufe.ablauf", "text \"1\"\n");

        foreach (var i in Enumerable.Range(2, 98))
        {
            Schreibe($"Abläufe {i}.ablauf", "text \"x\"\n");
        }

        var neu = Beide().Ablage.LegeAnAblauf("Neu", null);

        Assert.Contains("Abläufe", neu.Fehler, StringComparison.Ordinal);
    }

    [Fact]
    public void Neben_einem_Ablauf_einer_Sammlung_entsteht_der_neue_in_derselben_Datei()
    {
        Schreibe("Büro.ablauf", "=== A\ntext \"a\"\n");
        var (verzeichnis, ablage) = Beide();

        var neu = ablage.LegeAnAblauf("B", verzeichnis.Lies().Finde("ablauf:Büro.ablauf#A"));

        Assert.Equal("ablauf:Büro.ablauf#B", neu.Wert);
        Assert.Equal(2, verzeichnis.Lies().Bausteine.Values.Count(b => b.Herkunft == Herkunft.Ablauf));
    }

    [Fact]
    public void Die_Stoppart_Taste_wird_ausdruecklich_gemerkt()
    {
        Schreibe("a.ablauf", "stopp esc\ntext \"a\"\n");
        var (verzeichnis, ablage) = Beide();

        Assert.True(ablage.Stelle("ablauf:a.ablauf", new Angaben { Stopp = Stoppart.Taste }).Ok);

        Assert.Equal(Stoppart.Taste, verzeichnis.Lies().Finde("ablauf:a.ablauf")!.Angaben.Stopp);
    }

    // ---- Vorschau: was gesendet wird, ist zu lesen ----

    private static readonly Optionen Vorgaben = Zeichenvorgaben.Neu();

    private static byte[] Vorschaubild(Feldzeichner zeichner, string text)
    {
        var ablauf = new Ablauf([new Textschritt(text, 0)], 1, Stoppart.Taste);
        var zeilen = zeichner.UmbrecheGenau(Ablaufbeschreibung.Schritt(ablauf.Schritte[0]).Text)
            .Select(z => new Ablaufzeile(z)).ToList();
        Assert.True(zeilen.Count <= zeichner.Vorschauzeilen, "der Fall passt nicht mehr auf eine Seite");
        return zeichner.ZeichneBlatt(new Ablaufvorschau(
            new Baustein("ablauf:a", "a", "", Herkunft.Ablauf), ablauf, Ziel.Unbekannt, false, zeilen,
            zeichner.Vorschauzeilen), 1).Pixel;
    }

    private static void EndeIstZuLesen(string davor)
    {
        using var zeichner = Feldzeichner.Aus(Vorgaben.Mass(), Vorgaben.EmojiSchriftPfad).Wert!;

        Assert.NotEqual(Vorschaubild(zeichner, davor + " ; MMMM"), Vorschaubild(zeichner, davor + " ; WWWW"));
    }

    [Theory]
    [InlineData("\uFDFD", 20)] // eine Spalte, sehr breit gezeichnet
    [InlineData("\u2E3B", 40)] // Drei-Geviert-Strich
    [InlineData("\U00012219", 40)] // Keilschrift
    [InlineData("\uA9C4", 60)]
    [InlineData("\u0BF5", 60)]
    [InlineData("\u05D0\u0627", 60)] // von rechts nach links
    [InlineData("\u0915\u094D\u0937", 60)]
    [InlineData("👨‍👩‍👧‍👦 ", 30)]
    [InlineData("a\uFF9E\uFF9E\uFF9E\uFF9E", 20)]
    public void Hinter_ungewoehnlichen_Zeichen_bleibt_das_Ende_des_Schritts_zu_lesen(string zeichen, int mal) =>
        EndeIstZuLesen(string.Concat(Enumerable.Repeat(zeichen, mal)));

    [Fact]
    public void Eine_lange_verbundene_Zeichenkette_wird_nicht_rechts_abgeschnitten()
    {
        using var zeichner = Feldzeichner.Aus(Vorgaben.Mass(), Vorgaben.EmojiSchriftPfad).Wert!;
        var kette = string.Concat(Enumerable.Repeat("‼\u200D", 90));

        Assert.NotEqual(Vorschaubild(zeichner, kette + "‼"), Vorschaubild(zeichner, kette + "⁉"));
    }

    private static string Beschrieben(string zeichen) =>
        Ablaufbeschreibung.Schritt(new Textschritt("a" + zeichen + "b", 0)).Text;

    [Theory]
    [InlineData("\u00AD", "U+00AD")]
    [InlineData("\u061C", "U+061C")]
    [InlineData("\u200B", "U+200B")]
    [InlineData("\u200F", "U+200F")]
    [InlineData("\u2060", "U+2060")]
    [InlineData("\uFEFF", "U+FEFF")]
    [InlineData("\U000E0041", "U+E0041")] // unsichtbare „Etiketten“, mit denen sich Text schmuggeln lässt
    public void Unsichtbare_Formatzeichen_werden_in_der_Vorschau_benannt(string zeichen, string name) =>
        Assert.Contains("‹" + name + "›", Beschrieben(zeichen), StringComparison.Ordinal);

    [Theory]
    [InlineData("\u034F", "U+034F")]
    [InlineData("\u115F", "U+115F")]
    [InlineData("\u3164", "U+3164")]
    [InlineData("\uFE00", "U+FE00")]
    [InlineData("\U000E0100", "U+E0100")]
    public void Auch_andere_unsichtbare_Zeichen_werden_benannt(string zeichen, string name) =>
        Assert.Contains("‹" + name + "›", Beschrieben(zeichen), StringComparison.Ordinal);

    // Jedes Zeichen, für das Unicode keine Darstellung vorsieht, nicht nur die bekannten Beispiele.
    [Fact]
    public void Kein_ignorierbares_Zeichen_bleibt_unbenannt()
    {
        var ignorierbare = Enumerable.Range(0, 0x110000).Where(Rune.IsValid).Select(c => new Rune(c))
            .Where(Unsichtbares.IstIgnorierbar).ToList();

        Assert.Equal(4174, ignorierbare.Count);
        Assert.All(ignorierbare, r => Assert.Equal($"a‹U+{r.Value:X4}›b", Unsichtbares.Benenne($"a{r}b")));
    }

    [Theory]
    [InlineData("a\u00A0b", "a‹U+00A0›b")] // sieht wie ein Leerzeichen aus, trennt in der Konsole aber nicht
    [InlineData("a\u2003\u202F\u3000b", "a‹U+2003›‹U+202F›‹U+3000›b")]
    [InlineData("a\u200Db", "a‹U+200D›b")]
    [InlineData("😀\u200D", "😀‹U+200D›")]
    [InlineData("\u200D😀", "‹U+200D›😀")]
    [InlineData("😀\u200D\u200D😀", "😀‹U+200D›‹U+200D›😀")]
    [InlineData("a\uFE0F", "a‹U+FE0F›")]
    [InlineData("❤\uFE0F\uFE0F", "❤\uFE0F‹U+FE0F›")]
    [InlineData("x\u0301\u0302\u0303\u0304\u0305\u0306", "x\u0301\u0302\u0303\u0304‹U+0305›\u0306")]
    [InlineData("a b é ß € \u05D0 \u0915\u094D\u0937", "a b é ß € \u05D0 \u0915\u094D\u0937")]
    public void Nur_was_zu_sehen_ist_steht_ohne_Namen_da(string text, string gezeigt) =>
        Assert.Equal(gezeigt, Unsichtbares.Benenne(text));

    [Theory]
    [InlineData("taste \u3164", "‹U+3164›")]
    [InlineData("taste \u200B", "‹U+200B›")]
    [InlineData("taste strg+\u034F", "‹U+034F›")]
    [InlineData("taste \U000E0100", "‹U+E0100›")]
    public void Auch_eine_unsichtbare_Taste_wird_benannt(string zeile, string name) =>
        Assert.Contains(name, Ablaufbeschreibung.Schritt(Ablaufleser.Lies(zeile).Wert!.Schritte[0]).Text,
            StringComparison.Ordinal);

    [Theory]
    [InlineData("👨\u200D👩")]
    [InlineData("❤\uFE0F")]
    [InlineData("1\uFE0F\u20E3")]
    [InlineData("👩\U0001F3FD\u200D💻")]
    [InlineData("🏳\uFE0F\u200D🌈")]
    public void Die_Verbinder_der_Emojis_bleiben_unbenannt(string emoji) =>
        Assert.DoesNotContain("‹U+", Beschrieben(emoji), StringComparison.Ordinal);

    // Ein Zeichen ohne eigene Regel, das die Schrift leer malt (Braille ohne Punkte).
    [Fact]
    public void Was_die_Schrift_leer_malt_wird_benannt()
    {
        using var zeichner = Feldzeichner.Aus(Vorgaben.Mass(), Vorgaben.EmojiSchriftPfad).Wert!;

        var zeilen = zeichner.UmbrecheGenau("a\u2800b 👨\u200D👩 c");

        Assert.Equal("a‹U+2800›b 👨\u200D👩 c", string.Concat(zeilen));
    }

    [Fact]
    public void Eine_lange_verbundene_Kette_geht_beim_Umbrechen_nicht_verloren()
    {
        using var zeichner = Feldzeichner.Aus(Vorgaben.Mass(), Vorgaben.EmojiSchriftPfad).Wert!;
        var kette = string.Concat(Enumerable.Repeat("‼\u200D", 90)) + "‼";

        var zeilen = zeichner.UmbrecheGenau(kette);

        Assert.True(zeilen.Count > 1);
        Assert.Equal(kette, Vorschautext.OhneEinzug(zeilen));
    }

    // Ohne das Wort auf dem Knopf sieht niemand, ob Enter startet oder erst freigibt.
    [Theory]
    [InlineData(4)]
    [InlineData(10)]
    public void Der_Startknopf_unterscheidet_Freigeben_von_Starten_auch_im_schmalen_Feld(int spalten)
    {
        var mass = Vorgaben.Mass() with { Raster = new Rastermass(spalten, 6) };
        using var zeichner = Feldzeichner.Aus(mass, Vorgaben.EmojiSchriftPfad).Wert!;
        var knopf = mass.Ablaufplaetze().First().Feld;
        var ablauf = new Ablauf([new Textschritt("x", 0)], 1, Stoppart.Taste);
        byte[] Ausschnitt(bool freigegeben)
        {
            var bild = zeichner.ZeichneBlatt(new Ablaufvorschau(
                new Baustein("ablauf:a", "a", "", Herkunft.Ablauf), ablauf, Ziel.Unbekannt, freigegeben,
                [new Ablaufzeile("x")], zeichner.Vorschauzeilen), 1);
            return Enumerable.Range(knopf.Y, knopf.Hoehe).SelectMany(
                y => bild.Pixel.AsSpan(((y * bild.Breite) + knopf.X) * 4, knopf.Breite * 4).ToArray()).ToArray();
        }

        Assert.NotEqual(Ausschnitt(false), Ausschnitt(true));
    }

    // Die Zeile sagt, wo der Ablauf falsch ist; die Fußzeile gehört hier dem ersten Eintrag.
    [Theory]
    [InlineData("Zeile 3: unbekannte Taste", "Zeile 4: unbekannte Taste", false)]
    [InlineData("Zeile 3: unbekannte Taste", "Zeile 3: Steuerzeichen", true)]
    [InlineData("Datei nicht lesbar: a", "Die Datei ist zu groß.", true)]
    public void Die_Liste_nennt_bei_einem_fehlerhaften_Ablauf_nur_die_Zeile(string einer, string anderer, bool gleich)
    {
        using var zeichner = Feldzeichner.Aus(Vorgaben.Mass(), Vorgaben.EmojiSchriftPfad).Wert!;
        var mass = Vorgaben.Mass();
        var erster = new Baustein("ablauf:a", "a", "", Herkunft.Ablauf) { Zeilen = 1, Auszug = "x" };
        byte[] Zeile(string grund)
        {
            var kaputt = new Baustein("ablauf:b", "b", "", Herkunft.Ablauf) { Grund = grund };
            var ansicht = new Ansicht(Ansichtsart.Bausteine, [new Abschnitt("x", "x", [erster, kaputt], 1)]);
            var auswahl = Auswahl.Oeffne([ansicht], mass.Raster);
            var feld = mass.Ordne(auswahl).Single(p => p.Art == Zielart.Eintrag && p.Index == 1).Feld;
            var bild = zeichner.Zeichne(auswahl, Verlauf.Leer, 1);
            return Enumerable.Range(feld.Y, feld.Hoehe).SelectMany(
                y => bild.Pixel.AsSpan(((y * bild.Breite) + feld.X) * 4, feld.Breite * 4).ToArray()).ToArray();
        }

        Assert.Equal(gleich, Zeile(einer).AsSpan().SequenceEqual(Zeile(anderer)));
    }

    private static byte[] Vorschaubild(
        Feldzeichner zeichner, Rechteck ausschnitt, IReadOnlyList<Ablaufzeile> zeilen, bool gerollt = false)
    {
        var vorschau = new Ablaufvorschau(
            new Baustein("ablauf:a", "a", "", Herkunft.Ablauf),
            new Ablauf([new Textschritt("x", 0)], 1, Stoppart.Taste),
            Ziel.Unbekannt, false, zeilen, zeichner.Vorschauzeilen);
        var bild = zeichner.ZeichneBlatt(gerollt ? vorschau.Rolle(1000).Rolle(-1000) : vorschau, 1);
        return Enumerable.Range(ausschnitt.Y, ausschnitt.Hoehe).SelectMany(
            y => bild.Pixel.AsSpan(((y * bild.Breite) + ausschnitt.X) * 4, ausschnitt.Breite * 4).ToArray()).ToArray();
    }

    // Der graue Knopf allein erklärt sich nicht: solange das Ende fehlt, steht der Grund darunter.
    [Fact]
    public void Solange_das_Ende_nicht_zu_sehen_war_sagt_die_Vorschau_warum()
    {
        using var zeichner = Feldzeichner.Aus(Vorgaben.Mass(), Vorgaben.EmojiSchriftPfad).Wert!;
        var warnzeile = Vorgaben.Mass().Warnzeile;
        var lang = Enumerable.Range(0, 40).Select(i => new Ablaufzeile($"{i}")).ToList();

        var vorher = Vorschaubild(zeichner, warnzeile, lang);
        var nachher = Vorschaubild(zeichner, warnzeile, lang, gerollt: true);

        Assert.NotEqual(vorher, nachher);
        Assert.Equal(Vorschaubild(zeichner, warnzeile, [new Ablaufzeile("0")]), nachher);
    }

    [Fact]
    public void Ein_gefaehrlicher_Schritt_ist_farblich_hervorgehoben()
    {
        using var zeichner = Feldzeichner.Aus(Vorgaben.Mass(), Vorgaben.EmojiSchriftPfad).Wert!;
        var text = Vorgaben.Mass().Textfeld;

        Assert.NotEqual(
            Vorschaubild(zeichner, text, [new Ablaufzeile("⚠ Enter", Wichtig: true)]),
            Vorschaubild(zeichner, text, [new Ablaufzeile("⚠ Enter", Wichtig: false)]));
    }

    // Die Vorschau eines Ablaufs an der Obergrenze: verschiedene Zeichen kosten je eine Ersatzschrift-Suche.
    [Fact]
    public void Eine_Vorschau_aus_lauter_verschiedenen_Zeichen_bleibt_unter_der_Frist_des_Wachhunds()
    {
        using var zeichner = Feldzeichner.Aus(Vorgaben.Mass(), Vorgaben.EmojiSchriftPfad).Wert!;
        var text = new StringBuilder();

        for (var zeichen = 0x4E00; zeichen < 0x4E00 + 16_000; zeichen++)
        {
            text.Append((char)zeichen);
        }

        var uhr = System.Diagnostics.Stopwatch.StartNew();
        var zeilen = zeichner.UmbrecheGenau(text.ToString());

        Assert.Equal(text.ToString(), Vorschautext.OhneEinzug(zeilen));
        var dauer = uhr.Elapsed;
        Assert.True(dauer < Zusammenbau.Haengefrist,
            dauer < Zusammenbau.Haengefrist ? string.Empty : Zeitbericht(zeichner, text.ToString(), dauer));
    }

    // Nur wenn die Frist reißt: wo die Zeit bleibt. Der zweite Durchlauf hat alle Ersatzschriften schon. Danach je eine
    // Zeile für die Teile der Arbeit, jeder für sich über dieselben Zeichen.
    private static string Zeitbericht(Feldzeichner zeichner, string text, TimeSpan dauer)
    {
        var uhr = System.Diagnostics.Stopwatch.StartNew();
        zeichner.UmbrecheGenau(text);
        var nochmal = uhr.ElapsedMilliseconds;
        uhr.Restart();
        var gefunden = text.Take(200).Select(zeichen => SKFontManager.Default.MatchCharacter(zeichen))
            .OfType<SKTypeface>().ToList();
        var suchen = uhr.ElapsedMilliseconds;

        var kopf = $"{dauer.TotalMilliseconds:F0} ms, zweiter Durchlauf {nochmal} ms; 200 Suchen {suchen} ms, "
            + $"{gefunden.Distinct().Count()} Objekte, Familien: {string.Join(", ", gefunden.Select(s => s.FamilyName).Distinct())}";

        var zeilen = Teilzeiten(text);

        // Zum Schluss zweimal der ganze Umbruch am vorhandenen Zeichner: der zweite Wert ist warm und entsteht unter
        // denselben Bedingungen wie die Zeilen davor.
        foreach (var mal in (int[])[1, 2])
        {
            zeilen.Add(Messe($"Umbruch am Ende, {mal}. Mal", 1, _ => i => zeichner.UmbrecheGenau(text)));
        }

        return string.Join('\n', zeilen.Prepend(kopf));
    }

    // So lange läuft eine Messung höchstens: auch alle zusammen bleiben unter der Hänge-Grenze des Testlaufs.
    private static readonly TimeSpan Messgrenze = TimeSpan.FromSeconds(10);

    // Was nach Glyphen zwischengespeichert wird, misst „kalt“ mit einer sonst unbenutzten Schriftgröße; wo die Größe fest
    // ist (MaltNichts), wird der Speicher vorher geleert. Was das System selbst behält, bleibt in beiden Fällen.
    private static List<string> Teilzeiten(string text)
    {
        var zeichen = text.Select(c => c.ToString()).ToArray();
        var arten = new Lazy<SKTypeface[]>(() => Ersatzschriften(text));
        var zeilen = new List<string>
        {
            Messe("Umbruch neu, Glyphen-Speicher geleert", 1, offen =>
            {
                var neu = Feldzeichner.Aus(Vorgaben.Mass(), Vorgaben.EmojiSchriftPfad).Wert!;
                offen.Add(neu);
                SKGraphics.PurgeFontCache();
                return _ => neu.UmbrecheGenau(text);
            }),
        };

        // MaltNichts für jedes Zeichen, dann noch einmal am selben Objekt.
        using var leer = new Textsatz(Schriftbild.Festschrift(), eingehegt: true);
        SKGraphics.PurgeFontCache();

        foreach (var lauf in (string[])["kalt", "erneut"])
        {
            zeilen.Add(Messe($"MaltNichts {lauf}", text.Length, _ => i => leer.MaltNichts(new Rune(text[i]))));
        }

        using var breite = new Textsatz(Schriftbild.Festschrift(), eingehegt: true);

        foreach (var lauf in (string[])["kalt", "warm"])
        {
            zeilen.Add(Messe($"Breite je Zeichen {lauf}", text.Length, _ => i => breite.Breite(zeichen[i], 12.31f)));
        }

        zeilen.Add(Messe("GetGlyphWidths ohne Tintenkästen", text.Length, offen => Glyphenbreiten(12.47f, false, offen)));
        zeilen.Add(Messe("GetGlyphWidths mit Tintenkästen", text.Length, offen => Glyphenbreiten(12.53f, true, offen)));
        zeilen.Add(Messe("SKShaper.Shape je Zeichen", text.Length, offen =>
        {
            var schriften = JeArt(arten.Value, 12.61f, offen);
            var former = schriften.Keys.ToDictionary(art => art, art => new SKShaper(art));
            offen.AddRange(former.Values);
            return i => former[arten.Value[i]].Shape(zeichen[i], schriften[arten.Value[i]]);
        }));
        zeilen.Add(Messe("new SKFont je Zeichen", text.Length, _ =>
        {
            var art = arten.Value;
            return i => Messschrift(art[i], 12.7f).Dispose();
        }));

        return zeilen;

        Action<int> Glyphenbreiten(float grad, bool mitKaesten, List<IDisposable> offen)
        {
            var schriften = JeArt(arten.Value, grad, offen);
            var glyphen = text.Select((c, i) => schriften[arten.Value[i]].GetGlyph(c)).ToArray();
            var weiten = new float[1];
            var kaesten = new SKRect[mitKaesten ? 1 : 0];
            return i => schriften[arten.Value[i]].GetGlyphWidths(glyphen.AsSpan(i, 1), weiten, kaesten);
        }
    }

    // Wie beim Setzen: die zuletzt gefundene Schrift, solange sie das Zeichen kennt, sonst eine neue Suche.
    private static SKTypeface[] Ersatzschriften(string text)
    {
        var arten = new SKTypeface[text.Length];
        var art = SKTypeface.Default;

        for (var i = 0; i < text.Length; i++)
        {
            using var probe = Messschrift(art, 12);

            if (!probe.ContainsGlyph(text[i]))
            {
                art = SKFontManager.Default.MatchCharacter(text[i]) ?? art;
            }

            arten[i] = art;
        }

        return arten;
    }

    private static Dictionary<SKTypeface, SKFont> JeArt(SKTypeface[] arten, float grad, List<IDisposable> offen)
    {
        var schriften = arten.Distinct().ToDictionary(art => art, art => Messschrift(art, grad));
        offen.AddRange(schriften.Values);
        return schriften;
    }

    // Mit den Einstellungen, mit denen gesetzt wird.
    private static SKFont Messschrift(SKTypeface art, float grad) =>
        new(art, grad) { Edging = SKFontEdging.Antialias, Subpixel = true };

    // Eine Messung: der Aufbau zählt nicht mit. Wirft sie, nennt die Zeile den Ausnahmetyp, und die übrigen laufen.
    private static string Messe(string name, int anzahl, Func<List<IDisposable>, Action<int>> aufbau)
    {
        var offen = new List<IDisposable>();

        try
        {
            var schritt = aufbau(offen);
            var uhr = System.Diagnostics.Stopwatch.StartNew();
            var fertig = 0;

            while (fertig < anzahl && uhr.Elapsed < Messgrenze)
            {
                schritt(fertig++);
            }

            var abbruch = fertig < anzahl ? $", abgebrochen nach {fertig} von {anzahl}" : string.Empty;
            return $"{name}: {uhr.Elapsed.TotalMilliseconds:F0} ms{abbruch}";
        }
        catch (Exception fehler)
        {
            return $"{name}: {fehler.GetType().Name}";
        }
        finally
        {
            offen.ForEach(o => o.Dispose());
        }
    }

    // ---- Nichts Langes hält die Ereignisschleife auf (der Wachhund erlaubt 2 s) ----

    private static readonly TimeSpan Weit_darunter = Zusammenbau.Haengefrist * 0.75; // auch auf einem belasteten Rechner

    private static Auswahl Liste(Baustein baustein) => Auswahl.Oeffne(
        [new Ansicht(Ansichtsart.Bausteine, [new Abschnitt("x", "x", [baustein], 1)])], Vorgaben.Mass().Raster);

    [Fact]
    public void Ein_Ablauf_an_der_Obergrenze_haelt_Liste_Favorit_und_Vorschau_nicht_auf()
    {
        var schritt = new string('x', 65_000);
        Schreibe("a.ablauf", $"text \"{schritt}\"");
        var verzeichnis = Verzeichnis();
        var baustein = verzeichnis.Lies().Finde("ablauf:a.ablauf")!;
        using var zeichner = Feldzeichner.Aus(Vorgaben.Mass(), Vorgaben.EmojiSchriftPfad).Wert!;
        var uhr = System.Diagnostics.Stopwatch.StartNew();

        zeichner.Zeichne(Liste(baustein), Verlauf.Leer, 1);
        zeichner.Zeichne(Liste(baustein), Verlauf.Leer.Hefte(baustein.Schluessel), 1);
        var ablauf = verzeichnis.LiesAblauf(baustein).Wert!;
        var zeilen = Ablaufbeschreibung.Von(ablauf, Ziel.Unbekannt, TimeSpan.Zero)
            .SelectMany(z => zeichner.UmbrecheGenau(z.Text).Select(teil => z with { Text = teil })).ToList();
        zeichner.ZeichneBlatt(new Ablaufvorschau(
            baustein, ablauf, Ziel.Unbekannt, false, zeilen, zeichner.Vorschauzeilen), 1);

        Assert.True(uhr.Elapsed < Weit_darunter, $"{uhr.ElapsedMilliseconds} ms");
        Assert.Contains(schritt, Vorschautext.OhneEinzug(zeilen.Select(z => z.Text)), StringComparison.Ordinal);
    }

    // Fußzeile (Grund, Meldung), Name in der Zeile und der umbrochene Hinweis im Tastenbild.
    [Theory]
    [InlineData("x")]
    [InlineData("Wort ")]
    [InlineData("\u200B")]
    [InlineData("\u0301")]
    public void Auch_andere_sehr_lange_Zeichenketten_sind_rasch_gezeichnet(string stueck)
    {
        var lang = string.Concat(Enumerable.Repeat(stueck, 100_000 / stueck.Length));
        using var zeichner = Feldzeichner.Aus(Vorgaben.Mass(), Vorgaben.EmojiSchriftPfad).Wert!;
        var baustein = new Baustein("ablauf:a", lang, "", Herkunft.Ablauf) { Grund = lang };
        var uhr = System.Diagnostics.Stopwatch.StartNew();

        zeichner.Zeichne(Liste(baustein), Verlauf.Leer, 1);
        zeichner.Zeichne(Liste(baustein), Verlauf.Leer, 1, lang);
        zeichner.ZeichneBlatt(new Tastenbild([], lang, Tastenbildmodus.Zeigen), 1);

        Assert.True(uhr.Elapsed < Weit_darunter, $"{uhr.ElapsedMilliseconds} ms");
    }

    [Fact]
    public void Wie_lang_der_Rest_ist_aendert_am_gekuerzten_Bild_nichts()
    {
        using var zeichner = Feldzeichner.Aus(Vorgaben.Mass(), Vorgaben.EmojiSchriftPfad).Wert!;
        var auswahl = Liste(new Baustein("ablauf:a", "a", "", Herkunft.Ablauf));
        byte[] Bild(int laenge) => zeichner.Zeichne(auswahl, Verlauf.Leer, 1, new string('x', laenge)).Pixel;

        Assert.Equal(Bild(200), Bild(100_000));
        Assert.NotEqual(Bild(20), Bild(200));
    }
}
