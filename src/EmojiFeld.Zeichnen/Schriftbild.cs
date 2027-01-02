using EmojiFeld.Kern;
using SkiaSharp;

namespace EmojiFeld.Zeichnen;

/// <summary>Was alle Blätter und die Liste gemeinsam zeichnen: Zeilen, Knöpfe, umbrochenen Text.</summary>
internal sealed class Schriftbild(Aussehen aussehen) : IDisposable
{
    /// <summary>Für Hinweise, Rückfragen und Favoriten.</summary>
    public static readonly SKColor Warnfarbe = new(0xF5, 0xB9, 0x1E);

    // Dicktengleiche Familien in der Reihenfolge der Wahl; nicht jedes System hat die erste.
    private static readonly string[] Festschriften = ["Noto Sans Mono", "Consolas", "Courier New"];

    public Textsatz Satz { get; } = new();

    /// <summary>Dicktengleich und eingehegt, für Texte, die unverändert zu sehen sein müssen.</summary>
    public Textsatz Fest { get; } = new(Festschrift(), eingehegt: true);

    public Farbschema Farben => aussehen.Farben;

    public float Textgrad => aussehen.Schriftgrad;

    public float Kleingrad => aussehen.Schriftgrad * 0.88f;

    /// <summary>Die erste installierte dicktengleiche Familie; ist keine da, ersetzt das System die erste.</summary>
    public static string Festschrift() => Festschrift(name => SKTypeface.FromFamilyName(name)?.FamilyName);

    /// <param name="geliefert">Welche Familie das System für einen Namen hergibt: fehlt er, eine andere.</param>
    internal static string Festschrift(Func<string, string?> geliefert) =>
        Festschriften.FirstOrDefault(name => string.Equals(geliefert(name), name, StringComparison.OrdinalIgnoreCase))
        ?? Festschriften[0];

    public void Dispose()
    {
        Satz.Dispose();
        Fest.Dispose();
    }

    public static float Grundlinie(Rechteck feld, float grad) => feld.Y + (feld.Hoehe / 2f) + (grad * 0.36f);

    /// <summary>Links in der Zeile, bei Bedarf gekürzt.</summary>
    /// <returns>Breite des gezeichneten Textes.</returns>
    public float Schreibe(SKCanvas leinwand, SKPaint pinsel, string text, Rechteck zeile, float grad, SKColor farbe)
    {
        if (zeile.Breite <= 8)
        {
            return 0;
        }

        var gekuerzt = Satz.Gekuerzt(text, grad, zeile.Breite - 8);
        pinsel.Color = farbe;
        Satz.Zeichne(leinwand, gekuerzt, zeile.X + 4, Grundlinie(zeile, grad), grad, pinsel);
        return Satz.Breite(gekuerzt, grad);
    }

    public void Mittig(SKCanvas leinwand, SKPaint pinsel, string text, Rechteck feld, float grad, SKColor farbe)
    {
        var gekuerzt = Satz.Gekuerzt(text, grad, Math.Max(1, feld.Breite - 4));
        pinsel.Color = farbe;
        var x = feld.X + ((feld.Breite - Satz.Breite(gekuerzt, grad)) / 2);
        Satz.Zeichne(leinwand, gekuerzt, x, Grundlinie(feld, grad), grad, pinsel);
    }

    /// <summary>Die längste Beschriftung, die ungekürzt in den Knopf passt, sonst die letzte.</summary>
    public string Passend(Rechteck knopf, string[] wege) =>
        wege.FirstOrDefault(w => Satz.Breite(w, Textgrad) <= knopf.Breite - 4) ?? wege[^1];

    public void Knopf(
        SKCanvas leinwand, SKPaint pinsel, Rechteck feld, string text, SKColor grund, SKColor? farbe = null)
    {
        pinsel.Color = grund;
        leinwand.DrawRoundRect(feld.X, feld.Y + 1, feld.Breite, feld.Hoehe - 2, 6, 6, pinsel);
        Mittig(leinwand, pinsel, text, feld, Textgrad, farbe ?? Farben.Schrift);
    }

    /// <summary>Bricht an Leerzeichen um, höchstens <paramref name="zeilen"/> Zeilen; der Rest wird gekürzt.</summary>
    public void Absatz(SKCanvas leinwand, SKPaint pinsel, string text, Rechteck erste, int zeilen, SKColor farbe)
    {
        var rest = text;

        for (var i = 0; i < zeilen && rest.Length > 0; i++)
        {
            var zeile = i < zeilen - 1 ? Wortzeile(rest, erste.Breite - 8) : rest;
            rest = rest[zeile.Length..].TrimStart();
            Schreibe(leinwand, pinsel, zeile, erste with { Y = erste.Y + (i * erste.Hoehe) }, Kleingrad, farbe);
        }
    }

    /// <summary>So viele Zeilen braucht der Text, an Leerzeichen umbrochen; ein zu breites Wort passt in keine.</summary>
    public int Zeilenzahl(string text, float breite)
    {
        var (zeilen, belegt) = (1, string.Empty);

        foreach (var wort in text.Split(' '))
        {
            var mit = belegt.Length == 0 ? wort : belegt + " " + wort;

            if (Satz.Breite(mit, Kleingrad) <= breite)
            {
                belegt = mit;
                continue;
            }

            if (Satz.Breite(wort, Kleingrad) > breite)
            {
                return int.MaxValue;
            }

            (zeilen, belegt) = (zeilen + 1, wort);
        }

        return zeilen;
    }

    // Bis zum letzten Leerzeichen, das noch passt; ein erstes Wort, das allein zu breit ist, bleibt ganz.
    private string Wortzeile(string rest, float breite)
    {
        var passt = Satz.Passlaenge(rest, Kleingrad, breite);

        if (passt == rest.Length)
        {
            return rest;
        }

        var schnitt = rest.LastIndexOf(' ', passt);

        if (schnitt <= 0)
        {
            schnitt = rest.IndexOf(' ', 1);
        }

        return schnitt > 0 ? rest[..schnitt] : rest;
    }
}
