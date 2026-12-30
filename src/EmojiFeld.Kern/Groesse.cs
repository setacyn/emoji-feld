namespace EmojiFeld.Kern;

/// <summary>Breite und Höhe in logischen Bildpunkten.</summary>
public readonly record struct Abmessung(int Breite, int Hoehe);

/// <summary>Die gemerkte Größe: nur was vom Standard abweicht.</summary>
public sealed record Groesse(int? Spalten = null, int? Zeilen = null, int? Zoom = null)
{
    public bool IstStandard => this == new Groesse();
}

/// <summary>
/// Wie groß das Feld werden darf. „Standard“ sind die Maße aus der Konfiguration; mehr Spalten und Zeilen
/// geben mehr Platz, der Zoom vergrößert alles gemeinsam.
/// </summary>
public static class Groessenregeln
{
    public const int KleinsterZoom = 70;
    public const int GroessterZoom = 200;
    public const int Zoomschritt = 10;
    public const int HoechsteSpalten = 30;
    public const int HoechsteZeilen = 20;

    // Nie so schmal wie die Kaomoji-Spalten: daran erkennt der Neuumbruch die rasterbreiten Abschnitte.
    private const int KleinsteSpalten = 4;

    // So viel brauchen Tastenbild, Vorschau und Liste, um lesbar zu bleiben (bei 100 %).
    private const int LesbareBreite = 350;
    private const int LesbareRasterhoehe = 170;

    /// <summary>Kleiner als das geht nicht; ein noch kleinerer Standard bleibt erlaubt.</summary>
    public static Rastermass Kleinstes(Feldmass standard) => new(
        Math.Min(standard.Raster.Spalten, Math.Max(KleinsteSpalten, Aufgerundet(LesbareBreite, standard.Zelle))),
        Math.Min(standard.Raster.Zeilen, Aufgerundet(LesbareRasterhoehe, standard.Zelle)));

    /// <summary>
    /// Das Feld zur gemerkten Größe, passend zum Bildschirm. Ohne Gemerktes ist es unverändert der Standard.
    /// </summary>
    public static Feldmass Passe(Feldmass standard, Groesse wunsch, Abmessung? bildschirm)
    {
        if (wunsch.IstStandard)
        {
            return standard;
        }

        var mass = standard with
        {
            Raster = Begrenzt(standard, new(
                wunsch.Spalten ?? standard.Raster.Spalten, wunsch.Zeilen ?? standard.Raster.Zeilen)),
            Zoom = Math.Clamp(wunsch.Zoom ?? standard.Zoom, KleinsterZoom, GroessterZoom),
        };
        return bildschirm is { } platz ? Eingepasst(mass, Kleinstes(standard), platz) : mass;
    }

    /// <summary>Ein anderes Raster, innerhalb der Grenzen und nicht größer als der Bildschirm.</summary>
    public static Rastermass Raster(Feldmass standard, Feldmass jetzt, Rastermass gewuenscht, Abmessung? bildschirm)
    {
        var mass = jetzt with { Raster = Begrenzt(standard, gewuenscht) };
        return (bildschirm is { } platz ? Eingepasst(mass, Kleinstes(standard), platz) : mass).Raster;
    }

    /// <summary>
    /// Der Zoom nach so vielen Schritten (positiv: größer). Größer wird er nur, solange das Feld auf den
    /// Bildschirm passt.
    /// </summary>
    public static int Zoom(Feldmass jetzt, int schritte, Abmessung? bildschirm)
    {
        var ziel = Math.Clamp(((jetzt.Zoom / Zoomschritt) + schritte) * Zoomschritt, KleinsterZoom, GroessterZoom);

        while (ziel > jetzt.Zoom && bildschirm is { } platz && !Passt(jetzt with { Zoom = ziel }, platz))
        {
            ziel -= Zoomschritt;
        }

        return schritte > 0 ? Math.Max(ziel, jetzt.Zoom) : Math.Min(ziel, jetzt.Zoom);
    }

    private static Rastermass Begrenzt(Feldmass standard, Rastermass gewuenscht)
    {
        var kleinstes = Kleinstes(standard);
        return new(
            Math.Clamp(gewuenscht.Spalten, kleinstes.Spalten, HoechsteSpalten),
            Math.Clamp(gewuenscht.Zeilen, kleinstes.Zeilen, HoechsteZeilen));
    }

    // Zuerst Spalten und Zeilen, erst dann der Zoom.
    private static Feldmass Eingepasst(Feldmass mass, Rastermass kleinstes, Abmessung platz)
    {
        while (mass.Aussen.Breite > platz.Breite && mass.Raster.Spalten > kleinstes.Spalten)
        {
            mass = mass with { Raster = mass.Raster with { Spalten = mass.Raster.Spalten - 1 } };
        }

        while (mass.Aussen.Hoehe > platz.Hoehe && mass.Raster.Zeilen > kleinstes.Zeilen)
        {
            mass = mass with { Raster = mass.Raster with { Zeilen = mass.Raster.Zeilen - 1 } };
        }

        while (!Passt(mass, platz) && mass.Zoom > KleinsterZoom)
        {
            mass = mass with { Zoom = Math.Max(KleinsterZoom, mass.Zoom - Zoomschritt) };
        }

        return mass;
    }

    private static bool Passt(Feldmass mass, Abmessung platz) =>
        mass.Aussen.Breite <= platz.Breite && mass.Aussen.Hoehe <= platz.Hoehe;

    private static int Aufgerundet(int laenge, int teil) => (laenge + teil - 1) / teil;
}
