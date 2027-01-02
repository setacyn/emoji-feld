namespace EmojiFeld.Kern.Ablaeufe;

/// <summary>Was eine Zeile eines Ablauftexts ist: nach ihrem Anweisungswort, wie der Leser es liest.</summary>
public enum Zeilenart
{
    Text,
    Taste,
    Pause,
    Takt,
    Wiederholen,
    Stopp,

    /// <summary>Beginnt mit „#“.</summary>
    Notiz,

    /// <summary>Nicht verstanden: die Liste zeigt sie nur, ändern lässt sie sich als Text.</summary>
    Gesperrt,
}

/// <summary>Eine sichtbare Zeile eines Ablauftexts. Alle Stellen zählen im ganzen Text.</summary>
public sealed record Listenzeile
{
    /// <summary>Die Zeile des Texts, ab 0; Leerzeilen zählen mit.</summary>
    public required int Nummer { get; init; }

    public required int Anfang { get; init; }

    /// <summary>Hinter dem letzten Zeichen, vor dem Umbruch.</summary>
    public required int Ende { get; init; }

    public required Zeilenart Art { get; init; }

    /// <summary>Wo nach der Einrückung das Anweisungswort beginnt.</summary>
    public required int WortAnfang { get; init; }

    public required int WortEnde { get; init; }

    /// <summary>Wo der Wert beginnt: bei „text“ hinter dem ersten Anführungszeichen, gesperrt am Zeilenanfang.</summary>
    public required int WertAnfang { get; init; }

    /// <summary>Wo der Wert endet: bei „text“ vor dem letzten Anführungszeichen, sonst am Zeilenende.</summary>
    public required int WertEnde { get; init; }

    /// <summary>Die wievielte unter Text, Taste und Pause, ab 1.</summary>
    public int? Schritt { get; init; }

    /// <summary>Warum der Leser die Zeile nicht versteht; nie ihr Inhalt.</summary>
    public string? Fehler { get; init; }

    public bool Aenderbar => Art != Zeilenart.Gesperrt;

    public bool IstSchritt => Art is Zeilenart.Text or Zeilenart.Taste or Zeilenart.Pause;

    /// <summary>Steht nach dem Wort nichts, gehört vor das erste Zeichen des Werts ein Zwischenraum.</summary>
    public bool BrauchtZwischenraum =>
        Art is Zeilenart.Taste or Zeilenart.Pause or Zeilenart.Takt or Zeilenart.Wiederholen or Zeilenart.Stopp
        && WertAnfang == WortEnde;

    /// <summary>Wie die Zeile in einer Meldung heißt: „Schritt 2“, sonst ihre Art.</summary>
    public string Name => Schritt is { } nummer
        ? $"Schritt {nummer}"
        : Art switch
        {
            Zeilenart.Takt => "Takt",
            Zeilenart.Wiederholen => "Wiederholen",
            Zeilenart.Stopp => "Stopp",
            Zeilenart.Notiz => "Notiz",
            _ => "Unbekannte Zeile",
        };

    public string Wert(string text) => text[WertAnfang..WertEnde];
}

/// <summary>
/// Liest einen Ablauftext als Liste: je Zeile höchstens ein Eintrag, Leerzeilen zeigt sie nicht. Was eine Zeile ist,
/// entscheiden dieselben Regeln wie beim <see cref="Ablaufleser"/>.
/// </summary>
public static class Ablaufliste
{
    public static IReadOnlyList<Listenzeile> Lies(string text)
    {
        var zeilen = text.Split('\n');
        var fehler = Ablaufleser.Zeilenfehler(zeilen);
        var liste = new List<Listenzeile>();
        var anfang = 0;
        var schritte = 0;

        for (var i = 0; i < zeilen.Length; i++)
        {
            if (Zeile(zeilen[i], i, anfang) is { } zeile)
            {
                liste.Add(zeile with { Schritt = zeile.IstSchritt ? ++schritte : null, Fehler = fehler[i] });
            }

            anfang += zeilen[i].Length + 1;
        }

        return liste;
    }

    // Nichts für eine Zeile, die nur aus Leerraum besteht und nichts Verbotenes enthält.
    private static Listenzeile? Zeile(string roh, int nummer, int anfang)
    {
        var gesperrt = new Listenzeile
        {
            Nummer = nummer,
            Anfang = anfang,
            Ende = anfang + roh.Length,
            Art = Zeilenart.Gesperrt,
            WortAnfang = anfang,
            WortEnde = anfang,
            WertAnfang = anfang,
            WertEnde = anfang + roh.Length,
        };

        if (roh.Any(Ablaufleser.Verboten))
        {
            return gesperrt;
        }

        var zeile = roh.Trim();

        if (zeile.Length == 0)
        {
            return null;
        }

        var einrueckung = roh.Length - roh.TrimStart().Length;

        if (zeile[0] == '#')
        {
            var hinter = einrueckung + 1;
            return gesperrt with
            {
                Art = Zeilenart.Notiz,
                WortAnfang = anfang + einrueckung,
                WortEnde = anfang + hinter,
                WertAnfang = anfang + Wertbeginn(roh, hinter),
            };
        }

        var (wort, rest) = Ablaufleser.Zerlege(zeile);
        var wortende = einrueckung + wort.Length;
        var art = Art(wort);
        var anweisung = gesperrt with { Art = art, WortAnfang = anfang + einrueckung, WortEnde = anfang + wortende };

        if (art == Zeilenart.Text)
        {
            return Ablaufleser.InAnfuehrung(rest)
                ? anweisung with
                {
                    WertAnfang = anfang + roh.IndexOf('"', wortende) + 1,
                    WertEnde = anfang + roh.LastIndexOf('"'),
                }
                : gesperrt;
        }

        // Folgt auf das Wort anderer Leerraum, ließe sich nichts anfügen, ohne dass es ein anderes Wort würde.
        return art == Zeilenart.Gesperrt || (wortende < roh.Length && roh[wortende] is not (' ' or '\t'))
            ? gesperrt
            : anweisung with { WertAnfang = anfang + Wertbeginn(roh, wortende) };
    }

