namespace EmojiFeld.Wayland;

/// <summary>Was alle Ebenenflächen brauchen: die gebundenen Objekte und einen durchsichtigen Bildpunkt.</summary>
internal sealed class Ebenenzubehoer(Verbindung verbindung, uint compositor, uint shm, uint ebenen, uint sichtfenster)
{
    private uint _punkt;

    public Verbindung Verbindung => verbindung;

    public uint Compositor => compositor;

    public uint Ebenen => ebenen;

    public uint Sichtfenster => sichtfenster;

    // Ein Bildpunkt aus Nullen (ARGB: durchsichtig), den ein Ausschnitt beliebig groß zieht.
    public uint DurchsichtigerPunkt()
    {
        if (_punkt != 0)
        {
            return _punkt;
        }

        using var speicher = Libc.SpeicherDatei("emoji-feld-punkt", 4);
        var vorrat = verbindung.Neu();
        verbindung.Sende(shm, 0, new Schreiber().U(vorrat).I(4), speicher);
        _punkt = verbindung.Neu();
        verbindung.Sende(vorrat, 0, new Schreiber().U(_punkt).I(0).I(1).I(1).I(4).U(0));
        verbindung.Sende(vorrat, 1);
        return _punkt;
    }
}

// Lage und Gestalt einer Ebenenfläche. Ausgabe 0: der Compositor wählt. Breite und Höhe 0: von Rand zu Rand.
// Eingabe: Region, die Eingaben annimmt; 0 lässt die ganze Fläche.
internal sealed record Ebenenform(
    uint Ausgabe, string Name, int Breite = 0, int Hoehe = 0, int Links = 0, int Oben = 0, uint Eingabe = 0);

/// <summary>Eine Fläche auf der obersten Ebene (zwlr_layer_shell_v1), ohne Tastaturfokus.</summary>
internal sealed class Ebenenflaeche
{
    private const uint ObersteEbene = 3;
    private const uint Oben = 1;
    private const uint Links = 4;
    private const uint AlleRaender = 15;

    private readonly Ebenenzubehoer _zubehoer;
    private readonly Action<Ebenenflaeche> _bereit;
    private readonly Action? _geschlossen;
    private uint _ebene;
    private uint _ausschnitt;

    // geschlossen: der Compositor hat die Fläche von sich aus aufgegeben, etwa weil ihre Ausgabe fort ist.
    public Ebenenflaeche(
        Ebenenzubehoer zubehoer,
        Ebenenform form,
        Action<Ebenenflaeche> bereit,
        Action<ushort, Leser>? aufFlaeche = null,
        Action? geschlossen = null)
    {
        _zubehoer = zubehoer;
        _bereit = bereit;
        _geschlossen = geschlossen;
        Ausgabe = form.Ausgabe;
        var verbindung = zubehoer.Verbindung;

        Flaeche = verbindung.Neu(aufFlaeche);
        verbindung.Sende(zubehoer.Compositor, 0, new Schreiber().U(Flaeche));
        _ebene = verbindung.Neu(AufEbene);
        verbindung.Sende(zubehoer.Ebenen, 0,
            new Schreiber().U(_ebene).U(Flaeche).U(form.Ausgabe).U(ObersteEbene).S(form.Name));
        var vollflaechig = form is { Breite: 0, Hoehe: 0 };
        verbindung.Sende(_ebene, 1, new Schreiber().U(vollflaechig ? AlleRaender : Oben | Links));
        verbindung.Sende(_ebene, 0, new Schreiber().I(form.Breite).I(form.Hoehe));
        verbindung.Sende(_ebene, 2, new Schreiber().I(-1)); // Ränder zählen ab der Ausgabe, auch über Leisten
        verbindung.Sende(_ebene, 3, new Schreiber().I(form.Oben).I(0).I(0).I(form.Links));
        verbindung.Sende(_ebene, 4, new Schreiber().U(0)); // kein Tastaturfokus

        if (form.Eingabe != 0)
        {
            verbindung.Sende(Flaeche, 5, new Schreiber().U(form.Eingabe));
        }

        verbindung.Sende(Flaeche, 6);
    }

    public uint Flaeche { get; private set; }

    public uint Ausgabe { get; }

    /// <summary>Vom Compositor zugewiesene Größe in logischen Punkten.</summary>
    public (int Breite, int Hoehe) Groesse { get; private set; }

    public bool Konfiguriert { get; private set; }

    /// <summary>Versetzt die Fläche; ruft angewendet, sobald das Bild an der neuen Stelle dargestellt ist.</summary>
    public void Rand(int oben, int links, Action angewendet)
    {
        var verbindung = _zubehoer.Verbindung;
        verbindung.Sende(_ebene, 3, new Schreiber().I(oben).I(0).I(0).I(links));
        var antwort = verbindung.Neu((_, _) => angewendet());
        verbindung.Sende(Flaeche, 3, new Schreiber().U(antwort));
        verbindung.Sende(Flaeche, 6);
    }

    /// <summary>Neue Größe und Lage; gilt mit dem nächsten Bild der Fläche.</summary>
    public void Bemesse(int breite, int hoehe, int oben, int links)
    {
        _zubehoer.Verbindung.Sende(_ebene, 0, new Schreiber().I(breite).I(hoehe));
        _zubehoer.Verbindung.Sende(_ebene, 3, new Schreiber().I(oben).I(0).I(0).I(links));
    }

    /// <summary>Bildet die Fläche durchsichtig ab; ruft fertig, wenn das Bild dargestellt ist.</summary>
    public void FuelleDurchsichtig(Action? fertig = null)
    {
        var verbindung = _zubehoer.Verbindung;
        var (breite, hoehe) = Groesse;

        if (Flaeche == 0 || breite <= 0 || hoehe <= 0)
        {
            return;
        }

        _ausschnitt = verbindung.Neu();
        verbindung.Sende(_zubehoer.Sichtfenster, 1, new Schreiber().U(_ausschnitt).U(Flaeche));
        verbindung.Sende(_ausschnitt, 2, new Schreiber().I(breite).I(hoehe));
        verbindung.Sende(Flaeche, 1, new Schreiber().U(_zubehoer.DurchsichtigerPunkt()).I(0).I(0));
        verbindung.Sende(Flaeche, 2, new Schreiber().I(0).I(0).I(int.MaxValue).I(int.MaxValue));

        if (fertig is not null)
        {
            var antwort = verbindung.Neu((_, _) => fertig());
            verbindung.Sende(Flaeche, 3, new Schreiber().U(antwort));
        }

        verbindung.Sende(Flaeche, 6);
    }

    public void Zerstoere()
    {
        if (Flaeche == 0)
        {
            return;
        }

        if (_ausschnitt != 0)
        {
            Gib(_ausschnitt, 0);
        }

        Gib(_ebene, 7);
        Gib(Flaeche, 0);
        (Flaeche, _ebene, _ausschnitt) = (0, 0, 0);
    }

    private void Gib(uint nummer, ushort opcode)
    {
        _zubehoer.Verbindung.Sende(nummer, opcode);
        _zubehoer.Verbindung.Vergiss(nummer);
    }

    // configure(0), closed(1)
    private void AufEbene(ushort opcode, Leser leser)
    {
        if (opcode == 1)
        {
            Zerstoere();
            _geschlossen?.Invoke();
            return;
        }

        var serial = leser.U();
        Groesse = (leser.I(), leser.I());
        _zubehoer.Verbindung.Sende(_ebene, 6, new Schreiber().U(serial));

        if (!Konfiguriert)
        {
            Konfiguriert = true;
            _bereit(this);
        }
    }
}
