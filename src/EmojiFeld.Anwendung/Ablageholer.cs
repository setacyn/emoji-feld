using EmojiFeld.Kern;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Anwendung;

/// <summary>
/// Holt für Titelblatt und Editor den Text der Zwischenablage. Er kommt nur dort an, wo er verlangt wurde: ist das
/// Blatt inzwischen zu oder ein anderes, steht eine Rückfrage oder wird im anderen Feld geschrieben, verfällt er.
/// </summary>
internal sealed class Ablageholer(Feldsitzung sitzung, IZwischenablage ablage)
{
    private const string Kennwort = "Kennwort: liegt im Klartext auf Platte";

    private (int Folge, bool ImTitel, (int Nummer, int Zeilenfolge)? Listenzeile)? _erwartet;

    /// <summary>Läuft für dieselbe Stelle schon ein Lesen, bleibt es beim ersten.</summary>
    /// <param name="fuege">Bekommt das Ergebnis, solange die Stelle noch besteht.</param>
    public void Hole(Action<Blatt, Ablagelesung> fuege)
    {
        var stelle = Stelle();

        if (stelle is null || stelle == _erwartet)
        {
            return;
        }

        _erwartet = stelle;
        ablage.Lies(lesung =>
        {
            _erwartet = null;

            if (sitzung.Offen && Stelle() == stelle)
            {
                fuege(sitzung.Blatt!, lesung);
            }
        });
    }

    /// <summary>Der geprüfte Text, oder warum es keinen gibt.</summary>
    public static Ergebnis<string> Text(Ablagelesung lesung) => lesung switch
    {
        Ablagelesung.Gelesen gelesen => Textpruefung.AusZwischenablage(gelesen.Bytes),
        Ablagelesung.Gescheitert gescheitert => Ergebnis<string>.Schlecht(Grund(gescheitert.Fehler)),
        _ => Ergebnis<string>.Schlecht(Grund(Ablagefehler.Gescheitert)),
    };

    /// <summary>Was nach dem Einfügen dasteht: nichts oder die Warnung vor einem Kennwort.</summary>
    public static string? Warnung(Ablagelesung lesung) =>
        lesung is Ablagelesung.Gelesen { Kennwort: true } ? Kennwort : null;

    private static string Grund(Ablagefehler fehler) => fehler switch
    {
        Ablagefehler.KeinZugang => "Einfügen geht hier nicht",
        Ablagefehler.Leer => "Die Zwischenablage ist leer",
        Ablagefehler.KeinText => "Kein Text in der Zwischenablage",
        Ablagefehler.ZuGross => "Mehr als 64 KiB: nicht eingefügt",
        Ablagefehler.Zeitgrenze => "Die Zwischenablage antwortet nicht",
        _ => "Einfügen ging nicht",
    };

    // Wo gerade geschrieben wird; nichts, wenn nirgends. Der Titel ist in beiden Ansichten dasselbe Feld. Der Text
    // und der Wert einer Zeile der Liste sind es nicht: dort wäre mehrzeilig, was hier nur eine Zeile sein darf.
    // Dieselbe Zeile ist es nur, solange keine verrückt ist: ihre Nummer allein sagt das nicht.
    private (int, bool, (int, int)?)? Stelle() => sitzung.Blatt switch
    {
        Editorblatt { Frage: Editorfrage.Keine, Entwurf: { AlsListe: true, ImTitel: false } } editor =>
            editor.Entwurf.Liste() is { ImWert: true, Zeile: { } zeile }
                ? (sitzung.Schreibfolge, false, (zeile.Nummer, sitzung.Zeilenfolge))
                : null,
        Editorblatt { Frage: Editorfrage.Keine } editor => (sitzung.Schreibfolge, editor.Entwurf.ImTitel, null),
        Titelblatt => (sitzung.Schreibfolge, true, null),
        _ => null,
    };
}
