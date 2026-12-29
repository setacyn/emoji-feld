using System.Diagnostics;
using EmojiFeld.Anwendung;
using Microsoft.Win32.SafeHandles;

namespace EmojiFeld.Wayland;

/// <summary>
/// Was beim Verbergen gegen ein stehenbleibendes Nachbild geschieht (manche Grafiktreiber zeichnen den
/// Bereich sonst erst neu, wenn sich darunter etwas ändert).
/// </summary>
public enum Nachputzen
{
    /// <summary>Puffer nur entfernen.</summary>
    Aus,

    /// <summary>Vorher ein durchsichtiges Bild gleicher Größe übergeben.</summary>
    Puffer,

    /// <summary>Dazu die ganze Ausgabe einmal neu zeichnen lassen.</summary>
    Bildschirm,
}

/// <summary>
/// Die Fläche des Feldes: ein Eingabe-Panel, das KWin an den Textcursor setzt, oder nach dem Verschieben
/// eine freie Ebenenfläche. Beim nächsten Öffnen steht das Feld wieder am Cursor.
/// </summary>
public sealed class Feldflaeche(Verbindung verbindung) : IFeldanzeige
{
    // Bleibt der Bild-Rückruf aus (der Compositor hat die Fläche schon selbst versteckt), geht es so weiter.
    private static readonly TimeSpan Rueckruffrist = TimeSpan.FromMilliseconds(100);
    private const uint ZeigerPfeil = 1;

    private readonly List<Puffer> _puffer = [];
    private readonly Dictionary<uint, int> _ausgaben = [];
    private IEingabeereignisse? _an;
    private uint _flaeche;
    private bool _zeigerGebunden;
    private uint _shm;
    private uint _formen;
    private uint _fassung;
    private uint _ausgabe;
    private uint _keineEingabe;
    private uint _stand;
    private long _verbirgtSeit;
    private Feldbild? _gezeigt; // null: nicht abgebildet
    private Feldzeiger? _zeiger;
    private Bildschirmputzer? _putzer;
    private Verschiebung? _verschiebung;

    /// <summary>Der Compositor hat ein gezeigtes Bild tatsächlich dargestellt.</summary>
    public event Action? Dargestellt;

    public int Skalierung { get; private set; } = 1;

    public Nachputzen Nachputzen { get; set; } = Nachputzen.Bildschirm;

    /// <summary>Ob der Compositor die dafür nötigen Protokolle anbietet.</summary>
    public bool KannBildschirmPutzen => _putzer is not null;

    /// <summary>Ob noch etwas auf dem Bildschirm liegt: das Feld oder die Putzfläche.</summary>
    public bool Abgebildet => _gezeigt is not null || _putzer?.Aktiv == true;

    /// <summary>Ob das Feld verschoben ist und nicht mehr am Textcursor hängt.</summary>
    public bool Frei => _verschiebung?.Feld is not null;

    /// <summary>Höhe des Bereichs oben, an dem sich das Feld ziehen lässt; 0 schaltet das Verschieben ab.</summary>
    public int Kopfhoehe { get; set; }

    /// <summary>Die Fläche, die das Feld gerade trägt.</summary>
    internal uint Oberflaeche => _verschiebung?.Feld?.Flaeche ?? _flaeche;

    /// <summary>Zeit, bis <see cref="Takt"/> etwas nachholen muss.</summary>
    public TimeSpan? Wartezeit
    {
        get
        {
            var fang = _verschiebung?.Wartezeit;

            if (_verbirgtSeit == 0)
            {
                return fang;
            }

            var rest = Rueckruffrist - Stopwatch.GetElapsedTime(_verbirgtSeit);
            var verbergen = rest > TimeSpan.Zero ? rest : TimeSpan.Zero;
            return fang < verbergen ? fang : verbergen;
        }
    }

    public void Binde(IEingabeereignisse an)
    {
        _an = an;
        var compositor = verbindung.Finde("wl_compositor");
        _fassung = Math.Min(compositor.Fassung, 6);
        var compositorNummer = verbindung.Binde(compositor, _fassung);
        _shm = verbindung.Binde("wl_shm");

        if (verbindung.Angebote.FirstOrDefault(a => a.Schnittstelle == "wp_cursor_shape_manager_v1") is { } formen)
        {
            _formen = verbindung.Binde(formen, 1);
        }

        var panel = verbindung.Binde("zwp_input_panel_v1");
        _flaeche = verbindung.Neu(AufFlaeche);
        verbindung.Sende(compositorNummer, 0, new Schreiber().U(_flaeche));
        var panelFlaeche = verbindung.Neu();
        verbindung.Sende(panel, 0, new Schreiber().U(panelFlaeche).U(_flaeche));
        verbindung.Sende(panelFlaeche, 1);

        foreach (var ausgabe in verbindung.Angebote.Where(a => a.Schnittstelle == "wl_output").ToList())
        {
            BindeAusgabe(ausgabe);
        }

        _keineEingabe = verbindung.Neu();
        verbindung.Sende(compositorNummer, 1, new Schreiber().U(_keineEingabe));
        BindeEbenen(compositorNummer);
        _zeiger = new Feldzeiger(verbindung, this, an);

        uint sitz = 0;
        sitz = verbindung.Binde("wl_seat", 5, (opcode, leser) => AufSitz(sitz, opcode, leser));
        verbindung.Rundreise();
    }

