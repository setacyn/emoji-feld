namespace EmojiFeld.Kern;

// Zeilen: Höhe des Rasters in Zellen.
public readonly record struct Rastermass(int Spalten, int Zeilen);

public enum Bewegung
{
    Links,
    Rechts,
    Hoch,
    Runter,
    Anfang,
    Ende,
    SeiteHoch,
    SeiteRunter,
}

/// <summary>
/// Unveränderlicher Zustand des offenen Feldes: Ansicht, gewählter Eintrag, Rollstand. Suche und
/// Hautton-Wahl liegen als Sonderansicht darüber; darunter bleibt die Stelle gemerkt.
/// </summary>
public sealed record Auswahl
{
    private Auswahl(IReadOnlyList<Ansicht> ansichten, Rastermass mass)
    {
        Ansichten = ansichten;
        Mass = mass;
    }

    /// <summary>Die festen Ansichten: Senke, Emojis, Symbole, Kaomoji und gegebenenfalls Bausteine.</summary>
    public IReadOnlyList<Ansicht> Ansichten { get; private init; }

    public Rastermass Mass { get; }

    public int AnsichtIndex { get; private init; }

    public Ansicht? Sonder { get; private init; }

    /// <summary>Das Getippte; lebt nur, solange das Feld offen ist.</summary>
    public string Suche { get; private init; } = string.Empty;

    public int Index { get; private init; }

    public int ErsteZeile { get; private init; }

    private (int Index, int ErsteZeile) Darunter { get; init; }

    public Ansicht Aktuell => Sonder ?? Ansichten[AnsichtIndex];

    public IEintrag? Gewaehlt => Aktuell.Eintrag(Index);

    public int Abschnitt => Aktuell.AbschnittVon(Index);

    /// <summary>Beim Öffnen: die Senke, solange sie leer ist die Emojis.</summary>
    public static Auswahl Oeffne(IReadOnlyList<Ansicht> ansichten, Rastermass mass)
    {
        var start = 0;

        while (start < ansichten.Count - 1 && ansichten[start].Anzahl == 0)
        {
            start++;
        }

        return new Auswahl(ansichten, mass) { AnsichtIndex = start };
    }

    /// <summary>Wählt einen Eintrag (begrenzt) und rollt ihn samt Überschrift ins Bild.</summary>
    public Auswahl Waehle(int index)
    {
        var neu = Math.Clamp(index, 0, Math.Max(0, Aktuell.Anzahl - 1));
        return this with { Index = neu, ErsteZeile = Rollstand(Aktuell, neu, ErsteZeile) };
    }

    public Auswahl Bewege(Bewegung bewegung) => Waehle(bewegung switch
    {
        Bewegung.Links => Index - 1,
        Bewegung.Rechts => Index + 1,
        Bewegung.Hoch => Zeilenweise(-1),
        Bewegung.Runter => Zeilenweise(1),
        Bewegung.Anfang => Aktuell.Anzahl == 0 ? 0 : Aktuell.Anfang(Abschnitt),
        Bewegung.Ende => Aktuell.Anzahl == 0 ? 0 : Aktuell.Anfang(Abschnitt + 1) - 1,
        Bewegung.SeiteHoch => Zeilenweise(1 - Mass.Zeilen),
        Bewegung.SeiteRunter => Zeilenweise(Mass.Zeilen - 1),
        _ => Index,
    });

    /// <summary>
    /// Wählt diesen Eintrag: in der gezeigten Ansicht, sonst in der Ansicht „Bausteine“. Gibt es ihn in keiner,
    /// bleibt alles.
    /// </summary>
    public Auswahl WaehleEintrag(string schluessel)
    {
        if (Stelle(Aktuell, schluessel) is { } hier)
        {
            return Waehle(hier);
        }

        for (var i = 0; i < Ansichten.Count; i++)
        {
            if (Ansichten[i].Art == Ansichtsart.Bausteine && Stelle(Ansichten[i], schluessel) is { } dort)
            {
                return ZeigeAnsicht(i).Waehle(dort);
            }
        }

        return this;
    }

