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

    /// <summary>
    /// Der Dateiinhalt mit anderem Text im Teil <paramref name="teil"/>, gezählt wie von <see cref="Lies"/>.
    /// Geändert wird allein sein Körper: Kennung (BOM), Markenzeilen, Trennzeile, Endumbruch und jeder andere Teil
    /// bleiben Zeichen für Zeichen; die neuen Zeilen bekommen den Umbruch der Datei. Ohne Marken ist die ganze
    /// Datei der Text, dort wird nichts maskiert. Nichts, wenn es den Teil nicht gibt.
    /// </summary>
    /// <param name="roh">Der Inhalt, wie er in der Datei steht.</param>
    /// <param name="teil">Nummer des Teils.</param>
    /// <param name="text">Der neue Text mit „\n“ als Umbruch.</param>
    public static string? Ersetze(string roh, int teil, string text)
    {
        var zeilen = Zeilen(roh);
        var marken = Enumerable.Range(0, zeilen.Count).Where(i => IstMarke(zeilen[i].Inhalt)).ToList();

        if (marken.Count == 0)
        {
            return teil == 0 ? Ganz(roh, text) : null;
        }

        if (teil < 0 || teil >= marken.Count)
        {
            return null;
        }

        var letzter = teil == marken.Count - 1;
        var ab = marken[teil] + 1;
        var bis = letzter ? zeilen.Count : marken[teil + 1];
        var trennt = !letzter && bis > ab && zeilen[bis - 1].Inhalt.Length == 0;
        bis -= trennt ? 1 : 0;

        var umbruch = Umbruch(zeilen, ab, bis) ?? Umbruch(zeilen, marken[teil], ab) ?? Umbruch(zeilen, 0, zeilen.Count)
            ?? "\n";
        var davor = roh[..Beginn(zeilen, ab, roh.Length)];
        var danach = roh[Beginn(zeilen, bis, roh.Length)..];
        var neu = text.Length == 0 ? [] : Maskiert(text).Split('\n').ToList();

        // Eine leere letzte Zeile ginge als Trennzeile oder Endumbruch verloren: sie braucht eine dahinter.
        var offen = neu.Count > 0 && neu[^1].Length == 0;

        if (!letzter)
        {
            if (offen && !trennt)
            {
                neu.Add(string.Empty);
            }

            return davor + string.Concat(neu.Select(z => z + umbruch)) + danach;
        }

        if (neu.Count == 0)
        {
            return davor;
        }

        var ende = roh.EndsWith('\n') || offen ? umbruch : string.Empty;
        davor += davor.EndsWith('\n') ? string.Empty : umbruch;
        return davor + string.Join(umbruch, neu) + ende;
    }

    /// <summary>Ob eine Zeile des Textes als Marke gelesen würde.</summary>
    public static bool EnthaeltMarke(string text) => text.Split('\n').Any(IstMarke);

    // Ohne Marke: die Kennung und der Umbruch am Ende bleiben, der Rest ist der neue Text.
    private static string Ganz(string roh, string text)
    {
        var inhalt = roh.TrimStart((char)0xFEFF);
        var zeilen = Zeilen(inhalt);
        var umbruch = Umbruch(zeilen, 0, zeilen.Count) ?? "\n";
        var ende = inhalt.EndsWith('\n') || text.EndsWith('\n') ? umbruch : string.Empty;
        return roh[..(roh.Length - inhalt.Length)] + text.Replace("\n", umbruch, StringComparison.Ordinal) + ende;
    }

    // Die Zeilen, wie die Datei sie trennt: Inhalt ohne Umbruch, ihr Anfang und ihr Umbruch. Die Kennung (BOM)
    // zählt nicht zur ersten.
    private static List<(int Anfang, string Inhalt, string Umbruch)> Zeilen(string roh)
    {
        var zeilen = new List<(int, string, string)>();
        var anfang = 0;

        while (anfang < roh.Length && roh[anfang] == (char)0xFEFF)
        {
            anfang++;
        }

        while (anfang < roh.Length)
        {
            var umbruch = roh.IndexOf('\n', anfang);
            var ende = umbruch < 0 ? roh.Length : umbruch;
            var rueck = umbruch >= 0 && ende > anfang && roh[ende - 1] == '\r';
            zeilen.Add((anfang, roh[anfang..(rueck ? ende - 1 : ende)], umbruch < 0 ? string.Empty : rueck ? "\r\n" : "\n"));
            anfang = umbruch < 0 ? roh.Length : umbruch + 1;
        }

        return zeilen;
    }

    private static int Beginn(List<(int Anfang, string Inhalt, string Umbruch)> zeilen, int nummer, int sonst) =>
        nummer < zeilen.Count ? zeilen[nummer].Anfang : sonst;

    private static string? Umbruch(List<(int Anfang, string Inhalt, string Umbruch)> zeilen, int ab, int bis) =>
        zeilen.Skip(ab).Take(bis - ab).Select(z => z.Umbruch).FirstOrDefault(u => u.Length > 0);

    /// <summary>Ein Text, wie er in einer Sammlung stehen muss: Zeilen wie Marken bekommen ein „\“.</summary>
    public static string Maskiert(string text) => string.Join('\n', text.Split('\n')
        .Select(z => z.AsSpan().TrimStart('\\').StartsWith(Marke) ? "\\" + z : z));

    private static bool IstMarke(string zeile) =>
        zeile.StartsWith(Marke, StringComparison.Ordinal) && !zeile.AsSpan(Marke.Length).IsWhiteSpace();

    // Eine vorangestellte Rücktaste weniger: „\=== “ wird „=== “, „\\=== “ wird „\=== “.
    private static string Entschaerft(string zeile) =>
        zeile.StartsWith('\\') && zeile.AsSpan().TrimStart('\\').StartsWith(Marke) ? zeile[1..] : zeile;
}
