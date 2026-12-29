using System.ComponentModel;
using System.Diagnostics;
using EmojiFeld.Anwendung;

namespace EmojiFeld.Daten;

/// <summary>Startet die bisherige Auswahl als eigenes Programm, ohne auf sie zu warten.</summary>
public sealed class Ersatzbefehl(IReadOnlyList<string> befehl, Action<string> warne) : IErsatzauswahl
{
    public bool Oeffne()
    {
        if (befehl.Count == 0)
        {
            return false;
        }

        var start = new ProcessStartInfo(befehl[0]) { UseShellExecute = false };

        foreach (var argument in befehl.Skip(1))
        {
            start.ArgumentList.Add(argument);
        }

        // Die vererbte Compositor-Verbindung gehört allein dem Dienst.
        start.Environment.Remove("WAYLAND_SOCKET");

        try
        {
            using var prozess = Process.Start(start);
            return prozess is not null;
        }
        catch (Exception e) when (e is Win32Exception or InvalidOperationException)
        {
            warne($"Ersatz-Auswahl startet nicht: {e.Message}");
            return false;
        }
    }
}