    public void Zeige(Feldbild bild)
    {
        _stand++;
        _verbirgtSeit = 0;
        _putzer?.Entferne();
        _gezeigt = bild;

        // Eine neue freie Fläche bekommt ihr Bild, sobald sie eingerichtet ist.
        if (_verschiebung?.Feld is { Konfiguriert: false })
        {
            return;
        }

        verbindung.Sende(Oberflaeche, 5, new Schreiber().U(0)); // die ganze Fläche nimmt wieder Eingaben an
        Uebergib(bild, () => Dargestellt?.Invoke());
    }

    public void Verbirg()
    {
        _zeiger?.Verlasse();

        if (_gezeigt is not { } bild)
        {
            return;
        }

        var stand = ++_stand;

        if (Nachputzen == Nachputzen.Aus || _verschiebung?.Feld is { Konfiguriert: false })
        {
            Entferne();
            return;
        }

        // Erst durchsichtig mit vollem Schaden, dann entfernen; bis dahin schluckt die Fläche keinen Klick.
        _verbirgtSeit = Stopwatch.GetTimestamp();
        verbindung.Sende(Oberflaeche, 5, new Schreiber().U(_keineEingabe));
        Uebergib(Leer(bild), () =>
        {
            if (stand == _stand && _verbirgtSeit != 0)
            {
                Entferne();
            }
        });
    }

    public void Takt()
    {
        _verschiebung?.Takt();

        if (_verbirgtSeit != 0 && Stopwatch.GetElapsedTime(_verbirgtSeit) >= Rueckruffrist)
        {
            Entferne();
        }
    }

    // Nach dem Ziehen des Panels: die Stelle suchen, an der die Maus steht.
    internal void Ablegen((double X, double Y) griff)
    {
        if (!Frei && _gezeigt is { } bild)
        {
            _verschiebung?.Fange(_ausgaben.Keys, griff, (bild.Breite, bild.Hoehe));
        }
    }

    // Die Maus ist auf einer fremden Fläche erschienen; war es ein Netz, zieht das Feld dorthin um.
    internal void Lege(uint ziel, double x, double y) =>
        _verschiebung?.Lege(ziel, x, y, _ =>
        {
            if (_gezeigt is { } bild)
            {
                VerbirgPanel(Leer(bild));
                Zeige(bild);
            }
        }, AufFlaeche);

    internal void Ruecke(double wegX, double wegY) => _verschiebung?.Ruecke(wegX, wegY);

    private static Feldbild Leer(Feldbild bild) => bild with { Pixel = new byte[bild.Pixel.Length] };

    // Das Panel weicht der freien Fläche: auch hier erst durchsichtig, damit kein Nachbild bleibt.
    private void VerbirgPanel(Feldbild leer)
    {
        if (Nachputzen != Nachputzen.Aus)
        {
            Uebergib(_flaeche, leer, null);
        }

        verbindung.Sende(_flaeche, 1, new Schreiber().U(0).I(0).I(0));
        verbindung.Sende(_flaeche, 6);
    }

    private void Entferne()
    {
        _verbirgtSeit = 0;
        _gezeigt = null;

        if (Frei)
        {
            _verschiebung!.Beende();
        }
        else
        {
            _verschiebung?.Beende();
            verbindung.Sende(_flaeche, 1, new Schreiber().U(0).I(0).I(0));
            verbindung.Sende(_flaeche, 6);
        }

        if (Nachputzen == Nachputzen.Bildschirm)
        {
            _putzer?.Putze(_ausgabe);
        }
    }

    private void Uebergib(Feldbild bild, Action dargestellt) => Uebergib(Oberflaeche, bild, dargestellt);

