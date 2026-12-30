using EmojiFeld.Kern;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Anwendung;

/// <summary>Die Größe des Feldes: am Griff ziehen, zoomen, zurück zum Standard, merken.</summary>
internal sealed class Groessenwahl(
    Feldsitzung sitzung,
    Feldbuehne buehne,
    IGroessenspeicher speicher,
    IFeldanzeige anzeige,
    Feldmass standard,
    bool aenderbar,
    TimeProvider uhr)
{
    private static readonly TimeSpan Doppelklickfrist = TimeSpan.FromMilliseconds(400);
    private const double Zugschwelle = 8; // weiter bewegt: gezogen, nicht geklickt

    // Was gemerkt ist. Gezeigt wird es eingepasst in den Bildschirm, gemerkt bleibt es unverkürzt.
    private Groesse _wunsch = new();
    private Rastermass? _zug; // gesetzt, solange gezogen wird: das Raster beim Druck
    private bool _gezogen;
    private long? _geklickt;

    public void Lade()
    {
        if (aenderbar)
        {
            _wunsch = speicher.Lade();
            Passe();
        }
    }

    /// <summary>Vor dem Öffnen: der Bildschirm kann ein anderer sein als beim letzten Mal.</summary>
    public void BeimOeffnen()
    {
        Lasse(); // das Feld ging mitten im Ziehen zu
        _geklickt = null; // ein Doppelklick reicht nicht über das Schließen
        Passe();
    }

    public void Zoome(int schritte)
    {
        NimmGehaltenesTastenbild();
        var zoom = Groessenregeln.Zoom(sitzung.Mass, schritte, anzeige.Bildschirm);

        if (zoom != sitzung.Mass.Zoom)
        {
            Merke(_wunsch with { Zoom = Abweichend(zoom, standard.Zoom) });
        }
    }

    public void Standard()
    {
        NimmGehaltenesTastenbild();
        _zug = null;
        Merke(new Groesse());
    }

    // x, y in den Maßen des Feldes (bei 100 %).
    public bool Trifft(double x, double y) =>
        aenderbar && sitzung is { Offen: true, Blatt: null } && sitzung.Mass.Grifffeld.Enthaelt(x, y);

    /// <returns>Ob gezogen wird; ein Doppelklick stellt stattdessen den Standard her.</returns>
    public bool Greife()
    {
        if (_geklickt is { } zuvor && uhr.GetElapsedTime(zuvor) < Doppelklickfrist)
        {
            _geklickt = null;
            Standard();
            return false;
        }

        _zug = sitzung.Mass.Raster;
        _gezogen = false;
        return true;
    }

    // Weg seit dem Druck in Bildpunkten des Bildschirms: eine Spalte bzw. Zeile je Zellenbreite.
    public void Ziehe(double wegX, double wegY)
    {
        if (_zug is not { } start)
        {
            return;
        }

        _gezogen |= Math.Abs(wegX) + Math.Abs(wegY) > Zugschwelle;
        var zelle = sitzung.Mass.Zelle * sitzung.Mass.Zoom / 100.0;
        var gewuenscht = new Rastermass(
            start.Spalten + (int)Math.Round(wegX / zelle), start.Zeilen + (int)Math.Round(wegY / zelle));
        var raster = gewuenscht == start
            ? start
            : Groessenregeln.Raster(standard, sitzung.Mass, gewuenscht, anzeige.Bildschirm);
        buehne.Bemesse(sitzung.Mass with { Raster = raster });
    }

    public void Lasse()
    {
        if (_zug is not { } start)
        {
            return;
        }

        _zug = null;
        // Auch ein Zug, der nichts geändert hat, ist kein Klick: sonst löschte das Nachfassen das Gemerkte.
        _geklickt = _gezogen ? null : uhr.GetTimestamp();
        var raster = sitzung.Mass.Raster;

        if (raster == start)
        {
            return;
        }

        // Nur was sich geändert hat: was der Bildschirm gerade kürzt, bleibt so gemerkt, wie es war.
        Merke(_wunsch with
        {
            Spalten = raster.Spalten == start.Spalten ? _wunsch.Spalten : Abweichend(raster.Spalten, standard.Raster.Spalten),
            Zeilen = raster.Zeilen == start.Zeilen ? _wunsch.Zeilen : Abweichend(raster.Zeilen, standard.Raster.Zeilen),
        });
    }

    // Wer mit gehaltenem Strg die Größe ändert, will das Raster sehen, nicht die Tasten darüber.
    private void NimmGehaltenesTastenbild()
    {
        if (sitzung.Blatt is Tastenbild { Gehalten: true })
        {
            buehne.Raeume();
        }
    }

    private void Merke(Groesse wunsch)
    {
        _wunsch = wunsch;
        speicher.Speichere(wunsch);
        Passe();
    }

    private void Passe() => buehne.Bemesse(Groessenregeln.Passe(standard, _wunsch, anzeige.Bildschirm));

    private static int? Abweichend(int wert, int sonst) => wert == sonst ? null : wert;
}
