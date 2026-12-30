using System.Text;
using EmojiFeld.Kern;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Daten;

/// <summary>Liest eine Textdatei für Bausteine: streng UTF-8, mit Grenze für die Größe.</summary>
internal static class Textdatei
{
    private const long HoechstensByte = 4 * 1024 * 1024;
    private static readonly UTF8Encoding Streng = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <returns>Der Inhalt, Umbrüche als „\n“.</returns>
    public static Ergebnis<string> Lies(string pfad)
    {
        try
        {
            var datei = new FileInfo(pfad);

            if (datei.LinkTarget is not null)
            {
                datei = datei.ResolveLinkTarget(returnFinalTarget: true) as FileInfo ?? datei;
            }

            if (!datei.Exists)
            {
                return Ergebnis<string>.Schlecht($"Datei fehlt: {pfad}");
            }

            // Länge 0 ist leer, oder ein Gerät bzw. eine Pipe: dort bliebe das Lesen hängen.
            if (datei.Length == 0)
            {
                return Ergebnis<string>.Gut(string.Empty);
            }

            if (datei.Length > HoechstensByte)
            {
                return Ergebnis<string>.Schlecht("Die Datei ist zu groß.");
            }

            return Ergebnis<string>.Gut(Textpruefung.Normalisiert(Streng.GetString(File.ReadAllBytes(datei.FullName))));
        }
        catch (DecoderFallbackException)
        {
            return Ergebnis<string>.Schlecht("Die Datei ist kein UTF-8-Text.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return Ergebnis<string>.Schlecht($"Datei nicht lesbar: {pfad}");
        }
    }

    /// <summary>Den Umbruch, den Editoren ans Dateiende hängen, nicht einsetzen.</summary>
    public static string OhneEndumbruch(string text) => text.EndsWith('\n') ? text[..^1] : text;
}
