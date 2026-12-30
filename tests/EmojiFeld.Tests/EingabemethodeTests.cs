using System.Net.Sockets;
using System.Text;
using EmojiFeld.Anwendung;
using EmojiFeld.Wayland;

namespace EmojiFeld.Tests;

/// <summary>
/// zwp_input_method_v1 gegen einen nachgestellten Compositor: Einsetzen in Stücken, Kontextwechsel,
/// Passwortfeld und die Beschriftung der Tasten aus der Belegung (libxkbcommon mit den Daten des Systems).
/// </summary>
public sealed class EingabemethodeTests : IDisposable
{
    private const uint Methode = 4;
    private const uint Kontext = 0xff000000;
    private const uint Tastatur = 5;

    private readonly Gegenstelle _draht = new();
    private readonly Ereignisse _an = new();
    private readonly Eingabemethode _methode;

    public EingabemethodeTests()
    {
        _methode = new Eingabemethode(_draht.Verbindung);

        // Angebot (Registry, Objekt 2) und Ende der Rundreise (Objekt 3) liegen schon bereit.
        _draht.Lege(2, 0, new Schreiber().U(1).S("zwp_input_method_v1").U(1));
        _draht.Lege(3, 0, new Schreiber().U(0));
        _methode.Binde(_an);
        _draht.Gesendet();
    }

    public void Dispose()
    {
        _methode.Dispose();
        _draht.Dispose();
    }

    private void Aktiviere(uint kontext = Kontext) => _draht.Melde(Methode, 0, new Schreiber().U(kontext));

    private static string Argument(Nachricht nachricht)
    {
        var leser = new Leser(nachricht.Rumpf);
        leser.U();
        return leser.S();
    }

    private static uint Serial(Nachricht nachricht) => new Leser(nachricht.Rumpf).U();

    // ---- Einsetzen ----

    [Fact]
    public void Ein_langer_Text_geht_in_Stuecken_mit_dem_letzten_Stand_hinaus()
    {
        var text = string.Concat(Enumerable.Repeat("Zeile mit Umlaut ü und 👨‍👩‍👧\n", 400));
        Aktiviere();
        _draht.Melde(Kontext, 4, new Schreiber().U(41)); // commit_state

        _methode.Einsetzen(text);

        var gesendet = _draht.Gesendet();
        Assert.True(gesendet.Count >= 4);
        Assert.All(gesendet, n => Assert.Equal((Kontext, 1, 41u), (n.Objekt, n.Opcode, Serial(n))));
        Assert.All(gesendet, n => Assert.InRange(n.Laenge, 1, Verbindung.HoechsteNachricht));
        Assert.Equal(text, string.Concat(gesendet.Select(Argument)));
    }

    [Fact]
    public void Ohne_Textfeld_geht_nichts_hinaus()
    {
        _methode.Einsetzen("a");
        _methode.Taste(1, 30, gedrueckt: true);
        _methode.Modifikatoren(new Modifikatoren(1, 0, 0, 0));
        _methode.Greife();

        Assert.Empty(_draht.Gesendet());
    }

    [Fact]
    public void Nach_dem_Verlassen_ist_der_Kontext_zerstoert_und_nimmt_nichts_mehr()
    {
        Aktiviere();
        _draht.Melde(Methode, 1, new Schreiber().U(Kontext)); // deactivate

        _methode.Einsetzen("a");

        Assert.Equal((Kontext, 0), Assert.Single(_draht.Gesendet().Select(n => (n.Objekt, n.Opcode))));
        Assert.Equal(["aktiv", "weg"], _an.Folge);
    }

    [Fact]
    public void Ein_neues_Textfeld_beginnt_wieder_bei_Stand_null()
    {
        Aktiviere();
        _draht.Melde(Kontext, 4, new Schreiber().U(41));
        Aktiviere(Kontext + 1);

        _methode.Einsetzen("a");

        var gesendet = _draht.Gesendet();
        Assert.Equal([(Kontext, 0), (Kontext + 1, 1)], gesendet.Select(n => (n.Objekt, n.Opcode)));
        Assert.Equal(0u, Serial(gesendet[1]));
    }

