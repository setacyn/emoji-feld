using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Anwendung;

/// <summary>
/// Hält den geänderten Entwurf auf der Platte: spätestens eine halbe Sekunde nach einer Änderung, sofort beim
/// Schließen des Felds und beim Ende des Dienstes; nach Speichern und Verwerfen ist er dort weg. Die Wahrheit bleibt
/// der Entwurf der Sitzung; nach jedem Ereignis wird verglichen, was davon schon geschrieben ist.
/// </summary>
internal sealed class Entwurfshalter(
    Feldsitzung sitzung, Feldbuehne buehne, IEntwurfsspeicher speicher, TimeProvider uhr)
{
    private const string Ungesichert = "Der Entwurf lässt sich nicht sichern.";

    // So viel darf höchstens verloren gehen, wenn der Dienst abgeschossen wird.
    private static readonly TimeSpan Frist = TimeSpan.FromMilliseconds(500);

    private Entwurf? _geschrieben; // so steht er auf der Platte bzw. so wurde es versucht
    private long? _seit; // die älteste noch nicht geschriebene Änderung
    private bool _gescheitert;

    // Nur ein geänderter Entwurf wird gehalten.
    private Entwurf? Soll => sitzung.Entwurf is { Geaendert: true } entwurf ? entwurf : null;

    public TimeSpan? Wartezeit
    {
        get
        {
            if (_seit is not { } seit)
            {
                return null;
            }

            var rest = Frist - uhr.GetElapsedTime(seit);
            return rest > TimeSpan.Zero ? rest : TimeSpan.Zero;
        }
    }

    /// <summary>Beim Start: der gemerkte Entwurf ist wieder der der Sitzung.</summary>
    public void Lade()
    {
        var geladen = speicher.Lade();
        sitzung.Entwurf = _geschrieben = geladen.Entwurf;
        sitzung.Nachricht = geladen.Hinweis ?? sitzung.Nachricht;
    }

    /// <summary>Nach jedem Ereignis: merken, dass etwas zu schreiben ist, und es schreiben, wenn es fällig ist.</summary>
    public void Takt()
    {
        if (ReferenceEquals(Soll, _geschrieben))
        {
            _seit = null;
            return;
        }

        _seit ??= uhr.GetTimestamp();

        // Ist das Feld zu, ändert sich nichts mehr: sofort.
        if (!sitzung.Offen || Wartezeit == TimeSpan.Zero)
        {
            Schreibe();
        }
    }

    /// <summary>Vor dem Ende des Dienstes: was noch aussteht oder gescheitert ist, sofort.</summary>
    public void Sichere()
    {
        if (_gescheitert || !ReferenceEquals(Soll, _geschrieben))
        {
            Schreibe();
        }
    }

    // Auch ein gescheiterter Versuch gilt als gemacht: erst die nächste Änderung versucht es wieder. Vermerkt wird
    // er vor dem Schreiben, damit auch ein unerwarteter Fehler nicht bei jedem Takt wiederkommt.
    private void Schreibe()
    {
        var soll = Soll;
        _geschrieben = soll;
        _seit = null;
        _gescheitert = !speicher.Speichere(soll);

        if (_gescheitert && sitzung.Offen && sitzung.Blatt is Editorblatt editor)
        {
            buehne.Zeige(editor with { Hinweis = Ungesichert });
        }
    }
}
