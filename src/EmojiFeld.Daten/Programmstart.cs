using System.ComponentModel;
using System.Diagnostics;

namespace EmojiFeld.Daten;

/// <summary>Startet ein fremdes Programm, ohne auf es zu warten.</summary>
internal static class Programmstart
{
    /// <returns>Ob es gestartet werden konnte.</returns>
    public static bool Starte(IReadOnlyList<string> befehl, string? argument, Action<string> warne, string wozu)
    {
        if (befehl.Count == 0)
        {
            return false;
        }

        var start = new ProcessStartInfo(befehl[0]) { UseShellExecute = false };

        foreach (var teil in befehl.Skip(1))
        {
            start.ArgumentList.Add(teil);
        }

        if (argument is not null)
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
            warne($"{wozu} startet nicht: {e.Message}");
            return false;
        }
    }
}
