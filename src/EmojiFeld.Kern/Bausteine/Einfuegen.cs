using System.Globalization;
using System.Text.RegularExpressions;

namespace EmojiFeld.Kern.Bausteine;

public enum Zieltyp
{
    Unbekannt,
    Terminal,
    Anderes,
}

/// <summary>Das Programm, in das eingesetzt wird; die Kennung ist die seines Fensters, nie ein Titel.</summary>
public sealed record Ziel(Zieltyp Typ, string? Kennung = null)
{
    /// <summary>Welches Fenster; die Kennung nennt nur sein Programm.</summary>
    public string? Fenster { get; init; }

    /// <summary>
    /// Wofür eine Freigabe gilt: das Programm, sein Terminal getrennt davon; nichts, solange es unbekannt ist.
    /// </summary>
    public string? Programm => Typ == Zieltyp.Unbekannt || Kennung is null
        ? null
        : Typ == Zieltyp.Terminal ? Kennung + " (Terminal)" : Kennung;

    public static Ziel Unbekannt { get; } = new(Zieltyp.Unbekannt);
}

/// <summary>Was ankommen soll und wie weit der Cursor danach zurückgeht.</summary>
public sealed record Einfuegeplan(string Text, int CursorZurueck);

/// <summary>Aus Text, Art und Ziel wird, was das Programm bekommt.</summary>
public static partial class Einfuegen
{
    public const int HoechstensCursorschritte = 500;
    private const int LangAbZeichen = 200;
    private const string KlammerAuf = "\e[200~";
    private const string KlammerZu = "\e[201~";

    /// <summary>Mehr als eine Zeile oder mehr als 200 Zeichen.</summary>
    public static bool IstLang(string text) =>
        text.Contains('\n') || Ohne(text).EnumerateRunes().Count() > LangAbZeichen;

    /// <summary>Ein einzelnes sichtbares Zeichen: nur das wird beim Halten der Taste wiederholt.</summary>
    public static bool IstEinZeichen(string text)
    {
        var zeichen = Ohne(text);
        return zeichen.Length > 0 && StringInfo.GetNextTextElementLength(zeichen) == zeichen.Length
            && !char.IsWhiteSpace(zeichen[0]) && !char.IsControl(zeichen[0]);
    }

    /// <summary>Was „automatisch“ hier bedeutet; jede andere Art gilt, wie sie ist.</summary>
    public static Einfuegeart Wirksam(Einfuegeart art, string text, Ziel ziel)
    {
        if (art != Einfuegeart.Automatisch)
        {
            return art;
        }

        return ziel.Typ == Zieltyp.Terminal && text.AsSpan().ContainsAny('\n', '\t')
            ? Einfuegeart.WieEingefuegt
            : Einfuegeart.Direkt;
    }

    /// <summary>
    /// Nur mit <paramref name="mitCursor"/> ist die <see cref="Platzhalter.Cursormarke"/> eine Marke; in einem
    /// Text ohne Platzhalter ist auch dieses Zeichen Text und kommt an.
    /// </summary>
    public static Einfuegeplan Plane(string text, Einfuegeart art, Ziel ziel, bool mitCursor = true)
    {
        var wirksam = Wirksam(art, text, ziel);
        var ergebnis = wirksam == Einfuegeart.EineZeile ? Umbruch().Replace(text, " ") : text;
        var zurueck = 0;
        var marke = mitCursor ? ergebnis.IndexOf(Platzhalter.Cursormarke) : -1;

        if (marke >= 0)
        {
            zurueck = new StringInfo(ergebnis[(marke + 1)..]).LengthInTextElements;
            zurueck = zurueck > HoechstensCursorschritte ? 0 : zurueck;
            ergebnis = ergebnis.Remove(marke, 1);
        }

        return new Einfuegeplan(
            wirksam == Einfuegeart.WieEingefuegt ? KlammerAuf + ergebnis + KlammerZu : ergebnis, zurueck);
    }

    /// <summary>Der Text ohne die Cursormarke.</summary>
    public static string Ohne(string text) =>
        text.Replace(Platzhalter.Cursormarke.ToString(), string.Empty, StringComparison.Ordinal);

    [GeneratedRegex("[ \t]*\n[ \t\n]*")]
    private static partial Regex Umbruch();
}
