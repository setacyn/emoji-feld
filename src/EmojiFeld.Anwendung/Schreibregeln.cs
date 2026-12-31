using EmojiFeld.Kern;

namespace EmojiFeld.Anwendung;

/// <summary>Was für Titelblatt und Editor gemeinsam gilt.</summary>
internal static class Schreibregeln
{
    public const string ZwischenablageHinweis = "Kopieren geht im Editor noch nicht";

    public const string TitelLaenger = "Länger als 255 Zeichen geht ein Titel nicht";

    public const string LeererName = "Der Name darf nicht leer sein.";

    // Länger wird ein Titel durch Tippen nicht; so lang darf ein Dateiname sein.
    private const int LaengsterTitel = 255;

    /// <summary>Ein längerer vorhandener Name lässt sich kürzen, aber nicht verlängern.</summary>
    public static bool TitelZuLang(Editierpuffer bisher, Editierpuffer neu) =>
        neu.Text.Length > Math.Max(LaengsterTitel, bisher.Text.Length);

    /// <summary>Ein Titel ist eine Zeile: Umbruch, Tabulator und andere Steuerzeichen nimmt er nicht an.</summary>
    public static bool NimmtDerTitel(Pufferschritt schritt) => schritt.Text is not { } text || !text.Any(char.IsControl);

    /// <summary>Ein Text als Titel: Umbrüche und Tabulatoren werden Leerzeichen, die Ränder fallen weg.</summary>
    public static string Einzeilig(string text) =>
        text.ReplaceLineEndings(" ").Replace('\t', ' ').Trim();
}
