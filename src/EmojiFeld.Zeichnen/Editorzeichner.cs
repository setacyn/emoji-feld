using System.Globalization;
using EmojiFeld.Kern;
using EmojiFeld.Kern.Ablaeufe;
using EmojiFeld.Kern.Bausteine;
using SkiaSharp;

namespace EmojiFeld.Zeichnen;

/// <summary>
/// Der Editor: Kopf mit Einfügen ↶ ↷ ✕, Stand oder Rückfrage mit dem Häkchen, Titelfeld, Text, bei Abläufen die
/// Wahl „als Text“ oder „als Liste“, Hilfe und Prüfzeile, und die Knöpfe.
/// </summary>
/// <param name="masse">Die Aufteilung des Feldes, wie sie gerade gilt.</param>
/// <param name="schrift">Text und Knöpfe.</param>
/// <param name="titel">Zeichnet das Titelfeld wie auf dem Titelblatt.</param>
/// <param name="liste">Zeichnet einen Ablauf als Liste.</param>
internal sealed class Editorzeichner(
    Func<Feldmass> masse, Schriftbild schrift, Titelzeichner titel, Ablauflistenzeichner liste)
{
    private const int Rollbalken = 4;
    private const string Rueckfrage = "Strg+Enter speichern · Strg+Entf verwerfen · Esc weiter";
    private const string KurzeRueckfrage = "Strg+⏎ speichern · Strg+Entf weg · Esc weiter";
    private const string Konflikttasten = "Strg+Enter als neu · Strg+Entf verwerfen · Esc weiter";
    private const string KurzeKonflikttasten = "Strg+⏎ neu · Strg+Entf weg · Esc weiter";
    private const string Anlegen = "Strg+Enter anlegen und öffnen · Esc zurück";
    private const string Speichern = "Strg+Enter speichern und öffnen · Esc zurück";
    private const string KurzesOeffnen = "Strg+⏎ öffnen · Esc zurück";
    private const string HilfeEins = "text \"…\" · taste enter|tab|strg+s";
    private const string HilfeZwei = "pause 500 · # Notiz";
    private const int Kaestchen = 13;
    private const int SchmalBis = 300; // darunter passt die ganze Rückfrage nicht in ihre zwei Zeilen

    private readonly Editorumbruch _umbruch = new(stueck => schrift.Fest.Breite(stueck, schrift.Kleingrad));

    private Feldmass Mass => masse();

    private Farbschema Farben => schrift.Farben;

    private float Zeilenhoehe => MathF.Ceiling(schrift.Kleingrad * 1.45f);

    /// <summary>Der Text, umbrochen für das Feld, wie es gerade groß ist.</summary>
    public Textbild Setze(string text, bool ablauf)
    {
        var feld = Mass.Textflaeche(ablauf);
        var sichtbar = Math.Max(1, (int)((feld.Hoehe - (2 * Textbild.Oben)) / Zeilenhoehe));
        var platz = feld.Breite - (2 * Textbild.Innen) - Rollbalken;
        return new Textbild(
            text, _umbruch.Setze(text, platz), stueck => schrift.Fest.Breite(stueck, schrift.Kleingrad), sichtbar,
            Zeilenhoehe);
    }

    public void Male(SKCanvas leinwand, SKPaint pinsel, Editorblatt blatt)
    {
        var entwurf = blatt.Entwurf;
        MaleKopf(leinwand, pinsel, blatt);
        MaleStand(leinwand, pinsel, blatt);
        titel.MaleFeld(leinwand, pinsel, entwurf.Titel, entwurf.Vorgabe, cursor: entwurf.ImTitel,
            fest: entwurf.Inhalt!.TitelFest);

        if (entwurf.AlsListe)
        {
            liste.Male(leinwand, pinsel, blatt);
        }
        else
        {
            MaleText(leinwand, pinsel, blatt);
        }

        if (IstAblauf(blatt))
        {
            MaleAblaufzeilen(leinwand, pinsel, blatt);
        }

        if (blatt.Frage == Editorfrage.Keine)
        {
            MaleHaekchen(leinwand, pinsel, blatt.Extern);

            if (IstAblauf(blatt))
            {
                MaleAnsichtswahl(leinwand, pinsel, entwurf.AlsListe);
            }
        }

        MaleKnoepfe(leinwand, pinsel, blatt);
    }

    private static bool IstAblauf(Editorblatt blatt) => blatt.Entwurf.Inhalt!.Art == Herkunft.Ablauf;

    private void MaleKopf(SKCanvas leinwand, SKPaint pinsel, Editorblatt blatt)
    {
        var entwurf = blatt.Entwurf;
        var puffer = entwurf.ImTitel ? entwurf.Titel : entwurf.Inhalt!.Puffer;
        var links = Mass.Vorschaukopf.X + Mass.Vorschaukopf.Breite;

        foreach (var platz in Mass.Editorplaetze(blatt))
        {
            if (platz.Art == Zielart.Einfuegen)
            {
                links = Math.Min(links, platz.Feld.X);
                Klemmbrett.Male(leinwand, pinsel, platz.Feld, Farben.Schrift);
                continue;
            }

            var (zeichen, farbe) = platz.Art switch
            {
                Zielart.Schliessen => ("✕", Farben.Gedaempft),
                Zielart.Rueckgaengig => ("↶", puffer.KannZurueck ? Farben.Schrift : Farben.Linie),
                Zielart.Wiederholen => ("↷", puffer.KannVor ? Farben.Schrift : Farben.Linie),
                _ => (null, default),
            };

            if (zeichen is not null)
            {
                links = Math.Min(links, platz.Feld.X);
                schrift.Mittig(leinwand, pinsel, zeichen, platz.Feld, schrift.Textgrad, farbe);
            }
        }

        var art = entwurf.Inhalt!.Art switch
        {
            Herkunft.Ablauf => "Ablauf",
            Herkunft.Vorlage => "Vorlage",
            Herkunft.Text => "Texttaste",
            _ => "Baustein",
        };
        var zeile = Mass.Vorschaukopf with { Breite = links - Mass.Vorschaukopf.X };
        var breite = schrift.Schreibe(leinwand, pinsel, art, zeile, schrift.Textgrad, Farben.Schrift);

        if (entwurf.Neu || entwurf.Geaendert)
        {
            var rest = zeile with { X = zeile.X + (int)breite + 8, Breite = zeile.Breite - (int)breite - 8 };
            var ungespeichert = schrift.Satz.Breite("● ungespeichert", schrift.Kleingrad) <= rest.Breite - 8
                ? "● ungespeichert"
                : "●";
            schrift.Schreibe(leinwand, pinsel, ungespeichert, rest, schrift.Kleingrad, Schriftbild.Warnfarbe);
        }
    }

    // Eine Rückfrage oder ein Hinweis in zwei Zeilen, sonst wo man ist und wie viel dasteht.
    private void MaleStand(SKCanvas leinwand, SKPaint pinsel, Editorblatt blatt)
    {
        var zeile = Mass.Standzeile;

        // Rechts stehen das Häkchen und bei Abläufen die Ansicht; eine Rückfrage hat die Zeile für sich.
        if (blatt.Frage == Editorfrage.Keine)
        {
            var rechts = IstAblauf(blatt) ? Mass.Ansichtsfeld.X : Mass.Haekchenfeld.X;
            zeile = zeile with { Breite = rechts - zeile.X };
        }

        var warnung = Frage(blatt, zeile.Breite)
            ?? (blatt.Hinweis is { } hinweis ? Passender(hinweis, zeile.Breite) : null);

        if (blatt.Frage == Editorfrage.Konflikt && MaleKonflikt(leinwand, pinsel, zeile, warnung))
        {
            return;
        }

        if (warnung is not null)
        {
            schrift.Absatz(leinwand, pinsel, warnung, zeile with { Hoehe = zeile.Hoehe / 2 }, 2, Schriftbild.Warnfarbe);
            return;
        }

        if (blatt.Entwurf.AlsListe)
        {
            liste.MaleStand(leinwand, pinsel, blatt, zeile);
            return;
        }

        var puffer = blatt.Entwurf.Inhalt!.Puffer;
        var nummer = puffer.Text.AsSpan(0, puffer.Cursor).Count('\n') + 1;
        var zeichen = StringInfo.ParseCombiningCharacters(puffer.Text).Length;
        var stand = $"Zeile {nummer} · {zeichen} Zeichen" + (blatt.Sammlung is { } name ? " · in: " + name : null);

        // Bei einem Ablauf steht daneben die Ansicht: dann lieber weniger sagen als mitten im Wort abschneiden.
        if (IstAblauf(blatt) && schrift.Satz.Breite(stand, schrift.Kleingrad) > zeile.Breite - 8)
        {
            var kurz = $"Zeile {nummer} · {zeichen} Zeichen";
            stand = schrift.Satz.Breite(kurz, schrift.Kleingrad) <= zeile.Breite - 8 ? kurz : $"Zeile {nummer}";
        }

        schrift.Schreibe(leinwand, pinsel, stand, zeile, schrift.Kleingrad, Farben.Gedaempft);
    }

    // Die längste Fassung eines Hinweises, die in die zwei Zeilen passt.
    private string Passender(string hinweis, int breite)
    {
        var fassungen = Editorhinweise.Fassungen(hinweis);
        return fassungen.FirstOrDefault(f => schrift.Zeilenzahl(f, breite - 8) <= 2) ?? fassungen[^1];
    }

    // Beim Konflikt steht erst der Grund, darunter die Tasten der Antworten, sofern beides je in eine Zeile passt;
    // sonst behält der Grund beide Zeilen, und die Tasten stehen nur in der README.
    private bool MaleKonflikt(SKCanvas leinwand, SKPaint pinsel, Rechteck zeile, string? grund)
    {
        var tasten = zeile.Breite < SchmalBis ? KurzeKonflikttasten : Konflikttasten;
        bool Passt(string text) => schrift.Satz.Breite(text, schrift.Kleingrad) <= zeile.Breite - 8;

        if (grund is null || !Passt(grund) || !Passt(tasten))
        {
            return false;
        }

        var oben = zeile with { Hoehe = zeile.Hoehe / 2 };
        schrift.Schreibe(leinwand, pinsel, grund, oben, schrift.Kleingrad, Schriftbild.Warnfarbe);
        schrift.Schreibe(
            leinwand, pinsel, tasten, oben with { Y = oben.Y + oben.Hoehe }, schrift.Kleingrad, Schriftbild.Warnfarbe);
        return true;
    }

    private static string? Frage(Editorblatt blatt, int breite) => blatt.Frage switch
    {
        Editorfrage.Verwerfen => breite < SchmalBis ? KurzeRueckfrage : Rueckfrage,
        Editorfrage.Oeffnen => breite < SchmalBis ? KurzesOeffnen : blatt.Entwurf.Neu ? Anlegen : Speichern,
        _ => null,
    };

    // Die Wahl „als Text“ bzw. „als Liste“, mit der Taste, wo Platz ist.
    private void MaleAnsichtswahl(SKCanvas leinwand, SKPaint pinsel, bool alsListe)
    {
        var feld = Mass.Ansichtsfeld;
        schrift.Knopf(leinwand, pinsel, feld, schrift.Passend(feld, Ansichtsnamen(alsListe)), Farben.Mulde);
    }

    /// <summary>
    /// Wie der Knopf für die Ansicht heißen kann, das Längste zuerst; jede Fassung nennt, wohin er führt, nicht was
    /// gerade gilt.
    /// </summary>
    internal static string[] Ansichtsnamen(bool alsListe) => alsListe
        ? ["als Text Strg+L", "als Text", "→ Text", "→Text"]
        : ["als Liste Strg+L", "als Liste", "→ Liste", "→Liste"];

    // Die Hilfe, wo Platz ist, und darunter, was der Leser des Ablaufs versteht.
    private void MaleAblaufzeilen(SKCanvas leinwand, SKPaint pinsel, Editorblatt blatt)
    {
        var text = blatt.Entwurf.Inhalt!.Puffer.Text;

        if (blatt.Entwurf.AlsListe)
        {
            if (Mass.Hilfefeld is { } hilfe)
            {
                liste.MaleHilfe(leinwand, pinsel, blatt, hilfe);
            }

            liste.MalePruefzeile(leinwand, pinsel, blatt);
            return;
        }

        if (Mass.Hilfefeld is { } feld)
        {
            var einzeilig = HilfeEins + " · " + HilfeZwei;

            // Schmal hat die Hilfe zwei Zeilen Platz; breit passt sie in eine.
            if (feld.Hoehe < 2 * schrift.Kleingrad
                || schrift.Satz.Breite(einzeilig, schrift.Kleingrad) <= feld.Breite - 8)
            {
                schrift.Schreibe(leinwand, pinsel, einzeilig, feld, schrift.Kleingrad, Farben.Gedaempft);
            }
            else
            {
                var oben = feld with { Hoehe = feld.Hoehe / 2 };
                schrift.Schreibe(leinwand, pinsel, HilfeEins, oben, schrift.Kleingrad, Farben.Gedaempft);
                schrift.Schreibe(
                    leinwand, pinsel, HilfeZwei, oben with { Y = oben.Y + oben.Hoehe }, schrift.Kleingrad,
                    Farben.Gedaempft);
            }
        }

        var pruefung = Ablaufpruefung.Von(text);
        schrift.Schreibe(leinwand, pinsel, pruefung.Zeile, Mass.Pruefzeile, schrift.Kleingrad,
            pruefung.Gilt ? Farben.Gedaempft : Schriftbild.Warnfarbe);
    }

    // Das Kästchen „extern öffnen“: gezeichnet, nicht aus der Schrift, damit es überall gleich aussieht.
    private void MaleHaekchen(SKCanvas leinwand, SKPaint pinsel, bool angehakt)
    {
        var feld = Mass.Haekchenfeld;
        var oben = feld.Y + ((feld.Hoehe - Kaestchen) / 2f);
        pinsel.Color = angehakt ? Farben.Markierung : Farben.Mulde;
        leinwand.DrawRoundRect(feld.X + 2, oben, Kaestchen, Kaestchen, 3, 3, pinsel);
        using var rand = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 1.2f,
            Color = Farben.Gedaempft,
        };
        leinwand.DrawRoundRect(feld.X + 2, oben, Kaestchen, Kaestchen, 3, 3, rand);

        if (angehakt)
        {
            rand.Color = Farben.Schrift;
            rand.StrokeWidth = 2;
            leinwand.DrawLine(feld.X + 5, oben + 7, feld.X + 8, oben + 10, rand);
            leinwand.DrawLine(feld.X + 8, oben + 10, feld.X + 13, oben + 3, rand);
        }

        var platz = feld with { X = feld.X + Kaestchen + 2, Breite = feld.Breite - Kaestchen - 2 };
        schrift.Schreibe(leinwand, pinsel, schrift.Passend(platz with { Breite = platz.Breite - 4 },
            ["↗ extern öffnen", "↗ extern", "↗"]), platz, schrift.Textgrad, Farben.Schrift);
    }

    private void MaleText(SKCanvas leinwand, SKPaint pinsel, Editorblatt blatt)
    {
        var feld = Mass.Textflaeche(IstAblauf(blatt));
        pinsel.Color = Farben.Mulde;
        leinwand.DrawRoundRect(feld.X, feld.Y, feld.Breite, feld.Hoehe, 6, 6, pinsel);

        var puffer = blatt.Entwurf.Inhalt!.Puffer;
        var bild = Setze(puffer.Text, IstAblauf(blatt));
        var erste = blatt.Erste(bild.ZeileVon(puffer.Cursor), bild.Sichtbar, bild.Zeilen);
        var schreibt = !blatt.Entwurf.ImTitel;
        var links = feld.X + Textbild.Innen;

        leinwand.Save();
        leinwand.ClipRect(new SKRect(feld.X + 2, feld.Y, feld.X + feld.Breite - 2, feld.Y + feld.Hoehe));

        for (var i = erste; i < Math.Min(bild.Zeilen, erste + bild.Sichtbar); i++)
        {
            var oben = feld.Y + Textbild.Oben + ((i - erste) * bild.Zeilenhoehe);

            if (schreibt)
            {
                MaleMarkierung(leinwand, pinsel, bild, puffer, i, new SKPoint(links, oben));
            }

            pinsel.Color = Farben.Schrift;
            var grundlinie = oben + (bild.Zeilenhoehe / 2f) + (schrift.Kleingrad * 0.36f);
            schrift.Fest.Zeichne(leinwand, bild.Gezeigt(i), links, grundlinie, schrift.Kleingrad, pinsel);

            if (schreibt && bild.ZeileVon(puffer.Cursor) == i)
            {
                leinwand.DrawRect(links + (float)bild.X(puffer.Cursor), oben + 1, 1.5f, bild.Zeilenhoehe - 2, pinsel);
            }
        }

        leinwand.Restore();
        MaleRollbalken(leinwand, pinsel, feld, bild, erste);
    }

    // Was in dieser Zeile markiert ist; ein mitmarkierter Umbruch ragt ein Stück hinaus.
    private void MaleMarkierung(
        SKCanvas leinwand, SKPaint pinsel, Textbild bild, Editierpuffer puffer, int nummer, SKPoint ecke)
    {
        var (von, bis) = puffer.Markierung;
        var zeile = bild.Zeile(nummer);

        if (von == bis || bis <= zeile.Anfang || von > zeile.Ende || (von == zeile.Ende && !zeile.Letzte))
        {
            return;
        }

        var ab = bild.Breite(zeile.Anfang, Math.Max(von, zeile.Anfang));
        var ende = bild.Breite(zeile.Anfang, Math.Min(bis, zeile.Ende)) + (bis > zeile.Ende && zeile.Letzte ? 4 : 0);
        pinsel.Color = Farben.Markierung;
        leinwand.DrawRect(ecke.X + ab, ecke.Y, ende - ab, bild.Zeilenhoehe, pinsel);
    }

    private void MaleRollbalken(SKCanvas leinwand, SKPaint pinsel, Rechteck feld, Textbild bild, int erste)
    {
        if (bild.Zeilen <= bild.Sichtbar)
        {
            return;
        }

        var bahn = feld.Hoehe - 4f;
        var laenge = Math.Max(8, bahn * bild.Sichtbar / bild.Zeilen);
        var oben = feld.Y + 2 + ((bahn - laenge) * erste / (bild.Zeilen - bild.Sichtbar));
        pinsel.Color = Farben.Linie;
        leinwand.DrawRoundRect(feld.X + feld.Breite - Rollbalken - 1, oben, 3, laenge, 1.5f, 1.5f, pinsel);
    }

    private void MaleKnoepfe(SKCanvas leinwand, SKPaint pinsel, Editorblatt blatt)
    {
        var imWert = blatt.Entwurf is { AlsListe: true, ImTitel: false, ImWert: true } && blatt.Entwurf.Liste().ImWert;

        foreach (var platz in Mass.Editorplaetze(blatt))
        {
            if (Beschriftungen(platz.Art, blatt.Frage, blatt.Entwurf.Neu, imWert) is { } wege)
            {
                schrift.Knopf(leinwand, pinsel, platz.Feld, schrift.Passend(platz.Feld, wege),
                    platz.Art == Zielart.Einsetzen ? Farben.Markierung : Farben.Mulde);
            }
        }
    }

    /// <summary>
    /// Was auf einem Knopf stehen kann, das Längste zuerst: gezeigt wird die erste Fassung, die ungekürzt passt.
    /// Nichts, wenn dort kein Knopf ist.
    /// </summary>
    internal static string[]? Beschriftungen(Zielart art, Editorfrage frage, bool neu, bool imWert = false) =>
        (art, frage) switch
        {
            (Zielart.Einsetzen, Editorfrage.Konflikt) => ["Als neuen Eintrag anlegen", "Als neu anlegen", "Als neu"],
            (Zielart.Einsetzen, Editorfrage.Oeffnen) when neu => ["Anlegen und öffnen", "Anlegen + öffnen", "OK ⏎"],
            (Zielart.Einsetzen, Editorfrage.Oeffnen) => ["Speichern und öffnen", "Speichern + öffnen", "Öffnen ⏎", "OK ⏎"],
            (Zielart.Einsetzen, _) => ["Speichern Strg+⏎", "Speichern", "OK ⏎"],
            (Zielart.Spaeter, _) => ["Später F3", "Später", "F3"],
            // Im Wert einer Zeile verlässt Esc nur ihn: dort verspricht der Knopf die Taste nicht.
            (Zielart.Zurueck, Editorfrage.Keine) when imWert => ["Verwerfen", "Weg"],
            (Zielart.Zurueck, Editorfrage.Keine) => ["Verwerfen Esc", "Verwerfen", "Weg"],
            (Zielart.Zurueck, Editorfrage.Verwerfen) => ["Verwerfen Strg+Entf", "Verwerfen", "Weg"],
            (Zielart.Zurueck, _) => ["Verwerfen", "Weg"],
            (Zielart.Weiter, Editorfrage.Oeffnen) => ["Zurück Esc", "Zurück", "Esc"],
            (Zielart.Weiter, _) => ["Weiter Esc", "Weiter", "Esc"],
            _ => null,
        };
}
