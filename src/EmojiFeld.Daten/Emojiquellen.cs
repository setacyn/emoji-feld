using System.Xml;
using EmojiFeld.Kern;

namespace EmojiFeld.Daten;

/// <summary>Ein Eintrag aus emoji-test.txt; bei Hautton-Fassungen der Schlüssel des neutralen Emojis.</summary>
public sealed record Testzeile(string Gruppe, string Zeichen, string EnglischerName, string? Basis = null);

/// <summary>Liest die Emoji-Liste des Unicode-Konsortiums (emoji-test.txt).</summary>
public static class EmojiTest
{
    private const string Gruppenmarke = "# group: ";

    /// <summary>
    /// Alle vollständig qualifizierten Emojis ohne die Gruppe „Component“. Hautton-Fassungen nur, wenn alle
    /// Personen denselben Ton tragen.
    /// </summary>
    public static IEnumerable<Testzeile> Lies(TextReader quelle)
    {
        var gruppe = string.Empty;

        while (quelle.ReadLine() is { } zeile)
        {
            if (zeile.StartsWith(Gruppenmarke, StringComparison.Ordinal))
            {
                gruppe = zeile[Gruppenmarke.Length..].Trim();
            }
            else if (gruppe != "Component" && Eintrag(gruppe, zeile) is { } eintrag)
            {
                yield return eintrag;
            }
        }
    }

    // Form: „1F600  ; fully-qualified  # 😀 E1.0 grinning face“
    private static Testzeile? Eintrag(string gruppe, string zeile)
    {
        var semikolon = zeile.IndexOf(';', StringComparison.Ordinal);
        var raute = zeile.IndexOf('#', StringComparison.Ordinal);

        if (semikolon < 0 || raute < semikolon || zeile[(semikolon + 1)..raute].Trim() != "fully-qualified")
        {
            return null;
        }

        var punkte = zeile[..semikolon]
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(p => Convert.ToInt32(p, 16))
            .ToList();
        var toene = punkte.Where(IstHautton).ToList();

        if (toene.Distinct().Count() > 1)
        {
            return null;
        }

        var teile = zeile[(raute + 1)..].Split(' ', 3, StringSplitOptions.RemoveEmptyEntries);
        var basis = toene.Count == 0 ? null : Zeichenschluessel.Von(Text(punkte.Where(p => !IstHautton(p))));

        return new Testzeile(gruppe, Text(punkte), teile.Length > 2 ? teile[2] : string.Empty, basis);
    }

    private static bool IstHautton(int punkt) => punkt is >= 0x1F3FB and <= 0x1F3FF;

    private static string Text(IEnumerable<int> punkte) => string.Concat(punkte.Select(char.ConvertFromUtf32));
}

/// <summary>Liest Namen (type="tts") und Stichwörter aus CLDR-Annotationen.</summary>
public static class CldrAnnotationen
{
    public static void Lies(Stream quelle, IDictionary<string, string> namen, IDictionary<string, string[]> stichwoerter)
    {
        var einstellungen = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null };
        using var leser = XmlReader.Create(quelle, einstellungen);

        while (!leser.EOF)
        {
            if (leser.NodeType != XmlNodeType.Element || leser.Name != "annotation" || leser.GetAttribute("cp") is not { } zeichen)
            {
                leser.Read();
                continue;
            }

            var istName = leser.GetAttribute("type") == "tts";
            var text = leser.ReadElementContentAsString();

            if (istName)
            {
                namen[Zeichenschluessel.Von(zeichen)] = text;
            }
            else
            {
                stichwoerter[Zeichenschluessel.Von(zeichen)] =
                    text.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            }
        }
    }
}

/// <summary>
/// Liest die eigenen Listen: „Zeichen = Name, Stichwort, Stichwort“, Gruppen als „[Name] Sinnbild“,
/// Kommentare mit „# “.
/// </summary>
public static class Zeichenliste
{
    private const string Trenner = " = ";

    public sealed record Zeile(string Gruppe, string Sinnbild, string Zeichen, string? Name, string[] Stichwoerter);

    public static IEnumerable<Zeile> Lies(TextReader quelle, Action<int>? unlesbar = null)
    {
        var (gruppe, sinnbild) = (string.Empty, string.Empty);
        var nummer = 0;

        while (quelle.ReadLine() is { } roh)
        {
            nummer++;
            var zeile = roh.Trim();

            if (zeile.Length == 0 || zeile == "#" || zeile.StartsWith("# ", StringComparison.Ordinal))
            {
                continue;
            }

            var trenner = zeile.IndexOf(Trenner, StringComparison.Ordinal);

            if (trenner > 0)
            {
                var teile = zeile[(trenner + Trenner.Length)..].Split(',', StringSplitOptions.TrimEntries);
                var name = teile[0].Length > 0 ? teile[0] : null;
                var worte = teile.Skip(1).Where(w => w.Length > 0).ToArray();
                yield return new Zeile(gruppe, sinnbild, zeile[..trenner].Trim(), name, worte);
            }
            else if (zeile.StartsWith('[') && zeile.IndexOf(']', StringComparison.Ordinal) is var ende and > 1)
            {
                (gruppe, sinnbild) = (zeile[1..ende], zeile[(ende + 1)..].Trim());
            }
            else
            {
                unlesbar?.Invoke(nummer);
            }
        }
    }
}