    [Fact]
    public void Tasten_und_Zusatztasten_gehen_mit_Stand_ans_Programm_zurueck()
    {
        Aktiviere();
        _draht.Melde(Kontext, 4, new Schreiber().U(9));

        _methode.Taste(77, 105, gedrueckt: true);
        _methode.Modifikatoren(new Modifikatoren(1, 2, 3, 4));

        var gesendet = _draht.Gesendet();
        Assert.Equal([(Kontext, 10), (Kontext, 11)], gesendet.Select(n => (n.Objekt, n.Opcode)));
        Assert.Equal([9u, 77u, 105u, 1u], Zahlen(gesendet[0]));
        Assert.Equal([9u, 1u, 2u, 3u, 4u], Zahlen(gesendet[1]));
    }

    private static uint[] Zahlen(Nachricht nachricht)
    {
        var leser = new Leser(nachricht.Rumpf);
        return Enumerable.Range(0, nachricht.Rumpf.Length / 4).Select(_ => leser.U()).ToArray();
    }

    // ---- Art des Textfelds ----

    [Theory]
    [InlineData(0u, 8u, true)]
    [InlineData(0x40u, 0u, true)] // verdeckt
    [InlineData(0x80u, 0u, true)] // vertraulich
    [InlineData(0u, 0u, false)]
    [InlineData(0x3fu, 7u, false)]
    public void Ein_Passwortfeld_wird_an_Zweck_oder_Hinweis_erkannt(uint hinweise, uint zweck, bool passwort)
    {
        Aktiviere();

        _draht.Melde(Kontext, 2, new Schreiber().U(hinweise).U(zweck));

        Assert.Equal(passwort, _an.Passwort);
    }

    [Fact]
    public void Ein_schlichtes_Feld_gilt_nur_fuer_das_Feld_das_es_gemeldet_hat()
    {
        Aktiviere();
        Assert.False(_methode.SchlichtesFeld);

        _draht.Melde(Kontext, 2, new Schreiber().U(0).U(0));
        Assert.True(_methode.SchlichtesFeld);

        Aktiviere(Kontext + 1);
        Assert.False(_methode.SchlichtesFeld);
        _draht.Melde(Kontext + 1, 2, new Schreiber().U(1).U(0));
        Assert.False(_methode.SchlichtesFeld);
    }

    // ---- Tastengriff und Belegung ----

    private void Greife()
    {
        Aktiviere();
        _methode.Greife();
        _methode.Greife();
        Assert.Equal((Kontext, 9), Assert.Single(_draht.Gesendet().Select(n => (n.Objekt, n.Opcode))));
    }

    private void Belegung(string symbole) => _draht.Keymap(Tastatur, $$"""
        xkb_keymap {
          xkb_keycodes { include "evdev+aliases(qwerty)" };
          xkb_types { include "complete" };
          xkb_compat { include "complete" };
          xkb_symbols { include "{{symbole}}" };
        };
        """);

    private void Zusatz(uint gedrueckt, uint gruppe = 0) =>
        _draht.Melde(Tastatur, 4, new Schreiber().U(1).U(gedrueckt).U(0).U(0).U(gruppe));

    [Theory]
    [InlineData(21, "z")] // deutsche Beschriftung, nicht die US-Lage
    [InlineData(44, "y")]
    [InlineData(39, "ö")]
    [InlineData(12, "ß")]
    [InlineData(2, "1")]
    [InlineData(86, "<")]
    [InlineData(57, "")] // Leertaste heißt über ihren festen Namen
    [InlineData(13, "")] // tote Taste: nichts, was man ansagen könnte
    [InlineData(28, "")] // Enter schreibt ein Steuerzeichen
    public void Eine_Taste_heisst_wie_ihre_Beschriftung_auf_der_Grundebene(int code, string name)
    {
        Greife();
        Belegung("pc+de+inet(evdev)");

        Zusatz(gedrueckt: 1); // Umschalt ändert die Beschriftung nicht

        Assert.Equal(name, _methode.Grundzeichen(code));
    }

    [Fact]
    public void Ohne_Belegung_hat_keine_Taste_eine_Beschriftung()
    {
        Greife();

        Assert.Equal((string.Empty, string.Empty), (_methode.Grundzeichen(30), _methode.Zeichen(30)));
    }

    [Fact]
    public void Bei_kyrillischer_Belegung_zaehlt_fuer_die_Namen_die_erste()
    {
        Greife();
        Belegung("pc+us+ru:2+inet(evdev)");

        Zusatz(gedrueckt: 0, gruppe: 1);

        Assert.Equal(("a", "ф"), (_methode.Grundzeichen(30), _methode.Zeichen(30)));
    }

