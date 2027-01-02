using System.Text.Json;

namespace EmojiFeld.Tests;

/// <summary>Pfade, wie das System sie schreibt, und wie sie in einer JSON-Datei stehen.</summary>
internal static class Testpfad
{
    /// <summary>Der Pfad unter dem Ordner, mit den Trennzeichen des Systems.</summary>
    public static string In(string ordner, string relativ) =>
        Path.Combine(ordner, relativ.Replace('/', Path.DirectorySeparatorChar));

    /// <summary>Als JSON-Zeichenkette samt Anführungszeichen: unter Windows trennt „\“, das dort maskiert sein muss.</summary>
    public static string AlsJson(string pfad) => $"\"{JsonEncodedText.Encode(pfad)}\"";
}
