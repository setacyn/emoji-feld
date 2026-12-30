using System.Diagnostics;

namespace EmojiFeld.Wayland;

/// <summary>
/// Verschieben mit der Maus. Das Panel am Textcursor setzt allein der Compositor, und wo die Maus auf dem
/// Bildschirm steht, verrät er nur einer Fläche unter ihr. Darum: nach dem Loslassen ein kurzes,
/// durchsichtiges Fangnetz über jede Ausgabe; wo die Maus darauf erscheint, kommt das Feld als eigene,
/// frei platzierbare Fläche hin. Die lässt sich dann beim Ziehen mitführen.
/// </summary>
internal sealed class Verschiebung(Ebenenzubehoer zubehoer)
{
    private static readonly TimeSpan Fangfrist = TimeSpan.FromMilliseconds(400);
    private static readonly TimeSpan Versatzfrist = TimeSpan.FromMilliseconds(100);

    private readonly List<Ebenenflaeche> _netze = [];
    private (int Breite, int Hoehe) _ausgabe;
    private (int Breite, int Hoehe) _feld;
    private (double X, double Y) _griff;
    private (int Links, int Oben) _ort;
    private long _fangtSeit;
    private long _versetztSeit;

    /// <summary>Die freie Fläche des Feldes, solange es verschoben ist.</summary>
    public Ebenenflaeche? Feld { get; private set; }

    public TimeSpan? Wartezeit
    {
        get
        {
            if (_fangtSeit == 0)
            {
                return null;
            }

            var rest = Fangfrist - Stopwatch.GetElapsedTime(_fangtSeit);
            return rest > TimeSpan.Zero ? rest : TimeSpan.Zero;
        }
    }

    // griff: wo die Maus das Feld hält, in Feldkoordinaten.
    public void Fange(IEnumerable<uint> ausgaben, (double X, double Y) griff, (int Breite, int Hoehe) feld)
    {
        GibNetzeAuf();
        (_griff, _feld, _fangtSeit) = (griff, feld, Stopwatch.GetTimestamp());

        foreach (var ausgabe in ausgaben)
        {
            _netze.Add(new Ebenenflaeche(
                zubehoer, new Ebenenform(ausgabe, "emoji-feld-fang"), netz => netz.FuelleDurchsichtig()));
        }
    }

    /// <summary>Die Maus ist auf einem Netz erschienen: dort entsteht die freie Fläche.</summary>
    /// <returns>Ob die Fläche ein Netz war.</returns>
    public bool Lege(
        uint flaeche,
        double x,
        double y,
        Action<Ebenenflaeche> bereit,
        Action<ushort, Leser> aufFlaeche,
        Action freiGeschlossen)
    {
        if (_netze.Find(n => n.Flaeche == flaeche && flaeche != 0) is not { } netz)
        {
            return false;
        }

        _ausgabe = netz.Groesse;
        _ort = Begrenzt(x - _griff.X, y - _griff.Y);
        var ausgabe = netz.Ausgabe;
        GibNetzeAuf();
        Feld = new Ebenenflaeche(
            zubehoer,
            new Ebenenform(ausgabe, "emoji-feld", _feld.Breite, _feld.Hoehe, _ort.Links, _ort.Oben),
            bereit,
            aufFlaeche,
            () =>
            {
                Feld = null;
                freiGeschlossen();
            });
        return true;
    }

    /// <summary>Eine Ausgabe ist fort: was auf ihr lag, wird aufgegeben.</summary>
    /// <returns>Ob die freie Fläche des Feldes darunter war.</returns>
    public bool VergissAusgabe(uint ausgabe)
    {
        foreach (var netz in _netze.Where(n => n.Ausgabe == ausgabe).ToList())
        {
            netz.Zerstoere();
            _netze.Remove(netz);
        }

        if (Feld?.Ausgabe != ausgabe)
        {
            return false;
        }

        Feld.Zerstoere();
        Feld = null;
        return true;
    }

    /// <summary>Führt die freie Fläche um den Weg seit dem Griff mit.</summary>
    public void Ruecke(double wegX, double wegY)
    {
        // Mausorte, die vor dem Versetzen entstanden, zählen noch von der alten Stelle: überspringen.
        if (Feld is not { Konfiguriert: true }
            || (_versetztSeit != 0 && Stopwatch.GetElapsedTime(_versetztSeit) < Versatzfrist))
        {
            return;
        }

        var neu = Begrenzt(_ort.Links + wegX, _ort.Oben + wegY);

        if (neu != _ort)
        {
            _ort = neu;
            _versetztSeit = Stopwatch.GetTimestamp();
            Feld.Rand(_ort.Oben, _ort.Links, () => _versetztSeit = 0);
        }
    }

    /// <summary>Neue Maße des Feldes; die freie Fläche bleibt ganz auf der Ausgabe.</summary>
    public void Bemesse((int Breite, int Hoehe) feld)
    {
        if (Feld is null || feld == _feld)
        {
            return;
        }

        _feld = feld;
        _ort = Begrenzt(_ort.Links, _ort.Oben);
        Feld.Bemesse(feld.Breite, feld.Hoehe, _ort.Oben, _ort.Links);
    }

    public void Takt()
    {
        if (Wartezeit == TimeSpan.Zero)
        {
            GibNetzeAuf();
        }
    }

    public void Beende()
    {
        GibNetzeAuf();
        Feld?.Zerstoere();
        Feld = null;
    }

    private void GibNetzeAuf()
    {
        _netze.ForEach(n => n.Zerstoere());
        _netze.Clear();
        _fangtSeit = 0;
    }

    // Das Feld bleibt ganz auf der Ausgabe.
    private (int Links, int Oben) Begrenzt(double links, double oben) => (
        (int)Math.Clamp(Math.Round(links), 0, Math.Max(0, _ausgabe.Breite - _feld.Breite)),
        (int)Math.Clamp(Math.Round(oben), 0, Math.Max(0, _ausgabe.Hoehe - _feld.Hoehe)));
}