    // Der Wert beginnt hinter dem Zwischenraum. Steht dahinter nichts, beginnt er nach dem ersten Zeichen davon:
    // was man dort tippt, lässt sich so auch wieder löschen.
    private static int Wertbeginn(string roh, int ab)
    {
        var stelle = ab;

        while (stelle < roh.Length && roh[stelle] is ' ' or '\t')
        {
            stelle++;
        }

        return stelle < roh.Length ? stelle : Math.Min(ab + 1, roh.Length);
    }

    private static Zeilenart Art(string wort) => wort.ToLowerInvariant() switch
    {
        "text" => Zeilenart.Text,
        "taste" => Zeilenart.Taste,
        "pause" => Zeilenart.Pause,
        "takt" => Zeilenart.Takt,
        "wiederhole" => Zeilenart.Wiederholen,
        "stopp" => Zeilenart.Stopp,
        _ => Zeilenart.Gesperrt,
    };
}

/// <summary>
/// Ein Entwurf als Liste mit seiner Wahl: die Zeile mit dem Cursor des Texts, oder „＋ Schritt“ darunter.
/// </summary>
/// <param name="Zeilen">Die sichtbaren Zeilen.</param>
/// <param name="Gewaehlt">Nummer des gewählten Eintrags; hinter der letzten Zeile „＋ Schritt“.</param>
/// <param name="ImWert">Ob im Wert der gewählten Zeile geschrieben wird.</param>
public sealed record Listenbild(IReadOnlyList<Listenzeile> Zeilen, int Gewaehlt, bool ImWert)
{
    public Listenzeile? Zeile => Gewaehlt < Zeilen.Count ? Zeilen[Gewaehlt] : null;

    /// <summary>Die Zeilen und „＋ Schritt“.</summary>
    public int Eintraege => Zeilen.Count + 1;

    public int Schritte => Zeilen.Count(z => z.IstSchritt);

    /// <summary>Wo die Liste anfängt, wenn sie rollen muss: bei der ersten Anweisung.</summary>
    public int ErsteAnweisung => Finde(z => z.Art != Zeilenart.Notiz) ?? 0;

    /// <summary>Die erste Zeile, die der Leser nicht versteht.</summary>
    public int? Fehlerzeile => Finde(z => z.Fehler is not null);

    /// <param name="puffer">Der Text mit seinem Cursor.</param>
    /// <param name="aufPlus">Gewählt ist „＋ Schritt“, wo immer der Cursor steht.</param>
    /// <param name="imWert">Geschrieben werden soll im Wert; in einer gesperrten Zeile geht das nicht.</param>
    public static Listenbild Von(Editierpuffer puffer, bool aufPlus, bool imWert)
    {
        var zeilen = Ablaufliste.Lies(puffer.Text);
        var gewaehlt = aufPlus ? zeilen.Count : Wahl(zeilen, puffer);
        return new(zeilen, gewaehlt, imWert && gewaehlt < zeilen.Count && zeilen[gewaehlt].Aenderbar);
    }

    /// <summary>Der erste Schritt, sonst die erste Zeile; ohne Zeilen „＋ Schritt“.</summary>
    public int ErsterSchritt() => Finde(z => z.IstSchritt) ?? 0;

    /// <summary>Was unter der Liste steht: wie die Prüfzeile des Texts, doch die Zeile so genannt, wie man sie sieht.</summary>
    public Ablaufpruefung Pruefung(string text)
    {
        var gesamt = Ablaufpruefung.Von(text);
        return gesamt.Gilt || Fehlerzeile is not { } i
            ? gesamt
            : new(false, $"{Zeilen[i].Name}: {Zeilen[i].Fehler}");
    }

    // Steht der Cursor in einer Leerzeile, gilt die nächste sichtbare, dahinter die letzte.
    private static int Wahl(IReadOnlyList<Listenzeile> zeilen, Editierpuffer puffer)
    {
        var nummer = puffer.Text.AsSpan(0, puffer.Cursor).Count('\n');

        for (var i = 0; i < zeilen.Count; i++)
        {
            if (zeilen[i].Nummer >= nummer)
            {
                return i;
            }
        }

        return Math.Max(0, zeilen.Count - 1);
    }

    private int? Finde(Predicate<Listenzeile> gesucht)
    {
        for (var i = 0; i < Zeilen.Count; i++)
        {
            if (gesucht(Zeilen[i]))
            {
                return i;
            }
        }

        return null;
    }
}
