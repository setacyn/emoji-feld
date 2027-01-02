using System.Globalization;
using EmojiFeld.Kern;
using EmojiFeld.Kern.Ablaeufe;
using EmojiFeld.Kern.Bausteine;
using SkiaSharp;

namespace EmojiFeld.Zeichnen;

/// <summary>
/// Der Ablauf als Liste im Editor: je Zeile Nummer, Art und Wert, an der gewählten ▲ ▼ ✕, darunter „＋ Schritt“.
/// </summary>
/// <param name="masse">Die Aufteilung des Feldes, wie sie gerade gilt.</param>
/// <param name="schrift">Art und Knöpfe; die Werte stehen dicktengleich da, wie im Text.</param>
internal sealed class Ablauflistenzeichner(Func<Feldmass> masse, Schriftbild schrift)
{
    private const int Rollbalken = 4;

    // So viele Zeichen werden am Stück gemessen: was kürzer ist, steht genau da, wo es gezeichnet wird.
    private const int Messstueck = 64;

    // Der zuletzt gemessene Wert: wo seine Zeichen beginnen und wie breit er vor jedem Messstück ist.
    private (string Wert, int[] Grenzen, float[] Davor) _gemessen = (string.Empty, [0], [0]);

    private Feldmass Mass => masse();

    private Farbschema Farben => schrift.Farben;

    private float Grad => schrift.Kleingrad;

    /// <summary>Wo im Wert die Stelle gezeichnet ist.</summary>
    public double Wertbreite(string wert, int stelle)
    {
        var (grenzen, davor) = Miss(wert);
        var treffer = Array.BinarySearch(grenzen, stelle);
        var zeichen = treffer >= 0 ? treffer : ~treffer - 1;
        var stueck = Math.Min(zeichen / Messstueck, davor.Length - 1);
        return davor[stueck]
            + schrift.Fest.Breite(Editorumbruch.Anzeige(wert[grenzen[stueck * Messstueck]..stelle]), Grad);
    }

    /// <summary>Die Stelle des Werts, die <paramref name="x"/> am nächsten liegt.</summary>
    public int Wertstelle(string wert, double x)
    {
        var grenzen = Miss(wert).Grenzen;
        var davor = Letzte(wert, grenzen, x);

        if (davor + 1 >= grenzen.Length)
        {
            return grenzen[davor];
        }

        var links = x - Wertbreite(wert, grenzen[davor]);
        var rechts = Wertbreite(wert, grenzen[davor + 1]) - x;
        return grenzen[rechts < links ? davor + 1 : davor];
    }

    public void Male(SKCanvas leinwand, SKPaint pinsel, Editorblatt blatt)
    {
        var feld = Mass.Textflaeche(ablauf: true);
        pinsel.Color = Farben.Mulde;
        leinwand.DrawRoundRect(feld.X, feld.Y, feld.Breite, feld.Hoehe, 6, 6, pinsel);
        var bild = blatt.Entwurf.Liste();
        var text = blatt.Entwurf.Inhalt!.Puffer.Text;

        leinwand.Save();
        leinwand.ClipRect(new SKRect(feld.X, feld.Y, feld.X + feld.Breite, feld.Y + feld.Hoehe));

        foreach (var (i, reihe) in Mass.Listenreihen(blatt, bild))
        {
            if (i == bild.Zeilen.Count)
            {
                MalePlus(leinwand, pinsel, blatt, reihe, i == bild.Gewaehlt);
            }
            else
            {
                MaleZeile(leinwand, pinsel, blatt, bild, i, reihe, text);
            }
        }

        leinwand.Restore();
        MaleRollbalken(
            leinwand, pinsel, feld, bild.Eintraege, blatt.Erste(bild.Gewaehlt, Mass.Listenzeilen, bild.Eintraege));
    }

    /// <summary>Wo man ist bzw. wie man aus dem Wert herauskommt.</summary>
    public void MaleStand(SKCanvas leinwand, SKPaint pinsel, Editorblatt blatt, Rechteck zeile)
    {
        var bild = blatt.Entwurf.Liste();

        if (blatt.Entwurf.ImTitel)
        {
            string[] weiter = ["Enter oder Tab: zu den Schritten", "Enter: zur Liste", "⏎ Liste"];
            var passt = weiter.FirstOrDefault(w => schrift.Satz.Breite(w, Grad) <= zeile.Breite - 8) ?? weiter[^1];
            schrift.Schreibe(leinwand, pinsel, passt, zeile, Grad, Farben.Gedaempft);
            return;
        }

        if (bild is { ImWert: true, Zeile: { } offen })
        {
            MaleWertstand(leinwand, pinsel, offen.Art, zeile);
            return;
        }

        var fassungen = Standnamen(bild, blatt.Sammlung);
        var stand = fassungen.FirstOrDefault(f => schrift.Satz.Breite(f, Grad) <= zeile.Breite - 8) ?? fassungen[^1];
        schrift.Schreibe(leinwand, pinsel, stand, zeile, Grad, Farben.Gedaempft);
    }

