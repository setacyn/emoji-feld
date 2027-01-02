using EmojiFeld.Dienst;

namespace EmojiFeld.Tests;

/// <summary>
/// Vorgaben wie im Programm, für alle Zeichentests. Wo Schrift und Liste nicht an ihrem Linux-Ort liegen
/// (Messlauf unter Windows), nennen EMOJI_FELD_SCHRIFT und EMOJI_FELD_LISTE andere Dateien.
/// </summary>
internal static class Zeichenvorgaben
{
    public static Optionen Neu()
    {
        var optionen = new Optionen();
        optionen.EmojiSchriftPfad = Umgebung("EMOJI_FELD_SCHRIFT") ?? optionen.EmojiSchriftPfad;
        optionen.EmojiTestPfad = Umgebung("EMOJI_FELD_LISTE") ?? optionen.EmojiTestPfad;
        return optionen;
    }

    /// <summary>Der Wert der Variablen; leer zählt wie nicht gesetzt.</summary>
    public static string? Umgebung(string name) =>
        Environment.GetEnvironmentVariable(name) is { Length: > 0 } wert ? wert : null;
}
