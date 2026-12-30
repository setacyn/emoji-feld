using EmojiFeld.Kern;

namespace EmojiFeld.Wayland;

/// <summary>
/// Wie groß die Ausgaben in logischen Punkten sind. Auch bei 125 % nennt das nur xdg-output; ohne das
/// Protokoll bleibt die Größe unbekannt.
/// </summary>
internal sealed class Bildschirmmasse(Verbindung verbindung, uint verwalter)
{
    private readonly Dictionary<uint, Abmessung> _masse = [];
    private readonly Dictionary<uint, uint> _beobachter = []; // Ausgabe → zxdg_output_v1

    public void Beobachte(uint ausgabe)
    {
        if (verwalter == 0)
        {
            return;
        }

        var masse = verbindung.Neu((opcode, leser) =>
        {
            if (opcode == 1) // logical_size
            {
                _masse[ausgabe] = new Abmessung(leser.I(), leser.I());
            }
        });
        verbindung.Sende(verwalter, 1, new Schreiber().U(masse).U(ausgabe));
        _beobachter[ausgabe] = masse;
    }

    /// <summary>Die Ausgabe ist fort: ihr Maß zählt nicht mehr.</summary>
    public void Vergiss(uint ausgabe)
    {
        _masse.Remove(ausgabe);

        if (_beobachter.Remove(ausgabe, out var masse))
        {
            verbindung.Sende(masse, 0); // destroy
            verbindung.Vergiss(masse);
        }
    }

    /// <summary>Die genannte Ausgabe; ist sie unbekannt, das kleinste Maß über alle.</summary>
    public Abmessung? Von(uint ausgabe) =>
        _masse.TryGetValue(ausgabe, out var eigene) ? eigene
        : _masse.Count == 0 ? null
        : new Abmessung(_masse.Values.Min(b => b.Breite), _masse.Values.Min(b => b.Hoehe));
}
