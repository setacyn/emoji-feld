namespace EmojiFeld.Kern.Bausteine;

/// <summary>Was der Editor sagt, wenn eben nichts geschah, und wie das heißen kann, wo wenig Platz ist.</summary>
public static class Editorhinweise
{
    public const string Gesperrt = "Diese Zeile geht nur als Text (Strg+L)";
    public const string ErstOeffnen = "Enter: Wert ändern";
    public const string ErstAnlegen = "Enter legt einen Schritt an";
    public const string ErstInDenWert = "Erst in den Wert (Enter), dann einfügen";
    public const string RueckLoescht = "Entf löscht die Zeile";
    public const string Geloescht = "Strg+Z holt sie zurück";
    public const string MehrAlsEineZeile = "Mehr als eine Zeile: nicht eingefügt";
    public const string MitTabulator = "Mit Tabulator: nicht eingefügt";
    public const string Unlesbar = "Mit Zeichen, die ein Ablauf nicht kennt: nicht eingefügt";
    public const string ZuLang = "Länger als 64 KiB geht ein Text nicht.";

    /// <summary>
    /// Wie ein Hinweis heißen kann, das Längste zuerst; die kurzen Fassungen behalten die Taste, die weiterführt.
    /// Ein Hinweis, der hier nicht steht, heißt nur, wie er heißt.
    /// </summary>
    public static string[] Fassungen(string hinweis) => hinweis switch
    {
        Gesperrt => [hinweis, "Nur als Text: Strg+L", "Strg+L: Text"],
        ErstOeffnen => [hinweis, "Enter: ändern"],
        ErstAnlegen => [hinweis, "Enter: neu"],
        ErstInDenWert => [hinweis, "Erst Enter"],
        RueckLoescht => [hinweis, "Entf: löschen"],
        Geloescht => [hinweis, "Strg+Z: zurück"],
        MehrAlsEineZeile => [hinweis, "Nur eine Zeile"],
        MitTabulator => [hinweis, "Kein Tabulator"],
        Unlesbar => [hinweis, "Fremdes Zeichen"],
        ZuLang => [hinweis, "Höchstens 64 KiB"],
        _ => [hinweis],
    };
}
