namespace EmojiFeld.Kern;

/// <summary>Wovon die Bedeutung einer Taste beim Schreiben im Feld abhängt.</summary>
public readonly record struct Schreiblage(Haltung Haltung, int Schliesstaste)
{
    /// <summary>Wie die Taste beschriftet ist, für Strg-Befehle.</summary>
    public string? Beschriftung { get; init; }

    /// <summary>Was die Taste zusammen mit Strg an der Größe ändert; nichts, wenn sie das nicht tut.</summary>
    public Tastenbefehl? Groessentaste { get; init; }

    /// <summary>Ob vor dieser Taste eine Akzent-Folge angefangen war.</summary>
    public bool Folge { get; init; }
}

/// <summary>
/// Was eine gedrückte Taste beim Schreiben im Feld bedeutet. Jede gehört dem Feld: hier wird nie etwas an das
/// Programm durchgereicht, und es gelten keine Kürzel der Bausteine.
/// </summary>
public static class Schreibtasten
{
    // zeichen: was die Taste schreibt, mit den Akzent-Tasten schon zusammengesetzt; leer, wenn nichts.
    public static Deutung Deute(int code, Schreiblage lage, string zeichen)
    {
        var haltung = lage.Haltung;

        // Win+. schließt auch von hier, falls KWin den Kurzbefehl an den Griff liefert.
        if (haltung.Meta && code == lage.Schliesstaste)
        {
            return new(Tastenbefehl.Schliessen);
        }

        if (Tastencodes.IstHaltetaste(code) || haltung.Alt || haltung.Meta)
        {
            return new(Tastenbefehl.Verschlucken);
        }

        if (haltung.Strg)
        {
            return MitStrg(code, lage);
        }

        return code switch
        {
            // Mitten in einer Akzent-Folge brechen Esc und die Rücktaste nur diese ab.
            Tastencodes.Esc or Tastencodes.Ruecktaste when lage.Folge => new(Tastenbefehl.Verschlucken),
            Tastencodes.Esc => new(Tastenbefehl.BlattZurueck),
            Tastencodes.Enter or Tastencodes.ZiffernblockEnter => new(Tastenbefehl.Einsetzen),
            _ => Bearbeitung(code, haltung.Umschalt, wortweise: false) ?? Eingabe(zeichen, lage.Folge),
        };
    }

    private static Deutung MitStrg(int code, Schreiblage lage)
    {
        if (Bearbeitung(code, lage.Haltung.Umschalt, wortweise: true) is { } bearbeitung)
        {
            return bearbeitung;
        }

        if (lage.Haltung.AltGr)
        {
            return new(Tastenbefehl.Verschlucken);
        }

        return lage.Beschriftung switch
        {
            "a" => Puffer(new(Pufferbefehl.Alles)),
            "c" or "x" or "v" => new(Tastenbefehl.Zwischenablage),
            _ => new(lage.Groessentaste ?? Tastenbefehl.Verschlucken),
        };
    }

    // Löschen und Bewegen: ohne Strg zeichenweise, mit Strg wortweise.
    private static Deutung? Bearbeitung(int code, bool umschalt, bool wortweise)
    {
        Pufferbefehl? befehl = code switch
        {
            Tastencodes.Ruecktaste => Pufferbefehl.LoescheZurueck,
            Tastencodes.Entf => Pufferbefehl.LoescheVor,
            Tastencodes.Links => Pufferbefehl.Links,
            Tastencodes.Rechts => Pufferbefehl.Rechts,
            Tastencodes.Pos1 => Pufferbefehl.Anfang,
            Tastencodes.Ende => Pufferbefehl.Ende,
            _ => null,
        };

        return befehl is { } gefunden
            ? Puffer(new(gefunden) { Wortweise = wortweise, Markierend = umschalt })
            : null;
    }

    // Zusammengesetzte Zeichen wiederholt das Halten nicht: die Folge gab es nur einmal.
    private static Deutung Eingabe(string zeichen, bool folge) =>
        zeichen.Length == 0 || zeichen.Any(char.IsControl)
            ? new(Tastenbefehl.Verschlucken)
            : Puffer(new(Pufferbefehl.Einfuegen) { Text = zeichen }) with { Einmalig = folge };

    private static Deutung Puffer(Pufferschritt schritt) => new(Tastenbefehl.Puffer) { Schritt = schritt };
}
