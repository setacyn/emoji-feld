using System.Text;
using SkiaSharp;
using SkiaSharp.HarfBuzz;

namespace EmojiFeld.Zeichnen;

/// <summary>
/// Setzt Schrift mit Ersatzschriften: Jedes Zeichen, das die Grundschrift nicht kennt, bekommt eine, die es
/// kennt (Sonderzeichen, Kaomoji). Eingehegt belegt jeder Lauf mindestens den Platz, den er bemalt: nötig, wo
/// nichts unlesbar werden darf.
/// </summary>
/// <param name="grundschrift">Die Familie, in der gesetzt wird.</param>
/// <param name="eingehegt">Ob jeder Lauf mindestens den Platz seiner Tinte belegt.</param>
/// <param name="suche">Findet eine Schrift für ein Zeichen; ohne Angabe die des Systems.</param>
/// <param name="merkeErsatz">
/// Ob für ostasiatische Zeichen zuerst die zuletzt gefundene Ersatzschrift gefragt wird; ohne Angabe nur unter Windows,
/// wo die Suche teuer ist. Anderswo entschiede sonst der Text davor, in welcher Schrift ein Zeichen steht.
/// </param>
/// <param name="kastenAnnahme">
/// Ob die Tinte von Ideogrammen und Hangul-Silben ungemessen bleibt; ohne Angabe nur unter Windows, wo das Messen teuer
/// ist. Wo das gilt, ruht für diese Zeichen „was leer gemalt würde, wird benannt“ auf der Annahme, dass sie etwas malen.
/// </param>
internal sealed class Textsatz(
    string grundschrift = "Noto Sans", bool eingehegt = false, Func<int, SKTypeface?>? suche = null,
    bool? merkeErsatz = null, bool? kastenAnnahme = null) : IDisposable
{
    // So viele Zeichen misst das Kürzen zuerst am Stück; ein Name oder eine Meldung ist selten länger.
    private const int ErsteProbe = 256;

    // Längeres passt in keine Zeile. Nur Zeichen ohne Breite kämen beim Kürzen so weit, und sie alle mehrfach zu
    // formen kostete Sekunden.
    private const int HoechstensJeZeile = 4096;

    // So weit darf eingehegte Tinte über den Platz ihres Laufs ragen: gewöhnlicher Überhang eines Zeichens,
    // weniger als der Rand neben dem Text.
    internal const float Ueberhang = 3;

    private readonly SKTypeface _grund = SKTypeface.FromFamilyName(grundschrift) ?? SKTypeface.Default;
    private readonly Dictionary<int, SKTypeface> _ersatz = [];
    private readonly Dictionary<SKTypeface, SKShaper> _former = [];
    private readonly Dictionary<(string, int, int, SKFontStyleSlant), List<SKTypeface>> _familien = [];
    private readonly Func<int, SKTypeface?> _suche = suche ?? (zeichen => SKFontManager.Default.MatchCharacter(zeichen));
    private readonly bool _merkeErsatz = merkeErsatz ?? OperatingSystem.IsWindows();
    private readonly bool _kastenAnnahme = kastenAnnahme ?? OperatingSystem.IsWindows();
    private SKTypeface? _zuletztOstasiatisch;

    /// <summary>Wie viele Zeichen und Glyphen bisher auf ihre Tinte gemessen wurden.</summary>
    internal int Tintenmessungen { get; private set; }

    public float Breite(string text, float grad) => Setze(text, grad).Sum(lauf => lauf.Weite);

    /// <summary>Zeichnet ab x auf der Grundlinie.</summary>
    public void Zeichne(SKCanvas leinwand, string text, float x, float grundlinie, float grad, SKPaint pinsel)
    {
        foreach (var lauf in Setze(text, grad))
        {
            using var schrift = Schrift(lauf.Art, grad);
            leinwand.DrawShapedText(
                Former(lauf.Art), lauf.Text, x + lauf.Versatz, grundlinie, SKTextAlign.Left, schrift, pinsel);
            x += lauf.Weite;
        }
    }

    // Der eine Rechenweg für Messen und Zeichnen: je Lauf, wo er beginnt und wie viel Platz er belegt.
    private IEnumerable<(SKTypeface Art, string Text, float Versatz, float Weite)> Setze(string text, float grad)
    {
        foreach (var (art, stueck) in Laeufe(text))
        {
            using var schrift = Schrift(art, grad);
            var geformt = Former(art).Shape(stueck, schrift);
            var (versatz, weite) = eingehegt ? Gehege(geformt, stueck, schrift) : (0f, geformt.Width);
            yield return (art, stueck, versatz, weite);
        }
    }

    // Manche Schriften laufen rückwärts oder malen weit neben ihren Vorschub (verbundene Ziffern). Dann belegt der
    // Lauf den Kasten seiner Tinte: so übermalt er keinen Nachbarn, und nichts rückt links aus dem Bild.
    private (float Versatz, float Weite) Gehege(SKShaper.Result geformt, string text, SKFont schrift)
    {
        var glyphen = Nachzumessen(geformt.Clusters, text, schrift);
        var zeichen = Array.ConvertAll(glyphen, i => (ushort)geformt.Codepoints[i]);
        var kaesten = new SKRect[zeichen.Length];
        schrift.GetGlyphWidths(zeichen, [], kaesten);
        Tintenmessungen += zeichen.Length;
        var (links, rechts) = (0f, 0f);

        for (var i = 0; i < kaesten.Length; i++)
        {
            if (!kaesten[i].IsEmpty)
            {
                links = Math.Min(links, geformt.Points[glyphen[i]].X + kaesten[i].Left);
                rechts = Math.Max(rechts, geformt.Points[glyphen[i]].X + kaesten[i].Right);
            }
        }

        var weite = Math.Max(0, geformt.Width);

        return links >= -Ueberhang && rechts <= weite + Ueberhang
            ? (0, weite)
            : (-links, Math.Max(weite, rechts) - links);
    }

    // Die Glyphen, deren Tintenkasten zu holen ist: alle, außer ein Cluster ist genau ein Zeichen der Kastenschrift.
    // Kommt etwas dazu (Akzent, Variantenwähler), zählt der ganze Cluster. Der Former zählt Cluster in UTF-8-Bytes.
    private int[] Nachzumessen(uint[] cluster, string text, SKFont schrift)
    {
        var glyphen = new int[cluster.Length];

        for (var i = 0; i < glyphen.Length; i++)
        {
            glyphen[i] = i;
        }

        // Ohne solche Zeichen bleibt nichts auszunehmen; die Zuordnung je Lauf bremste sonst jeden Text.
        if (!_kastenAnnahme || !HatOstasiatisches(text))
        {
            return glyphen;
        }

        var laenge = Encoding.UTF8.GetByteCount(text);
        var anfaenge = new bool[laenge + 1];
        var imVorschub = new bool[laenge];
        anfaenge[laenge] = true;

        foreach (var stelle in cluster)
        {
            anfaenge[stelle] = true;
        }

        var von = 0;

        foreach (var rune in text.EnumerateRunes())
        {
            var danach = von + rune.Utf8SequenceLength;
            imVorschub[von] = anfaenge[von] && anfaenge[danach] && IstKastenschrift(rune, schrift);
            von = danach;
        }

        return Array.FindAll(glyphen, i => !imVorschub[cluster[i]]);
    }

    private static bool HatOstasiatisches(string text)
    {
        foreach (var rune in text.EnumerateRunes())
        {
            if (IstOstasiatisch(rune.Value))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Der ganze Text, sonst sein längster passender Anfang mit „…“.</summary>
    public string Gekuerzt(string text, float grad, float breite) =>
        Passlaenge(text, grad, breite) == text.Length
            ? text
            : text[..Passlaenge(text, grad, breite, "…")] + "…";

    /// <summary>
    /// Länge des längsten Anfangs, der samt Anhang in die Breite passt; ein Ersatzpaar wird nicht geteilt.
    /// </summary>
    // Verdoppeln, dann halbieren: gemessen wird kaum mehr, als in die Zeile passt, auch bei sehr langem Text.
    // Ein Zeichen weniger je Versuch kostete quadratisch und hielte die Ereignisschleife an.
    public int Passlaenge(string text, float grad, float breite, string anhang = "")
    {
        var hoechstens = Math.Min(text.Length, HoechstensJeZeile);
        var zuLang = Math.Min(hoechstens, ErsteProbe);

        while (Breite(Anfang(text, zuLang) + anhang, grad) <= breite)
        {
            if (zuLang == hoechstens)
            {
                return Anfang(text, zuLang).Length;
            }

            zuLang = Math.Min(hoechstens, zuLang * 2);
        }

        var passt = 0;

        while (zuLang - passt > 1)
        {
            var mitte = passt + ((zuLang - passt) / 2);

            if (Breite(Anfang(text, mitte) + anhang, grad) <= breite)
            {
                passt = mitte;
            }
            else
            {
                zuLang = mitte;
            }
        }

        return Anfang(text, passt).Length;
    }

    /// <summary>Ob die Schrift für dieses Zeichen keinen einzigen Punkt malt.</summary>
    public bool MaltNichts(Rune rune)
    {
        using var schrift = Schrift(Passend(rune), 32);

        if (_kastenAnnahme && IstKastenschrift(rune, schrift))
        {
            return false;
        }

        Tintenmessungen++;
        schrift.MeasureText(rune.ToString(), out var tinte);
        return tinte.IsEmpty;
    }

    private static string Anfang(string text, int laenge) =>
        text[..(laenge > 0 && char.IsHighSurrogate(text[laenge - 1]) ? laenge - 1 : laenge)];

    public void Dispose()
    {
        foreach (var former in _former.Values)
        {
            former.Dispose();
        }

        foreach (var schrift in _ersatz.Values.Distinct().Where(s => s != _grund))
        {
            schrift.Dispose();
        }

        _grund.Dispose();
    }

    private static SKFont Schrift(SKTypeface art, float grad) =>
        new(art, grad) { Edging = SKFontEdging.Antialias, Subpixel = true };

    // Zusammenhängende Stücke in derselben Schrift; kombinierende Zeichen bleiben bei ihrem Grundzeichen.
    private List<(SKTypeface Art, string Text)> Laeufe(string text)
    {
        var laeufe = new List<(SKTypeface Art, string Text)>();
        SKTypeface? art = null;
        var anfang = 0;
        var stelle = 0;

        foreach (var rune in text.EnumerateRunes())
        {
            var passend = Passend(rune);

            if (art is not null && art != passend && Rune.GetUnicodeCategory(rune)
                    is not System.Globalization.UnicodeCategory.NonSpacingMark)
            {
                laeufe.Add((art, text[anfang..stelle]));
                (art, anfang) = (passend, stelle);
            }

            art ??= passend;
            stelle += rune.Utf16SequenceLength;
        }

        if (art is not null)
        {
            laeufe.Add((art, text[anfang..]));
        }

        return laeufe;
    }

    internal SKTypeface Passend(Rune rune)
    {
        if (!_ersatz.TryGetValue(rune.Value, out var art))
        {
            art = Kennt(_grund, rune.Value) ? _grund : Ersatz(rune.Value);
            _ersatz[rune.Value] = art;
        }

        return art;
    }

    private SKTypeface Ersatz(int zeichen)
    {
        var merken = _merkeErsatz && IstOstasiatisch(zeichen);

        if (merken && _zuletztOstasiatisch is { } zuletzt && Kennt(zuletzt, zeichen))
        {
            return zuletzt;
        }

        if (_suche(zeichen) is not { } gefunden)
        {
            return _grund;
        }

        var art = Einzig(gefunden, zeichen);

        if (merken)
        {
            _zuletztOstasiatisch = art;
        }

        return art;
    }

    // Liefert ein System je Suche ein neues Objekt derselben Schrift (unter Windows vermutet), bekäme jedes eigene Läufe
    // und einen eigenen Former, der die ganze Schriftdatei liest: darum gilt je Schrift das erste, das das Zeichen kennt.
    private SKTypeface Einzig(SKTypeface gefunden, int zeichen)
    {
        var schrift = (gefunden.FamilyName, gefunden.FontWeight, gefunden.FontWidth, gefunden.FontSlant);

        if (!_familien.TryGetValue(schrift, out var behalten))
        {
            _familien[schrift] = behalten = [];
        }

        if (behalten.Contains(gefunden))
        {
            return gefunden;
        }

        if (behalten.Find(art => Kennt(art, zeichen)) is { } erste)
        {
            gefunden.Dispose(); // an Schriften, die das System selbst verwaltet, ohne Wirkung
            return erste;
        }

        behalten.Add(gefunden);
        return gefunden;
    }

    // Ideogramme und Hangul-Silben, die die Schrift kennt. Von ihnen gilt ungemessen: Sie malen etwas und bleiben in
    // ihrem Vorschub. Tausende Tintenkästen zu holen dauert unter Windows Sekunden (gemessen: 16 000 in 2,1 s). Ob die
    // Annahme zu den Schriften eines Rechners passt, prüft ein Test. Kompatibilitäts-Ideogramme bleiben draußen:
    // Von ihnen meldet WenQuanYi Zen Hei über hundert als bekannt und malt nichts.
    internal static bool IstKastenschrift(Rune rune, SKFont schrift) => IstOstasiatisch(rune.Value)
        && rune.Value is not ((>= 0xF900 and <= 0xFAFF) or (>= 0x2F800 and <= 0x2FA1F))
        && Rune.GetUnicodeCategory(rune) is System.Globalization.UnicodeCategory.OtherLetter
        && schrift.ContainsGlyph(rune.Value);

    // CJK-Ideogramme und Hangul: viele verschiedene Zeichen, fast immer aus derselben Schrift.
    internal static bool IstOstasiatisch(int zeichen) => zeichen is (>= 0x3400 and <= 0x4DBF)
        or (>= 0x4E00 and <= 0x9FFF) or (>= 0xAC00 and <= 0xD7A3) or (>= 0xF900 and <= 0xFAFF) or (>= 0x20000 and <= 0x3FFFF);

    private static bool Kennt(SKTypeface art, int zeichen)
    {
        using var probe = Schrift(art, 12);
        return probe.ContainsGlyph(zeichen);
    }

    private SKShaper Former(SKTypeface art)
    {
        if (!_former.TryGetValue(art, out var former))
        {
            former = _former[art] = new SKShaper(art);
        }

        return former;
    }
}
