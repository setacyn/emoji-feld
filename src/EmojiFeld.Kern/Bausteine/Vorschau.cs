using System.Globalization;
using System.Text;

namespace EmojiFeld.Kern.Bausteine;

/// <summary>Ein langer Text vor dem Einsetzen: man sieht ihn, wählt die Art und bestätigt.</summary>
public sealed record Vorschau(
    Baustein Baustein, string Text, Einfuegeart Art, Ziel Ziel, IReadOnlyList<string> Zeilen, int SichtbareZeilen)
    : Blatt
{
    private static readonly Einfuegeart[] Arten =
        [Einfuegeart.Automatisch, Einfuegeart.Direkt, Einfuegeart.WieEingefuegt, Einfuegeart.EineZeile];

    public int ErsteZeile { get; init; }

    public Einfuegeart Wirksam => Einfuegen.Wirksam(Art, Text, Ziel);

    /// <summary>Direkt und mehrzeilig: in einer Shell liefe jede Zeile als Befehl.</summary>
    public bool WarntVorShell => Wirksam == Einfuegeart.Direkt && Text.Contains('\n');

    /// <summary>
    /// Geklammert und mehrzeilig: das hält nur eine Shell mit Einfüge-Modus auf, andere führen die Zeilen aus.
    /// </summary>
    public bool KlammertMehrzeilig => Wirksam == Einfuegeart.WieEingefuegt && Text.Contains('\n');

    /// <summary>„42 Zeilen · 2,1 kB“.</summary>
    public string Umfang
    {
        get
        {
            var text = Einfuegen.Ohne(Text);
            var zeilen = text.AsSpan().Count('\n') + 1;
            var byteZahl = Encoding.UTF8.GetByteCount(text);
            var groesse = byteZahl < 1000
                ? $"{byteZahl} Byte"
                : (byteZahl / 1000.0).ToString("0.0", CultureInfo.InvariantCulture).Replace('.', ',') + " kB";
            return (zeilen == 1 ? "1 Zeile" : $"{zeilen} Zeilen") + " · " + groesse;
        }
    }

    /// <summary>Die nächste oder vorige Art, nur für dieses Einsetzen.</summary>
    public Vorschau AndereArt(int schritt) =>
        this with { Art = Arten[(Array.IndexOf(Arten, Art) + Math.Sign(schritt) + Arten.Length) % Arten.Length] };

    public Vorschau Rolle(int zeilen) => this with
    {
        ErsteZeile = (int)Math.Clamp((long)ErsteZeile + zeilen, 0, Math.Max(0, Zeilen.Count - SichtbareZeilen)),
    };
}
