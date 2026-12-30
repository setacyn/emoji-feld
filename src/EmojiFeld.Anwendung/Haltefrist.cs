namespace EmojiFeld.Anwendung;

/// <summary>Strg allein gehalten: nach der Frist erscheint das Tastenbild.</summary>
internal sealed class Haltefrist(TimeProvider uhr, TimeSpan frist)
{
    private long _seit;
    private bool _laeuft;

    public TimeSpan? Wartezeit
    {
        get
        {
            if (!_laeuft)
            {
                return null;
            }

            var rest = frist - uhr.GetElapsedTime(_seit);
            return rest > TimeSpan.Zero ? rest : TimeSpan.Zero;
        }
    }

    public void Starte()
    {
        _laeuft = frist > TimeSpan.Zero;
        _seit = uhr.GetTimestamp();
    }

    public void Stoppe() => _laeuft = false;

    /// <returns>Ob die Frist gerade abgelaufen ist; sie meldet sich nur einmal.</returns>
    public bool Faellig()
    {
        if (Wartezeit != TimeSpan.Zero)
        {
            return false;
        }

        _laeuft = false;
        return true;
    }
}
