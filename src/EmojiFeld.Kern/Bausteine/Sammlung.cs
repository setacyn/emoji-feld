namespace EmojiFeld.Kern.Bausteine;

/// <summary>Ein Stück einer Datei: mit Marke ein benannter Baustein, ohne Marke die ganze Datei.</summary>
public readonly record struct Sammlungsteil(string? Name, string Text);

/// <summary>
/// Eine Datei mit mehreren Bausteinen: die Zeile „=== Name“ beginnt einen, der Inhalt reicht wörtlich bis
/// zur nächsten Marke. „\=== “ am Zeilenanfang steht für ein wörtliches „=== “. Was vor der ersten Marke
/// steht, ist Notiz.
/// </summary>
public static class Sammlung
{
    private const string Marke = "=== ";

    /// <param name="inhalt">Der Dateiinhalt, Umbrüche schon als „\n“.</param>
    public static IReadOnlyList<Sammlungsteil> Lies(string inhalt)
    {
        // Der Umbruch am Dateiende gehört nicht zum Text.
        var ohneEnde = inhalt.EndsWith('\n') ? inhalt[..^1] : inhalt;
        var zeilen = ohneEnde.Split('\n');
        var marken = Enumerable.Range(0, zeilen.Length).Where(i => IstMarke(zeilen[i])).ToList();

        if (marken.Count == 0)
        {
            return [new(null, ohneEnde)];
        }

        var teile = new List<Sammlungsteil>(marken.Count);

        for (var n = 0; n < marken.Count; n++)
        {
            var ab = marken[n] + 1;
            var bis = n + 1 < marken.Count ? marken[n + 1] : zeilen.Length;

            // Die eine Leerzeile vor der nächsten Marke trennt nur.
            if (bis < zeilen.Length && bis > ab && zeilen[bis - 1].Length == 0)
            {
                bis--;
            }

            var text = string.Join('\n', zeilen[ab..bis].Select(Entschaerft));
            teile.Add(new(zeilen[marken[n]][Marke.Length..].Trim(), text));
        }

        return teile;
    }

    /// <summary>In welcher Zeile der Datei der Text jedes Teils beginnt, gezählt ab 1.</summary>
    public static IReadOnlyList<int> Anfangszeilen(string inhalt)
    {
        var zeilen = inhalt.Split('\n');
        var anfaenge = Enumerable.Range(0, zeilen.Length).Where(i => IstMarke(zeilen[i])).Select(i => i + 2).ToList();
        return anfaenge.Count == 0 ? [1] : anfaenge;
    }

    /// <summary>
    /// Der Dateiinhalt mit anderem Namen in der ersten Marke, die <paramref name="alt"/> nennt. Alles andere,
    /// auch Kennung (BOM), Umbrüche und Dateiende, bleibt Zeichen für Zeichen. Nichts, wenn es die Marke nicht gibt.
    /// </summary>
    /// <param name="roh">Der Inhalt, wie er in der Datei steht.</param>
    /// <param name="alt">Der Name in der Marke, ohne Leerraum am Rand.</param>
    /// <param name="neu">Was statt seiner dort stehen soll.</param>
    public static string? Benenne(string roh, string alt, string neu)
    {
        for (var anfang = 0; anfang < roh.Length;)
        {
            var umbruch = roh.IndexOf('\n', anfang);
            var naechste = umbruch < 0 ? roh.Length : umbruch + 1;
            var ende = umbruch < 0 ? roh.Length : umbruch;
            ende -= ende > anfang && roh[ende - 1] == '\r' ? 1 : 0;

            while (anfang == 0 && anfang < ende && roh[anfang] == (char)0xFEFF)
            {
                anfang++;
            }

            var zeile = roh[anfang..ende];

            if (IstMarke(zeile) && zeile[Marke.Length..].Trim() == alt)
            {
                return string.Concat(roh.AsSpan(0, anfang), Marke, neu, roh.AsSpan(ende));
            }

            anfang = naechste;
        }

        return null;
    }

    /// <summary>Ein Text, wie er in einer Sammlung stehen muss: Zeilen wie Marken bekommen ein „\“.</summary>
    public static string Maskiert(string text) => string.Join('\n', text.Split('\n')
        .Select(z => z.AsSpan().TrimStart('\\').StartsWith(Marke) ? "\\" + z : z));

    private static bool IstMarke(string zeile) =>
        zeile.StartsWith(Marke, StringComparison.Ordinal) && !zeile.AsSpan(Marke.Length).IsWhiteSpace();

    // Eine vorangestellte Rücktaste weniger: „\=== “ wird „=== “, „\\=== “ wird „\=== “.
    private static string Entschaerft(string zeile) =>
        zeile.StartsWith('\\') && zeile.AsSpan().TrimStart('\\').StartsWith(Marke) ? zeile[1..] : zeile;
}
