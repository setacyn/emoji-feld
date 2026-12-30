using EmojiFeld.Kern.Ablaeufe;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Anwendung.Ablaeufe;

/// <summary>Was gerade läuft.</summary>
public sealed record Laufstand(string Name, int Runde, Stoppart Stopp);

/// <summary>
/// Führt einen Ablauf an den Ports: sammelt, was die Maschine über die Umgebung wissen muss, und sendet je
/// <see cref="Takt"/> höchstens einen Schritt. Es schläft nie.
/// </summary>
public sealed class Ablauflauf(
    IAblaufausgabe ausgabe, IStoppweg stoppweg, IZielerkennung ziel, Laufregeln regeln, TimeProvider uhr)
{
    /// <summary>
    /// So kurz nach einem Abbruch startet nichts: eine Maustaste schickt erst Zusatztasten (die stoppen) und
    /// dann ihren Befehl.
    /// </summary>
    public static readonly TimeSpan Startsperre = TimeSpan.FromMilliseconds(500);

    private readonly long _ursprung = uhr.GetTimestamp();
    private Lauf? _lauf;
    private TimeSpan? _gestoppt;

    /// <summary>Ein Lauf ist zu Ende, mit seinem Grund.</summary>
    public event Action<Stoppgrund>? Beendet;

    public bool Aktiv => _lauf is not null;

    public Laufstand? Stand => _lauf is { } lauf ? new(lauf.Name, lauf.Maschine.Runde, lauf.Ablauf.Stopp) : null;

    public bool KuerzlichGestoppt => _gestoppt is { } zuletzt && Jetzt - zuletzt < Startsperre;

    /// <summary>Zeit bis zum nächsten fälligen <see cref="Takt"/>.</summary>
    public TimeSpan? Wartezeit => _lauf?.Maschine.Wartezeit(Jetzt);

    private TimeSpan Jetzt => uhr.GetElapsedTime(_ursprung);

    /// <summary>Der Aufrufer hat geprüft: ein Textfeld ist da und kein Kennwortfeld.</summary>
    public void Starte(Ablauf ablauf, string name)
    {
        var start = ziel.Aktuell;
        var ruhe = regeln.NachTaste > ausgabe.Mindestruhe ? regeln.NachTaste : ausgabe.Mindestruhe;
        var maschine = new Ablaufmaschine(ablauf, regeln with { NachTaste = ruhe }, start.Programm is not null, Jetzt);
        _lauf = new Lauf(maschine, ablauf, name, start);
        stoppweg.Sichere();
    }

    public void Takt()
    {
        if (_lauf is not { } lauf)
        {
            return;
        }

        PruefeTasten(lauf);
        var umgebung = new Umgebung(stoppweg.Scharf, stoppweg.TastenFrei, lauf.Feld, GleichesZiel(lauf.Start));

        switch (lauf.Maschine.Weiter(Jetzt, umgebung))
        {
            case Schreibe schreibe:
                ausgabe.Schreibe(schreibe.Text);
                break;
            // Die Belegung kann mitten im Lauf wechseln: nie eine Taste auslassen und dann weitermachen.
            case Druecke druecke when !ausgabe.Kann(druecke.Taste):
                lauf.Maschine.Stoppe(Stoppgrund.TasteUnbekannt);
                break;
            case Druecke druecke:
                ausgabe.Druecke(druecke.Taste);
                break;
        }

        Schliesse();
    }

    /// <returns>Ob etwas lief.</returns>
    public bool Stoppe(Stoppgrund grund)
    {
        if (_lauf is null)
        {
            return false;
        }

        _lauf.Maschine.Stoppe(grund);
        Schliesse();
        return true;
    }

    /// <returns>Ob die Taste verschluckt wird.</returns>
    public bool NimmTaste(bool esc)
    {
        var verschluckt = _lauf?.Maschine.NimmTaste(esc) == true;
        Schliesse();
        return verschluckt;
    }

    public void FeldNeu()
    {
        if (_lauf is { } lauf)
        {
            lauf.Feld = true;
            lauf.Maschine.FeldNeu(Jetzt);
            Schliesse();
        }
    }

    public void FeldVerloren()
    {
        if (_lauf is { } lauf)
        {
            lauf.Feld = false;
            lauf.Maschine.FeldVerloren(Jetzt);
            Schliesse();
        }
    }

    /// <summary>Das Feld hat seine Art genannt, und es ist kein Kennwortfeld.</summary>
    public void FeldGemeldet()
    {
        _lauf?.Maschine.FeldGemeldet(Jetzt);
        Schliesse();

        // Mit einem neuen Feld ist der Stopp-Weg verfallen. Erst jetzt neu: nie in ein Kennwortfeld greifen.
        if (_lauf is not null)
        {
            stoppweg.Sichere();
        }
    }

    public void FeldGeaendert()
    {
        _lauf?.Maschine.FeldGeaendert(Jetzt);
        Schliesse();
    }

    public void Kennwortfeld()
    {
        _lauf?.Maschine.Kennwortfeld();
        Schliesse();
    }

    // Vor dem ersten Schritt: eine Taste, die es hier nicht gibt, lässt den ganzen Ablauf aus.
    private void PruefeTasten(Lauf lauf)
    {
        if (lauf.TastenGeprueft || !stoppweg.Scharf)
        {
            return;
        }

        lauf.TastenGeprueft = true;

        if (lauf.Ablauf.Schritte.OfType<Tastenschritt>().Any(s => !ausgabe.Kann(s.Taste)))
        {
            lauf.Maschine.Stoppe(Stoppgrund.TasteUnbekannt);
        }
    }

    // Ohne Fensterliste ist „dasselbe Fenster“ nicht prüfbar; dafür stoppt jeder Feldverlust.
    private bool GleichesZiel(Ziel start)
    {
        if (start.Programm is null)
        {
            return true;
        }

        var jetzt = ziel.Aktuell;
        return jetzt.Fenster == start.Fenster && jetzt.Programm == start.Programm;
    }

    private void Schliesse()
    {
        if (_lauf?.Maschine.Ende is not { } grund)
        {
            return;
        }

        _lauf = null;

        if (grund != Stoppgrund.Fertig)
        {
            _gestoppt = Jetzt;
        }

        stoppweg.GibFrei();
        Beendet?.Invoke(grund);
    }

    private sealed class Lauf(Ablaufmaschine maschine, Ablauf ablauf, string name, Ziel start)
    {
        public Ablaufmaschine Maschine => maschine;

        public Ablauf Ablauf => ablauf;

        public string Name => name;

        public Ziel Start => start;

        public bool Feld { get; set; } = true;

        public bool TastenGeprueft { get; set; }
    }
}
