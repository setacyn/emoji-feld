using EmojiFeld.Anwendung.Ablaeufe;
using EmojiFeld.Kern.Ablaeufe;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Anwendung;

/// <summary>Woher die Abläufe kommen, was freigegeben ist und wo sie gezeigt werden.</summary>
internal sealed record Ablaufwege(
    IAblaufinhalt Inhalt, IFreigaben Freigaben, IZielerkennung Ziel, IFeldzeichner Zeichner, IFeldanzeige Anzeige);

/// <summary>
/// Abläufe aus Sicht des Feldes: Vorschau und Freigabe, Start, die Laufanzeige am Cursor und warum ein Lauf
/// endete. Ohne Freigabe für genau diesen Inhalt und dieses Programm wird nie etwas gesendet.
/// </summary>
internal sealed class Ablaufbedienung
{
    /// <summary>So lange steht eine Vorschau mindestens, ehe sie sich bestätigen lässt.</summary>
    private static readonly TimeSpan Bestaetigfrist = TimeSpan.FromMilliseconds(500);

    private static readonly TimeSpan Meldedauer = TimeSpan.FromMilliseconds(2500);

    private readonly Feldsitzung _sitzung;
    private readonly Feldbuehne _buehne;
    private readonly Schliessen _schliessen;
    private readonly Ablaufwege _wege;
    private readonly Feldeinstellungen _einstellungen;
    private readonly TimeProvider _uhr;
    private Laufanzeige? _gemalt;
    private long? _meldungSeit;
    private long _vorschauSeit;
    private bool _stumm;

    public Ablaufbedienung(
        Feldsitzung sitzung, Feldbuehne buehne, Schliessen schliessen, Ablauflauf lauf, Ablaufwege wege,
        Feldeinstellungen einstellungen, TimeProvider uhr)
    {
        (_sitzung, _buehne, _schliessen, Lauf, _wege, _einstellungen, _uhr) =
            (sitzung, buehne, schliessen, lauf, wege, einstellungen, uhr);
        lauf.Beendet += Melde;
    }

    public Ablauflauf Lauf { get; }

    /// <summary>Zeit bis zum nächsten fälligen <see cref="Takt"/>.</summary>
    public TimeSpan? Wartezeit
    {
        get
        {
            var lauf = Lauf.Wartezeit;

            if (_meldungSeit is not { } seit)
            {
                return lauf;
            }

            var rest = Meldedauer - _uhr.GetElapsedTime(seit);
            var meldung = rest > TimeSpan.Zero ? rest : TimeSpan.Zero;
            return lauf < meldung ? lauf : meldung;
        }
    }

    /// <summary>Taste, Enter oder Klick auf den Eintrag: freigegeben läuft er, sonst wird er gezeigt.</summary>
    public void Ausfuehren(Baustein baustein)
    {
        if (Lies(baustein) is not { } ablauf)
        {
            return;
        }

        if (IstFreigegeben(baustein, ablauf, _wege.Ziel.Aktuell))
        {
            Starte(baustein, ablauf);
        }
        else
        {
            Zeige(baustein, ablauf);
        }
    }

    /// <summary>Alle Schritte zeigen.</summary>
    public void Zeige(Baustein baustein)
    {
        if (Lies(baustein) is { } ablauf)
        {
            Zeige(baustein, ablauf);
        }
    }

    /// <summary>„Freigeben und starten“: erst nach einer halben Sekunde und wenn das Ende zu sehen war.</summary>
    public void Bestaetige()
    {
        if (_sitzung.Blatt is not Ablaufvorschau { EndeGesehen: true } vorschau
            || _uhr.GetElapsedTime(_vorschauSeit) < Bestaetigfrist)
        {
            return;
        }

        if (_wege.Ziel.Aktuell != vorschau.Ziel)
        {
            Zeige(vorschau.Baustein, vorschau.Ablauf); // das gezeigte Ziel gilt nicht mehr
            return;
        }

        if (vorschau.Ziel.Programm is { } programm)
        {
            _wege.Freigaben.Erteile(vorschau.Baustein.Schluessel, vorschau.Ablauf.Abdruck, programm);
        }

        Starte(vorschau.Baustein, vorschau.Ablauf);
    }

    /// <returns>Ob er jetzt ohne Vorschau laufen dürfte, oder warum er sich nicht lesen lässt.</returns>
    public (string? Fehler, bool Freigegeben) Pruefe(Baustein baustein)
    {
        var gelesen = _wege.Inhalt.LiesAblauf(baustein);
        return gelesen.Ok
            ? (null, IstFreigegeben(baustein, Mit(baustein, gelesen.Wert), _wege.Ziel.Aktuell))
            : (gelesen.Fehler, false);
    }

    public Ablaufpunkte Punkte(Baustein baustein)
    {
        var stopp = baustein.Angaben.Stopp
            ?? (_wege.Inhalt.LiesAblauf(baustein) is { Ok: true } gelesen ? gelesen.Wert.Stopp : Stoppart.Taste);
        return new Ablaufpunkte(stopp, _wege.Freigaben.Erteilt(baustein.Schluessel));
    }

    public void Entziehe(Baustein baustein) => _wege.Freigaben.Entziehe(baustein.Schluessel);

    public void Takt()
    {
        Lauf.Takt();

        if (_meldungSeit is { } seit && _uhr.GetElapsedTime(seit) >= Meldedauer)
        {
            Verbirg();
        }

        Male();
    }

    /// <summary>Ein neues Textfeld: KWin hat die Fläche versteckt, die Anzeige muss neu hin.</summary>
    public void FeldNeu()
    {
        _gemalt = null;
        Lauf.FeldNeu();
    }

