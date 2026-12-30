using Microsoft.Win32.SafeHandles;

namespace EmojiFeld.Wayland;

/// <summary>Ein Bildpuffer im gemeinsamen Speicher; belegt, bis der Compositor ihn freigibt.</summary>
internal sealed class Puffer(uint nummer, SafeFileHandle speicher, int breite, int hoehe)
{
    public uint Nummer { get; } = nummer;

    public SafeFileHandle Speicher { get; } = speicher;

    public int Breite { get; } = breite;

    public int Hoehe { get; } = hoehe;

    public bool Belegt { get; set; }
}

/// <summary>Gibt freie Puffer der gewünschten Größe heraus und räumt freie anderer Größen weg.</summary>
internal sealed class Puffervorrat(Verbindung verbindung, uint shm)
{
    private readonly List<Puffer> _puffer = [];

    public Puffer Frei(int breite, int hoehe)
    {
        foreach (var veraltet in _puffer.Where(p => !p.Belegt && (p.Breite != breite || p.Hoehe != hoehe)).ToList())
        {
            verbindung.Sende(veraltet.Nummer, 0);
            veraltet.Speicher.Dispose();
            _puffer.Remove(veraltet);
        }

        return _puffer.Find(p => !p.Belegt && p.Breite == breite && p.Hoehe == hoehe) ?? Neu(breite, hoehe);
    }

    private Puffer Neu(int breite, int hoehe)
    {
        var schritt = breite * 4;
        var speicher = Libc.SpeicherDatei("emoji-feld", (long)schritt * hoehe);
        var vorrat = verbindung.Neu();
        verbindung.Sende(shm, 0, new Schreiber().U(vorrat).I(schritt * hoehe), speicher);

        Puffer? puffer = null;
        var nummer = verbindung.Neu((_, _) => puffer!.Belegt = false); // wl_buffer meldet nur „release“
        verbindung.Sende(vorrat, 0, new Schreiber().U(nummer).I(0).I(breite).I(hoehe).I(schritt).U(0));
        verbindung.Sende(vorrat, 1);

        puffer = new Puffer(nummer, speicher, breite, hoehe);
        _puffer.Add(puffer);
        return puffer;
    }
}