    /// <summary>Wo man bei gewählter Zeile ist, das Längste zuerst.</summary>
    internal static string[] Standnamen(Listenbild bild, string? sammlung)
    {
        var dazu = sammlung is null ? string.Empty : " · in: " + sammlung;
        return bild.Zeile switch
        {
            { Schritt: { } nummer } =>
            [
                $"Schritt {nummer} von {bild.Schritte}{dazu}", $"Schritt {nummer} von {bild.Schritte}",
                $"{nummer} von {bild.Schritte}", $"{nummer}/{bild.Schritte}",
            ],
            { Art: Zeilenart.Gesperrt } z => [z.Name + dazu, z.Name, "Unbekannt"],
            { } z => [z.Name + dazu, z.Name],
            null => ["Enter: neuer Schritt" + dazu, "Enter: neuer Schritt", "Enter: neu"],
        };
    }

    // Wie man aus dem Wert herauskommt, bei einer Taste auch ihre Schreibweise: die darf zwei Zeilen brauchen.
    private void MaleWertstand(SKCanvas leinwand, SKPaint pinsel, Zeilenart art, Rechteck zeile)
    {
        var taste = art == Zeilenart.Taste;
        string[] wege = taste
            ?
            [
                "Enter: zurück · enter, tab, strg+s, links 3", "enter, tab, strg+s, links 3", "enter, strg+s, links 3",
                "strg+s, links 3",
            ]
            : ["Enter: zurück", "⏎ zurück"];
        var text = wege.FirstOrDefault(w => schrift.Zeilenzahl(w, zeile.Breite - 8) <= (taste ? 2 : 1)) ?? wege[^1];

        if (schrift.Zeilenzahl(text, zeile.Breite - 8) == 1)
        {
            schrift.Schreibe(leinwand, pinsel, text, zeile, Grad, Farben.Gedaempft);
        }
        else
        {
            schrift.Absatz(leinwand, pinsel, text, zeile with { Hoehe = zeile.Hoehe / 2 }, 2, Farben.Gedaempft);
        }
    }

    /// <summary>Die Tasten der Liste, so viel davon in die Hilfe passt.</summary>
    public void MaleHilfe(SKCanvas leinwand, SKPaint pinsel, Editorblatt blatt, Rechteck feld)
    {
        var imWert = blatt.Entwurf.Liste().ImWert;
        string[] einzeilig = imWert
            ?
            [
                "⏎ oder Esc: zurück · ↑↓ andere Zeile · Strg+↑↓ schieben",
                "⏎ Esc: zurück · ↑↓ Zeile · Strg+↑↓ schieben",
            ]
            :
            [
                "↑↓ Zeile · ←→ Art · ⏎ Wert · Einfg neu · Entf weg · Strg+↑↓ schieben",
                "←→ Art · ⏎ Wert · Einfg neu · Entf weg · Strg+↑↓ schieben",
                "←→ Art · ⏎ Wert · Einfg · Entf · Strg+↑↓",
            ];
        (string Oben, string Unten) zweizeilig = imWert
            ? ("⏎ Esc: zurück · ↑↓ Zeile", "Strg+↑↓ schieben")
            : ("←→ Art · ⏎ Wert · Einfg neu", "Entf weg · Strg+↑↓ schieben");

        var passt = einzeilig.FirstOrDefault(h => schrift.Satz.Breite(h, Grad) <= feld.Breite - 8);

        if (passt is not null || feld.Hoehe < 2 * Grad)
        {
            schrift.Schreibe(leinwand, pinsel, passt ?? einzeilig[^1], feld, Grad, Farben.Gedaempft);
            return;
        }

        var oben = feld with { Hoehe = feld.Hoehe / 2 };
        schrift.Schreibe(leinwand, pinsel, zweizeilig.Oben, oben, Grad, Farben.Gedaempft);
        schrift.Schreibe(
            leinwand, pinsel, zweizeilig.Unten, oben with { Y = oben.Y + oben.Hoehe }, Grad, Farben.Gedaempft);
    }

