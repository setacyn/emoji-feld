using System.Net.Sockets;
using System.Text;
using EmojiFeld.Kern;

namespace EmojiFeld.Dienst;

/// <summary>Unix-Socket für die Befehlszeile: eine Befehlszeile hin, eine Antwortzeile zurück.</summary>
internal sealed class Steuersocket : IDisposable
{
    private const int Frist = 200;
    private const int Befehlsfrist = 3000;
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
        File.SetUnixFileMode(pfad, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        lauscher.Listen(8);
        return Ergebnis<Steuersocket>.Gut(new Steuersocket(lauscher, pfad));
    }

    /// <summary>Befehlszeilenseite.</summary>
    public static Ergebnis<string> Sende(string pfad, string befehl)
    {
        try
        {
            using var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            // Die Sendefrist begrenzt unter Linux auch das Verbinden: ist die Warteschlange voll, weil niemand annimmt,
            // wartete „Connect“ sonst ohne Ende.
            socket.SendTimeout = Befehlsfrist;
            socket.ReceiveTimeout = Befehlsfrist;
            socket.Connect(new UnixDomainSocketEndPoint(pfad));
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
