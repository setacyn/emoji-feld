namespace EmojiFeld.Kern;

/// <summary>Was im Editor eines Ablaufs offen ist.</summary>
public enum Listenlage
{
    /// <summary>Kein Editor eines Ablaufs.</summary>
    Keine,

    /// <summary>Der Ablauf als Text.</summary>
    Text,

    /// <summary>Als Liste, eine Zeile gewählt.</summary>
    Zeile,

    /// <summary>Als Liste, geschrieben wird im Wert der Zeile.</summary>
    Wert,
}

/// <summary>Wovon die Bedeutung einer Taste beim Schreiben im Feld abhängt.</summary>
public readonly record struct Schreiblage(Haltung Haltung, int Schliesstaste)
{
    /// <summary>Wie die Taste beschriftet ist, für Strg-Befehle.</summary>
    public string? Beschriftung { get; init; }

    /// <summary>Was die Taste zusammen mit Strg an der Größe ändert; nichts, wenn sie das nicht tut.</summary>
    public Tastenbefehl? Groessentaste { get; init; }

    /// <summary>Ob vor dieser Taste eine Akzent-Folge angefangen war.</summary>
    public bool Folge { get; init; }

    /// <summary>Der Editor mit Titel und Text ist offen, nicht das Titelblatt.</summary>
    public bool ImEditor { get; init; }

    /// <summary>Im Editor: geschrieben wird gerade im Titel, nicht im Text.</summary>
    public bool ImTitel { get; init; }

    /// <summary>Im Editor steht eine Rückfrage: nur ihre Antworten zählen.</summary>
    public bool Rueckfrage { get; init; }

    public Listenlage Liste { get; init; }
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

        if (lage.Rueckfrage)
        {
            return BeiRueckfrage(code, lage);
        }

        if (lage is { ImTitel: false, Liste: Listenlage.Zeile or Listenlage.Wert })
        {
            return InDerListe(code, lage, zeichen);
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
            Tastencodes.Enter or Tastencodes.ZiffernblockEnter => Enter(lage),
            _ => (lage.ImEditor ? ImEditor(code, lage) : null)
                ?? Bearbeitung(code, haltung.Umschalt, wortweise: false)
                ?? Eingabe(zeichen, lage.Folge),
        };
    }

    private static Deutung Enter(Schreiblage lage) => !lage.ImEditor
        ? new(Tastenbefehl.Einsetzen)
        : lage.ImTitel
            ? new(Tastenbefehl.FeldWechsel)
            : Puffer(new(Pufferbefehl.Einfuegen) { Text = "\n" });

    // Was der Editor zusätzlich kennt: Tab, F3 und die Bewegung nach sichtbaren Zeilen.
    private static Deutung? ImEditor(int code, Schreiblage lage)
    {
        var umschalt = lage.Haltung.Umschalt;

        if (code == Tastencodes.F3 && !umschalt)
        {
            return new(Tastenbefehl.Spaeter);
        }

        // Im Text ein Tabulator, aus dem Titel in den Text, mit Umschalt aus dem Text in den Titel.
        if (code == Tastencodes.Tab)
        {
            return (lage.ImTitel, umschalt) switch
            {
                (false, false) => Puffer(new(Pufferbefehl.Einfuegen) { Text = "\t" }),
                (true, true) => new Deutung(Tastenbefehl.Verschlucken),
                _ => new Deutung(Tastenbefehl.FeldWechsel),
            };
        }

        Bewegung? zeile = code switch
        {
            Tastencodes.Hoch => Bewegung.Hoch,
            Tastencodes.Runter => Bewegung.Runter,
            Tastencodes.BildHoch => Bewegung.SeiteHoch,
            Tastencodes.BildRunter => Bewegung.SeiteRunter,
            _ => null,
        };

        if (zeile is not { } bewegung)
        {
            return null;
        }

        return lage.ImTitel
            ? new(Tastenbefehl.Verschlucken)
            : new Deutung(Tastenbefehl.Zeile, bewegung) { Markierend = umschalt };
    }

    private static Deutung BeiRueckfrage(int code, Schreiblage lage)
    {
        if (!lage.Haltung.Strg)
        {
            return new(code == Tastencodes.Esc ? Tastenbefehl.BlattZurueck : Tastenbefehl.Verschlucken);
        }

        return code switch
        {
            Tastencodes.Enter or Tastencodes.ZiffernblockEnter => new(Tastenbefehl.Speichern),
            Tastencodes.Entf => new(Tastenbefehl.Verwerfen),
            _ when !lage.Haltung.AltGr && lage.Beschriftung == "s" => new(Tastenbefehl.Speichern),
            _ => new(lage.Haltung.AltGr ? Tastenbefehl.Verschlucken : lage.Groessentaste ?? Tastenbefehl.Verschlucken),
        };
    }

    private static Deutung MitStrg(int code, Schreiblage lage)
    {
        if (lage.ImEditor && code is Tastencodes.Enter or Tastencodes.ZiffernblockEnter)
        {
            return new(Tastenbefehl.Speichern);
        }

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
            "v" => new(Tastenbefehl.ZwischenablageEinfuegen),
            "c" or "x" => new(Tastenbefehl.Zwischenablage),
            "s" when lage.ImEditor => new(Tastenbefehl.Speichern),
            "e" when lage.ImEditor => new(Tastenbefehl.ExternOeffnen),
            "l" when lage.Liste != Listenlage.Keine => new(Tastenbefehl.AnsichtWechseln),
            "z" when lage.ImEditor => Puffer(
                new(lage.Haltung.Umschalt ? Pufferbefehl.Wiederholen : Pufferbefehl.Rueckgaengig)),
            "y" when lage.ImEditor => Puffer(new(Pufferbefehl.Wiederholen)),
            _ => new(lage.Groessentaste ?? Tastenbefehl.Verschlucken),
        };
    }

    // Die Liste eines Ablaufs: bei gewählter Zeile wählen, wechseln, anlegen und schieben die Tasten, im Wert
    // schreiben sie wie im Text. Was hier nicht steht, gilt wie im Editor.
    private static Deutung InDerListe(int code, Schreiblage lage, string zeichen)
    {
        var haltung = lage.Haltung;
        var imWert = lage.Liste == Listenlage.Wert;

        // Mitten in einer Akzent-Folge brechen Esc und die Rücktaste nur diese ab.
        if (lage.Folge && code is Tastencodes.Esc or Tastencodes.Ruecktaste)
        {
            return new(Tastenbefehl.Verschlucken);
        }

        if (haltung.Strg)
        {
            return MitStrgInDerListe(code, lage, imWert);
        }

        Bewegung? zeile = code switch
        {
            Tastencodes.Hoch => Bewegung.Hoch,
            Tastencodes.Runter => Bewegung.Runter,
            Tastencodes.BildHoch => Bewegung.SeiteHoch,
            Tastencodes.BildRunter => Bewegung.SeiteRunter,
            Tastencodes.Pos1 when !imWert => Bewegung.Anfang,
            Tastencodes.Ende when !imWert => Bewegung.Ende,
            _ => null,
        };

        if (zeile is { } bewegung)
        {
            return new(Tastenbefehl.ListeWaehlen, bewegung);
        }

        return code switch
        {
            Tastencodes.F3 when !haltung.Umschalt => new(Tastenbefehl.Spaeter),
            Tastencodes.F8 => new(Tastenbefehl.ZumFehler),
            Tastencodes.Esc => new(imWert ? Tastenbefehl.ListeSchliessen : Tastenbefehl.BlattZurueck),
            Tastencodes.Tab when haltung.Umschalt && !imWert => new(Tastenbefehl.FeldWechsel),
            Tastencodes.Tab or Tastencodes.Enter or Tastencodes.ZiffernblockEnter =>
                new(imWert ? Tastenbefehl.ListeSchliessen : Tastenbefehl.ListeOeffnen),
            _ => imWert
                ? Bearbeitung(code, haltung.Umschalt, wortweise: false) ?? Eingabe(zeichen, lage.Folge)
                : BeiGewaehlterZeile(code, zeichen),
        };
    }

    private static Deutung BeiGewaehlterZeile(int code, string zeichen) => code switch
    {
        Tastencodes.Links => new(Tastenbefehl.ArtWechseln, Bewegung.Links),
        Tastencodes.Rechts => new(Tastenbefehl.ArtWechseln, Bewegung.Rechts),
        Tastencodes.Einfg => new(Tastenbefehl.ZeileNeu),
        Tastencodes.Entf => new(Tastenbefehl.ZeileLoeschen),
        Tastencodes.Ruecktaste => new(Tastenbefehl.ListeRuecktaste),
        _ when zeichen.Length == 0 || zeichen.Any(char.IsControl) => new(Tastenbefehl.Verschlucken),
        _ => new(Tastenbefehl.ListeZeichen, Zeichen: zeichen),
    };

    // Strg+↑ ↓ schiebt die Zeile, auch aus dem Wert; bei gewählter Zeile wählen Strg+Pos1 und Ende wie ohne Strg.
    private static Deutung MitStrgInDerListe(int code, Schreiblage lage, bool imWert) => code switch
    {
        Tastencodes.Hoch => new(Tastenbefehl.ZeileSchieben, Bewegung.Hoch),
        Tastencodes.Runter => new(Tastenbefehl.ZeileSchieben, Bewegung.Runter),
        Tastencodes.Pos1 when !imWert => new(Tastenbefehl.ListeWaehlen, Bewegung.Anfang),
        Tastencodes.Ende when !imWert => new(Tastenbefehl.ListeWaehlen, Bewegung.Ende),
        Tastencodes.Links or Tastencodes.Rechts or Tastencodes.Entf or Tastencodes.Ruecktaste when !imWert =>
            new(Tastenbefehl.Verschlucken),
        _ when !imWert && !lage.Haltung.AltGr && lage.Beschriftung == "a" => new(Tastenbefehl.Verschlucken),
        _ => MitStrg(code, lage),
    };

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
