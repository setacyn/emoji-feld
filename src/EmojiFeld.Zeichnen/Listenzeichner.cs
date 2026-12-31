using EmojiFeld.Kern;
using EmojiFeld.Kern.Bausteine;
using SkiaSharp;

namespace EmojiFeld.Zeichnen;

/// <summary>Was die Bausteine zum Raster beitragen: ihre Zeilen, die Knöpfe und die Fußzeile dazu.</summary>
internal sealed class Listenzeichner(Func<Feldmass> masse, Schriftbild schrift)
{
    private Feldmass Mass => masse();

    private Farbschema Farben => schrift.Farben;

    /// <summary>Name, Taste, Umfang; rechts bleibt Platz für das Zahnrad.</summary>
    public void MaleBaustein(SKCanvas leinwand, SKPaint pinsel, Baustein baustein, bool favorit, Rechteck feld)
    {
        var rechts = feld.X + feld.Breite - Math.Min(feld.Hoehe, feld.Breite / 4);
        var ablauf = baustein.Herkunft == Herkunft.Ablauf;
        var umfang = baustein.Grund is { } grund ? Mangel(ablauf, grund) : Anzahl(ablauf, baustein.Zeilen);
        var breite = (int)schrift.Satz.Breite(umfang, schrift.Kleingrad) + 10;
        schrift.Schreibe(leinwand, pinsel, umfang, feld with { X = rechts - breite, Breite = breite + 6 },
            schrift.Kleingrad, Farben.Gedaempft);
        rechts -= breite;

        if (baustein.Taste is { } taste)
        {
            rechts = MaleTaste(leinwand, pinsel, taste, feld, rechts);
        }

        var name = (ablauf ? "▶ " : string.Empty) + (favorit ? "★ " : string.Empty) + baustein.Name
            + (baustein.Herkunft == Herkunft.Verweis ? " ↗" : string.Empty);
        schrift.Schreibe(leinwand, pinsel, name, feld with { X = feld.X + 4, Breite = rechts - feld.X - 8 },
            schrift.Textgrad, baustein.Grund is null ? Farben.Schrift : Farben.Gedaempft);
    }

    // Bei einem Ablauf nennt die Zeile, wo er nicht verstanden wird; der Grund steht in der Fußzeile.
    private static string Mangel(bool ablauf, string grund) => !ablauf
        ? "fehlt"
        : grund.StartsWith("Zeile ", StringComparison.Ordinal) && grund.IndexOf(':') is var ende and > 0
            ? grund[..ende]
            : "ungültig";

    private static string Anzahl(bool ablauf, int anzahl) => ablauf
        ? anzahl == 1 ? "1 Schritt" : $"{anzahl} Schritte"
        : anzahl == 1 ? "1 Zeile" : $"{anzahl} Zeilen";

    /// <summary>✕ im Suchfeld, ⚙ in den Zeilen und die Knöpfe unten.</summary>
    public void MaleKnopf(SKCanvas leinwand, SKPaint pinsel, Auswahl auswahl, Verlauf verlauf, Platz platz)
    {
        var feld = platz.Feld;

        switch (platz.Art)
        {
            case Zielart.Schliessen:
                schrift.Mittig(leinwand, pinsel, "✕", feld, schrift.Textgrad, Farben.Gedaempft);
                break;
            case Zielart.Zahnrad when platz.Index >= 0:
                schrift.Mittig(leinwand, pinsel, "⚙", feld, schrift.Textgrad, Farben.Gedaempft);
                break;
            case Zielart.Favorit:
                var geheftet = auswahl.Gewaehlt is { } wahl && verlauf.Favoriten.Contains(wahl.Schluessel);
                schrift.Knopf(leinwand, pinsel, feld, geheftet ? "★" : "☆", Farben.Mulde);
                break;
            case Zielart.Zahnrad:
                schrift.Knopf(leinwand, pinsel, feld, "⚙ F2", Farben.Mulde);
                break;
            case Zielart.Tasten:
                schrift.Knopf(leinwand, pinsel, feld, "⌨", Farben.Mulde);
                break;
        }
    }

    /// <summary>
    /// Links der Name, beim Baustein seine erste Zeile oder der Grund, warum er fehlt; rechts die Knöpfe. Der Text
    /// beginnt am linken Rand von <paramref name="fuss"/>: steht dort schon eine Marke, ist er kürzer.
    /// </summary>
    public void MaleFuss(SKCanvas leinwand, SKPaint pinsel, Auswahl auswahl, Rechteck fuss)
    {
        var text = auswahl.Gewaehlt switch
        {
            Baustein { Grund: { } grund } => grund,
            Baustein baustein => $"„{baustein.Auszug}“",
            { } eintrag => eintrag.Name,
            null => auswahl.Suche.Length > 0 ? "Nichts gefunden" : "Noch nichts benutzt",
        };
        var links = Mass.Fussknoepfe().Min(p => p.Feld.X) - fuss.X - 6;
        schrift.Schreibe(leinwand, pinsel, text, fuss with { Breite = links }, schrift.Textgrad, Farben.Schrift);
    }

    /// <summary>Die Marke für einen zurückgestellten Entwurf: F3 oder ein Klick darauf schreibt weiter.</summary>
    public void MaleEntwurf(SKCanvas leinwand, SKPaint pinsel)
    {
        var feld = Mass.Entwurfsfeld;
        var text = schrift.Passend(feld, ["✎ Ungespeichert · F3", "✎ offen · F3", "✎ F3", "✎"]);
        schrift.Knopf(leinwand, pinsel, feld, text, Farben.Mulde, Schriftbild.Warnfarbe);
    }

    // „Strg+G“ als kleine Kappe; liefert ihren linken Rand.
    private int MaleTaste(SKCanvas leinwand, SKPaint pinsel, Kuerzel taste, Rechteck feld, int rechts)
    {
        var text = "Strg+" + (taste.Umschalt ? "⇧" : string.Empty) + taste.Taste.ToUpperInvariant();
        var breite = (int)schrift.Satz.Breite(text, schrift.Kleingrad) + 12;
        var kappe = new Rechteck(rechts - breite - 4, feld.Y + (feld.Hoehe / 2) - 10, breite, 20);
        pinsel.Color = Farben.Mulde;
        leinwand.DrawRoundRect(kappe.X, kappe.Y, kappe.Breite, kappe.Hoehe, 4, 4, pinsel);
        schrift.Mittig(leinwand, pinsel, text, kappe, schrift.Kleingrad, Farben.Schrift);
        return kappe.X;
    }
}
