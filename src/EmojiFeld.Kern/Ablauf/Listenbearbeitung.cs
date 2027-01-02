using System.Collections.Immutable;

namespace EmojiFeld.Kern.Ablaeufe;

/// <summary>Die Werte, die eine Zeile unter ihren Arten schon hatte; gilt, bis die Wahl sie verlässt.</summary>
/// <param name="Zeile">Die Zeile des Texts, ab 0.</param>
/// <param name="Werte">Je Art der Wert.</param>
public sealed record Artgedaechtnis(int Zeile, ImmutableDictionary<Zeilenart, string> Werte);

/// <summary>
/// Was die Liste am Text ändert: je Aktion eine Ersetzung, so klein wie möglich und für sich zurückzunehmen. Alle
/// anderen Zeilen, Leerzeilen und Einrückungen bleiben, wie sie sind.
/// </summary>
public static class Listenbearbeitung
{
    private const string NeueZeile = "text \"\"";

    private static readonly Zeilenart[] Ring =
    [
        Zeilenart.Text, Zeilenart.Taste, Zeilenart.Pause, Zeilenart.Takt, Zeilenart.Wiederholen, Zeilenart.Stopp,
    ];

    /// <summary>Womit eine Art beginnt, wenn die Zeile unter ihr noch keinen Wert hatte.</summary>
    public static string Vorgabe(Zeilenart art) => art switch
    {
        Zeilenart.Taste => "enter",
        Zeilenart.Pause => "500",
        Zeilenart.Takt => "40",
        Zeilenart.Wiederholen => "2",
        Zeilenart.Stopp => "esc",
        _ => string.Empty,
    };

    /// <summary>
    /// Ein leerer Textschritt hinter <paramref name="nach"/>, ohne sie hinter der letzten sichtbaren Zeile. Der
    /// Cursor steht an seinem Ende.
    /// </summary>
    public static Editierpuffer Neu(Editierpuffer puffer, IReadOnlyList<Listenzeile> zeilen, Listenzeile? nach)
    {
        var hinter = nach ?? (zeilen.Count > 0 ? zeilen[^1] : null);
        var stelle = hinter?.Ende ?? puffer.Text.Length;
        var neu = puffer.Text.Length == 0 ? NeueZeile : "\n" + NeueZeile;
        return puffer.Ersetzt(stelle, stelle, neu, stelle + neu.Length, stelle + neu.Length);
    }

    /// <summary>Die Zeile samt ihrem Umbruch; der Cursor steht, wo sie begann.</summary>
    public static Editierpuffer Loesche(Editierpuffer puffer, Listenzeile zeile)
    {
        var (von, bis) = zeile.Ende < puffer.Text.Length
            ? (zeile.Anfang, zeile.Ende + 1)
            : (Math.Max(0, zeile.Anfang - 1), zeile.Ende);
        return puffer.Ersetzt(von, bis, string.Empty, von, von);
    }

    /// <summary>
    /// Tauscht den Inhalt zweier Zeilen; was zwischen ihnen steht, bleibt. Cursor und Markierung gehen mit
    /// <paramref name="zeile"/>.
    /// </summary>
    public static Editierpuffer Tausche(Editierpuffer puffer, Listenzeile zeile, Listenzeile nachbar)
    {
        var (oben, unten) = zeile.Anfang < nachbar.Anfang ? (zeile, nachbar) : (nachbar, zeile);
        var text = puffer.Text;
        var dazwischen = text[oben.Ende..unten.Anfang];
        var neu = text[unten.Anfang..unten.Ende] + dazwischen + text[oben.Anfang..oben.Ende];
        var ziel = zeile == oben ? oben.Anfang + (unten.Ende - unten.Anfang) + dazwischen.Length : oben.Anfang;
        int Mit(int stelle) => ziel + Math.Clamp(stelle - zeile.Anfang, 0, zeile.Ende - zeile.Anfang);
        return puffer.Ersetzt(oben.Anfang, unten.Ende, neu, Mit(puffer.Cursor), Mit(puffer.Anker));
    }

    /// <summary>
    /// Die nächste Art im Ring; „wiederhole“ und „stopp“ nur, wenn vor der Zeile kein Schritt steht und es sie sonst
    /// nirgends gibt.
    /// </summary>
    /// <param name="zeilen">Alle Zeilen.</param>
    /// <param name="zeile">Eine Anweisung, keine Notiz und nichts Gesperrtes.</param>
    /// <param name="richtung">1 vorwärts, -1 rückwärts.</param>
    public static Zeilenart Naechste(IReadOnlyList<Listenzeile> zeilen, Listenzeile zeile, int richtung)
    {
        var stelle = Array.IndexOf(Ring, zeile.Art);

        do
        {
            stelle = (stelle + richtung + Ring.Length) % Ring.Length;
        }
        while (!Erlaubt(zeilen, zeile, Ring[stelle]));

        return Ring[stelle];
    }

    /// <summary>
    /// Ob im Wert noch die Vorgabe steht, mit der die Zeile zu ihrer jetzigen Art kam: ein Artwechsel hat sie
    /// hineingeschrieben, und niemand hat sie geändert. Sie zählt nicht als Wert der Zeile.
    /// </summary>
    public static bool IstVorgabe(Artgedaechtnis? gemerkt, Listenzeile zeile, string text) =>
        gemerkt?.Zeile == zeile.Nummer && !gemerkt.Werte.ContainsKey(zeile.Art)
        && EigenerWert(zeile, text) == Vorgabe(zeile.Art);

