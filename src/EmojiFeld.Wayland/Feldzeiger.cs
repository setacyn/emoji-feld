using EmojiFeld.Anwendung;

namespace EmojiFeld.Wayland;

/// <summary>
/// Die Maus auf dem Feld: Klick, Rechtsklick, Rad und das Ziehen an der Kopfleiste. In der Kopfleiste
/// zählt ein Klick erst beim Loslassen, damit er vom Ziehen zu unterscheiden ist.
/// </summary>
internal sealed class Feldzeiger(Verbindung verbindung, Feldflaeche flaeche, IEingabeereignisse an)
{
    private const uint LinkeMaustaste = 0x110;
    private const uint RechteMaustaste = 0x111;
    private const uint FormPfeil = 1;
    private const uint FormVerschieben = 13;
    private const double Zugschwelle = 8;
    private const double WegJeRadraste = 15;

    private uint _form;
    private uint _serial;
    private bool _drauf;
    private double _x;
    private double _y;
    private double _rad;
    private (double X, double Y)? _griff; // gedrückt in der Kopfleiste
    private bool _zieht;

    public void Binde(uint sitz, uint formen)
    {
        var zeiger = verbindung.Neu(Auf);
        verbindung.Sende(sitz, 0, new Schreiber().U(zeiger));

        if (formen != 0)
        {
            _form = verbindung.Neu();
            verbindung.Sende(formen, 1, new Schreiber().U(_form).U(zeiger));
        }
    }

    public void Verlasse()
    {
        _drauf = false;
        _rad = 0;
    }

    private void Auf(ushort opcode, Leser leser)
    {
        switch (opcode)
        {
            case 0:
                _serial = leser.U();
                Betritt(leser.U(), leser.Fix(), leser.Fix());
                break;
            case 1:
                Verlasse();
                break;
            case 2:
                leser.U();
                Bewegt(leser.Fix(), leser.Fix());
                break;
            case 3:
                leser.U();
                leser.U();
                Taste(leser.U(), leser.U());
                break;
            case 4:
                leser.U();

                if (leser.U() == 0)
                {
                    Gerollt(leser.Fix());
                }

                break;
        }
    }

    private void Betritt(uint ziel, double x, double y)
    {
        _drauf = ziel == flaeche.Oberflaeche;
        (_x, _y) = (x, y);

        if (_drauf)
        {
            Forme(FormPfeil);
        }
        else
        {
            flaeche.Lege(ziel, x, y);
        }
    }

    private void Bewegt(double x, double y)
    {
        (_x, _y) = (x, y);

        if (_griff is not { } griff)
        {
            return;
        }

        if (!_zieht && Math.Abs(x - griff.X) + Math.Abs(y - griff.Y) > Zugschwelle)
        {
            _zieht = true;
            Forme(FormVerschieben);
        }

        if (_zieht)
        {
            flaeche.Ruecke(x - griff.X, y - griff.Y);
        }
    }

    private void Taste(uint taste, uint zustand)
    {
        if (zustand != 1)
        {
            if (taste == LinkeMaustaste)
            {
                Losgelassen();
            }
        }
        else if (_drauf && taste == LinkeMaustaste && _y < flaeche.Kopfhoehe)
        {
            _griff = (_x, _y);
        }
        else if (_drauf && taste == LinkeMaustaste)
        {
            an.Klick(_x, _y);
        }
        else if (_drauf && taste == RechteMaustaste)
        {
            an.Rechtsklick(_x, _y);
        }
    }

    private void Losgelassen()
    {
        if (_griff is not { } griff)
        {
            return;
        }

        _griff = null;

        if (_zieht)
        {
            _zieht = false;
            Forme(FormPfeil);
            flaeche.Ablegen(griff);
        }
        else
        {
            an.Klick(griff.X, griff.Y);
        }
    }

    // Mäuse melden je Raste 15 Einheiten, Berührflächen viele kleine Schritte.
    private void Gerollt(double weg)
    {
        _rad += weg;
        var rasten = (int)(_rad / WegJeRadraste);

        if (rasten != 0 && _drauf)
        {
            _rad -= rasten * WegJeRadraste;
            an.Rollen(rasten);
        }
    }

    private void Forme(uint form)
    {
        if (_form != 0)
        {
            verbindung.Sende(_form, 1, new Schreiber().U(_serial).U(form));
        }
    }
}
