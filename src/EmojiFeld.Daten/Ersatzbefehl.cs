using EmojiFeld.Anwendung;

namespace EmojiFeld.Daten;

/// <summary>Startet die bisherige Auswahl als eigenes Programm, ohne auf sie zu warten.</summary>
public sealed class Ersatzbefehl(IReadOnlyList<string> befehl, Action<string> warne) : IErsatzauswahl
{
    public bool Oeffne() => Programmstart.Starte(befehl, null, warne, "Ersatz-Auswahl");
}
