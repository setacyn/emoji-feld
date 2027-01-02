using System.Diagnostics;
using System.Net.Sockets;
using System.Text;
using EmojiFeld.Daten;
using EmojiFeld.Kern;

namespace EmojiFeld.Dienst;

/// <summary>Unix-Socket für die Befehlszeile: eine Befehlszeile hin, eine Antwortzeile zurück.</summary>
internal sealed class Steuersocket : IDisposable
{
    private const int Frist = 200;
    private const int Befehlsfrist = 3000;
    private const int Wiederholpause = 20;
    private readonly string _pfad;

    private Steuersocket(Socket lauscher, string pfad)
    {
        Lauscher = lauscher;
        _pfad = pfad;
    }

    public Socket Lauscher { get; }

    public static Ergebnis<Steuersocket> Oeffne(string pfad)
    {
        if (Sende(pfad, "stand").Ok)
        {
            return Ergebnis<Steuersocket>.Schlecht($"An {pfad} antwortet schon ein Dienst.");
        }

        // Rest eines abgebrochenen Laufs: niemand hört mehr darauf. Auch ein Dienst, der in der Frist nicht antwortet,
        // wird so abgelöst.
        File.Delete(pfad);
        var lauscher = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        lauscher.Bind(new UnixDomainSocketEndPoint(pfad));
        Dateirechte.Hier.SchuetzeSocket(pfad);
        lauscher.Listen(8);
        return Ergebnis<Steuersocket>.Gut(new Steuersocket(lauscher, pfad));
    }

    /// <summary>Befehlszeilenseite.</summary>
    /// <param name="pfad">Der Socket.</param>
    /// <param name="befehl">Die Befehlszeile.</param>
    /// <param name="wiederholenBei">Bei diesem Fehler wird der Verbindungsversuch bis zur Frist wiederholt; ohne Angabe
    /// unter Windows bei <see cref="SocketError.NoBufferSpaceAvailable"/>, sonst nie.</param>
    public static Ergebnis<string> Sende(string pfad, string befehl, SocketError? wiederholenBei = null)
    {
        try
        {
            using var socket = Verbinde(pfad, wiederholenBei
                ?? (OperatingSystem.IsWindows() ? SocketError.NoBufferSpaceAvailable : null));
            socket.Send(Encoding.UTF8.GetBytes(befehl + "\n"));
            return Ergebnis<string>.Gut(LiesZeile(socket));
        }
        catch (SocketException e)
        {
            return Ergebnis<string>.Schlecht(e.Message);
        }
    }

    /// <summary>Nimmt eine Anfrage an und beantwortet sie; ein säumiger Anrufer hält nicht auf.</summary>
    public void Bediene(Func<string, string> antworte)
    {
        try
        {
            using var kunde = Lauscher.Accept();
            kunde.ReceiveTimeout = Frist;
            kunde.SendTimeout = Frist;
            var antwort = antworte(LiesZeile(kunde));
            kunde.Send(Encoding.UTF8.GetBytes(antwort + "\n"));
        }
        catch (SocketException)
        {
            // Der Anrufer ist weg oder schweigt: nichts zu tun.
        }
    }

    public void Dispose()
    {
        Lauscher.Dispose();
        File.Delete(_pfad);
    }

    // Unter Linux wartet „Connect“ bei voller Warteschlange selbst, begrenzt von der Sendefrist (sonst ohne Ende).
    // Unter Windows weist es dann sofort mit „NoBufferSpaceAvailable“ ab (gemessen): das wird bis zur selben Frist
    // wiederholt, solange die Datei da ist.
    private static Socket Verbinde(string pfad, SocketError? wiederholenBei)
    {
        var uhr = Stopwatch.StartNew();

        while (true)
        {
            var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);

            try
            {
                socket.SendTimeout = Befehlsfrist;
                socket.ReceiveTimeout = Befehlsfrist;
                socket.Connect(new UnixDomainSocketEndPoint(pfad));
                return socket;
            }
            catch (SocketException e) when (e.SocketErrorCode == wiederholenBei
                && uhr.ElapsedMilliseconds < Befehlsfrist && File.Exists(pfad))
            {
                socket.Dispose();
                Thread.Sleep(Wiederholpause);
            }
            catch (SocketException)
            {
                socket.Dispose();
                throw;
            }
        }
    }

    private static string LiesZeile(Socket socket)
    {
        var puffer = new byte[1024];
        var laenge = 0;

        while (laenge < puffer.Length)
        {
            var gelesen = socket.Receive(puffer.AsSpan(laenge), SocketFlags.None);
            laenge += gelesen;

            if (gelesen == 0 || puffer.AsSpan(0, laenge).Contains((byte)'\n'))
            {
                break;
            }
        }

        return Encoding.UTF8.GetString(puffer, 0, laenge).TrimEnd('\n');
    }
}
