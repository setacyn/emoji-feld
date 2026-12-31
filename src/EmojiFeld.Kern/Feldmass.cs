using EmojiFeld.Kern.Ablaeufe;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Kern;

public readonly record struct Rechteck(int X, int Y, int Breite, int Hoehe)
{
    public bool Enthaelt(double x, double y) => x >= X && x < X + Breite && y >= Y && y < Y + Hoehe;
}

public enum Zielart
{
    Nichts,
    Ansicht,
    Abschnitt,
    Ueberschrift,
    Eintrag,

    // Knöpfe im Feld. Zahnrad: Index des Eintrags, -1 meint den gewählten.
    Schliessen,
    Favorit,
    Zahnrad,
    Tasten,

    // Auf den Blättern. Punkt: Index im Menü; Kappe: Tastencode.
    Art,
    Einsetzen,
    Zurueck,
    Bearbeiten,
    Punkt,
    Kappe,
    Loesen,

    // Auf dem Titelblatt.
    Titelfeld,
}

// Index je Art: Ansicht, Abschnitt (Reiter und Überschrift) oder Eintrag der Ansicht.
public readonly record struct Platz(Zielart Art, int Index, Rechteck Feld);

/// <summary>
/// Aufteilung des Feldes in logischen Bildpunkten: Ansichten, Suchfeld, Abschnitte, Raster, Fußzeile.
/// Zeichnen und Maustreffer lesen dieselbe Liste der Plätze.
/// </summary>
public sealed record Feldmass(int Zelle, Rastermass Raster)
{
    private const int Griffseite = 14;
    private const int Titelrand = 40;

    public int Rand { get; init; } = 8;

    public int Ansichtsleiste { get; init; } = 30;

    public int Suchzeile { get; init; } = 30;

    public int Abschnittsleiste { get; init; } = 32;

    public int Fusszeile { get; init; } = 28;

    /// <summary>Zeigt die Knöpfe zum Schließen, Anheften, für das Zahnrad und das Tastenbild.</summary>
    public bool Knoepfe { get; init; }

    /// <summary>Die Ecke unten rechts lässt sich ziehen; zu sehen ist der Griff nur mit <see cref="Knoepfe"/>.</summary>
    public bool Griff { get; init; }

    /// <summary>Vergrößerung in Prozent. Alle Maße hier gelten bei 100; das Bild wird als Ganzes skaliert.</summary>
    public int Zoom { get; init; } = 100;

    /// <summary>So groß liegt das Feld auf dem Bildschirm.</summary>
    public Abmessung Aussen => new(((Breite * Zoom) + 50) / 100, ((Hoehe * Zoom) + 50) / 100);

    public Rechteck Grifffeld => new(Breite - Griffseite, Hoehe - Griffseite, Griffseite, Griffseite);

    public int Breite => (2 * Rand) + (Raster.Spalten * Zelle);

    public int Hoehe => Rasterfeld.Y + Rasterfeld.Hoehe + Fusszeile + Rand;

    /// <summary>Höhe von Ansichten und Suchfeld: der Griff zum Verschieben.</summary>
    public int Kopfhoehe => Rand + Ansichtsleiste + Suchzeile;

    public Rechteck Suchfeld => new(Rand, Rand + Ansichtsleiste + 2, Raster.Spalten * Zelle, Suchzeile - 4);

    public Rechteck Rasterfeld => new(
        Rand, Rand + Ansichtsleiste + Suchzeile + Abschnittsleiste, Raster.Spalten * Zelle, Raster.Zeilen * Zelle);

    public Rechteck Fuss => new(Rand, Rasterfeld.Y + Rasterfeld.Hoehe, Raster.Spalten * Zelle, Fusszeile);

    /// <summary>Vorschau: Name und Umfang oben.</summary>
    public Rechteck Vorschaukopf => new(Rand, Rand, Raster.Spalten * Zelle, Ansichtsleiste);

    /// <summary>Vorschau: die Knöpfe unten.</summary>
    public Rechteck Knopfzeile => new(Rand, Hoehe - Rand - Fusszeile, Raster.Spalten * Zelle, Fusszeile);

    /// <summary>Vorschau: der Hinweis auf eine Shell, über den Knöpfen.</summary>
    public Rechteck Warnzeile => Knopfzeile with { Y = Knopfzeile.Y - Fusszeile };

    /// <summary>Vorschau: die Einfügeart.</summary>
    public Rechteck Artzeile => Warnzeile with { Y = Warnzeile.Y - Fusszeile };

    /// <summary>Vorschau: der Text selbst, zwischen Kopf und Einfügeart.</summary>
    public Rechteck Textfeld
    {
        get
        {
            var oben = Vorschaukopf.Y + Vorschaukopf.Hoehe + 2;
            return new(Rand, oben, Raster.Spalten * Zelle, Math.Max(0, Artzeile.Y - 4 - oben));
        }
    }

