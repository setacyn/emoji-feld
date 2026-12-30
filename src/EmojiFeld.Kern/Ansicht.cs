namespace EmojiFeld.Kern;

public enum Ansichtsart
{
    /// <summary>Favoriten, Häufig und Zuletzt in einem.</summary>
    Senke,
    Emojis,
    Symbole,
    Kaomoji,
    Suche,
    Toene,
    Bausteine,
}

/// <summary>Überschrift samt Einträgen; Kaomoji brauchen weniger Spalten als Emojis.</summary>
public sealed record Abschnitt(string Titel, string Sinnbild, IReadOnlyList<IEintrag> Eintraege, int Spalten)
{
    /// <summary>So viele Zeilen zeigt der Abschnitt höchstens, in jeder Breite; 0: alle Einträge.</summary>
    public int Hoechstzeilen { get; init; }

    internal Abschnitt Gekuerzt() => Hoechstzeilen > 0 && Eintraege.Count > Hoechstzeilen * Spalten
        ? this with { Eintraege = Eintraege.Take(Hoechstzeilen * Spalten).ToList() }
        : this;
}

/// <summary>Eine Zeile des Rasters: Überschrift oder bis zu <see cref="Abschnitt.Spalten"/> Einträge ab Start.</summary>
public readonly record struct Zeile(bool Kopf, int Abschnitt, int Start, int Anzahl)
{
    /// <summary>Höhe in halben Zellen.</summary>
    public int Hoehe => Kopf ? 1 : 2;
}

/// <summary>Eine Ansicht: Abschnitte, deren Einträge durchgehend nummeriert sind.</summary>
public sealed class Ansicht
{
    private readonly List<Zeile> _zeilen = [];

    // Ungekürzt: ein breiteres Raster zeigt wieder mehr, ohne dass neu sortiert wird.
    private readonly IReadOnlyList<Abschnitt> _ganz;

    public Ansicht(Ansichtsart art, IReadOnlyList<Abschnitt> abschnitte)
    {
        Art = art;
        _ganz = abschnitte;
        Abschnitte = abschnitte.Select(a => a.Gekuerzt()).ToList();

        for (var i = 0; i < Abschnitte.Count; i++)
        {
            var abschnitt = Abschnitte[i];
            _zeilen.Add(new Zeile(true, i, Anzahl, 0));

            for (var ab = 0; ab < abschnitt.Eintraege.Count; ab += abschnitt.Spalten)
            {
                _zeilen.Add(new Zeile(false, i, Anzahl + ab, Math.Min(abschnitt.Spalten, abschnitt.Eintraege.Count - ab)));
            }

            Anzahl += abschnitt.Eintraege.Count;
        }
    }

    public Ansichtsart Art { get; }

    /// <summary>Die Abschnitte, wie sie zu sehen sind: mit Höchstzeilen gekürzt.</summary>
    public IReadOnlyList<Abschnitt> Abschnitte { get; }

    public IReadOnlyList<Zeile> Zeilen => _zeilen;

    public int Anzahl { get; }

    /// <summary>
    /// Dieselben Einträge in derselben Reihenfolge, neu umbrochen: Abschnitte in voller Rasterbreite bekommen die
    /// neue Spaltenzahl, Kaomoji und Bausteine behalten ihre eigene. Abschnitte mit Höchstzeilen zeigen je nach
    /// Breite mehr oder weniger davon.
    /// </summary>
    public Ansicht MitSpalten(int bisher, int neu) => bisher == neu
        ? this
        : new(Art, _ganz.Select(a => a.Spalten == bisher ? a with { Spalten = neu } : a).ToList());

    /// <summary>
    /// Der Platz, der hier dem Eintrag <paramref name="index"/> der anders umbrochenen Ansicht entspricht: derselbe
    /// im selben Abschnitt, ist er weggekürzt, der letzte dort gezeigte.
    /// </summary>
    internal int Entsprechung(Ansicht vorher, int index)
    {
        if (vorher.Anzahl == 0)
        {
            return 0;
        }

        var abschnitt = vorher.AbschnittVon(index);
        return Anfang(abschnitt) + Math.Min(index - vorher.Anfang(abschnitt), Abschnitte[abschnitt].Eintraege.Count - 1);
    }

