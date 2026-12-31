using System.ComponentModel;
using System.Net.Sockets;
using EmojiFeld.Wayland;

namespace EmojiFeld.Tests;

/// <summary>
/// Ein Programm, dem im Test-Desktop die Zwischenablage gehört: es bietet je Art feste Bytes an, auf Wunsch erst
/// nach einer Weile oder nie. Nur im Test-Desktop verwenden.
/// </summary>
internal sealed class Ablagequelle : IDisposable
{
    private readonly Verbindung _verbindung;
    private readonly Thread _faden;
    private readonly List<IDisposable> _offen = [];

    /// <param name="verbindung">Zum Compositor des Test-Desktops; geht in den Besitz der Quelle über.</param>
    /// <param name="arten">Je Art der Inhalt; nichts: diese Art wird nie geliefert.</param>
    /// <param name="verzoegerung">So lange nach der Bitte um den Inhalt kommt er.</param>
    public Ablagequelle(
        Verbindung verbindung, IReadOnlyDictionary<string, byte[]?> arten, TimeSpan verzoegerung = default)
    {
        _verbindung = verbindung;
        var verwaltung = verbindung.Binde("ext_data_control_manager_v1");
        var sitz = verbindung.Binde("wl_seat");
        var quelle = verbindung.Neu((opcode, leser) =>
        {
            if (opcode == 0)
            {
                Liefere(arten.GetValueOrDefault(leser.S()), verzoegerung);
            }
        });
        verbindung.Sende(verwaltung, 0, new Schreiber().U(quelle)); // create_data_source

        foreach (var art in arten.Keys)
        {
            verbindung.Sende(quelle, 0, new Schreiber().S(art)); // offer
        }

        var geraet = verbindung.Neu((opcode, leser) =>
        {
            if (opcode == 0)
            {
                verbindung.Lausche(leser.U(), (_, _) => { });
            }
        });
        verbindung.Sende(verwaltung, 1, new Schreiber().U(geraet).U(sitz)); // get_data_device
        verbindung.Sende(geraet, 0, new Schreiber().U(quelle)); // set_selection
        verbindung.Rundreise();
        _faden = new Thread(Bediene) { IsBackground = true };
        _faden.Start();
    }

    public void Dispose()
    {
        _verbindung.Socket.Shutdown(SocketShutdown.Both);
        _faden.Join(TimeSpan.FromSeconds(5));

        lock (_offen)
        {
            _offen.ForEach(o => o.Dispose());
        }

        _verbindung.Dispose();
    }

    private void Bediene()
    {
        try
        {
            while (true)
            {
                _verbindung.Lies();
            }
        }
        catch (Exception e) when (e is WaylandFehler or SocketException or Win32Exception or ObjectDisposedException)
        {
            // Die Quelle wird abgebaut oder der Desktop ist weg.
        }
    }

    private void Liefere(byte[]? inhalt, TimeSpan verzoegerung)
    {
        var ziel = _verbindung.NimmDeskriptor()!;

        if (inhalt is null)
        {
            lock (_offen)
            {
                _offen.Add(ziel); // offen lassen: der Leser sieht kein Ende
            }

            return;
        }

        _ = Task.Run(async () =>
        {
            await Task.Delay(verzoegerung);

            try
            {
                using var strom = new FileStream(ziel, FileAccess.Write);
                strom.Write(inhalt);
            }
            catch (IOException)
            {
                // Der Leser hat vorher zugemacht.
            }
        });
    }
}
