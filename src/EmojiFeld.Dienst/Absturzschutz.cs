using System.ComponentModel;
using System.Net.Sockets;
using EmojiFeld.Wayland;

namespace EmojiFeld.Dienst;

/// <summary>
/// Sicherheitsnetz der Ereignisschleife: ein unerwarteter Fehler schließt das Feld, der Dienst läuft weiter.
/// Ist die Verbindung verloren, muss der Prozess per Signal enden: nach einem gewöhnlichen Ende startet KWin
/// die Eingabemethode nicht neu. Gemeldet wird nur die Art des Fehlers, nie sein Text.
/// </summary>
internal sealed class Absturzschutz(Action<string> melde, Action abbrechen, Action beendeHart)
{
    /// <summary>Antwort an die Befehlszeile, wenn ein Befehl gescheitert ist.</summary>
    public const string Fehlerantwort = "fehler";

    public void Schuetze(Action schritt)
    {
        try
        {
            schritt();
        }
        catch (Exception e) when (e is WaylandFehler or SocketException or Win32Exception)
        {
            // Die Meldung eines Protokollfehlers nennt Objekt und Grund, nie Eingaben.
            var grund = e is WaylandFehler ? e.Message : e.GetType().Name;
            melde($"Verbindung zum Compositor verloren ({grund}): Ende, damit er neu startet.");
            beendeHart();
        }
        catch (Exception e)
        {
            Fange(e);
        }
    }

    /// <summary>
    /// Ein Befehl der Befehlszeile: auch bei einem Fehler kommt eine Antwort, sonst ginge Win+. ins Leere.
    /// </summary>
    public string Beantworte(Func<string> befehl)
    {
        try
        {
            return befehl();
        }
        catch (Exception e) when (e is not (WaylandFehler or SocketException or Win32Exception))
        {
            Fange(e);
            return Fehlerantwort;
        }
    }

    public void Fange(Exception fehler)
    {
        melde($"Unerwarteter Fehler ({fehler.GetType().Name}): das Feld wird geschlossen.");

        try
        {
            abbrechen();
        }
        catch (Exception e)
        {
            melde($"Auch das Schließen scheitert ({e.GetType().Name}): Neustart.");
            beendeHart();
        }
    }
}
