using System.Globalization;

namespace EmojiFeld.Kern.Ablaeufe;

/// <summary>Warum ein Lauf zu Ende ist.</summary>
public enum Stoppgrund
{
    Fertig,

    /// <summary>Eine Taste von Hand.</summary>
    Taste,

    /// <summary>Ein Klick auf die Laufanzeige.</summary>
    Klick,

    /// <summary>Win+., „stopp“, „einsetzen“ oder das Ende des Dienstes.</summary>
    Befehl,
    Fensterwechsel,

    /// <summary>Es gibt kein Textfeld mehr.</summary>
    Textfeld,

    /// <summary>Der Cursor steht in einem anderen Feld.</summary>
    Feldwechsel,
    Kennwortfeld,
    Hoechstdauer,
    KeinStoppweg,

    /// <summary>Vor dem Start wurden nicht alle Tasten losgelassen.</summary>
    TastenGehalten,

    /// <summary>Die Tastatur hat eine der Tasten nicht.</summary>
    TasteUnbekannt,

    /// <summary>Das Programm meldet nach einer Taste über eine Sekunde lang Änderungen.</summary>
    Unruhe,
    Fehler,
}

/// <param name="NachTaste">Ruhe nach jeder Taste.</param>
/// <param name="Hoechstdauer">Danach endet jeder Lauf; null Dauer: keine Grenze.</param>
public sealed record Laufregeln(TimeSpan NachTaste, TimeSpan Hoechstdauer);

/// <summary>Was vor einem Schritt über die Umgebung gelten muss.</summary>
public readonly record struct Umgebung(bool Scharf, bool TastenFrei, bool Feld, bool GleichesZiel);

/// <summary>Was jetzt ans Programm geht.</summary>
public abstract record Handlung;

public sealed record Schreibe(string Text) : Handlung;

public sealed record Druecke(Ablauftaste Taste) : Handlung;

/// <summary>
/// Der Lauf eines Ablaufs als Zustandsmaschine: wartet auf den Stopp-Weg und losgelassene Tasten, gibt dann je
/// Aufruf höchstens einen Schritt heraus und ruht nach jeder Taste. Sie misst nichts selbst: die Zeit kommt mit
/// jedem Aufruf, als Abstand zu einem beliebigen festen Anfang.
/// </summary>
public sealed class Ablaufmaschine(Ablauf ablauf, Laufregeln regeln, bool zielBekannt, TimeSpan beginn)
{
    public static readonly TimeSpan Startfrist = TimeSpan.FromSeconds(2);
    public static readonly TimeSpan Unruhefrist = TimeSpan.FromSeconds(1);
    public static readonly TimeSpan Rundenabstand = TimeSpan.FromMilliseconds(100);

    private TimeSpan? _laeuftSeit;
    private TimeSpan? _taste; // gesetzt, solange nach einer Taste geruht wird
    private TimeSpan _meldung; // die letzte Meldung des Feldes
    private TimeSpan _frei; // der nächste Schritt nicht davor
    private TimeSpan _rundenbeginn;
    private int _schritt;
    private int _mal;
    private int _stelle;

    public Stoppgrund? Ende { get; private set; }

    public int Runde { get; private set; } = 1;

    private bool LetzteRunde => ablauf.Runden != Ablauf.Endlos && Runde >= ablauf.Runden;

    // Alles ist hinaus; was danach geschieht, ist kein Abbruch mehr.
    private bool Getan => LetzteRunde && _schritt >= ablauf.Schritte.Count;

    /// <returns>Was jetzt zu senden ist; nichts, wenn nichts fällig oder der Lauf vorbei ist.</returns>
    public Handlung? Weiter(TimeSpan jetzt, Umgebung umgebung)
    {
        if (Ende is not null || !Gestartet(jetzt, umgebung) || Abgelaufen(jetzt) || Ruht(jetzt))
        {
            return null;
        }

        if (Getan && jetzt >= _frei)
        {
            Ende = Stoppgrund.Fertig;
            return null;
        }

        return Gefahrlos(umgebung) && jetzt >= _frei ? Naechste(jetzt) : null;
    }

    /// <summary>So lange bis zum nächsten Schritt oder bis eine Frist abläuft.</summary>
    public TimeSpan? Wartezeit(TimeSpan jetzt)
    {
        if (Ende is not null)
        {
            return null;
        }

        var faellig = _laeuftSeit is null ? beginn + Startfrist : _frei;

        if (_taste is { } taste)
        {
            faellig = Spaeter(faellig, Ruheende(taste));
        }

        if (_laeuftSeit is { } seit && regeln.Hoechstdauer > TimeSpan.Zero && seit + regeln.Hoechstdauer < faellig)
        {
            faellig = seit + regeln.Hoechstdauer;
        }

        return faellig > jetzt ? faellig - jetzt : TimeSpan.Zero;
    }

    public void Stoppe(Stoppgrund grund) => Ende ??= grund;

    /// <summary>Eine von Hand gedrückte Taste; eigene Tasten des Laufs kommen hier nie an.</summary>
    /// <returns>Ob sie verschluckt wird: dann hat sie den Lauf gestoppt.</returns>
    public bool NimmTaste(bool esc)
    {
        if (Ende is not null || (ablauf.Stopp == Bausteine.Stoppart.Esc && !esc))
        {
            return false;
        }

        Stoppe(Stoppgrund.Taste);
        return true;
    }

    /// <summary>Das Feld meldet sich (etwa mit seinem Inhaltstyp): die Ruhezeit zählt ab hier neu.</summary>
    public void FeldGemeldet(TimeSpan jetzt)
    {
        _meldung = jetzt;

        if (_taste is { } taste && Ruheende(taste) - taste > Unruhefrist)
        {
            Verliere(Stoppgrund.Unruhe);
        }
    }

