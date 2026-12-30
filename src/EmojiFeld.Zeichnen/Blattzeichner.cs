using EmojiFeld.Kern;
using EmojiFeld.Kern.Bausteine;
using SkiaSharp;

namespace EmojiFeld.Zeichnen;

/// <summary>Das Zahnrad-Menü und das Tastenbild.</summary>
/// <param name="masse">Die Aufteilung des Feldes, wie sie gerade gilt.</param>
/// <param name="schrift">Text und Knöpfe.</param>
/// <param name="emoji">Zeichnet ein Farb-Emoji mittig in ein Feld.</param>
internal sealed class Blattzeichner(Func<Feldmass> masse, Schriftbild schrift, Action<SKCanvas, SKPaint, string, Rechteck> emoji)
{
    private Feldmass Mass => masse();

    private Farbschema Farben => schrift.Farben;

    public void Male(SKCanvas leinwand, SKPaint pinsel, Menue menue)
    {
        var kopf = Mass.Vorschaukopf;

        if (menue.Eintrag is Emoji { Schrift: false } farbig)
        {
            emoji(leinwand, pinsel, farbig.Zeichen, kopf with { Breite = kopf.Hoehe });
            var rest = kopf with { X = kopf.X + kopf.Hoehe, Breite = kopf.Breite - kopf.Hoehe };
            schrift.Schreibe(leinwand, pinsel, farbig.Name, rest, schrift.Textgrad, Farben.Schrift);
        }
        else
        {
            var titel = menue.Eintrag is Emoji zeichen ? $"{zeichen.Zeichen}  {zeichen.Name}" : $"„{menue.Eintrag.Name}“";
            schrift.Schreibe(leinwand, pinsel, titel, kopf, schrift.Textgrad, Farben.Schrift);
        }

        foreach (var platz in Mass.Menueplaetze(menue))
        {
            if (platz.Index == menue.Index)
            {
                pinsel.Color = Farben.Markierung;
                var feld = platz.Feld;
                leinwand.DrawRoundRect(feld.X, feld.Y + 1, feld.Breite, feld.Hoehe - 2, 6, 6, pinsel);
            }

            schrift.Schreibe(leinwand, pinsel, "▸  " + menue.Punkte[platz.Index].Text, platz.Feld, schrift.Textgrad, Farben.Schrift);
        }
    }

    public void Male(SKCanvas leinwand, SKPaint pinsel, Tastenbild bild)
    {
        schrift.Schreibe(leinwand, pinsel, "Strg +", Mass.Vorschaukopf, schrift.Textgrad, Farben.Gedaempft);

        foreach (var platz in Mass.Tastenplaetze(bild))
        {
            switch (platz.Art)
            {
                case Zielart.Kappe:
                    MaleKappe(leinwand, pinsel, bild.Kappen.First(k => k.Code == platz.Index), platz.Feld);
                    break;
                case Zielart.Loesen:
                    schrift.Knopf(leinwand, pinsel, platz.Feld, "Lösen",
                        bild.Modus == Tastenbildmodus.Loesen ? Farben.Markierung : Farben.Mulde);
                    break;
                case Zielart.Zurueck when platz.Index == 0:
                    schrift.Mittig(leinwand, pinsel, "✕", platz.Feld, schrift.Textgrad, Farben.Gedaempft);
                    break;
                case Zielart.Zurueck:
                    schrift.Knopf(leinwand, pinsel, platz.Feld, "Nein Esc", Farben.Mulde);
                    break;
                case Zielart.Einsetzen:
                    schrift.Knopf(leinwand, pinsel, platz.Feld, "Ja ⏎", Farben.Markierung);
                    break;
            }
        }

        MaleText(leinwand, pinsel, bild);
    }

    private void MaleKappe(SKCanvas leinwand, SKPaint pinsel, Kappe kappe, Rechteck feld)
    {
        pinsel.Color = kappe.Name is null ? Farben.Mulde : Farben.Markierung;
        leinwand.DrawRoundRect(feld.X + 1, feld.Y + 1, feld.Breite - 2, feld.Hoehe - 2, 4, 4, pinsel);
        var zweizeilig = kappe.Name is not null && kappe.Name != kappe.Zeichen; // „→“ auf → steht nur einmal
        var oben = feld with { Hoehe = zweizeilig ? feld.Hoehe * 3 / 5 : feld.Hoehe };
        schrift.Mittig(leinwand, pinsel, kappe.Zeichen, oben, schrift.Textgrad, Farben.Schrift);

        if (zweizeilig && kappe.Name is { } name)
        {
            // Nur die ersten Zeichen: die volle Bezeichnung steht in der Legende darunter.
            var unten = feld with { Y = feld.Y + oben.Hoehe - 2, Hoehe = feld.Hoehe - oben.Hoehe };
            var kurz = name.EnumerateRunes().Take(4).Aggregate(string.Empty, (text, zeichen) => text + zeichen);
            schrift.Mittig(leinwand, pinsel, kurz, unten, schrift.Kleingrad * 0.85f, Farben.Schrift);
        }
    }

    // Unter den Tasten: was gerade zu tun ist, sonst die Legende; bei einer Rückfrage deren Text.
    private void MaleText(SKCanvas leinwand, SKPaint pinsel, Tastenbild bild)
    {
        var zeile = new Rechteck(
            Mass.Rand, Mass.Tastenoben + (4 * Mass.Tastenhoehe) + 6, Mass.Raster.Spalten * Mass.Zelle, Mass.Fusszeile - 6);
        var (text, farbe) = bild switch
        {
            { Frage: { } frage } => (frage.Text, Schriftbild.Warnfarbe),
            { Hinweis: { } hinweis } => (hinweis, Schriftbild.Warnfarbe),
            { Modus: Tastenbildmodus.Belegen } =>
                ($"Taste drücken oder anklicken für „{bild.Eintrag?.Name}“ · Esc bricht ab", Farben.Schrift),
            { Modus: Tastenbildmodus.Loesen } => ("Belegte Taste anklicken, um sie zu lösen.", Farben.Schrift),
            _ => (bild.Legende.Length > 0 ? bild.Legende : "Noch keine weiteren Tasten belegt.", Farben.Gedaempft),
        };
        var platz = (bild.Frage is null ? Mass.Hoehe - Mass.Rand : Mass.Knopfzeile.Y) - zeile.Y;
        schrift.Absatz(leinwand, pinsel, text, zeile, Math.Max(1, platz / Math.Max(1, zeile.Hoehe)), farbe);
    }
}