    /// <summary>Was nicht verstanden wird, so genannt wie in der Liste; „F8“ führt hin.</summary>
    public void MalePruefzeile(SKCanvas leinwand, SKPaint pinsel, Editorblatt blatt)
    {
        var bild = blatt.Entwurf.Liste();
        var pruefung = bild.Pruefung(blatt.Entwurf.Inhalt!.Puffer.Text);
        var zeile = Mass.Pruefzeile;

        if (blatt.Frage == Editorfrage.Keine && bild.Fehlerzeile is { } fehler && fehler != bild.Gewaehlt)
        {
            var knopf = zeile with { X = zeile.X + zeile.Breite - 24, Breite = 24 };
            schrift.Knopf(leinwand, pinsel, knopf, "F8", Farben.Mulde);
            zeile = zeile with { Breite = zeile.Breite - knopf.Breite - 2 };
        }

        schrift.Schreibe(leinwand, pinsel, pruefung.Zeile, zeile, Grad,
            pruefung.Gilt ? Farben.Gedaempft : Schriftbild.Warnfarbe);
    }

    /// <summary>Wie eine Art heißen kann, das Längste zuerst.</summary>
    internal static string[] Artnamen(Zeilenart art) => art switch
    {
        Zeilenart.Text => ["Text"],
        Zeilenart.Taste => ["Taste"],
        Zeilenart.Pause => ["Pause"],
        Zeilenart.Takt => ["Takt"],
        Zeilenart.Wiederholen => ["Wiederholen", "Wdh."],
        Zeilenart.Stopp => ["Stopp"],
        Zeilenart.Notiz => ["Notiz"],
        _ => ["?"],
    };

    // Die gewählte Zeile ist gefüllt; wird in ihrem Wert geschrieben, ist nur dessen Feld hervorgehoben.
    private void MaleZeile(
        SKCanvas leinwand, SKPaint pinsel, Editorblatt blatt, Listenbild bild, int i, Rechteck reihe, string text)
    {
        var zeile = bild.Zeilen[i];
        var teile = Mass.Teile(reihe, zeile.Art, bild.Schritte);
        var gewaehlt = i == bild.Gewaehlt;
        var imWert = gewaehlt && bild.ImWert;
        var frei = gewaehlt && blatt.Frage == Editorfrage.Keine && zeile.Aenderbar;
        // Gefüllt ist die Zeile, der die Tasten gelten; im Titel und im Wert steht sie nur leicht hervor.
        var gefuellt = gewaehlt && !imWert && !blatt.Entwurf.ImTitel;
        var farbe = zeile.Fehler is not null ? Schriftbild.Warnfarbe
            : zeile.Art == Zeilenart.Notiz ? Farben.Gedaempft
            : Farben.Schrift;

        if (gewaehlt)
        {
            MaleGrund(leinwand, pinsel, reihe, gefuellt);
        }

        if (zeile.Schritt is { } nummer)
        {
            Zentriert(leinwand, pinsel, nummer.ToString(CultureInfo.InvariantCulture), teile.Nummer,
                gefuellt ? Farben.Schrift : Farben.Gedaempft);
        }

        var wechselbar = frei && !blatt.Entwurf.ImTitel && zeile.Art != Zeilenart.Notiz;
        // Passen die Pfeile nicht mehr, stehen sie enger, zuletzt gar nicht: der Name geht vor.
        var namen = wechselbar
            ? [.. Artnamen(zeile.Art).Select(n => $"‹ {n} ›"), .. Artnamen(zeile.Art).Select(n => $"‹{n}›"),
                .. Artnamen(zeile.Art)]
            : Artnamen(zeile.Art);
        var name = namen.FirstOrDefault(n => schrift.Satz.Breite(n, Grad) <= teile.Art.Breite - 2) ?? namen[^1];
        schrift.Schreibe(leinwand, pinsel, name, teile.Art with { X = teile.Art.X - 4, Breite = teile.Art.Breite + 8 },
            Grad, farbe);
        var wertende = MaleWert(leinwand, pinsel, blatt, zeile, teile, gewaehlt, imWert, farbe, text);

        if (teile.Einheit.Breite > 0)
        {
            pinsel.Color = gefuellt ? Farben.Schrift : Farben.Gedaempft;
            schrift.Satz.Zeichne(
                leinwand, "ms", wertende + 3, Schriftbild.Grundlinie(teile.Einheit, Grad), Grad, pinsel);
        }

        if (frei)
        {
            var erste = i == 0;
            var letzte = i == bild.Zeilen.Count - 1;
            Zentriert(leinwand, pinsel, "▲", teile.Hoch, erste ? Farben.Linie : Farben.Schrift);
            Zentriert(leinwand, pinsel, "▼", teile.Runter, letzte ? Farben.Linie : Farben.Schrift);
            Zentriert(leinwand, pinsel, "✕", teile.Loeschen, Farben.Schrift);
        }
    }