    /// <summary>Ein neues Textfeld: nur kurz nach einer eigenen Taste und im selben Fenster erwartet.</summary>
    public void FeldNeu(TimeSpan jetzt) => Wechsel(jetzt, zielBekannt, Stoppgrund.Feldwechsel);

    /// <summary>Das Textfeld ist weg; ohne Fensterliste ist jeder Verlust einer zu viel.</summary>
    public void FeldVerloren(TimeSpan jetzt)
    {
        if (!zielBekannt || !Erwartet(jetzt))
        {
            Verliere(Stoppgrund.Textfeld);
        }
    }

    /// <summary>Das Programm hat das Feld zurückgesetzt oder seine Art geändert.</summary>
    public void FeldGeaendert(TimeSpan jetzt) => Wechsel(jetzt, erlaubt: true, Stoppgrund.Feldwechsel);

    public void Kennwortfeld() => Verliere(Stoppgrund.Kennwortfeld);

    private void Wechsel(TimeSpan jetzt, bool erlaubt, Stoppgrund grund)
    {
        if (erlaubt && Erwartet(jetzt))
        {
            FeldGemeldet(jetzt);
        }
        else
        {
            Verliere(grund);
        }
    }

    private bool Erwartet(TimeSpan jetzt) => _taste is { } taste && jetzt < Ruheende(taste);

    private void Verliere(Stoppgrund grund) => Stoppe(Getan ? Stoppgrund.Fertig : grund);

    private TimeSpan Ruheende(TimeSpan taste) => Spaeter(taste, _meldung) + regeln.NachTaste;

    private bool Ruht(TimeSpan jetzt)
    {
        if (_taste is { } taste && jetzt < Ruheende(taste))
        {
            return true;
        }

        _taste = null;
        return false;
    }

    // Kein Stopp-Weg, kein Lauf; und losgeschickt wird erst, wenn die auslösenden Tasten oben sind.
    private bool Gestartet(TimeSpan jetzt, Umgebung umgebung)
    {
        if (_laeuftSeit is not null)
        {
            return true;
        }

        if (umgebung is { Scharf: true, TastenFrei: true })
        {
            _laeuftSeit = jetzt;
            _rundenbeginn = jetzt;
            return true;
        }

        if (jetzt - beginn >= Startfrist)
        {
            Stoppe(umgebung.Scharf ? Stoppgrund.TastenGehalten : Stoppgrund.KeinStoppweg);
        }

        return false;
    }

    private bool Abgelaufen(TimeSpan jetzt)
    {
        if (regeln.Hoechstdauer <= TimeSpan.Zero || jetzt - _laeuftSeit!.Value < regeln.Hoechstdauer)
        {
            return false;
        }

        Verliere(Stoppgrund.Hoechstdauer);
        return true;
    }

    // Vor jedem Schritt: Feld, Stopp-Weg und Fenster. Ohne Feld fehlt auch der Griff; gemeldet wird dann das Feld.
    private bool Gefahrlos(Umgebung umgebung)
    {
        Stoppgrund? grund = umgebung switch
        {
            { Feld: false } => Stoppgrund.Textfeld,
            { Scharf: false } => Stoppgrund.KeinStoppweg,
            { GleichesZiel: false } => Stoppgrund.Fensterwechsel,
            _ => null,
        };

        if (grund is { } halt)
        {
            Verliere(halt);
        }

        return grund is null;
    }

    private Handlung? Naechste(TimeSpan jetzt)
    {
        if (_schritt >= ablauf.Schritte.Count)
        {
            NeueRunde(jetzt);
            return null;
        }

        switch (ablauf.Schritte[_schritt])
        {
            case Textschritt { TaktMs: 0 } text:
                Vor();
                return new Schreibe(text.Text);
            case Textschritt text:
                return new Schreibe(Zeichen(text, jetzt));
            case Tastenschritt taste:
                _taste = jetzt;

                if (++_mal >= taste.Mal)
                {
                    Vor();
                }

                return new Druecke(taste.Taste);
            case Pausenschritt pause:
                _frei = jetzt + TimeSpan.FromMilliseconds(pause.Ms);
                Vor();
                return null;
            default:
                throw new InvalidOperationException("Unbekannter Schritt.");
        }
    }

    // Ein sichtbares Zeichen: eine Emoji-Verbindung bleibt ganz.
    private string Zeichen(Textschritt text, TimeSpan jetzt)
    {
        var laenge = StringInfo.GetNextTextElementLength(text.Text.AsSpan(_stelle));
        var zeichen = text.Text.Substring(_stelle, laenge);
        _stelle += laenge;
        _frei = jetzt + TimeSpan.FromMilliseconds(text.TaktMs);

        if (_stelle >= text.Text.Length)
        {
            Vor();
        }

        return zeichen;
    }

    private void Vor()
    {
        _schritt++;
        _mal = 0;
        _stelle = 0;
    }

    // Auch ein Ablauf ohne Pause dreht höchstens zehnmal je Sekunde.
    private void NeueRunde(TimeSpan jetzt)
    {
        if (jetzt < _rundenbeginn + Rundenabstand)
        {
            _frei = _rundenbeginn + Rundenabstand;
            return;
        }

        Runde = Runde < int.MaxValue ? Runde + 1 : Runde;
        _schritt = 0;
        _rundenbeginn = jetzt;
    }

    private static TimeSpan Spaeter(TimeSpan eins, TimeSpan zwei) => eins > zwei ? eins : zwei;
}