    private void Uebergib(uint flaeche, Feldbild bild, Action? dargestellt)
    {
        var puffer = FreierPuffer(bild.Breite * bild.Skalierung, bild.Hoehe * bild.Skalierung);
        RandomAccess.Write(puffer.Speicher, bild.Pixel, 0);
        puffer.Belegt = true;

        verbindung.Sende(flaeche, 8, new Schreiber().I(bild.Skalierung));
        verbindung.Sende(flaeche, 1, new Schreiber().U(puffer.Nummer).I(0).I(0));
        verbindung.Sende(flaeche, _fassung >= 4 ? (ushort)9 : (ushort)2,
            new Schreiber().I(0).I(0).I(int.MaxValue).I(int.MaxValue));

        if (dargestellt is not null)
        {
            var antwort = verbindung.Neu((_, _) => dargestellt());
            verbindung.Sende(flaeche, 3, new Schreiber().U(antwort));
        }

        verbindung.Sende(flaeche, 6);
    }

    private void BindeEbenen(uint compositor)
    {
        var ebenen = verbindung.Angebote.FirstOrDefault(a => a.Schnittstelle == "zwlr_layer_shell_v1");
        var sichtfenster = verbindung.Angebote.FirstOrDefault(a => a.Schnittstelle == "wp_viewporter");

        if (ebenen is not null && sichtfenster is not null)
        {
            var zubehoer = new Ebenenzubehoer(
                verbindung, compositor, _shm, verbindung.Binde(ebenen, 4), verbindung.Binde(sichtfenster, 1));
            _putzer = new Bildschirmputzer(zubehoer, _keineEingabe);
            _verschiebung = new Verschiebung(zubehoer);
        }
    }

    private Puffer FreierPuffer(int breite, int hoehe)
    {
        foreach (var veraltet in _puffer.Where(p => !p.Belegt && (p.Breite != breite || p.Hoehe != hoehe)).ToList())
        {
            verbindung.Sende(veraltet.Nummer, 0);
            veraltet.Speicher.Dispose();
            _puffer.Remove(veraltet);
        }

        return _puffer.Find(p => !p.Belegt && p.Breite == breite && p.Hoehe == hoehe) ?? NeuerPuffer(breite, hoehe);
    }

    private Puffer NeuerPuffer(int breite, int hoehe)
    {
        var schritt = breite * 4;
        var speicher = Libc.SpeicherDatei("emoji-feld", (long)schritt * hoehe);
        var vorrat = verbindung.Neu();
        verbindung.Sende(_shm, 0, new Schreiber().U(vorrat).I(schritt * hoehe), speicher);

        Puffer? puffer = null;
        var nummer = verbindung.Neu((_, _) => puffer!.Belegt = false); // wl_buffer meldet nur „release“
        verbindung.Sende(vorrat, 0, new Schreiber().U(nummer).I(0).I(breite).I(hoehe).I(schritt).U(0));
        verbindung.Sende(vorrat, 1);

        puffer = new Puffer(nummer, speicher, breite, hoehe);
        _puffer.Add(puffer);
        return puffer;
    }

    private void BindeAusgabe(Angebot ausgabe)
    {
        uint nummer = 0;
        nummer = verbindung.Binde(ausgabe, 2, (opcode, leser) =>
        {
            if (opcode == 3)
            {
                var faktor = leser.I();
                _ausgaben[nummer] = faktor;

                // Vor Fassung 6 nennt die Fläche ihre Skalierung nicht: dann gilt die größte.
                if (_fassung < 6)
                {
                    Skaliere(_ausgaben.Values.Max());
                }
                else if (_ausgaben.Count == 1)
                {
                    Skaliere(faktor);
                }
            }
        });
    }

    private void Skaliere(int faktor)
    {
        if (faktor > 0 && faktor != Skalierung)
        {
            Skalierung = faktor;
            _an!.SkalierungGeaendert();
        }
    }

    // enter(0): Ausgabe, die die Fläche zeigt; preferred_buffer_scale(2) ab Fassung 6.
    private void AufFlaeche(ushort opcode, Leser leser)
    {
        if (opcode == 2)
        {
            Skaliere(leser.I());
        }
        else if (opcode == 0)
        {
            _ausgabe = leser.U();

            if (_fassung < 6 && _ausgaben.TryGetValue(_ausgabe, out var faktor))
            {
                Skaliere(faktor);
            }
        }
    }

    private void AufSitz(uint sitz, ushort opcode, Leser leser)
    {
        if (opcode != 0 || (leser.U() & 1) == 0 || _zeigerGebunden)
        {
            return;
        }

        _zeigerGebunden = true;
        _zeiger!.Binde(sitz, _formen);
    }

    private sealed class Puffer(uint nummer, SafeFileHandle speicher, int breite, int hoehe)
    {
        public uint Nummer { get; } = nummer;

        public SafeFileHandle Speicher { get; } = speicher;

        public int Breite { get; } = breite;

        public int Hoehe { get; } = hoehe;

        public bool Belegt { get; set; }
    }
}
