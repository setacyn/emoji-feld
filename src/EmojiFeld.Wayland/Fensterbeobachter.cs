using EmojiFeld.Anwendung;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Wayland;

/// <summary>Welche Anwendungen als Terminal gelten.</summary>
/// <param name="Ganz">Terminalprogramme.</param>
/// <param name="ImFenster">
/// Programme mit eingebettetem Terminal: dort gilt ein <see cref="Eingabemethode.SchlichtesFeld"/> als Terminal.
/// </param>
public sealed record Terminalliste(IReadOnlyList<string> Ganz, IReadOnlyList<string> ImFenster);

/// <summary>
/// Kennt die Anwendungskennung des aktiven Fensters (org_kde_plasma_window_management), um ein Terminal zu
/// erkennen. Die Fensterliste liefert auch Titel; sie werden weder gelesen noch gemerkt.
/// </summary>
public sealed class Fensterbeobachter(Verbindung verbindung, Terminalliste terminals, Func<bool> schlichtesFeld)
    : IZielerkennung
{
    private const string Schnittstelle = "org_kde_plasma_window_management";
    private const uint Mindestfassung = 17; // das Protokoll verlangt sie
    private const uint Aktiv = 1;

    // Anfragen, in der Reihenfolge des Protokolls.
    private const ushort HoleFensterNachUuid = 2;
    private const ushort GibFensterFrei = 7; // destroy

    private readonly HashSet<string> _terminals = new(terminals.Ganz, StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _imFenster = new(terminals.ImFenster, StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<uint, Fenster> _fenster = [];
    private uint _verwaltung;

    public Ziel Aktuell
    {
        get
        {
            var aktiv = _fenster.Values.FirstOrDefault(f => f.Aktiv);

            if (aktiv?.Kennung is not { Length: > 0 } kennung)
            {
                return Ziel.Unbekannt;
            }

            var terminal = _terminals.Contains(kennung) || (_imFenster.Contains(kennung) && schlichtesFeld());
            return new Ziel(terminal ? Zieltyp.Terminal : Zieltyp.Anderes, kennung) { Fenster = aktiv.Uuid };
        }
    }

    /// <returns>Ob der Compositor die Fensterliste anbietet.</returns>
    public bool Binde()
    {
        var angebot = verbindung.Angebote.FirstOrDefault(a => a.Schnittstelle == Schnittstelle);

        if (angebot is null || angebot.Fassung < Mindestfassung)
        {
            return false;
        }

        _verwaltung = verbindung.Binde(angebot, Mindestfassung, AufVerwaltung);
        return true;
    }

    // window_with_uuid(4): ein neues Fenster.
    private void AufVerwaltung(ushort opcode, Leser leser)
    {
        if (opcode != 4)
        {
            return;
        }

        leser.U();
        var uuid = leser.S();
        uint nummer = 0;
        nummer = verbindung.Neu((ereignis, inhalt) => AufFenster(nummer, ereignis, inhalt));
        _fenster[nummer] = new Fenster { Uuid = uuid };
        verbindung.Sende(_verwaltung, HoleFensterNachUuid, new Schreiber().U(nummer).S(uuid));
    }

    // title_changed(0) wird absichtlich nicht gelesen.
    private void AufFenster(uint nummer, ushort opcode, Leser leser)
    {
        if (!_fenster.TryGetValue(nummer, out var fenster))
        {
            return;
        }

        switch (opcode)
        {
            case 1:
                fenster.Kennung = leser.S();
                break;
            case 2:
                fenster.Aktiv = (leser.U() & Aktiv) != 0;
                break;
            case 5:
                _fenster.Remove(nummer);
                verbindung.Sende(nummer, GibFensterFrei);
                break;
        }
    }

    private sealed class Fenster
    {
        public required string Uuid { get; init; }

        public string? Kennung { get; set; }

        public bool Aktiv { get; set; }
    }
}
