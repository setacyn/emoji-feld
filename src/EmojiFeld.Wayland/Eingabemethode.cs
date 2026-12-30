using EmojiFeld.Anwendung;

namespace EmojiFeld.Wayland;

/// <summary>zwp_input_method_v1: Textfeld, Einsetzen, Tastengriff, Belegung, Durchreichen.</summary>
public sealed class Eingabemethode(Verbindung verbindung)
    : ITextziel, ITastenziel, ITastengriff, ITastenbelegung, IDisposable
{
    // text-input-unstable-v1: content_purpose.password, content_hint.hidden_text | sensitive_data
    private const uint ZweckPasswort = 8;
    private const uint HinweisVerdeckt = 0x40 | 0x80;

    private readonly Belegung _belegung = new();
    private IEingabeereignisse? _an;
    private uint _kontext;
    private uint _tastatur;
    private uint _serial;

    /// <summary>
    /// Das Textfeld meldet weder Hinweise noch Zweck. So melden sich Terminals, auch eingebettete; die
    /// Editorfelder von Qt melden Hinweise.
    /// </summary>
    public bool SchlichtesFeld { get; private set; }

    public static bool IstPasswort(uint hinweise, uint zweck) =>
        zweck == ZweckPasswort || (hinweise & HinweisVerdeckt) != 0;

    public void Binde(IEingabeereignisse an)
    {
        _an = an;
        verbindung.Binde("zwp_input_method_v1", empfaenger: AufMethode);
    }

    public string Zeichen(int code) => _belegung.Zeichen(code);

    public string Grundzeichen(int code) => _belegung.Grundzeichen(code);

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

    public void Greife()
    {
        if (_kontext != 0 && _tastatur == 0)
        {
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
    }

    private void AufKontext(ushort opcode, Leser leser)
    {
        switch (opcode)
        {
            case 2:
                var hinweise = leser.U();
                var zweck = leser.U();
                SchlichtesFeld = hinweise == 0 && zweck == 0;
                _an!.Inhaltstyp(IstPasswort(hinweise, zweck));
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
            }
        }
        else if (opcode == 3)
        {
            leser.U();
            var zeit = leser.U();
            var code = (int)leser.U();
            var zustand = leser.U();
            _an!.Taste(zeit, code, zustand == 1);
        }
        else if (opcode == 4)
        {
            leser.U();
            var stand = new Modifikatoren(leser.U(), leser.U(), leser.U(), leser.U());
            _belegung.Uebernimm(stand);
            _an!.Modifikatoren(stand);
        }
    }
}
