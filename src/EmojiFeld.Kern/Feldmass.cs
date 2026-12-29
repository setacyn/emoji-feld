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
}

// Index je Art: Ansicht, Abschnitt (Reiter und Überschrift) oder Eintrag der Ansicht.
public readonly record struct Platz(Zielart Art, int Index, Rechteck Feld);

/// <summary>
/// Aufteilung des Feldes in logischen Bildpunkten: Ansichten, Suchfeld, Abschnitte, Raster, Fußzeile.
/// Zeichnen und Maustreffer lesen dieselbe Liste der Plätze.
/// </summary>
public sealed record Feldmass(int Zelle, Rastermass Raster)
{
    public int Rand { get; init; } = 8;

    public int Ansichtsleiste { get; init; } = 30;

    public int Suchzeile { get; init; } = 30;

    public int Abschnittsleiste { get; init; } = 32;

    public int Fusszeile { get; init; } = 28;

    public int Breite => (2 * Rand) + (Raster.Spalten * Zelle);

    public int Hoehe => Rasterfeld.Y + Rasterfeld.Hoehe + Fusszeile + Rand;

    /// <summary>Höhe von Ansichten und Suchfeld: der Griff zum Verschieben.</summary>
    public int Kopfhoehe => Rand + Ansichtsleiste + Suchzeile;

    public Rechteck Suchfeld => new(Rand, Rand + Ansichtsleiste + 2, Raster.Spalten * Zelle, Suchzeile - 4);

    public Rechteck Rasterfeld => new(
        Rand, Rand + Ansichtsleiste + Suchzeile + Abschnittsleiste, Raster.Spalten * Zelle, Raster.Zeilen * Zelle);

    public Rechteck Fuss => new(Rand, Rasterfeld.Y + Rasterfeld.Hoehe, Raster.Spalten * Zelle, Fusszeile);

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
    }

    public Platz Treffer(double x, double y, Auswahl auswahl) =>
        Ordne(auswahl).FirstOrDefault(p => p.Feld.Enthaelt(x, y));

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
                    yield return new(Zielart.Eintrag, zeile.Start + i, new(raster.X + (i * breite), y, breite, hoehe));
                }
            }

            y += hoehe;
        }
    }
}
