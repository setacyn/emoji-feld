using System.Diagnostics;
using EmojiFeld.Anwendung;
using EmojiFeld.Kern;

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

    private readonly Dictionary<uint, int> _ausgaben = [];
    private readonly Dictionary<uint, uint> _gebunden = []; // Nummer in der Registry → wl_output
    private IEingabeereignisse? _an;
    private uint _flaeche;
    private bool _zeigerGebunden;
    private uint _shm;
    private Puffervorrat? _vorrat;
    private uint _formen;
    private uint _relativ;
    private Bildschirmmasse? _masse;
    private bool _nachbild; // das Feld ist kleiner geworden
    private bool _putztNachVerkleinern;
    private bool _abgelegt; // nach dem ersten Ziehen: wartet auf die Stelle der Maus
    private uint _fassung;
    private uint _ausgabe;
    private uint _keineEingabe;
    private uint _stand;
    private long _verbirgtSeit;
    private Feldbild? _gezeigt; // null: nicht abgebildet
    private Feldzeiger? _zeiger;
    private Bildschirmputzer? _putzer;
    private Verschiebung? _verschiebung;
    private Zugbild? _zugbild;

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

    /// <summary>
    /// Höhe des Bereichs oben, an dem sich das Feld ziehen lässt, bei 100 %; 0 schaltet das Verschieben ab.
    /// </summary>
    public int Kopfhoehe { get; set; }

    /// <summary>Die Kopfhöhe, wie sie gerade auf dem Bildschirm liegt.</summary>
    internal int KopfhoeheImBild => Kopfhoehe * (_gezeigt?.Zoom ?? 100) / 100;

    /// <summary>Die Ausgabe, auf der das Feld zuletzt stand.</summary>
    public Abmessung? Bildschirm => _masse?.Von(_ausgabe);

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
        _vorrat = new Puffervorrat(verbindung, _shm);

        _formen = BindeFalls("wp_cursor_shape_manager_v1", 1);
        _relativ = BindeFalls("zwp_relative_pointer_manager_v1", 1);
        _masse = new Bildschirmmasse(verbindung, BindeFalls("zxdg_output_manager_v1", 3));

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

        // Ausgaben kommen und gehen zur Laufzeit: Bildschirm aus und wieder an, angesteckt, abgezogen.
        verbindung.Angeboten += angebot =>
        {
            if (angebot.Schnittstelle == "wl_output")
            {
                BindeAusgabe(angebot);
            }
        };
        verbindung.Zurueckgezogen += VergissAusgabe;

        _keineEingabe = verbindung.Neu();
        verbindung.Sende(compositorNummer, 1, new Schreiber().U(_keineEingabe));
        BindeEbenen(compositorNummer);

        if (BindeFalls("wl_subcompositor", 1) is var unterflaechen and not 0)
        {
            _zugbild = new Zugbild(verbindung, compositorNummer, unterflaechen, _keineEingabe);
        }

        _zeiger = new Feldzeiger(verbindung, this, an);

        uint sitz = 0;
        sitz = verbindung.Binde("wl_seat", 5, (opcode, leser) => AufSitz(sitz, opcode, leser));
        verbindung.Rundreise();
    }

    public void Zeige(Feldbild bild)
    {
        var stand = ++_stand;
        _verbirgtSeit = 0;

        // Die Putzfläche nach dem Verkleinern ist durchsichtig und räumt sich selbst weg.
        if (!_putztNachVerkleinern)
        {
            _putzer?.Entferne();
        }

        _nachbild |= _gezeigt is { } bisher && (bild.Breite < bisher.Breite || bild.Hoehe < bisher.Hoehe);
        _gezeigt = bild;
        _abgelegt = false;
        _zugbild?.Beende();
        _verschiebung?.Bemesse((bild.Breite, bild.Hoehe));

        // Eine neue freie Fläche bekommt ihr Bild, sobald sie eingerichtet ist.
        if (_verschiebung?.Feld is { Konfiguriert: false })
        {
            return;
        }

        verbindung.Sende(Oberflaeche, 5, new Schreiber().U(0)); // die ganze Fläche nimmt wieder Eingaben an
        Uebergib(bild, () =>
        {
            Dargestellt?.Invoke();

            if (stand == _stand)
            {
                PutzeNachVerkleinern();
            }
        });
    }

    // Wie beim Schließen: manche Treiber zeichnen den frei gewordenen Rand sonst nicht neu.
    private void PutzeNachVerkleinern()
    {
        if (_nachbild && Nachputzen == Nachputzen.Bildschirm)
        {
            _putztNachVerkleinern = true;
            _putzer?.Putze(_ausgabe);
        }

        _nachbild = false;
    }

    public void Verbirg()
    {
        _zeiger?.BrichAb();

        _zugbild?.Beende();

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

        // Beim Ablegen kam keine Antwort: das Feld bleibt, wo es war.
        if (_abgelegt && !Frei && _verschiebung is { Wartezeit: null } && _gezeigt is { } bild)
        {
            Zeige(bild);
        }

        if (_verbirgtSeit != 0 && Stopwatch.GetElapsedTime(_verbirgtSeit) >= Rueckruffrist)
        {
            Entferne();
        }
    }

    // Nach dem Ziehen des Panels: die Stelle suchen, an der die Maus steht.
    internal void Ablegen((double X, double Y) griff)
    {
        if (!Frei && _gezeigt is { } bild && _verschiebung is not null)
        {
            _verschiebung.Fange(_ausgaben.Keys, griff, (bild.Breite, bild.Hoehe));
            _abgelegt = true;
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
        }, AufFlaeche, ZurueckAnDenCursor);

    // Weg der Maus seit dem Griff: die freie Fläche wandert selbst, am Panel nur ihr Bild.
    internal void Ruecke(double wegX, double wegY)
    {
        if (Frei)
        {
            _verschiebung!.Ruecke(wegX, wegY);
        }
        else if (_zugbild is not null && _gezeigt is { } bild)
        {
            if (_zugbild.Flaeche == 0)
            {
                _zugbild.Beginne(_flaeche);
                Uebergib(_zugbild.Flaeche, bild, null);
                _zugbild.Ruecke((int)Math.Round(wegX), (int)Math.Round(wegY));
                Uebergib(_flaeche, Leer(bild), null);

                if (Nachputzen == Nachputzen.Bildschirm)
                {
                    _putzer?.Putze(_ausgabe); // die alte Stelle, wie beim Schließen
                }
            }
            else
            {
                _zugbild.Ruecke((int)Math.Round(wegX), (int)Math.Round(wegY));
                verbindung.Sende(_flaeche, 6);
            }
        }
    }

    // Die freie Fläche ist fort (ihre Ausgabe wurde abgeschaltet): ein sichtbares Feld kommt an den Cursor zurück.
    private void ZurueckAnDenCursor()
    {
        if (_verbirgtSeit != 0)
        {
            Entferne();
        }
        else if (_gezeigt is { } bild)
        {
            Zeige(bild);
        }
    }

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

        _zugbild?.Beende();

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

        _nachbild = false;
        _putztNachVerkleinern = false;

        if (Nachputzen == Nachputzen.Bildschirm)
        {
            _putzer?.Putze(_ausgabe);
        }
    }

    private uint BindeFalls(string schnittstelle, uint fassung) =>
        verbindung.Angebote.FirstOrDefault(a => a.Schnittstelle == schnittstelle) is { } angebot
            ? verbindung.Binde(angebot, fassung)
            : 0;

    private void Uebergib(Feldbild bild, Action dargestellt) => Uebergib(Oberflaeche, bild, dargestellt);

    private void Uebergib(uint flaeche, Feldbild bild, Action? dargestellt)
    {
        var puffer = _vorrat!.Frei(bild.Breite * bild.Skalierung, bild.Hoehe * bild.Skalierung);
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

    private void BindeAusgabe(Angebot ausgabe)
    {
        uint nummer = 0;
        nummer = verbindung.Binde(ausgabe, 3, (opcode, leser) => // ab Fassung 3 lässt sie sich zurückgeben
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
        _masse!.Beobachte(nummer);
        _gebunden[ausgabe.Nummer] = nummer;
    }

    // Nach dem Zurückgeben darf keine Anfrage die Ausgabe mehr nennen: das beendete die Verbindung.
    private void VergissAusgabe(Angebot angebot)
    {
        if (!_gebunden.Remove(angebot.Nummer, out var nummer))
        {
            return;
        }

        _ausgaben.Remove(nummer);
        _masse!.Vergiss(nummer);

        if (_ausgabe == nummer)
        {
            _ausgabe = 0; // der Compositor wählt
        }

        var freiesFeldWeg = _verschiebung?.VergissAusgabe(nummer) == true;

        if (angebot.Fassung >= 3)
        {
            verbindung.Sende(nummer, 0); // release
            verbindung.Vergiss(nummer);
        }

        if (_fassung < 6 && _ausgaben.Count > 0)
        {
            Skaliere(_ausgaben.Values.Max());
        }

        if (freiesFeldWeg)
        {
            ZurueckAnDenCursor();
        }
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
            var betreten = leser.U();

            if (!_gebunden.ContainsValue(betreten))
            {
                return; // inzwischen zurückgegeben
            }

            _ausgabe = betreten;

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
        _zeiger!.Binde(sitz, _formen, _relativ);
    }
}
