using System.Buffers.Binary;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace EmojiFeld.Wayland;

public sealed class WaylandFehler(string meldung) : Exception(meldung);

/// <summary>Ein vom Compositor angebotenes Objekt aus der Registry.</summary>
public sealed record Angebot(uint Nummer, string Schnittstelle, uint Fassung);

/// <summary>
/// Schmaler Wayland-Client: Objektnummern, Senden, Empfangen, Registry. Nicht threadsicher.
/// Empfangene Dateideskriptoren warten in der Reihenfolge ihres Eintreffens; wer ein Ereignis mit
/// Deskriptor bekommt, muss ihn abholen.
/// </summary>
public sealed class Verbindung : IDisposable
{
    private const uint Anzeige = 1;

    /// <summary>Die Puffergröße des Protokolls: eine größere Nachricht beendet die Verbindung.</summary>
    public const int HoechsteNachricht = 4096;

    private readonly Socket _socket;
    private readonly Dictionary<uint, Action<ushort, Leser>> _empfaenger = [];
    private readonly Stack<uint> _frei = [];
    private readonly List<Angebot> _angebote = [];
    private readonly byte[] _puffer = new byte[1 << 16];
    private readonly Queue<SafeFileHandle> _deskriptoren = [];
    private uint _naechste = 2;
    private uint _registry;
    private int _gefuellt;

    public Verbindung(Socket socket)
    {
        _socket = socket;
        _socket.SendTimeout = 1000;
        _empfaenger[Anzeige] = AufAnzeige;
    }

    public Socket Socket => _socket;

    /// <summary>Ein Angebot ist nach der ersten Abfrage der Registry hinzugekommen.</summary>
    public event Action<Angebot>? Angeboten;

    /// <summary>Der Compositor hat ein Angebot zurückgezogen, etwa eine abgeschaltete Ausgabe.</summary>
    public event Action<Angebot>? Zurueckgezogen;

    /// <summary>
    /// Bekommt Ausnahmen aus den Empfängern; die übrigen Nachrichten werden trotzdem verteilt. Fehler der
    /// Verbindung selbst gehen weiter nach oben.
    /// </summary>
    public Action<Exception>? Fehlerfang { get; set; }

    /// <summary>Verbindung, die KWin seiner Eingabemethode vererbt (WAYLAND_SOCKET).</summary>
    public static Verbindung AusDeskriptor(int fd)
    {
        Libc.SchliesseBeiExec(fd);
        return new(new Socket(new SafeSocketHandle(fd, ownsHandle: true)));
    }

    public static Verbindung Zu(string pfad)
    {
        var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        socket.Connect(new UnixDomainSocketEndPoint(pfad));
        return new(socket);
    }

    /// <summary>
    /// Vergibt eine Objektnummer. Der Aufrufer muss sie sofort mitsenden: neue Nummern müssen beim
    /// Compositor in der Reihenfolge ihrer Vergabe ankommen.
    /// </summary>
    public uint Neu(Action<ushort, Leser>? empfaenger = null)
    {
        var nummer = _frei.Count > 0 ? _frei.Pop() : _naechste++;
        _empfaenger[nummer] = empfaenger ?? ((_, _) => { });
        return nummer;
    }

    /// <summary>Für Objekte, deren Nummer der Compositor vergibt.</summary>
    public void Lausche(uint nummer, Action<ushort, Leser> empfaenger) => _empfaenger[nummer] = empfaenger;

    public void Vergiss(uint nummer) => _empfaenger.Remove(nummer);

    public void Sende(uint objekt, ushort opcode, Schreiber? argumente = null, SafeHandle? fd = null)
    {
        var nachricht = (argumente ?? new Schreiber()).Nachricht(objekt, opcode);

        if (nachricht.Length > HoechsteNachricht)
        {
            throw new InvalidOperationException($"Nachricht mit {nachricht.Length} Byte ist zu groß für Wayland.");
        }

        if (fd is not null)
        {
            Libc.SendeMitFd((int)_socket.Handle, nachricht, fd);
            return;
        }

        for (var gesendet = 0; gesendet < nachricht.Length;)
        {
            gesendet += _socket.Send(nachricht.AsSpan(gesendet), SocketFlags.None);
        }
    }