    /// <summary>Was auf einem Blatt anklickbar ist.</summary>
    public IEnumerable<Platz> Blattplaetze(Blatt blatt) => blatt switch
    {
        Vorschau => Vorschauplaetze(),
        Ablaufvorschau => Ablaufplaetze(),
        Menue menue => Menueplaetze(menue),
        Tastenbild bild => Tastenplaetze(bild),
        Titelblatt => Titelplaetze(),
        _ => [],
    };

    /// <summary>
    /// Titelblatt: das Feld für den Titel. Es liegt unter der Zieh-Zone des Kopfs, sonst zöge ein Zug darin das Feld.
    /// </summary>
    public Rechteck Titelfeld => new(Rand + Titelrand, Kopfhoehe + 2, (Raster.Spalten * Zelle) - Titelrand, Suchzeile);

    /// <summary>Titelblatt: „Titel“ links neben dem Feld.</summary>
    public Rechteck Titelbezeichnung => Titelfeld with { X = Rand, Breite = Titelrand };

    /// <summary>Titelblatt: ✕ oben rechts, das Titelfeld und unten die zwei Knöpfe.</summary>
    public IEnumerable<Platz> Titelplaetze()
    {
        var kopf = Vorschaukopf;
        yield return new(Zielart.Schliessen, 0, kopf with { X = kopf.X + kopf.Breite - kopf.Hoehe, Breite = kopf.Hoehe });
        yield return new(Zielart.Titelfeld, 0, Titelfeld);
        var knoepfe = Knopfzeile;
        var breite = Math.Min(170, (knoepfe.Breite - 8) / 2);
        yield return new(Zielart.Einsetzen, 0, knoepfe with { Breite = breite });
        yield return new(Zielart.Zurueck, 0, knoepfe with { X = knoepfe.X + breite + 8, Breite = breite });
    }

    public Platz Blatttreffer(double x, double y, Blatt blatt) =>
        Blattplaetze(blatt).LastOrDefault(p => p.Feld.Enthaelt(x, y));

    /// <summary>Menü: eine Zeile je Punkt unter dem Namen; bei kleinem Feld rücken sie zusammen.</summary>
    public IEnumerable<Platz> Menueplaetze(Menue menue)
    {
        var oben = Vorschaukopf.Y + Vorschaukopf.Hoehe + 4;
        var hoehe = Math.Min(Fusszeile + 6, (Hoehe - Rand - oben) / Math.Max(1, menue.Punkte.Count));

        return menue.Punkte.Select((_, i) =>
            new Platz(Zielart.Punkt, i, new(Rand, oben + (i * hoehe), Raster.Spalten * Zelle, hoehe)));
    }

    /// <summary>Breite einer Taste im Tastenbild.</summary>
    public double Tastenbreite => Raster.Spalten * Zelle / Tastenbild.Spalten;

    /// <summary>Höhe einer Tastenreihe.</summary>
    public int Tastenhoehe => (int)Math.Min(Tastenbreite * 1.35, (Hoehe - (2 * Rand) - Ansichtsleiste - (3 * Fusszeile)) / 4.0);

    /// <summary>Oberkante der Tasten.</summary>
    public int Tastenoben => Vorschaukopf.Y + Vorschaukopf.Hoehe + 4;

    public IEnumerable<Platz> Tastenplaetze(Tastenbild bild)
    {
        foreach (var kappe in bild.Kappen)
        {
            yield return new(Zielart.Kappe, kappe.Code, new(
                Rand + (int)(kappe.Spalte * Tastenbreite),
                Tastenoben + (kappe.Reihe * Tastenhoehe),
                (int)Tastenbreite,
                Tastenhoehe));
        }

        var kopf = Vorschaukopf;
        var zu = new Rechteck(kopf.X + kopf.Breite - kopf.Hoehe, kopf.Y, kopf.Hoehe, kopf.Hoehe);
        yield return new(Zielart.Zurueck, 0, zu);

        if (bild.Modus != Tastenbildmodus.Belegen)
        {
            var breite = Math.Min(80, kopf.Breite / 3);
            yield return new(Zielart.Loesen, 0, zu with { X = zu.X - breite - 6, Breite = breite, Y = zu.Y + 2, Hoehe = zu.Hoehe - 4 });
        }

        if (bild.Frage is not null)
        {
            var knoepfe = Knopfzeile;
            var breite = Math.Min(170, (knoepfe.Breite - 8) / 2);
            yield return new(Zielart.Einsetzen, 0, knoepfe with { Breite = breite });
            yield return new(Zielart.Zurueck, 1, knoepfe with { X = knoepfe.X + breite + 8, Breite = breite });
        }
    }

    /// <summary>Was in der Vorschau anklickbar ist.</summary>
    public IEnumerable<Platz> Vorschauplaetze()
    {
        var knoepfe = Knopfzeile;
        var anzahl = Knoepfe ? 3 : 2;
        var breite = Math.Min(170, (knoepfe.Breite - (8 * (anzahl - 1))) / anzahl);
        yield return new(Zielart.Art, 0, Artzeile);
        yield return new(Zielart.Einsetzen, 0, knoepfe with { Breite = breite });

        if (Knoepfe)
        {
            yield return new(Zielart.Bearbeiten, 0, knoepfe with { X = knoepfe.X + breite + 8, Breite = breite });
        }

        yield return new(Zielart.Zurueck, 0, knoepfe with { X = knoepfe.X + ((anzahl - 1) * (breite + 8)), Breite = breite });
    }