    private static int? Stelle(Ansicht ansicht, string schluessel)
    {
        for (var i = 0; i < ansicht.Anzahl; i++)
        {
            if (ansicht.Eintrag(i)!.Schluessel == schluessel)
            {
                return i;
            }
        }

        return null;
    }

    /// <summary>
    /// Springt an den Anfang des nächsten oder vorigen Abschnitts und über den Rand in die benachbarte
    /// Ansicht; in einer Sonderansicht nur im Kreis.
    /// </summary>
    public Auswahl WechsleAbschnitt(int schritt)
    {
        var ziel = Abschnitt + schritt;
        var zahl = Aktuell.Abschnitte.Count;

        if (ziel >= 0 && ziel < zahl)
        {
            return ZeigeAbschnitt(ziel);
        }

        if (Sonder is not null)
        {
            return zahl == 0 ? this : ZeigeAbschnitt((ziel + zahl) % zahl);
        }

        var nachbar = WechsleAnsicht(schritt);
        return schritt < 0 ? nachbar.ZeigeAbschnitt(nachbar.Aktuell.Abschnitte.Count - 1) : nachbar;
    }

    public Auswahl ZeigeAbschnitt(int abschnitt)
    {
        if (abschnitt < 0 || abschnitt >= Aktuell.Abschnitte.Count)
        {
            return this;
        }

        // Die Überschrift des Abschnitts oben ins Bild.
        var erste = Aktuell.Zeilen.TakeWhile(z => z.Abschnitt < abschnitt).Count();
        return this with { Index = Aktuell.Anfang(abschnitt), ErsteZeile = erste };
    }

    /// <summary>Nächste oder vorige Ansicht mit Inhalt, im Kreis.</summary>
    public Auswahl WechsleAnsicht(int schritt)
    {
        var zahl = Ansichten.Count;

        for (var i = 1; i <= zahl; i++)
        {
            var ziel = (((AnsichtIndex + (i * Math.Sign(schritt))) % zahl) + zahl) % zahl;

            if (Ansichten[ziel].Anzahl > 0)
            {
                return ZeigeAnsicht(ziel);
            }
        }

        return this;
    }

    /// <summary>Zeigt eine feste Ansicht; Suche und Hautton-Wahl enden.</summary>
    public Auswahl ZeigeAnsicht(int ansicht) =>
        ansicht < 0 || ansicht >= Ansichten.Count
            ? this
            : this with { AnsichtIndex = ansicht, Sonder = null, Suche = string.Empty, Index = 0, ErsteZeile = 0 };

    public Auswahl MitSonder(Ansicht sonder, string suche = "", int index = 0) => (this with
    {
        Sonder = sonder,
        Suche = suche,
        Index = 0,
        ErsteZeile = 0,
        Darunter = Sonder is null ? (Index, ErsteZeile) : Darunter,
    }).Waehle(index);

    // Unter der Sonderansicht kann die gemerkte Stelle inzwischen fehlen (Eintrag entfernt): Waehle begrenzt sie.
    public Auswahl OhneSonder() => Sonder is null
        ? this
        : (this with { Sonder = null, Suche = string.Empty, ErsteZeile = Darunter.ErsteZeile, Darunter = default })
            .Waehle(Darunter.Index);

    /// <summary>
    /// Neue Ansichten (nach dem Anheften): die Auswahl bleibt auf demselben Eintrag, wenn es ihn im
    /// selben Abschnitt noch gibt.
    /// </summary>
    public Auswahl MitAnsichten(IReadOnlyList<Ansicht> ansichten)
    {
        var neu = this with { Ansichten = ansichten };

        if (Sonder is not null || Gewaehlt is not { } alt)
        {
            return neu;
        }

        var titel = Aktuell.Abschnitte[Abschnitt].Titel;
        var ansicht = neu.Aktuell;

        for (var i = 0; i < ansicht.Anzahl; i++)
        {
            if (ansicht.Eintrag(i)!.Schluessel == alt.Schluessel && ansicht.Abschnitte[ansicht.AbschnittVon(i)].Titel == titel)
            {
                return neu.Waehle(i);
            }
        }

        return neu.Waehle(Index);
    }

