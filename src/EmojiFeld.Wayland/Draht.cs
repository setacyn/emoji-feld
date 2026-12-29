using System.Buffers.Binary;
using System.Text;

namespace EmojiFeld.Wayland;

/// <summary>Baut die Argumente einer Nachricht. Zahlen liegen wie im Protokoll in Rechnerreihenfolge (little endian).</summary>
public sealed class Schreiber
{
    private readonly List<byte> _rumpf = [];

    public Schreiber U(uint wert)
    {
        Span<byte> vier = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(vier, wert);
        _rumpf.AddRange(vier);
        return this;
    }

    public Schreiber I(int wert) => U(unchecked((uint)wert));

    /// <summary>Festkommazahl 24.8.</summary>
    public Schreiber Fix(double wert) => I((int)Math.Round(wert * 256));

    /// <summary>Länge mit Abschlussnull, Daten auf vier Bytes aufgefüllt.</summary>
    public Schreiber S(string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        U((uint)bytes.Length + 1);
        _rumpf.AddRange(bytes);
        _rumpf.AddRange(new byte[4 - (bytes.Length % 4)]);
        return this;
    }

    public byte[] Nachricht(uint objekt, ushort opcode)
    {
        var alles = new byte[8 + _rumpf.Count];
        BinaryPrimitives.WriteUInt32LittleEndian(alles, objekt);
        BinaryPrimitives.WriteUInt32LittleEndian(alles.AsSpan(4), ((uint)alles.Length << 16) | opcode);
        _rumpf.CopyTo(alles, 8);
        return alles;
    }
}

/// <summary>Liest die Argumente einer Nachricht der Reihe nach.</summary>
public sealed class Leser(byte[] rumpf)
{
    private int _stelle;

    public uint U()
    {
        var wert = BinaryPrimitives.ReadUInt32LittleEndian(rumpf.AsSpan(_stelle));
        _stelle += 4;
        return wert;
    }

    public int I() => unchecked((int)U());

    public double Fix() => I() / 256.0;

    public string S()
    {
        var laenge = checked((int)U());
        if (laenge == 0)
        {
            return string.Empty;
        }

        var text = Encoding.UTF8.GetString(rumpf, _stelle, laenge - 1);
        _stelle += (laenge + 3) & ~3;
        return text;
    }
}