    public IEintrag? Eintrag(int index) =>
        index >= 0 && index < Anzahl
            ? Abschnitte[AbschnittVon(index)].Eintraege[index - Anfang(AbschnittVon(index))]
            : null;

    /// <summary>Nummer des ersten Eintrags eines Abschnitts.</summary>
    public int Anfang(int abschnitt) => Abschnitte.Take(abschnitt).Sum(a => a.Eintraege.Count);

    public int AbschnittVon(int index) => index >= 0 && index < Anzahl ? _zeilen[ZeileVon(index)].Abschnitt : 0;

    /// <summary>Die Rasterzeile, in der ein Eintrag steht.</summary>
    public int ZeileVon(int index) =>
        Math.Max(0, _zeilen.FindIndex(z => !z.Kopf && index >= z.Start && index < z.Start + z.Anzahl));
}

/// <summary>Stellt die festen Ansichten aus Katalog und Verlauf zusammen.</summary>
public static class Ansichtenbau
{
    public const int KaomojiSpalten = 3;

    /// <summary>
    /// Die festen Ansichten; dazu gegebenenfalls ein Abschnitt der Senke direkt unter den Favoriten und eine
    /// weitere Ansicht danach.
    /// </summary>
    public static IReadOnlyList<Ansicht> Baue(
        Katalog katalog,
        Verlauf verlauf,
        Rastermass raster,
        int haeufigAnzahl,
        int zuletztAnzahl,
        Abschnitt? angeheftet = null,
        Ansicht? weitere = null,
        int haeufigZeilen = 0)
    {
        List<Ansicht> ansichten =
        [
            Senke(katalog, verlauf, raster, haeufigAnzahl, haeufigZeilen, zuletztAnzahl, angeheftet),
            Gruppen(Ansichtsart.Emojis, katalog.Emojis, raster.Spalten),
            Gruppen(Ansichtsart.Symbole, katalog.Symbole, raster.Spalten),
            Gruppen(Ansichtsart.Kaomoji, katalog.Kaomoji, KaomojiSpalten),
        ];

        if (weitere is not null)
        {
            ansichten.Add(weitere);
        }

        return ansichten;
    }

    private static Ansicht Gruppen(Ansichtsart art, IReadOnlyList<Kategorie> gruppen, int spalten) =>
        new(art, gruppen.Select(k => new Abschnitt(k.Name, k.Sinnbild, k.Emojis, spalten)).ToList());

    // „Häufig“ heißt mindestens zweimal, sonst stünde anfangs alles doppelt unter „Zuletzt“. Favoriten fehlen
    // dort aus demselben Grund; „Zuletzt“ zeigt alles.
    private static Ansicht Senke(
        Katalog katalog,
        Verlauf verlauf,
        Rastermass raster,
        int haeufigAnzahl,
        int haeufigZeilen,
        int zuletztAnzahl,
        Abschnitt? angeheftet)
    {
        List<Emoji> Bekannte(IEnumerable<string> zeichen) => zeichen.Select(katalog.Finde).OfType<Emoji>().ToList();

        Abschnitt[] alle =
        [
            new("Favoriten", "⭐", Bekannte(verlauf.Favoriten), raster.Spalten),
            new("Häufig", "🔥", Bekannte(verlauf.Haeufige.Where(z => verlauf.Zaehler[z] > 1).Except(verlauf.Favoriten))
                .Take(haeufigAnzahl).ToList(), raster.Spalten)
            {
                Hoechstzeilen = haeufigZeilen,
            },
            new("Zuletzt", "🕘", Bekannte(verlauf.Zuletzt).Take(zuletztAnzahl).ToList(), raster.Spalten),
        ];

        var gefuellt = alle.Where(a => a.Eintraege.Count > 0).ToList();

        if (angeheftet is not null)
        {
            gefuellt.Insert(gefuellt.Count > 0 && gefuellt[0].Titel == "Favoriten" ? 1 : 0, angeheftet);
        }

        return new Ansicht(Ansichtsart.Senke, gefuellt);
    }
}