    // Nummern und Zeichen der Knöpfe werden nie zu „…“.
    private void Zentriert(SKCanvas leinwand, SKPaint pinsel, string text, Rechteck feld, SKColor farbe)
    {
        pinsel.Color = farbe;
        var links = feld.X + ((feld.Breite - schrift.Satz.Breite(text, Grad)) / 2);
        schrift.Satz.Zeichne(leinwand, text, links, Schriftbild.Grundlinie(feld, Grad), Grad, pinsel);
    }

    private void MaleGrund(SKCanvas leinwand, SKPaint pinsel, Rechteck reihe, bool gefuellt)
    {
        pinsel.Color = gefuellt ? Farben.Markierung : Farben.Linie.WithAlpha(90);
        leinwand.DrawRoundRect(reihe.X + 1, reihe.Y, reihe.Breite - 1, reihe.Hoehe - 1, 4, 4, pinsel);
    }

    // Gibt zurück, wo der Wert endet: dort steht seine Einheit.
    private float MaleWert(
        SKCanvas leinwand, SKPaint pinsel, Editorblatt blatt, Listenzeile zeile, Zeilenteile teile, bool gewaehlt,
        bool imWert, SKColor farbe, string text)
    {
        var wert = zeile.Wert(text);
        var feld = teile.Wert;

        // An den anderen Zeilen steht, wo keine Knöpfe sind, mehr vom Wert da.
        if (!gewaehlt)
        {
            var rechts = teile.Loeschen.X + teile.Loeschen.Breite;
            feld = feld with { Breite = rechts - feld.X - teile.Einheit.Breite };
        }

        if (imWert)
        {
            MaleOffenenWert(leinwand, pinsel, blatt, zeile, wert, feld);
            return feld.X + feld.Breite;
        }

        var gezeigt = zeile.Art == Zeilenart.Gesperrt ? Unsichtbares.Benenne(wert) : wert;
        var leer = gezeigt.Length == 0;
        var platz = feld.Breite - (2 * Feldmass.Wertrand);
        var stueck = schrift.Fest.Gekuerzt(leer ? "leer" : Editorumbruch.Anzeige(gezeigt), Grad, platz);
        pinsel.Color = leer ? Farben.Gedaempft : farbe;
        leinwand.Save();
        leinwand.ClipRect(Innen(feld));
        schrift.Fest.Zeichne(
            leinwand, stueck, feld.X + Feldmass.Wertrand, Schriftbild.Grundlinie(feld, Grad), Grad, pinsel);
        leinwand.Restore();
        return Math.Min(feld.X + Feldmass.Wertrand + schrift.Fest.Breite(stueck, Grad), feld.X + feld.Breite);
    }

    // Im Wert steht ein eigenes Feld mit Markierung und Cursor, so weit geschoben, dass der sichtbar ist.
    private void MaleOffenenWert(
        SKCanvas leinwand, SKPaint pinsel, Editorblatt blatt, Listenzeile zeile, string wert, Rechteck feld)
    {
        pinsel.Color = Farben.Grund;
        leinwand.DrawRoundRect(feld.X, feld.Y + 1, feld.Breite, feld.Hoehe - 3, 3, 3, pinsel);
        using (var rand = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1 })
        {
            rand.Color = Farben.Markierung;
            leinwand.DrawRoundRect(feld.X + 0.5f, feld.Y + 1.5f, feld.Breite - 1, feld.Hoehe - 4, 3, 3, rand);
        }

        var puffer = blatt.Entwurf.Inhalt!.Puffer;
        int Im(int stelle) => Math.Clamp(stelle - zeile.WertAnfang, 0, wert.Length);
        var breite = feld.Breite - (2 * Feldmass.Wertrand);
        var versatz = Feldmass.Wertversatz(
            blatt.Versatz, Wertbreite(wert, Im(puffer.Cursor)), Wertbreite(wert, wert.Length), breite);
        var links = (float)(feld.X + Feldmass.Wertrand - versatz);
        var (von, bis) = puffer.Markierung;

