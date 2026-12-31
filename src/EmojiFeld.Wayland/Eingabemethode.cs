using EmojiFeld.Anwendung;
using EmojiFeld.Anwendung.Ablaeufe;
using EmojiFeld.Kern.Ablaeufe;

namespace EmojiFeld.Wayland;

/// <summary>zwp_input_method_v1: Textfeld, Einsetzen, Tastengriff, Belegung, Durchreichen.</summary>
/// <param name="verbindung">Die Verbindung zum Compositor.</param>
/// <param name="sprachraum">Bestimmt die Folgen der Akzent-Tasten, etwa „de_DE.UTF-8“.</param>
/// <param name="warne">Wohin Hinweise gehen.</param>
public sealed class Eingabemethode(Verbindung verbindung, string sprachraum, Action<string> warne)
    : ITextziel, ITastenziel, ITastengriff, ITastenbelegung, IZeichenbildung, IAblaufausgabe, IDisposable
{
    // text-input-unstable-v1: content_purpose.password, content_hint.hidden_text | sensitive_data
    private const uint ZweckPasswort = 8;
    private const uint HinweisVerdeckt = 0x40 | 0x80;

    // Bits der Modifikator-Maske in den üblichen xkb-Belegungen.
    private const uint UmschaltBit = 1;
    private const uint StrgBit = 4;
    private const uint AltBit = 8;
    private const uint Haltebits = UmschaltBit | StrgBit | AltBit | 64 | 128; // dazu Meta und AltGr; keine Sperren

    private readonly Belegung _belegung = new(sprachraum, warne);
    private IEingabeereignisse? _an;
    private uint _kontext;
    private uint _tastatur;
    private uint _serial;
    private readonly HashSet<int> _gedrueckt = [];
    private Modifikatoren _stand;
    private bool _belegt; // die Belegung des Griffs ist da: er steht
    private (uint Hinweise, uint Zweck)? _art;

    /// <summary>
    /// Das Textfeld meldet weder Hinweise noch Zweck. So melden sich Terminals, auch eingebettete; die
    /// Editorfelder von Qt melden Hinweise.
    /// </summary>
    public bool SchlichtesFeld { get; private set; }

    public bool Steht => _tastatur != 0 && _belegt;

    public bool TastenGehalten => _gedrueckt.Count > 0 || (_stand.Gedrueckt & Haltebits) != 0;

    // Gemessen überholt Text eine Taste; ab 50 ms kam in den geprüften Programmen alles in seiner Reihenfolge an.
    public TimeSpan Mindestruhe => TimeSpan.FromMilliseconds(100);

    public static bool IstPasswort(uint hinweise, uint zweck) =>
        zweck == ZweckPasswort || (hinweise & HinweisVerdeckt) != 0;

    public void Binde(IEingabeereignisse an)
    {
        _an = an;
        verbindung.Binde("zwp_input_method_v1", empfaenger: AufMethode);
    }

    public string Zeichen(int code) => _belegung.Zeichen(code);

    public string Grundzeichen(int code) => _belegung.Grundzeichen(code);

    public bool Folge => _belegung.Folge;

    public string Tippe(int code) => _belegung.Tippe(code);

    public void Vergiss() => _belegung.Vergiss();

    public void Dispose() => _belegung.Dispose();

    public void Einsetzen(string text)
    {
        if (_kontext != 0)
        {
            foreach (var stueck in Stueckelung.Teile(text))
            {
                verbindung.Sende(_kontext, 1, new Schreiber().U(_serial).S(stueck));
            }
        }
    }

    public void Taste(uint zeit, int code, bool gedrueckt)
    {
        if (_kontext != 0)
        {
            verbindung.Sende(_kontext, 10, new Schreiber().U(_serial).U(zeit).U((uint)code).U(gedrueckt ? 1u : 0u));
        }
    }

    public void Modifikatoren(Modifikatoren stand)
    {
        if (_kontext != 0)
        {
            verbindung.Sende(_kontext, 11, new Schreiber()
                .U(_serial).U(stand.Gedrueckt).U(stand.Eingerastet).U(stand.Gesperrt).U(stand.Gruppe));
        }
    }

    public bool Kann(Ablauftaste taste) => _belegung.Finde(taste.Name) is not null;

    public void Schreibe(string text) => Einsetzen(text);

    // In einem Zug: Zusatztasten setzen, drücken, loslassen, den Stand von Hand wiederherstellen. So kann nie eine
    // Taste hängen bleiben. Diese Tasten erreichen den eigenen Griff nicht und lösen keine KDE-Kurzbefehle aus.
    public void Druecke(Ablauftaste taste)
    {
        if (_belegung.Finde(taste.Name) is not var (code, gruppe))
        {
            return;
        }

        var maske = (taste.Umschalt ? UmschaltBit : 0) | (taste.Strg ? StrgBit : 0) | (taste.Alt ? AltBit : 0);
        var zeit = (uint)Environment.TickCount64;
        Modifikatoren(new Modifikatoren(maske, 0, 0, gruppe));
        Taste(zeit, code, gedrueckt: true);
        Taste(zeit, code, gedrueckt: false);
        Modifikatoren(_stand);
    }

    public void Greife()
    {
        if (_kontext != 0 && _tastatur == 0)
        {
            VergissGriff();
            _tastatur = verbindung.Neu(AufTastatur);
            verbindung.Sende(_kontext, 9, new Schreiber().U(_tastatur));
        }
    }

    private void AufMethode(ushort opcode, Leser leser)
    {
        var kontext = leser.U();

        if (opcode == 0)
        {
            Verlasse();
            _kontext = kontext;
            _serial = 0;
            SchlichtesFeld = false;
            _art = null;
            verbindung.Lausche(kontext, AufKontext);
            _an!.TextfeldAktiviert();
        }
        else if (kontext == _kontext)
        {
            _an!.TextfeldDeaktiviert();
            Verlasse();
        }
    }

    // Mit dem Kontext verfällt auch der Tastengriff; ein eigenes Loslassen kennt Fassung 1 nicht.
    private void Verlasse()
    {
        if (_kontext == 0)
        {
            return;
        }

        verbindung.Sende(_kontext, 0);
        verbindung.Vergiss(_kontext);

        if (_tastatur != 0)
        {
            // Nachzügler der alten Tastatur: ihr Keymap-Deskriptor muss trotzdem abgeholt werden.
            verbindung.Lausche(_tastatur, (opcode, _) =>
            {
                if (opcode == 0)
                {
                    verbindung.NimmDeskriptor()?.Dispose();
                }
            });
        }

        _kontext = 0;
        _tastatur = 0;
        VergissGriff();
    }

    // Was der alte Griff über gehaltene Tasten wusste, gilt nicht mehr.
    private void VergissGriff()
    {
        _belegt = false;
        _gedrueckt.Clear();
        _stand = default;
    }

    private void AufKontext(ushort opcode, Leser leser)
    {
        switch (opcode)
        {
            case 1:
                _an!.FeldGeaendert(); // reset: der Cursor ist woanders
                break;
            case 2:
                var hinweise = leser.U();
                var zweck = leser.U();
                SchlichtesFeld = hinweise == 0 && zweck == 0;
                var gewechselt = _art is { } bisher && bisher != (hinweise, zweck);
                _art = (hinweise, zweck);
                _an!.Inhaltstyp(IstPasswort(hinweise, zweck));

                if (gewechselt)
                {
                    _an.FeldGeaendert();
                }

                break;
            case 4:
                _serial = leser.U();
                break;
        }
    }

    // keymap(0), key(3), modifiers(4)
    private void AufTastatur(ushort opcode, Leser leser)
    {
        if (opcode == 0)
        {
            var format = leser.U();
            var groesse = leser.I();
            using var datei = verbindung.NimmDeskriptor();

            if (format == 1 && datei is not null)
            {
                _belegung.Lade(datei, groesse);
                _belegt = true;
            }
        }
        else if (opcode == 3)
        {
            leser.U();
            var zeit = leser.U();
            var code = (int)leser.U();
            var zustand = leser.U();

            if (zustand == 1)
            {
                _gedrueckt.Add(code);
            }
            else
            {
                _gedrueckt.Remove(code);
            }

            _an!.Taste(zeit, code, zustand == 1);
        }
        else if (opcode == 4)
        {
            leser.U();
            var stand = new Modifikatoren(leser.U(), leser.U(), leser.U(), leser.U());
            _stand = stand;
            _belegung.Uebernimm(stand);
            _an!.Modifikatoren(stand);
        }
    }
}
