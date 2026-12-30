using System.Globalization;
using System.Text;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Kern.Ablaeufe;

/// <summary>Eine Zeile der Vorschau; Wichtiges wird hervorgehoben.</summary>
public readonly record struct Ablaufzeile(string Text, bool Wichtig = false);

/// <summary>
/// Die Vorschau eines Ablaufs: jeder Schritt in Alltagssprache. Freigeben lässt er sich erst, wenn das Ende der
/// Liste zu sehen war.
/// </summary>
public sealed record Ablaufvorschau : Blatt
{
    public Ablaufvorschau(
        Baustein baustein, Ablauf ablauf, Ziel ziel, bool freigegeben, IReadOnlyList<Ablaufzeile> zeilen,
        int sichtbareZeilen)
    {
        (Baustein, Ablauf, Ziel, Freigegeben, Zeilen, SichtbareZeilen) =
            (baustein, ablauf, ziel, freigegeben, zeilen, sichtbareZeilen);
        EndeGesehen = zeilen.Count <= sichtbareZeilen;
    }

    public Baustein Baustein { get; }

    /// <summary>Genau das, was gezeigt ist, läuft auch.</summary>
    public Ablauf Ablauf { get; }

    public Ziel Ziel { get; }

    public bool Freigegeben { get; }

    public IReadOnlyList<Ablaufzeile> Zeilen { get; }

    public int SichtbareZeilen { get; }

    public int ErsteZeile { get; private init; }

    public bool EndeGesehen { get; private init; }

    public Ablaufvorschau Rolle(int zeilen)
    {
        var hoechstens = Math.Max(0, Zeilen.Count - SichtbareZeilen);
        var erste = (int)Math.Clamp((long)ErsteZeile + zeilen, 0, hoechstens);
        return this with { ErsteZeile = erste, EndeGesehen = EndeGesehen || erste >= hoechstens };
    }
}

/// <summary>Was die Laufanzeige am Cursor zeigt: links, was läuft, rechts, wie es stoppt.</summary>
public sealed record Laufanzeige(string Links, string Rechts);

/// <summary>Schreibt Abläufe für Menschen auf.</summary>
public static class Ablaufbeschreibung
{
    /// <summary>Erst, was den Ablauf als Ganzes betrifft, dann nummeriert jeder Schritt.</summary>
    public static IReadOnlyList<Ablaufzeile> Von(Ablauf ablauf, Ziel ziel, TimeSpan hoechstdauer)
    {
        var zeilen = new List<Ablaufzeile>(Kopf(ablauf, ziel, hoechstdauer));
        zeilen.AddRange(ablauf.Schritte.Select((schritt, i) =>
        {
            var (text, wichtig) = Schritt(schritt);
            return new Ablaufzeile($"{i + 1,2}  {text}", wichtig);
        }));
        return zeilen;
    }

    /// <summary>Ein Schritt in Worten, und ob er hervorzuheben ist.</summary>
    public static Ablaufzeile Schritt(Schritt schritt) => schritt switch
    {
        Textschritt t => new($"tippe „{Sichtbar(t.Text)}“" + (t.TaktMs > 0 ? $" ({t.TaktMs} ms je Zeichen)" : string.Empty)),
        Tastenschritt k => Taste(k),
        Pausenschritt p => new("warte " + (p.Ms / 1000.0).ToString("0.###", CultureInfo.InvariantCulture).Replace('.', ',') + " s"),
        _ => throw new InvalidOperationException("Unbekannter Schritt."),
    };

    private static IEnumerable<Ablaufzeile> Kopf(Ablauf ablauf, Ziel ziel, TimeSpan hoechstdauer)
    {
        var grenze = hoechstdauer > TimeSpan.Zero ? $"höchstens {(int)hoechstdauer.TotalMinutes} min" : null;

        if (ablauf.Runden == Ablauf.Endlos)
        {
            yield return new("⚠ Wiederholt endlos" + (grenze is null ? ", ohne Zeitgrenze" : $", {grenze}"), true);
        }
        else if (ablauf.Runden > 1)
        {
            yield return new($"Wiederholt {ablauf.Runden} Mal" + (grenze is null ? string.Empty : $", {grenze}"));
        }

        yield return ablauf.Stopp == Stoppart.Esc
            ? new("⚠ Stoppt nur mit Esc; andere Tasten gehen ins Programm", true)
            : new("Stoppt mit jeder Taste");

        if (ziel.Typ == Zieltyp.Terminal)
        {
            yield return new("⚠ Terminal: Enter führt Befehle aus", true);
        }
        else if (ziel.Typ == Zieltyp.Unbekannt)
        {
            yield return new("Programm unbekannt: die Freigabe gilt nur für diesen Start", true);
        }
    }

    private static Ablaufzeile Taste(Tastenschritt schritt)
    {
        var taste = schritt.Taste;
        var zusatz = (taste.Strg ? "Strg+" : string.Empty) + (taste.Umschalt ? "Umschalt+" : string.Empty)
            + (taste.Alt ? "Alt+" : string.Empty);
        var name = taste.Name.Length == 1
            ? zusatz.Length == 0 ? $"Taste „{taste.Name}“" : taste.Name.ToUpperInvariant()
            : char.ToUpperInvariant(taste.Name[0]) + taste.Name[1..];
        var wichtig = taste.Strg || taste.Alt || taste.Name == "enter";
        var mal = schritt.Mal > 1 ? $" × {schritt.Mal}" : string.Empty;
        return new((wichtig ? "⚠ " : string.Empty) + zusatz + name + mal, wichtig);
    }

    // Unsichtbare Zeichen werden benannt: was ankommt, soll auch dastehen. Nur der Verbinder der Emojis bleibt.
    private static string Sichtbar(string text)
    {
        var ergebnis = new StringBuilder(text.Length);

        foreach (var rune in text.EnumerateRunes())
        {
            if (Rune.GetUnicodeCategory(rune) == UnicodeCategory.Format && rune.Value != 0x200D)
            {
                ergebnis.Append(CultureInfo.InvariantCulture, $"‹U+{rune.Value:X4}›");
            }
            else
            {
                ergebnis.Append(rune.ToString());
            }
        }

        return ergebnis.ToString();
    }
}
