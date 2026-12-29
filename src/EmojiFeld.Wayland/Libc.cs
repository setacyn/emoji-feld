using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace EmojiFeld.Wayland;

/// <summary>Die Systemaufrufe, die .NET nicht anbietet (Linux, 64 Bit).</summary>
internal static unsafe partial class Libc
{
    private const uint MfdCloexec = 1;
    private const int MsgNosignal = 0x4000;
    private const int SolSocket = 1;
    private const int ScmRights = 1;
    private const int FSetfd = 2;
    private const int FdCloexec = 1;
    private const int MsgCmsgCloexec = 0x40000000;
    private const int Eintr = 4;
    private const int Eagain = 11;

    public static SafeFileHandle SpeicherDatei(string name, long groesse)
    {
        var fd = MemfdCreate(name, MfdCloexec);
        if (fd < 0)
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError(), "memfd_create");
        }

        var griff = new SafeFileHandle(fd, ownsHandle: true);
        RandomAccess.SetLength(griff, groesse);
        return griff;
    }

    public static void SchliesseBeiExec(int fd)
    {
        if (Fcntl(fd, FSetfd, FdCloexec) < 0)
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError(), "fcntl");
        }
    }

    /// <summary>Schickt eine Nachricht samt Dateideskriptor (SCM_RIGHTS).</summary>
    public static void SendeMitFd(int socket, byte[] daten, SafeHandle fd)
    {
        fixed (byte* anfang = daten)
        {
            var stueck = new Iovec { Basis = anfang, Laenge = (nuint)daten.Length };
            var beilage = new Beilage
            {
                Laenge = (nuint)(sizeof(nuint) + (3 * sizeof(int))),
                Ebene = SolSocket,
                Art = ScmRights,
                Fd = (int)fd.DangerousGetHandle(),
            };
            var kopf = new Msghdr { Iov = &stueck, IovLaenge = 1, Control = &beilage, ControlLaenge = (nuint)sizeof(Beilage) };

            if (Sendmsg(socket, &kopf, MsgNosignal) != daten.Length)
            {
                throw new Win32Exception(Marshal.GetLastPInvokeError(), "sendmsg");
            }
        }

        GC.KeepAlive(fd);
    }

    /// <summary>
    /// Empfängt einmal und reiht mitgeschickte Deskriptoren ein. Liefert die Byte-Zahl, 0 am Ende der
    /// Verbindung und -1, wenn gerade nichts da ist.
    /// </summary>
    public static int Empfange(int socket, Span<byte> ziel, Queue<SafeFileHandle> deskriptoren)
    {
        const int Platz = 256;
        var beilagen = stackalloc byte[Platz];

        fixed (byte* anfang = ziel)
        {
            var stueck = new Iovec { Basis = anfang, Laenge = (nuint)ziel.Length };

            while (true)
            {
                var kopf = new Msghdr { Iov = &stueck, IovLaenge = 1, Control = beilagen, ControlLaenge = Platz };
                var gelesen = Recvmsg(socket, &kopf, MsgCmsgCloexec);

                if (gelesen >= 0)
                {
                    Sammle(new ReadOnlySpan<byte>(beilagen, (int)kopf.ControlLaenge), deskriptoren);
                    return (int)gelesen;
                }

                var fehler = Marshal.GetLastPInvokeError();

                if (fehler == Eagain)
                {
                    return -1;
                }

                if (fehler != Eintr)
                {
                    throw new Win32Exception(fehler, "recvmsg");
                }
            }
        }
    }

    // Folge von cmsghdr (Länge, Ebene, Art, Daten), jeweils auf die Wortbreite ausgerichtet.
    private static void Sammle(ReadOnlySpan<byte> beilagen, Queue<SafeFileHandle> deskriptoren)
    {
        var kopfLaenge = sizeof(nuint) + (2 * sizeof(int));

        while (beilagen.Length >= kopfLaenge)
        {
            var laenge = (int)MemoryMarshal.Read<nuint>(beilagen);

            if (laenge < kopfLaenge || laenge > beilagen.Length)
            {
                return;
            }

            if (MemoryMarshal.Read<int>(beilagen[sizeof(nuint)..]) == SolSocket
                && MemoryMarshal.Read<int>(beilagen[(sizeof(nuint) + sizeof(int))..]) == ScmRights)
            {
                foreach (var fd in MemoryMarshal.Cast<byte, int>(beilagen[kopfLaenge..laenge]))
                {
                    deskriptoren.Enqueue(new SafeFileHandle(fd, ownsHandle: true));
                }
            }

            var weiter = (laenge + sizeof(nuint) - 1) & ~(sizeof(nuint) - 1);
            beilagen = weiter < beilagen.Length ? beilagen[weiter..] : [];
        }
    }

    [LibraryImport("libc.so.6", EntryPoint = "recvmsg", SetLastError = true)]
    private static partial nint Recvmsg(int socket, Msghdr* nachricht, int flags);

    [LibraryImport("libc.so.6", EntryPoint = "memfd_create", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    private static partial int MemfdCreate(string name, uint flags);

    [LibraryImport("libc.so.6", EntryPoint = "sendmsg", SetLastError = true)]
    private static partial nint Sendmsg(int socket, Msghdr* nachricht, int flags);

    [LibraryImport("libc.so.6", EntryPoint = "fcntl", SetLastError = true)]
    private static partial int Fcntl(int fd, int befehl, int wert);

    [StructLayout(LayoutKind.Sequential)]
    private struct Iovec
    {
        public byte* Basis;
        public nuint Laenge;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Msghdr
    {
        public void* Name;
        public uint NameLaenge;
        public Iovec* Iov;
        public nuint IovLaenge;
        public void* Control;
        public nuint ControlLaenge;
        public int Flags;
    }

    // cmsghdr mit genau einem Deskriptor, auf 8 Byte aufgefüllt.
    [StructLayout(LayoutKind.Sequential)]
    private struct Beilage
    {
        public nuint Laenge;
        public int Ebene;
        public int Art;
        public int Fd;
    }
}
