using EmojiFeld.Kern;
using EmojiFeld.Kern.Bausteine;
using SkiaSharp;

namespace EmojiFeld.Zeichnen;

/// <summary>Die Vorschau eines langen Textes: Name, Text, Einfügeart, Knöpfe.</summary>
internal sealed class Vorschauzeichner(Func<Feldmass> masse, Schriftbild schrift) : IDisposable
{
    private Feldmass Mass => masse();

    private const string Festbreite = "Noto Sans Mono";

    private readonly Textsatz _fest = new(Festbreite);

    private float Zeilenhoehe => MathF.Ceiling(schrift.Kleingrad * 1.45f);

    public int SichtbareZeilen => Math.Max(1, (int)((Mass.Textfeld.Hoehe - 8) / Zeilenhoehe));

    public IReadOnlyList<string> Umbreche(string text) =>
        Umbruch.In(text, (int)((Mass.Textfeld.Breite - 18) / Math.Max(1, _fest.Breite("M", schrift.Kleingrad))));

    public void Male(SKCanvas leinwand, SKPaint pinsel, Vorschau vorschau)
    {
        var farben = schrift.Farben;
        MaleKopf(leinwand, pinsel, vorschau);
        MaleText(leinwand, pinsel, vorschau);
        MaleArt(leinwand, pinsel, vorschau);

        if (vorschau.WarntVorShell)
        {
            schrift.Schreibe(leinwand, pinsel, "In einer Shell wird jede Zeile ausgeführt.", Mass.Warnzeile,
                schrift.Kleingrad, Schriftbild.Warnfarbe);
        }
        else if (vorschau.KlammertMehrzeilig)
        {
            schrift.Schreibe(leinwand, pinsel, "Ohne Einfüge-Modus (etwa dash) führt eine Shell die Zeilen aus.",
                Mass.Warnzeile, schrift.Kleingrad, farben.Gedaempft);
        }

        foreach (var platz in Mass.Vorschauplaetze())
        {
            var (text, grund) = platz.Art switch
            {
                Zielart.Einsetzen => ("Einsetzen ⏎", farben.Markierung),
                Zielart.Bearbeiten => ("Bearbeiten", farben.Mulde),
                Zielart.Zurueck => ("Zurück Esc", farben.Mulde),
                _ => (null, default),
            };

            if (text is not null)
            {
                schrift.Knopf(leinwand, pinsel, platz.Feld, text, grund);
            }
        }
    }

    public void Dispose() => _fest.Dispose();

    private void MaleKopf(SKCanvas leinwand, SKPaint pinsel, Vorschau vorschau)
    {
        var kopf = Mass.Vorschaukopf;
        var umfang = vorschau.Umfang;
        var rechts = (int)schrift.Satz.Breite(umfang, schrift.Kleingrad) + 8;
        schrift.Schreibe(leinwand, pinsel, umfang, kopf with { X = kopf.X + kopf.Breite - rechts, Breite = rechts + 8 },
            schrift.Kleingrad, schrift.Farben.Gedaempft);
        schrift.Schreibe(leinwand, pinsel, vorschau.Baustein.Name, kopf with { Breite = kopf.Breite - rechts - 12 },
            schrift.Textgrad, schrift.Farben.Schrift);
    }

    private void MaleText(SKCanvas leinwand, SKPaint pinsel, Vorschau vorschau)
    {
        var feld = Mass.Textfeld;
        pinsel.Color = schrift.Farben.Mulde;
        leinwand.DrawRoundRect(feld.X, feld.Y, feld.Breite, feld.Hoehe, 6, 6, pinsel);
        pinsel.Color = schrift.Farben.Schrift;
        leinwand.Save();
        leinwand.ClipRect(new SKRect(feld.X, feld.Y, feld.X + feld.Breite - 6, feld.Y + feld.Hoehe));
        var y = feld.Y + 4 + (Zeilenhoehe * 0.75f);

        foreach (var zeile in vorschau.Zeilen.Skip(vorschau.ErsteZeile).Take(SichtbareZeilen))
        {
            _fest.Zeichne(leinwand, zeile, feld.X + 8, y, schrift.Kleingrad, pinsel);
            y += Zeilenhoehe;
        }

        leinwand.Restore();
        MaleRollbalken(leinwand, pinsel, vorschau, feld);
    }

    private void MaleRollbalken(SKCanvas leinwand, SKPaint pinsel, Vorschau vorschau, Rechteck feld)
    {
        if (vorschau.Zeilen.Count <= SichtbareZeilen)
        {
            return;
        }

        var laenge = Math.Max(12f, (float)feld.Hoehe * SichtbareZeilen / vorschau.Zeilen.Count);
        var anteil = (float)vorschau.ErsteZeile / (vorschau.Zeilen.Count - SichtbareZeilen);
        pinsel.Color = schrift.Farben.Linie;
        leinwand.DrawRoundRect(
            feld.X + feld.Breite - 5, feld.Y + ((feld.Hoehe - laenge) * Math.Min(1, anteil)), 3, laenge, 1.5f, 1.5f, pinsel);
    }

    private void MaleArt(SKCanvas leinwand, SKPaint pinsel, Vorschau vorschau)
    {
        var zeile = Mass.Artzeile;
        var art = vorschau.Art == Einfuegeart.Automatisch
            ? "automatisch: " + Menue.Artname(vorschau.Wirksam)
            : Menue.Artname(vorschau.Art);
        var breite = (int)schrift.Schreibe(
            leinwand, pinsel, $"Art: ‹ {art} ›", zeile, schrift.Textgrad, schrift.Farben.Schrift);
        var rest = zeile with { X = zeile.X + breite + 10, Breite = zeile.Breite - breite - 10 };
        schrift.Schreibe(leinwand, pinsel, Zieltext(vorschau.Ziel), rest, schrift.Kleingrad, schrift.Farben.Gedaempft);
    }

    private static string Zieltext(Ziel ziel) => ziel.Typ switch
    {
        Zieltyp.Terminal => $"Terminal erkannt: {Kurz(ziel.Kennung)}",
        Zieltyp.Anderes => $"Ziel: {Kurz(ziel.Kennung)}",
        _ => "Ziel unbekannt",
    };

    // „org.kde.konsole“ → „konsole“.
    private static string Kurz(string? kennung) => kennung?.Split('.')[^1] ?? "unbekannt";
}