        leinwand.Save();
        leinwand.ClipRect(Innen(feld));

        if (von != bis)
        {
            var ab = (float)Wertbreite(wert, Im(von));
            pinsel.Color = Farben.Markierung;
            leinwand.DrawRect(links + ab, feld.Y + 3, (float)Wertbreite(wert, Im(bis)) - ab, feld.Hoehe - 7, pinsel);
        }

        // Gezeichnet wird nur, was zu sehen ist: ein Wert kann sehr lang sein.
        var grenzen = Miss(wert).Grenzen;
        var anfang = grenzen[Letzte(wert, grenzen, versatz)];
        var ende = grenzen[Math.Min(Letzte(wert, grenzen, versatz + breite) + 1, grenzen.Length - 1)];
        var stueck = Editorumbruch.Anzeige(wert[..ende])[Editorumbruch.Anzeige(wert[..anfang]).Length..];
        pinsel.Color = zeile.Fehler is not null ? Schriftbild.Warnfarbe : Farben.Schrift;
        schrift.Fest.Zeichne(
            leinwand, stueck, links + (float)Wertbreite(wert, anfang), Schriftbild.Grundlinie(feld, Grad), Grad, pinsel);
        pinsel.Color = Farben.Schrift;
        leinwand.DrawRect(links + (float)Wertbreite(wert, Im(puffer.Cursor)), feld.Y + 3, 1.5f, feld.Hoehe - 7, pinsel);
        leinwand.Restore();
    }

    private static SKRect Innen(Rechteck feld) => new(feld.X + 2, feld.Y, feld.X + feld.Breite - 2, feld.Y + feld.Hoehe);

    // Einmal je Wert: den ganzen Anfang bei jeder Frage neu zu formen, hielte bei langem Text die Schleife an.
    private (int[] Grenzen, float[] Davor) Miss(string wert)
    {
        if (!string.Equals(wert, _gemessen.Wert, StringComparison.Ordinal))
        {
            int[] grenzen = [.. StringInfo.ParseCombiningCharacters(wert), wert.Length];
            var davor = new float[((grenzen.Length - 1) / Messstueck) + 1];

            for (var i = 1; i < davor.Length; i++)
            {
                var stueck = wert[grenzen[(i - 1) * Messstueck]..grenzen[i * Messstueck]];
                davor[i] = davor[i - 1] + schrift.Fest.Breite(Editorumbruch.Anzeige(stueck), Grad);
            }

            _gemessen = (wert, grenzen, davor);
        }

        return (_gemessen.Grenzen, _gemessen.Davor);
    }

    // Die letzte Grenze, die nicht hinter x gezeichnet ist. Halbiert: Zeichen für Zeichen wäre quadratisch.
    private int Letzte(string wert, int[] grenzen, double x)
    {
        var (von, bis) = (0, grenzen.Length - 1);

        while (von < bis)
        {
            var mitte = (von + bis + 1) / 2;
            (von, bis) = Wertbreite(wert, grenzen[mitte]) <= x ? (mitte, bis) : (von, mitte - 1);
        }

        return von;
    }

    private void MalePlus(SKCanvas leinwand, SKPaint pinsel, Editorblatt blatt, Rechteck reihe, bool gewaehlt)
    {
        if (gewaehlt)
        {
            MaleGrund(leinwand, pinsel, reihe, gefuellt: !blatt.Entwurf.ImTitel);
        }

        var nummer = Mass.Teile(reihe, Zeilenart.Text, schritte: 0).Nummer;
        schrift.Schreibe(leinwand, pinsel, "＋ Schritt", reihe with { X = nummer.X + 2, Breite = reihe.Breite - 2 }, Grad,
            gewaehlt ? Farben.Schrift : Farben.Gedaempft);
    }

    private void MaleRollbalken(SKCanvas leinwand, SKPaint pinsel, Rechteck feld, int eintraege, int erste)
    {
        var sichtbar = Mass.Listenzeilen;

        if (eintraege <= sichtbar)
        {
            return;
        }

        var bahn = feld.Hoehe - 4f;
        var laenge = Math.Max(8, bahn * sichtbar / eintraege);
        var oben = feld.Y + 2 + ((bahn - laenge) * erste / (eintraege - sichtbar));
        pinsel.Color = Farben.Linie;
        leinwand.DrawRoundRect(feld.X + feld.Breite - Rollbalken - 1, oben, 3, laenge, 1.5f, 1.5f, pinsel);
    }
}
