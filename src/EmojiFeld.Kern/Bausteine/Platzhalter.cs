using System.Globalization;

namespace EmojiFeld.Kern.Bausteine;

/// <summary>
/// {datum}, {datum-iso}, {uhrzeit}, {kw} und {cursor}; Unbekanntes in Klammern bleibt stehen.
/// </summary>
public static class Platzhalter
{
    /// <summary>Steht nach dem Ersetzen dort, wo der Cursor landen soll (ein Nicht-Zeichen).</summary>
    public const char Cursormarke = (char)0xFDD0;

    private const string Cursor = "{cursor}";

    public static string Setze(string text, DateTimeOffset jetzt)
    {
        var ergebnis = text.Replace(Cursormarke.ToString(), string.Empty, StringComparison.Ordinal);
        var stelle = ergebnis.IndexOf(Cursor, StringComparison.Ordinal);

        if (stelle >= 0)
        {
            var danach = ergebnis[(stelle + Cursor.Length)..].Replace(Cursor, string.Empty, StringComparison.Ordinal);
            ergebnis = ergebnis[..stelle] + Cursormarke + danach;
        }

        var kultur = CultureInfo.InvariantCulture;
        return ergebnis
            .Replace("{datum}", jetzt.ToString("dd.MM.yyyy", kultur), StringComparison.Ordinal)
            .Replace("{datum-iso}", jetzt.ToString("yyyy-MM-dd", kultur), StringComparison.Ordinal)
            .Replace("{uhrzeit}", jetzt.ToString("HH:mm", kultur), StringComparison.Ordinal)
            .Replace("{kw}", ISOWeek.GetWeekOfYear(jetzt.DateTime).ToString(kultur), StringComparison.Ordinal);
    }
}