    /// <summary>
    /// Anderes Rastermaß bei offenem Feld: nichts wird umsortiert, die Auswahl bleibt auf demselben Eintrag und
    /// möglichst an derselben Stelle von oben. Kürzt die neue Breite ihn weg, gilt der letzte seines Abschnitts.
    /// </summary>
    public Auswahl MitRaster(Rastermass neu)
    {
        var ansichten = Ansichten.Select(a => a.MitSpalten(Mass.Spalten, neu.Spalten)).ToList();
        var sonder = Sonder?.MitSpalten(Mass.Spalten, neu.Spalten);
        var index = (sonder ?? ansichten[AnsichtIndex]).Entsprechung(Aktuell, Index);
        var umbrochen = new Auswahl(ansichten, neu)
        {
            AnsichtIndex = AnsichtIndex,
            Sonder = sonder,
            Suche = Suche,
            Index = index,
        };
        var vonOben = Aktuell.Anzahl == 0 ? 0 : Math.Max(0, Aktuell.ZeileVon(Index) - ErsteZeile);
        var darunter = default((int Index, int ErsteZeile));

        if (Sonder is not null)
        {
            var unten = ansichten[AnsichtIndex].Entsprechung(Ansichten[AnsichtIndex], Darunter.Index);
            darunter = (unten, umbrochen.Gefuellt(ansichten[AnsichtIndex], unten, Darunter.ErsteZeile));
        }

        var erste = umbrochen.Aktuell.Anzahl == 0 ? 0 : Math.Max(0, umbrochen.Aktuell.ZeileVon(index) - vonOben);

        return umbrochen with { ErsteZeile = umbrochen.Gefuellt(umbrochen.Aktuell, index, erste), Darunter = darunter };
    }

    // Wie Rollstand, lässt aber unten keinen leeren Platz, solange oben noch Zeilen verborgen sind.
    private int Gefuellt(Ansicht ansicht, int index, int erste)
    {
        var neu = Rollstand(ansicht, index, erste);

        while (neu > 0 && ansicht.Zeilen.Skip(neu - 1).Sum(z => z.Hoehe) <= 2 * Mass.Zeilen)
        {
            neu--;
        }

        return neu;
    }

    // Gleiche Spalte, n Eintragszeilen weiter; Überschriften zählen nicht.
    private int Zeilenweise(int schritte)
    {
        if (Aktuell.Anzahl == 0)
        {
            return 0;
        }

        var zeilen = Aktuell.Zeilen.Where(z => !z.Kopf).ToList();
        var hier = zeilen.FindIndex(z => Index >= z.Start && Index < z.Start + z.Anzahl);
        var ziel = Math.Clamp(hier + schritte, 0, zeilen.Count - 1);

        if (ziel == hier)
        {
            return Index;
        }

        // Zwischen verschieden breiten Abschnitten bleibt die Lage in der Breite erhalten.
        var spalten = Aktuell.Abschnitte[zeilen[hier].Abschnitt].Spalten;
        var zielSpalten = Aktuell.Abschnitte[zeilen[ziel].Abschnitt].Spalten;
        var spalte = (Index - zeilen[hier].Start) * zielSpalten / spalten;
        return zeilen[ziel].Start + Math.Min(spalte, zeilen[ziel].Anzahl - 1);
    }

    private int Rollstand(Ansicht ansicht, int index, int erste)
    {
        if (ansicht.Anzahl == 0)
        {
            return 0;
        }

        var zeile = ansicht.ZeileVon(index);
        var oben = zeile > 0 && ansicht.Zeilen[zeile - 1].Kopf ? zeile - 1 : zeile;
        var neu = Math.Min(erste, oben);

        while (neu < oben && ansicht.Zeilen.Skip(neu).Take(zeile - neu + 1).Sum(z => z.Hoehe) > 2 * Mass.Zeilen)
        {
            neu++;
        }

        return neu;
    }
}
