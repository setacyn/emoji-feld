using EmojiFeld.Kern;

namespace EmojiFeld.Anwendung;

/// <summary>Der Tastengriff liefert keine Wiederholung, also erzeugt die Anwendung sie selbst.</summary>
internal sealed class Tastenwiederholung(TimeProvider uhr, TimeSpan verzoegerung, TimeSpan abstand)
{
    private int _code;
    private Deutung _deutung;
    private long _seit;
    private TimeSpan _frist;
    private bool _aktiv;

    /// <summary>Zeit bis zur nächsten Wiederholung; null, wenn keine läuft.</summary>
    public TimeSpan? Wartezeit
    {
        get
        {
            if (!_aktiv)
            {
                return null;
            }

            var rest = _frist - uhr.GetElapsedTime(_seit);
            return rest > TimeSpan.Zero ? rest : TimeSpan.Zero;
        }
    }

    public void Starte(int code, Deutung deutung)
    {
        _code = code;
        _deutung = deutung;
        _aktiv = verzoegerung > TimeSpan.Zero && abstand > TimeSpan.Zero;
        Plane(verzoegerung);
    }

    public void Stoppe(int code)
    {
        if (code == _code)
        {
            Stoppe();
        }
    }

    public void Stoppe() => _aktiv = false;

    public Deutung? Faellig()
    {
        if (Wartezeit != TimeSpan.Zero)
        {
            return null;
        }

        Plane(abstand);
        return _deutung;
    }

    private void Plane(TimeSpan frist)
    {
        _seit = uhr.GetTimestamp();
        _frist = frist;
    }
}
