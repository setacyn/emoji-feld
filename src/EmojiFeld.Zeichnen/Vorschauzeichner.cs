using System.Globalization;
using System.Text;
using EmojiFeld.Kern;
using EmojiFeld.Kern.Ablaeufe;
using EmojiFeld.Kern.Bausteine;
using SkiaSharp;

namespace EmojiFeld.Zeichnen;

/// <summary>Die Vorschau eines langen Textes (Name, Text, Einfügeart, Knöpfe) und die eines Ablaufs.</summary>
internal sealed class Vorschauzeichner(Func<Feldmass> masse, Schriftbild schrift) : IDisposable
{
    private Feldmass Mass => masse();

    private const string Festbreite = "Noto Sans Mono";

    private readonly Textsatz _fest = new(Festbreite);

    private float Zeilenhoehe => MathF.Ceiling(schrift.Kleingrad * 1.45f);

    public int SichtbareZeilen => Math.Max(1, (int)((Mass.Textfeld.Hoehe - 8) / Zeilenhoehe));

    public IReadOnlyList<string> Umbreche(string text) =>
        Umbruch.In(text, (int)((Mass.Textfeld.Breite - 18) / Math.Max(1, _fest.Breite("M", schrift.Kleingrad))));

    // Nach gemessener Breite, Zeichen für Zeichen: in einer Ablauf-Vorschau darf nichts rechts hinausragen oder
    // leer bleiben und so ungelesen bleiben. Ein Zeichen aus einer Ersatzschrift kann viele Spalten breit sein.
    public IReadOnlyList<string> UmbrecheGenau(string text)
    {
        var platz = Mass.Textfeld.Breite - 18f;
        var breiten = new Dictionary<string, float>(StringComparer.Ordinal);
        var zeilen = new List<string>();
        var zeile = new StringBuilder();
        var breite = 0f;
        var zeichen = StringInfo.GetTextElementEnumerator(BenenneLeeres(text));

        float Weite(string stueck) => breiten.TryGetValue(stueck, out var weit)
            ? weit
            : breiten[stueck] = _fest.Breite(stueck, schrift.Kleingrad);

        void Setze(string stueck, float weit)
        {
            if (breite + weit > platz && zeile.Length > 0)
            {
                zeilen.Add(zeile.ToString());
                zeile.Clear();
                breite = 0;
            }

            zeile.Append(stueck);
            breite += weit;
        }

        while (zeichen.MoveNext())
        {
            var element = zeichen.GetTextElement();
            var weit = Weite(element);

            if (weit <= platz)
            {
                Setze(element, weit);
                continue;
            }

            // Eine lange verbundene Folge ist ein einziges Zeichen und doch breiter als die Zeile.
            foreach (var teil in element.EnumerateRunes().Select(r => r.ToString()))
            {
                Setze(teil, Weite(teil));
            }
        }

        zeilen.Add(zeile.ToString());
        return zeilen;
    }

    // Was die Schriften dieses Rechners leer malen, wird benannt. Die Teile der Emojis bleiben: über sie ist schon
    // entschieden.
    private string BenenneLeeres(string text)
    {
        var leer = new Dictionary<Rune, bool>();
        var ergebnis = new StringBuilder(text.Length);

        foreach (var rune in text.EnumerateRunes())
        {
            if (!leer.TryGetValue(rune, out var malNichts))
            {
                malNichts = leer[rune] =
                    rune.Value != ' ' && !Unsichtbares.IstIgnorierbar(rune) && _fest.MaltNichts(rune);
            }

            ergebnis.Append(malNichts ? Unsichtbares.Name(rune) : rune.ToString());
        }

        return ergebnis.ToString();
    }

