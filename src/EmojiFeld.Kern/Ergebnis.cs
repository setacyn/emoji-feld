using System.Diagnostics.CodeAnalysis;

namespace EmojiFeld.Kern;

/// <summary>Ausgang eines Vorgangs, der erwartbar scheitern kann.</summary>
public sealed class Ergebnis<T>
    where T : class
{
    private Ergebnis(T? wert, string? fehler)
    {
        Wert = wert;
        Fehler = fehler;
    }

    public T? Wert { get; }

    public string? Fehler { get; }

    [MemberNotNullWhen(true, nameof(Wert))]
    [MemberNotNullWhen(false, nameof(Fehler))]
    public bool Ok => Wert is not null;

    public static Ergebnis<T> Gut(T wert) => new(wert, null);

    public static Ergebnis<T> Schlecht(string fehler) => new(null, fehler);
}