    /// <summary>Die Knöpfe unter der Vorschau eines Ablaufs; der erste ist breiter.</summary>
    public IEnumerable<Platz> Ablaufplaetze()
    {
        var knoepfe = Knopfzeile;
        var weitere = Knoepfe ? 2 : 1;
        var start = Math.Min(220, knoepfe.Breite / 2);
        var breite = Math.Min(120, (knoepfe.Breite - start - (8 * weitere)) / weitere);
        yield return new(Zielart.Einsetzen, 0, knoepfe with { Breite = start });
        var x = knoepfe.X + start + 8;

        if (Knoepfe)
        {
            yield return new(Zielart.Bearbeiten, 0, knoepfe with { X = x, Breite = breite });
            x += breite + 8;
        }

        yield return new(Zielart.Zurueck, 0, knoepfe with { X = x, Breite = breite });
    }

    /// <summary>Alles, was im Feld anklickbar ist oder überschrieben wird, an seinem Ort.</summary>
    public IEnumerable<Platz> Ordne(Auswahl auswahl)
    {
        var breite = Raster.Spalten * Zelle / auswahl.Ansichten.Count;

        for (var i = 0; i < auswahl.Ansichten.Count; i++)
        {
            yield return new(Zielart.Ansicht, i, new(Rand + (i * breite), Rand, breite, Ansichtsleiste));
        }

        var abschnitte = auswahl.Aktuell.Abschnitte.Count;
        var reiter = Math.Min(Zelle, Raster.Spalten * Zelle / Math.Max(1, abschnitte));
        var oben = Rand + Ansichtsleiste + Suchzeile;

        for (var i = 0; i < abschnitte; i++)
        {
            yield return new(Zielart.Abschnitt, i, new(Rand + (i * reiter), oben, reiter, Abschnittsleiste));
        }

        foreach (var platz in Zeilenplaetze(auswahl))
        {
            yield return platz;
        }

        if (!Knoepfe)
        {
            yield break;
        }

        var suche = Suchfeld;
        yield return new(Zielart.Schliessen, 0, new(suche.X + suche.Breite - suche.Hoehe, suche.Y, suche.Hoehe, suche.Hoehe));

        foreach (var platz in Fussknoepfe())
        {
            yield return platz;
        }
    }

    // Die Knöpfe liegen über den Einträgen und gehen ihnen vor.
    public Platz Treffer(double x, double y, Auswahl auswahl) =>
        Ordne(auswahl).LastOrDefault(p => p.Feld.Enthaelt(x, y));

    /// <summary>Rechts in der Fußzeile: Favorit, Zahnrad, Tastenbild.</summary>
    public IEnumerable<Platz> Fussknoepfe()
    {
        var fuss = Fuss;
        var (schmal, breit) = (Math.Min(30, fuss.Breite / 6), Math.Min(52, fuss.Breite / 4));
        var x = fuss.X + fuss.Breite - schmal;
        var tasten = new Rechteck(x, fuss.Y + 2, schmal, fuss.Hoehe - 4);
        var zahnrad = tasten with { X = x - breit - 2, Breite = breit };

        return
        [
            new(Zielart.Favorit, 0, tasten with { X = zahnrad.X - schmal - 2 }),
            new(Zielart.Zahnrad, -1, zahnrad),
            new(Zielart.Tasten, 0, tasten),
        ];
    }

    private IEnumerable<Platz> Zeilenplaetze(Auswahl auswahl)
    {
        var raster = Rasterfeld;
        var y = raster.Y;

        foreach (var zeile in auswahl.Aktuell.Zeilen.Skip(auswahl.ErsteZeile))
        {
            var hoehe = zeile.Hoehe * Zelle / 2;

            if (y + hoehe > raster.Y + raster.Hoehe)
            {
                yield break;
            }

            if (zeile.Kopf)
            {
                yield return new(Zielart.Ueberschrift, zeile.Abschnitt, new(raster.X, y, raster.Breite, hoehe));
            }
            else
            {
                var breite = raster.Breite / auswahl.Aktuell.Abschnitte[zeile.Abschnitt].Spalten;

                for (var i = 0; i < zeile.Anzahl; i++)
                {
                    var feld = new Rechteck(raster.X + (i * breite), y, breite, hoehe);
                    yield return new(Zielart.Eintrag, zeile.Start + i, feld);

                    if (Knoepfe && auswahl.Aktuell.Eintrag(zeile.Start + i) is Baustein)
                    {
                        var zahnrad = Math.Min(hoehe, breite / 4);
                        yield return new(Zielart.Zahnrad, zeile.Start + i, feld with { X = feld.X + feld.Breite - zahnrad, Breite = zahnrad });
                    }
                }
            }

            y += hoehe;
        }
    }
}
