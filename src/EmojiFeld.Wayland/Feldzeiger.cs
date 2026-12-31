using EmojiFeld.Anwendung;

namespace EmojiFeld.Wayland;

/// <summary>
/// Die Maus auf dem Feld: Klick, Rechtsklick, Rad, das Ziehen an der Kopfleiste, am Griff für die Größe und zum
/// Markieren in einem Schreibfeld. In der Kopfleiste zählt ein Klick erst beim Loslassen, damit er vom Ziehen zu
/// unterscheiden ist.
/// </summary>
internal sealed class Feldzeiger(Verbindung verbindung, Feldflaeche flaeche, IEingabeereignisse an)
{
    private const uint LinkeMaustaste = 0x110;
    private const uint RechteMaustaste = 0x111;
    private const uint FormPfeil = 1;
    private const uint FormVerschieben = 13;
    private const uint FormGroesse = 29; // nwse_resize
    private const double Zugschwelle = 8;
    private const double WegJeRadraste = 15;

    private uint _form;
    private uint _gezeigteForm;
    private uint _serial;
    private bool _drauf;
    private double _x;
    private double _y;
    private double _rad;
    private (double X, double Y)? _griff; // gedrückt in der Kopfleiste
    private bool _zieht;
    private bool _markiert; // gedrückt in einem Schreibfeld

    // Am Griff für die Größe: der Weg seit dem Druck. Relativ gemessen, weil KWin das wachsende Feld versetzen
    // darf; die Lage auf der Fläche verschöbe sich dann mit.
    private (double X, double Y)? _weg;

    public void Binde(uint sitz, uint formen, uint relativ)
    {
        var zeiger = verbindung.Neu(Auf);
        verbindung.Sende(sitz, 0, new Schreiber().U(zeiger));

        if (formen != 0)
        {
            _form = verbindung.Neu();
            verbindung.Sende(formen, 1, new Schreiber().U(_form).U(zeiger));
        }

        if (relativ != 0)
        {
            var bewegung = verbindung.Neu(AufWeg);
            verbindung.Sende(relativ, 1, new Schreiber().U(bewegung).U(zeiger));
        }
    }

    /// <summary>
    /// Die Fläche verbirgt sich: Angefangenes gilt nicht mehr. Wo die Maus steht, meldet allein der Compositor;
    /// wird die Fläche sofort wieder abgebildet, kommt kein neues „enter“.
    /// </summary>
    public void BrichAb()
    {
        _rad = 0;
        _weg = null;
        _markiert = false;
    }

    private void Verlasse()
    {
        _drauf = false;
        BrichAb();
    }

    // relative_motion(0): Zeit (zwei Worte), dann der Weg.
    private void AufWeg(ushort opcode, Leser leser)
    {
        if (opcode != 0 || _weg is not { } weg)
        {
            return;
        }

        leser.U();
        leser.U();
        _weg = (weg.X + leser.Fix(), weg.Y + leser.Fix());
        an.ZieheGroesse(_weg.Value.X, _weg.Value.Y);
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
                LasseGroesse();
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
            _gezeigteForm = 0; // mit neuer Seriennummer gilt die Form neu
            FormeNachOrt();
        }
        else
        {
            flaeche.Lege(ziel, x, y);
        }
    }

    private void Bewegt(double x, double y)
    {
        (_x, _y) = (x, y);

        // Die Taste ist noch unten: auch außerhalb der Fläche kommen die Bewegungen an.
        if (_markiert)
        {
            an.ZieheText(x, y);
            return;
        }

        if (_griff is not { } griff)
        {
            if (_drauf && _weg is null)
            {
                FormeNachOrt();
            }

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
                _markiert = false;
                LasseGroesse();
                Losgelassen();
            }
        }
        else if (_drauf && taste is LinkeMaustaste or RechteMaustaste && an.DruckStoppt())
        {
            // Ein Lauf hält schon beim Drücken an: auf seiner Anzeige wird nicht gezogen.
        }
        else if (_drauf && taste == LinkeMaustaste && an.Groessengriff(_x, _y))
        {
            // Beim Doppelklick wird nicht gezogen, sondern der Standard hergestellt.
            _weg = an.GreifeGroesse(_x, _y) ? (0, 0) : null;
        }
        else if (_drauf && taste == LinkeMaustaste && _y < flaeche.KopfhoeheImBild)
        {
            _griff = (_x, _y);
        }
        else if (_drauf && taste == LinkeMaustaste && an.GreifeText(_x, _y))
        {
            _markiert = true;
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

    private void LasseGroesse()
    {
        if (_weg is not null)
        {
            _weg = null;
            an.LasseGroesse();
        }
    }

    private void FormeNachOrt() => Forme(an.Groessengriff(_x, _y) ? FormGroesse : FormPfeil);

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
        if (_form != 0 && form != _gezeigteForm)
        {
            _gezeigteForm = form;
            verbindung.Sende(_form, 1, new Schreiber().U(_serial).U(form));
        }
    }
}
