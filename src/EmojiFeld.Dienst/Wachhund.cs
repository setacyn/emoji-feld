using System.Diagnostics;

namespace EmojiFeld.Dienst;

/// <summary>
/// Hängt die Ereignisschleife bei aktivem Tastengriff, käme keine Taste mehr an. Dann beendet der
/// Wachhund den Prozess; der Compositor gibt die Tastatur frei.
/// </summary>
internal sealed class Wachhund(TimeSpan frist, Func<bool> griffAktiv, Action beende)
{
    private long _arbeitetSeit;

    public void Arbeitet() => Volatile.Write(ref _arbeitetSeit, Stopwatch.GetTimestamp());

    public void Ruht() => Volatile.Write(ref _arbeitetSeit, 0);

    public bool Haengt()
    {
        var seit = Volatile.Read(ref _arbeitetSeit);
        return seit != 0 && griffAktiv() && Stopwatch.GetElapsedTime(seit) > frist;
    }

    public void Starte() => new Thread(Wache) { IsBackground = true, Name = "wachhund" }.Start();

    private void Wache()
    {
        while (!Haengt())
        {
            Thread.Sleep(frist / 8);
        }

        beende();
    }
}
