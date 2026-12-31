using System.Globalization;
using EmojiFeld.Kern;
using EmojiFeld.Kern.Bausteine;
using SkiaSharp;

namespace EmojiFeld.Zeichnen;

/// <summary>Das Titelblatt: Überschrift, das Feld mit Cursor und Markierung, Hinweis und Knöpfe.</summary>
internal sealed class Titelzeichner(Func<Feldmass> masse, Schriftbild schrift)
{
    // Abstand des Textes zum Rand des Feldes, links und rechts.
    private const int Innen = 6;
    private const int Hinweiszeile = 20;

    private Feldmass Mass => masse();

    private Farbschema Farben => schrift.Farben;

    public void Male(SKCanvas leinwand, SKPaint pinsel, Titelblatt blatt)
    {
        var entwurf = blatt.Entwurf;
        var kopf = Mass.Vorschaukopf;
        var titel = entwurf.Ziel == Titelziel.Umbenennen ? "Umbenennen" : entwurf.Vorgabe;
        schrift.Schreibe(leinwand, pinsel, titel, kopf with { Breite = kopf.Breite - (2 * kopf.Hoehe) },
            schrift.Textgrad, Farben.Schrift);

        var zeile = kopf with { Y = kopf.Y + kopf.Hoehe, Hoehe = Mass.Suchzeile };

        if (Unterzeile(blatt, zeile.Breite) is { } unterzeile)
        {
            schrift.Schreibe(leinwand, pinsel, unterzeile, zeile, schrift.Kleingrad, Farben.Gedaempft);
        }

        MaleFeld(leinwand, pinsel, entwurf.Titel, entwurf.Vorgabe, cursor: true);
        MaleHinweis(leinwand, pinsel, blatt.Hinweis);
        MaleKnoepfe(leinwand, pinsel, entwurf.Ziel);
    }

    // Die Sammlung und, beim Umbenennen, der bisherige Name: ohne ihn sähe ein liegen gebliebener Entwurf aus wie
    // der eines anderen Eintrags.
    private string? Unterzeile(Titelblatt blatt, int breite)
    {
        var sammlung = blatt.Sammlung is { } name ? "in: " + name : null;

        if (blatt.Entwurf.Ziel != Titelziel.Umbenennen)
        {
            return sammlung;
        }

        var bisher = "bisher: " + blatt.Entwurf.Anfang;

        if (sammlung is null)
        {
            return bisher;
        }

        // Gekürzt wird am Zeilenende: eine lange Sammlung bekommt nur die halbe Zeile und lässt dem Namen Platz.
        return schrift.Satz.Gekuerzt(sammlung, schrift.Kleingrad, breite / 2) + " · " + bisher;
    }

    /// <summary>Die Stelle zwischen zwei Zeichen, die dem Klick bei x am nächsten liegt.</summary>
    public int Stelle(Editierpuffer puffer, double x)
    {
        var gesucht = x - (Mass.Titelfeld.X + Innen) + Versatz(puffer);

        return StringInfo.ParseCombiningCharacters(puffer.Text)
            .Append(puffer.Text.Length)
            .MinBy(stelle => Math.Abs(Breite(puffer.Text, stelle) - gesucht));
    }

    private float Breite(string text, int bis) => schrift.Satz.Breite(text[..bis], schrift.Textgrad);

    // So weit ist der Text nach links geschoben, damit der Cursor im Feld bleibt.
    private float Versatz(Editierpuffer puffer) =>
        Math.Max(0, Breite(puffer.Text, puffer.Cursor) - (Mass.Titelfeld.Breite - (2 * Innen)));

    /// <summary>
    /// „Titel“ und sein Feld; ohne <paramref name="cursor"/> wird dort gerade nicht geschrieben, dann ist auch
    /// keine Markierung zu sehen.
    /// </summary>
    public void MaleFeld(SKCanvas leinwand, SKPaint pinsel, Editierpuffer puffer, string vorgabe, bool cursor,
        bool fest = false)
    {
        var feld = Mass.Titelfeld;
        schrift.Schreibe(leinwand, pinsel, "Titel", Mass.Titelbezeichnung, schrift.Kleingrad, Farben.Gedaempft);
        pinsel.Color = Farben.Mulde;
        leinwand.DrawRoundRect(feld.X, feld.Y, feld.Breite, feld.Hoehe, 6, 6, pinsel);

        leinwand.Save();
        leinwand.ClipRect(new SKRect(feld.X + 2, feld.Y, feld.X + feld.Breite - 2, feld.Y + feld.Hoehe));
        var links = feld.X + Innen - Versatz(puffer);
        var (von, bis) = puffer.Markierung;

        if (cursor && von != bis)
        {
            pinsel.Color = Farben.Markierung;
            var ab = Breite(puffer.Text, von);
            leinwand.DrawRect(links + ab, feld.Y + 4, Breite(puffer.Text, bis) - ab, feld.Hoehe - 8, pinsel);
        }

        var leer = puffer.Text.Length == 0;
        pinsel.Color = leer || fest ? Farben.Gedaempft : Farben.Schrift;
        var grundlinie = Schriftbild.Grundlinie(feld, schrift.Textgrad);
        schrift.Satz.Zeichne(leinwand, leer ? vorgabe : puffer.Text, links, grundlinie, schrift.Textgrad, pinsel);

        if (cursor)
        {
            pinsel.Color = Farben.Schrift;
            leinwand.DrawRect(links + Breite(puffer.Text, puffer.Cursor), feld.Y + 4, 1.5f, feld.Hoehe - 8, pinsel);
        }

        leinwand.Restore();
    }

    // Unter dem Feld, so viele Zeilen wie bis zu den Knöpfen passen.
    private void MaleHinweis(SKCanvas leinwand, SKPaint pinsel, string? hinweis)
    {
        if (hinweis is null)
        {
            return;
        }

        var feld = Mass.Titelfeld;
        var erste = new Rechteck(Mass.Rand, feld.Y + feld.Hoehe + 4, Mass.Raster.Spalten * Mass.Zelle, Hinweiszeile);
        var zeilen = Math.Max(1, (Mass.Knopfzeile.Y - erste.Y) / Hinweiszeile);
        schrift.Absatz(leinwand, pinsel, hinweis, erste, zeilen, Schriftbild.Warnfarbe);
    }

    private void MaleKnoepfe(SKCanvas leinwand, SKPaint pinsel, Titelziel ziel)
    {
        string[] bestaetigen = ziel == Titelziel.Umbenennen
            ? ["Umbenennen ⏎", "Umbenennen", "OK ⏎"]
            : ["Anlegen ⏎", "Anlegen", "OK ⏎"];

        foreach (var platz in Mass.Titelplaetze())
        {
            switch (platz.Art)
            {
                case Zielart.Schliessen:
                    schrift.Mittig(leinwand, pinsel, "✕", platz.Feld, schrift.Textgrad, Farben.Gedaempft);
                    break;
                case Zielart.Einfuegen:
                    Klemmbrett.Male(leinwand, pinsel, platz.Feld, Farben.Schrift);
                    break;
                case Zielart.Einsetzen:
                    schrift.Knopf(leinwand, pinsel, platz.Feld, schrift.Passend(platz.Feld, bestaetigen), Farben.Markierung);
                    break;
                case Zielart.Zurueck:
                    schrift.Knopf(leinwand, pinsel, platz.Feld,
                        schrift.Passend(platz.Feld, ["Abbrechen Esc", "Abbrechen", "Esc"]), Farben.Mulde);
                    break;
            }
        }
    }
}
