namespace EmojiFeld.Anwendung;

/// <summary>Erkennt zwei Klicks an derselben Stelle kurz nacheinander.</summary>
internal sealed class Klickfolge(TimeProvider uhr)
{
    private static readonly TimeSpan Frist = TimeSpan.FromMilliseconds(400);
    private const double Weg = 8;

    private (long Zeit, double X, double Y)? _zuvor;

    public bool Doppelt(double x, double y)
    {
        var doppelt = Dicht(x, y);
        _zuvor = doppelt ? null : (uhr.GetTimestamp(), x, y); // ein dritter Klick beginnt von vorn
        return doppelt;
    }

    /// <summary>Merkt sich diesen Klick als den vorigen.</summary>
    public void Merke(double x, double y) => _zuvor = (uhr.GetTimestamp(), x, y);

    /// <summary>
    /// Ob dieser Klick dem gemerkten dicht an derselben Stelle folgt. Dann gilt er selbst als gemerkt: auch der
    /// dritte und vierte einer schnellen Folge zählen noch dazu.
    /// </summary>
    public bool Folgt(double x, double y)
    {
        if (!Dicht(x, y))
        {
            return false;
        }

        Merke(x, y);
        return true;
    }

    private bool Dicht(double x, double y) => _zuvor is { } zuvor && uhr.GetElapsedTime(zuvor.Zeit) < Frist
        && Math.Abs(x - zuvor.X) + Math.Abs(y - zuvor.Y) < Weg;
}
