using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Daten;

/// <summary>
/// Ersetzt in „bausteine.json“ den Text einer Taste, ohne die Datei neu zu schreiben: nur die Zeichenkette wird
/// eine andere, Kommentare, Einrückung und alles Übrige bleiben Byte für Byte.
/// </summary>
internal static class Tastentext
{
    private static readonly JsonReaderOptions Lesen = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    /// <returns>Der neue Inhalt; nichts, wenn es dort diese Texttaste nicht gibt.</returns>
    public static byte[]? Ersetze(byte[] inhalt, Kuerzel kuerzel, string text)
    {
        var ab = inhalt.Length - BausteinDatei.OhneKennung(inhalt).Length;
        var json = inhalt.AsSpan(ab);

        if (Stelle(json, IstTasten, n => Kuerzel.Aus(n) == kuerzel, n => Gleich(n, "text")) is { Art: JsonTokenType.String } alt)
        {
            return Zusammen(inhalt, ab + alt.Von, ab + alt.Bis, Zeichenkette(json[alt.Von..alt.Bis], text));
        }

        // Ohne eigene „tasten“ gelten die ab Werk: sie werden samt dem neuen Text eingetragen.
        var tasten = Stelle(json, IstTasten);
        return tasten is null or { Art: JsonTokenType.Null } && AbWerk(kuerzel, text) is { } neu
            ? Trage(inhalt, ab, tasten is { } leer ? (leer.Von, leer.Bis) : null, neu)
            : null;
    }

    private static bool IstTasten(string name) => Gleich(name, "tasten");

    private static bool Gleich(string name, string gesucht) => name.Equals(gesucht, StringComparison.OrdinalIgnoreCase);

    // Wo der Wert unter diesem Weg von Namen steht: Anfang und Ende in Bytes. Der erste passende Name gilt.
    private static (int Von, int Bis, JsonTokenType Art)? Stelle(ReadOnlySpan<byte> json, params Predicate<string>[] weg)
    {
        var leser = new Utf8JsonReader(json, Lesen);
        leser.Read();

        foreach (var passt in weg)
        {
            if (!ZumWert(ref leser, passt))
            {
                return null;
            }
        }

        var von = (int)leser.TokenStartIndex;
        var art = leser.TokenType;
        leser.Skip();
        return (von, (int)leser.BytesConsumed, art);
    }

    // Vom Anfang eines Objekts zum Wert des ersten passenden Namens darin.
    private static bool ZumWert(ref Utf8JsonReader leser, Predicate<string> passt)
    {
        if (leser.TokenType != JsonTokenType.StartObject)
        {
            return false;
        }

        while (leser.Read() && leser.TokenType == JsonTokenType.PropertyName)
        {
            var gefunden = passt(leser.GetString()!);
            leser.Read();

            if (gefunden)
            {
                return true;
            }

            leser.Skip();
        }

        return false;
    }

    // Die neue Zeichenkette; standen in der alten „\r\n“, bleiben es solche.
    private static byte[] Zeichenkette(ReadOnlySpan<byte> alt, string text)
    {
        var leser = new Utf8JsonReader(alt);
        leser.Read();
        var neu = leser.GetString()!.Contains("\r\n", StringComparison.Ordinal)
            ? text.Replace("\n", "\r\n", StringComparison.Ordinal)
            : text;
        var innen = JsonEncodedText.Encode(neu, JavaScriptEncoder.UnsafeRelaxedJsonEscaping);
        return [(byte)'"', .. innen.EncodedUtf8Bytes, (byte)'"'];
    }

    // Der Abschnitt „tasten“ ab Werk mit dem neuen Text.
    private static byte[]? AbWerk(Kuerzel kuerzel, string text)
    {
        var anfang = Encoding.UTF8.GetBytes(BausteinDatei.Anfang);
        var geaendert = Ersetze(anfang, kuerzel, text);

        if (geaendert is null || Stelle(geaendert, IstTasten) is not { } stelle)
        {
            return null;
        }

        return geaendert[stelle.Von..stelle.Bis];
    }

    // Statt eines „null“, sonst gleich hinter der öffnenden Klammer.
    private static byte[] Trage(byte[] inhalt, int ab, (int Von, int Bis)? leer, byte[] tasten)
    {
        if (leer is { } stelle)
        {
            return Zusammen(inhalt, ab + stelle.Von, ab + stelle.Bis, tasten);
        }

        var leser = new Utf8JsonReader(inhalt.AsSpan(ab), Lesen);
        leser.Read();
        var hinter = ab + (int)leser.BytesConsumed;
        leser.Read();
        var komma = leser.TokenType == JsonTokenType.EndObject ? "" : ",";
        byte[] neu = [.. "\n  \"tasten\": "u8, .. tasten, .. Encoding.UTF8.GetBytes(komma)];
        return Zusammen(inhalt, hinter, hinter, neu);
    }

    private static byte[] Zusammen(byte[] inhalt, int von, int bis, byte[] neu) =>
        [.. inhalt.AsSpan(0, von), .. neu, .. inhalt.AsSpan(bis)];
}