    /// <summary>
    /// Nach dem Schreiben im Wert der Zeile: was dort steht, ist ihr eigener Wert, auch wenn es der Vorgabe gleicht.
    /// </summary>
    public static Artgedaechtnis? Geschrieben(Artgedaechtnis? gemerkt, Listenzeile zeile) =>
        // Dass die Art einen Eintrag hat, genügt: ihr Wert wird beim nächsten Wechsel gelesen und eingetragen.
        gemerkt?.Zeile == zeile.Nummer
            ? gemerkt with { Werte = gemerkt.Werte.SetItem(zeile.Art, string.Empty) }
            : gemerkt;

    /// <summary>
    /// Gibt der Zeile die nächste Art. Ihr bisheriger Wert wird gemerkt, und kehrt sie zu einer Art zurück, steht
    /// deren Wert wieder da. Einrückung, Zwischenraum und was hinter einem Text steht, bleiben.
    /// </summary>
    /// <returns>Der neue Text, der Cursor am Ende des Werts, und was nun gemerkt ist.</returns>
    public static (Editierpuffer Danach, Artgedaechtnis Gemerkt) WechsleArt(
        Editierpuffer puffer, IReadOnlyList<Listenzeile> zeilen, Listenzeile zeile, int richtung,
        Artgedaechtnis? gemerkt)
    {
        var text = puffer.Text;
        var werte = gemerkt?.Zeile == zeile.Nummer ? gemerkt.Werte : ImmutableDictionary<Zeilenart, string>.Empty;
        var bisher = EigenerWert(zeile, text);

        // Eine unberührte Vorgabe wird nicht gemerkt: sie käme beim Zurückwechseln als eigener Wert wieder.
        if (!IstVorgabe(gemerkt, zeile, text))
        {
            werte = werte.SetItem(zeile.Art, bisher);
        }

        var art = Naechste(zeilen, zeile, richtung);
        var wert = werte.GetValueOrDefault(art) ?? Vorgabe(art);

        // Vor dem Wert eines Texts steht noch sein Anführungszeichen.
        var rest = zeile.Art == Zeilenart.Text ? zeile.WertAnfang - 1 : zeile.WertAnfang;
        var zwischen = rest > zeile.WortEnde ? text[zeile.WortEnde..rest] : " ";
        var bis = zeile.Art == Zeilenart.Text ? zeile.WertEnde + 1 : zeile.WertAnfang + bisher.Length;
        var neu = Wort(art) + zwischen + (art == Zeilenart.Text ? $"\"{wert}\"" : wert);
        var cursor = zeile.WortAnfang + neu.Length - (art == Zeilenart.Text ? 1 : 0);
        return (puffer.Ersetzt(zeile.WortAnfang, bis, neu, cursor, cursor), new(zeile.Nummer, werte));
    }

    /// <summary>Ein Schritt im Wert der Zeile: Cursor und Änderung verlassen ihn nicht.</summary>
    public static Editierpuffer Schreibe(Editierpuffer puffer, Listenzeile zeile, Pufferschritt schritt)
    {
        if (zeile.BrauchtZwischenraum && schritt is { Befehl: Pufferbefehl.Einfuegen, Text.Length: > 0 })
        {
            schritt = schritt with { Text = " " + schritt.Text };
        }

        return puffer.Wende(schritt, zeile.WertAnfang, zeile.WertEnde);
    }

    /// <summary>Ersetzt die Markierung im Wert durch diesen Text, als eigenen Schritt.</summary>
    public static Editierpuffer FuegeEin(Editierpuffer puffer, Listenzeile zeile, string text)
    {
        var (von, bis) = puffer.Markierung;
        von = Math.Clamp(von, zeile.WertAnfang, zeile.WertEnde);
        bis = Math.Clamp(bis, zeile.WertAnfang, zeile.WertEnde);
        var neu = zeile.BrauchtZwischenraum ? " " + text : text;
        return puffer.Ersetzt(von, bis, neu, von + neu.Length, von + neu.Length);
    }

    /// <summary>Ob sich so etwas in einen Wert schreiben lässt: nichts, was die Zeile unlesbar machte.</summary>
    public static bool Schreibbar(string text) => !text.Any(Ablaufleser.Verboten);

    // Leerraum am Ende gehört zur Zeile, nicht zum Wert: er bleibt unter jeder Art stehen.
    private static string EigenerWert(Listenzeile zeile, string text) =>
        zeile.Art == Zeilenart.Text ? zeile.Wert(text) : zeile.Wert(text).TrimEnd(' ', '\t');

    private static bool Erlaubt(IReadOnlyList<Listenzeile> zeilen, Listenzeile zeile, Zeilenart art) =>
        art is not (Zeilenart.Wiederholen or Zeilenart.Stopp)
        || zeilen.All(z => z.Nummer == zeile.Nummer || (z.Art != art && (z.Nummer > zeile.Nummer || !z.IstSchritt)));

    private static string Wort(Zeilenart art) => art switch
    {
        Zeilenart.Text => "text",
        Zeilenart.Taste => "taste",
        Zeilenart.Pause => "pause",
        Zeilenart.Takt => "takt",
        Zeilenart.Wiederholen => "wiederhole",
        _ => "stopp",
    };
}