    public void Male(SKCanvas leinwand, SKPaint pinsel, Ablaufvorschau vorschau)
    {
        var farben = schrift.Farben;
        var schritte = vorschau.Ablauf.Schritte.Count;
        MaleKopf(leinwand, pinsel, vorschau.Baustein.Name, schritte == 1 ? "1 Schritt" : $"{schritte} Schritte");
        MaleZeilen(leinwand, pinsel, vorschau.Zeilen.Select(z => (z.Text, z.Wichtig)).ToList(), vorschau.ErsteZeile);
        schrift.Schreibe(leinwand, pinsel,
            Zieltext(vorschau.Ziel) + (vorschau.Freigegeben ? " · freigegeben" : " · noch nicht freigegeben"),
            Mass.Artzeile, schrift.Kleingrad, farben.Gedaempft);

        if (!vorschau.EndeGesehen)
        {
            schrift.Schreibe(leinwand, pinsel, "Erst bis zum Ende ansehen (↓, Bild↓, Ende, Rad).", Mass.Warnzeile,
                schrift.Kleingrad, Schriftbild.Warnfarbe);
        }

        foreach (var platz in Mass.Ablaufplaetze())
        {
            var (text, grund) = platz.Art switch
            {
                Zielart.Einsetzen => (Startwort(vorschau.Freigegeben, platz.Feld.Breite),
                    vorschau.EndeGesehen ? farben.Markierung : farben.Mulde),
                Zielart.Bearbeiten => ("Bearbeiten", farben.Mulde),
                _ => ("Zurück Esc", farben.Mulde),
            };
            schrift.Knopf(leinwand, pinsel, platz.Feld, text, grund);
        }
    }

    public void Male(SKCanvas leinwand, SKPaint pinsel, Vorschau vorschau)
    {
        var farben = schrift.Farben;
        MaleKopf(leinwand, pinsel, vorschau.Baustein.Name, vorschau.Umfang);
        MaleZeilen(leinwand, pinsel, vorschau.Zeilen.Select(z => (z, false)).ToList(), vorschau.ErsteZeile);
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

    private string Startwort(bool freigegeben, int breite)
    {
        const string Lang = "Freigeben und starten ⏎";

        if (freigegeben)
        {
            return "Starten ⏎";
        }

        return schrift.Satz.Breite(Lang, schrift.Textgrad) <= breite - 6 ? Lang : "Freigeben ⏎";
    }

    private void MaleKopf(SKCanvas leinwand, SKPaint pinsel, string name, string umfang)
    {
        var kopf = Mass.Vorschaukopf;
        var rechts = (int)schrift.Satz.Breite(umfang, schrift.Kleingrad) + 8;
        schrift.Schreibe(leinwand, pinsel, umfang, kopf with { X = kopf.X + kopf.Breite - rechts, Breite = rechts + 8 },
            schrift.Kleingrad, schrift.Farben.Gedaempft);
        schrift.Schreibe(leinwand, pinsel, name, kopf with { Breite = kopf.Breite - rechts - 12 },
            schrift.Textgrad, schrift.Farben.Schrift);
    }

    private void MaleZeilen(SKCanvas leinwand, SKPaint pinsel, List<(string Text, bool Wichtig)> zeilen, int erste)
    {
        var feld = Mass.Textfeld;
        pinsel.Color = schrift.Farben.Mulde;
        leinwand.DrawRoundRect(feld.X, feld.Y, feld.Breite, feld.Hoehe, 6, 6, pinsel);
        pinsel.Color = schrift.Farben.Schrift;
        leinwand.Save();
        leinwand.ClipRect(new SKRect(feld.X, feld.Y, feld.X + feld.Breite - 6, feld.Y + feld.Hoehe));
        var y = feld.Y + 4 + (Zeilenhoehe * 0.75f);

        foreach (var (zeile, wichtig) in zeilen.Skip(erste).Take(SichtbareZeilen))
        {
            pinsel.Color = wichtig ? Schriftbild.Warnfarbe : schrift.Farben.Schrift;
            _fest.Zeichne(leinwand, zeile, feld.X + 8, y, schrift.Kleingrad, pinsel);
            y += Zeilenhoehe;
        }

        leinwand.Restore();
        MaleRollbalken(leinwand, pinsel, zeilen.Count, erste, feld);
    }

    private void MaleRollbalken(SKCanvas leinwand, SKPaint pinsel, int gesamt, int erste, Rechteck feld)
    {
        if (gesamt <= SichtbareZeilen)
        {
            return;
        }

        var laenge = Math.Max(12f, (float)feld.Hoehe * SichtbareZeilen / gesamt);
        var anteil = (float)erste / (gesamt - SichtbareZeilen);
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