    /// <summary>Empfängt einmal und verteilt alle vollständigen Nachrichten.</summary>
    public void Lies()
    {
        var gelesen = Libc.Empfange((int)_socket.Handle, _puffer.AsSpan(_gefuellt), _deskriptoren);

        if (gelesen < 0)
        {
            _socket.Poll(-1, SelectMode.SelectRead);
            return;
        }

        if (gelesen == 0)
        {
            throw new WaylandFehler("Der Compositor hat die Verbindung geschlossen.");
        }

        _gefuellt += gelesen;
        var anfang = 0;

        while (_gefuellt - anfang >= 8)
        {
            var objekt = BinaryPrimitives.ReadUInt32LittleEndian(_puffer.AsSpan(anfang));
            var kopf = BinaryPrimitives.ReadUInt32LittleEndian(_puffer.AsSpan(anfang + 4));
            var laenge = (int)(kopf >> 16);

            if (laenge < 8)
            {
                throw new WaylandFehler("Nachricht ohne gültige Länge.");
            }

            if (_gefuellt - anfang < laenge)
            {
                break;
            }

            var rumpf = _puffer.AsSpan(anfang + 8, laenge - 8).ToArray();
            anfang += laenge;

            if (_empfaenger.TryGetValue(objekt, out var empfaenger))
            {
                Verteile(empfaenger, (ushort)(kopf & 0xFFFF), rumpf);
            }
        }

        _puffer.AsSpan(anfang, _gefuellt - anfang).CopyTo(_puffer);
        _gefuellt -= anfang;
    }

    private void Verteile(Action<ushort, Leser> empfaenger, ushort opcode, byte[] rumpf)
    {
        try
        {
            empfaenger(opcode, new Leser(rumpf));
        }
        catch (Exception e) when (Fehlerfang is not null && e is not (WaylandFehler or SocketException))
        {
            Fehlerfang(e);
        }
    }

    /// <summary>Wartet, bis der Compositor alles bisher Gesendete verarbeitet hat.</summary>
    public void Rundreise()
    {
        var fertig = false;
        Danach(() => fertig = true);

        while (!fertig)
        {
            Lies();
        }
    }

    /// <summary>Ruft zurück, sobald der Compositor alles bisher Gesendete verarbeitet hat, ohne zu warten.</summary>
    public void Danach(Action fertig)
    {
        var antwort = Neu((_, _) => fertig());
        Sende(Anzeige, 0, new Schreiber().U(antwort));
    }

    public IReadOnlyList<Angebot> Angebote
    {
        get
        {
            if (_registry == 0)
            {
                _registry = Neu(AufRegistry);
                Sende(Anzeige, 1, new Schreiber().U(_registry));
                Rundreise();
            }

            return _angebote;
        }
    }

    public Angebot Finde(string schnittstelle) =>
        Angebote.FirstOrDefault(a => a.Schnittstelle == schnittstelle)
        ?? throw new WaylandFehler($"Der Compositor bietet {schnittstelle} nicht an.");

    public uint Binde(Angebot angebot, uint hoechstens, Action<ushort, Leser>? empfaenger = null)
    {
        var nummer = Neu(empfaenger);
        Sende(_registry, 0, new Schreiber()
            .U(angebot.Nummer)
            .S(angebot.Schnittstelle)
            .U(Math.Min(angebot.Fassung, hoechstens))
            .U(nummer));
        return nummer;
    }

    public uint Binde(string schnittstelle, uint hoechstens = 1, Action<ushort, Leser>? empfaenger = null) =>
        Binde(Finde(schnittstelle), hoechstens, empfaenger);

    public SafeFileHandle? NimmDeskriptor() => _deskriptoren.TryDequeue(out var deskriptor) ? deskriptor : null;

    public void Dispose()
    {
        while (NimmDeskriptor() is { } deskriptor)
        {
            deskriptor.Dispose();
        }

        _socket.Dispose();
    }

    // global(0), global_remove(1)
    private void AufRegistry(ushort opcode, Leser leser)
    {
        if (opcode == 0)
        {
            var angebot = new Angebot(leser.U(), leser.S(), leser.U());
            _angebote.Add(angebot);
            Angeboten?.Invoke(angebot);
        }
        else if (opcode == 1)
        {
            var nummer = leser.U();

            if (_angebote.Find(a => a.Nummer == nummer) is { } weg)
            {
                _angebote.Remove(weg);
                Zurueckgezogen?.Invoke(weg);
            }
        }
    }

    private void AufAnzeige(ushort opcode, Leser leser)
    {
        if (opcode == 0)
        {
            var objekt = leser.U();
            var code = leser.U();
            throw new WaylandFehler($"Protokollfehler an Objekt {objekt}, Code {code}: {leser.S()}");
        }

        var frei = leser.U();
        _empfaenger.Remove(frei);
        _frei.Push(frei);
    }
}