    public void NeuZeichnen() => _gemalt = null;

    /// <summary>Vor allem, was die Fläche selbst braucht: eine noch stehende Meldung geht.</summary>
    public void RaeumeMeldung()
    {
        if (_meldungSeit is not null)
        {
            Verbirg();
        }
    }

    /// <returns>Ob der Klick einem laufenden Ablauf galt.</returns>
    public bool Klick() => Lauf.Stoppe(Stoppgrund.Klick);

    /// <summary>Nach einem unerwarteten Fehler: anhalten, ohne zu zeichnen.</summary>
    public void Verwirf()
    {
        _stumm = true;
        Lauf.Stoppe(Stoppgrund.Fehler);
        _stumm = false;
        Vergiss();
    }

    private Ablauf? Lies(Baustein baustein)
    {
        var gelesen = _wege.Inhalt.LiesAblauf(baustein);

        if (gelesen.Ok)
        {
            return Mit(baustein, gelesen.Wert);
        }

        _buehne.Melde(gelesen.Fehler);
        return null;
    }

    // Was am Zahnrad eingestellt ist, geht der Datei vor; es zählt damit auch für die Freigabe.
    private static Ablauf Mit(Baustein baustein, Ablauf ablauf) =>
        baustein.Angaben.Stopp is { } stopp ? ablauf with { Stopp = stopp } : ablauf;

    private bool IstFreigegeben(Baustein baustein, Ablauf ablauf, Ziel ziel) =>
        ziel.Programm is { } programm && _wege.Freigaben.Gilt(baustein.Schluessel, ablauf.Abdruck, programm);

    private void Zeige(Baustein baustein, Ablauf ablauf)
    {
        var ziel = _wege.Ziel.Aktuell;
        var zeilen = Ablaufbeschreibung.Von(ablauf, ziel, _einstellungen.AblaufHoechstdauer)
            .SelectMany(z => _wege.Zeichner.UmbrecheGenau(z.Text).Select(teil => z with { Text = teil }))
            .ToList();
        _buehne.Zeige(new Ablaufvorschau(
            baustein, ablauf, ziel, IstFreigegeben(baustein, ablauf, ziel), zeilen, _wege.Zeichner.Vorschauzeilen));
        _vorschauSeit = _uhr.GetTimestamp();
    }

    private void Starte(Baustein baustein, Ablauf ablauf)
    {
        if (!_sitzung.Textfeld || _sitzung.Passwort)
        {
            return;
        }

        _schliessen.Ausfuehren();
        _sitzung.Nachricht = null;
        Vergiss();
        Lauf.Starte(ablauf, baustein.Name);
        Male();
    }

    // Die Laufanzeige liegt, wo sonst das Feld liegt; neu gemalt wird nur, was sich geändert hat.
    private void Male()
    {
        if (Lauf.Stand is not { } stand || _sitzung.Offen || !_sitzung.Textfeld)
        {
            return;
        }

        var anzeige = new Laufanzeige(
            $"● läuft · {stand.Name} · Runde {stand.Runde}",
            stand.Stopp == Stoppart.Esc ? "Esc = Stopp" : "Taste = Stopp");

        if (anzeige != _gemalt)
        {
            Zeige(anzeige);
        }
    }

    private void Zeige(Laufanzeige anzeige)
    {
        _gemalt = anzeige;
        _wege.Anzeige.Zeige(_wege.Zeichner.ZeichneLauf(anzeige, _wege.Anzeige.Skalierung));
    }

    // Was auf der Fläche stand, gilt nicht mehr.
    private void Vergiss()
    {
        _gemalt = null;
        _meldungSeit = null;
    }

    private void Verbirg()
    {
        Vergiss();

        if (!_sitzung.Offen)
        {
            _wege.Anzeige.Verbirg();
        }
    }

    // Wer selbst gestoppt hat, braucht keine Meldung. Alles andere steht kurz am Cursor, und ohne Textfeld
    // beim nächsten Öffnen in der Fußzeile.
    private void Melde(Stoppgrund grund)
    {
        // Nach einem Fehler wird nicht gezeichnet: der Grund steht beim nächsten Öffnen in der Fußzeile.
        if (_stumm)
        {
            _sitzung.Nachricht = Wortlaut(grund);
            return;
        }

        if (Wortlaut(grund) is not { } text)
        {
            Verbirg();
        }
        else if (_sitzung is { Textfeld: true, Passwort: false, Offen: false })
        {
            Zeige(new Laufanzeige("■ " + text, string.Empty));
            _meldungSeit = _uhr.GetTimestamp();
        }
        else
        {
            _sitzung.Nachricht = text;
            Verbirg();
        }
    }

    private static string? Wortlaut(Stoppgrund grund)
    {
        var warum = grund switch
        {
            Stoppgrund.Fensterwechsel => "anderes Fenster",
            Stoppgrund.Textfeld => "Textfeld weg",
            Stoppgrund.Feldwechsel => "anderes Feld",
            Stoppgrund.Kennwortfeld => "Kennwortfeld",
            Stoppgrund.Hoechstdauer => "Höchstdauer erreicht",
            Stoppgrund.KeinStoppweg => "kein Stopp-Weg",
            Stoppgrund.TastenGehalten => "Tasten noch gedrückt",
            Stoppgrund.TasteUnbekannt => "eine Taste gibt es auf dieser Tastatur nicht",
            Stoppgrund.Unruhe => "das Programm kommt nicht zur Ruhe",
            Stoppgrund.Fehler => "unerwarteter Fehler",
            _ => null,
        };
        return warum is null ? null : "Ablauf beendet: " + warum;
    }
}