    [Fact]
    public void Was_die_Taste_schreibt_folgt_den_Zusatztasten_und_eine_kaputte_Belegung_ersetzt_nichts()
    {
        Greife();
        Belegung("pc+de+inet(evdev)");
        Zusatz(gedrueckt: 1);
        Assert.Equal("A", _methode.Zeichen(30));

        _draht.Keymap(Tastatur, "das ist keine Belegung");

        Assert.Equal("A", _methode.Zeichen(30));
        Assert.Equal("y", _methode.Grundzeichen(44));
    }

    private sealed record Nachricht(uint Objekt, int Opcode, byte[] Rumpf)
    {
        public int Laenge => Rumpf.Length + 8;
    }

    private sealed class Ereignisse : IEingabeereignisse
    {
        public List<string> Folge { get; } = [];

        public bool? Passwort { get; private set; }

        public void TextfeldAktiviert() => Folge.Add("aktiv");

        public void TextfeldDeaktiviert() => Folge.Add("weg");

        public void Inhaltstyp(bool passwort) => Passwort = passwort;

        public void Taste(uint zeit, int code, bool gedrueckt) => Folge.Add($"taste {code} {gedrueckt}");

        public void Modifikatoren(Modifikatoren stand) => Folge.Add($"maske {stand.Gedrueckt}");

        public void Klick(double x, double y)
        {
        }

        public void Rechtsklick(double x, double y)
        {
        }

        public void Rollen(int schritte)
        {
        }

        public void SkalierungGeaendert()
        {
        }

        public bool Groessengriff(double x, double y) => false;

        public bool GreifeGroesse(double x, double y) => false;

        public void ZieheGroesse(double wegX, double wegY)
        {
        }

        public void LasseGroesse()
        {
        }
    }

    // Beide Enden der Verbindung; die Gegenseite spielt den Compositor.
    private sealed class Gegenstelle : IDisposable
    {
        private readonly string _ordner = Directory.CreateTempSubdirectory("ef-w-").FullName;
        private readonly Socket _gegen;
        private readonly Verbindung _compositor;

        public Gegenstelle()
        {
            var pfad = Path.Combine(_ordner, "w");
            using var lauscher = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            lauscher.Bind(new UnixDomainSocketEndPoint(pfad));
            lauscher.Listen(1);
            Verbindung = Verbindung.Zu(pfad);
            _gegen = lauscher.Accept();
            _compositor = new Verbindung(_gegen);
        }

        public Verbindung Verbindung { get; }

        /// <summary>Stellt ein Ereignis bereit, ohne dass es schon gelesen wird.</summary>
        public void Lege(uint objekt, ushort opcode, Schreiber argumente) => _compositor.Sende(objekt, opcode, argumente);

        public void Melde(uint objekt, ushort opcode, Schreiber argumente)
        {
            Lege(objekt, opcode, argumente);
            Verbindung.Lies();
        }

        public void Keymap(uint objekt, string inhalt)
        {
            var pfad = Path.Combine(_ordner, "keymap");
            byte[] bytes = [.. Encoding.UTF8.GetBytes(inhalt), 0];
            File.WriteAllBytes(pfad, bytes);
            using var datei = File.OpenHandle(pfad);
            _compositor.Sende(objekt, 0, new Schreiber().U(1).I(bytes.Length), datei);
            Verbindung.Lies();
        }

        /// <summary>Alle Anfragen, die seit dem letzten Aufruf angekommen sind.</summary>
        public List<Nachricht> Gesendet()
        {
            using var alles = new MemoryStream();
            var puffer = new byte[1 << 16];

            while (_gegen.Available > 0)
            {
                alles.Write(puffer, 0, _gegen.Receive(puffer));
            }

            return Zerlege(alles.ToArray()).ToList();
        }

        public void Dispose()
        {
            Verbindung.Dispose();
            _compositor.Dispose();
            Directory.Delete(_ordner, recursive: true);
        }

        private static IEnumerable<Nachricht> Zerlege(byte[] bytes)
        {
            for (var ab = 0; ab < bytes.Length;)
            {
                var kopf = BitConverter.ToUInt32(bytes, ab + 4);
                var laenge = (int)(kopf >> 16);
                yield return new(BitConverter.ToUInt32(bytes, ab), (int)(kopf & 0xFFFF), bytes[(ab + 8)..(ab + laenge)]);
                ab += laenge;
            }
        }
    }
}
