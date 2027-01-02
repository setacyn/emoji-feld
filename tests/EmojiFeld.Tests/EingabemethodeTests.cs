using System.Net.Sockets;
using System.Text;
using EmojiFeld.Anwendung;
using EmojiFeld.Kern;
using EmojiFeld.Kern.Ablaeufe;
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
        _methode = new Eingabemethode(_draht.Verbindung, "de_DE.UTF-8", _ => { });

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

    [LinuxFact(Braucht.Xkbcommon)]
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

    [LinuxFact(Braucht.Xkbcommon)]
    public void Ohne_Textfeld_geht_nichts_hinaus()
    {
        _methode.Einsetzen("a");
        _methode.Taste(1, 30, gedrueckt: true);
        _methode.Modifikatoren(new Modifikatoren(1, 0, 0, 0));
        _methode.Greife();

        Assert.Empty(_draht.Gesendet());
    }

    [LinuxFact(Braucht.Xkbcommon)]
    public void Nach_dem_Verlassen_ist_der_Kontext_zerstoert_und_nimmt_nichts_mehr()
    {
        Aktiviere();
        _draht.Melde(Methode, 1, new Schreiber().U(Kontext)); // deactivate

        _methode.Einsetzen("a");

        Assert.Equal((Kontext, 0), Assert.Single(_draht.Gesendet().Select(n => (n.Objekt, n.Opcode))));
        Assert.Equal(["aktiv", "weg"], _an.Folge);
    }

    [LinuxFact(Braucht.Xkbcommon)]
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

    [LinuxFact(Braucht.Xkbcommon)]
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

    [LinuxTheory(Braucht.Xkbcommon)]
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

    [LinuxFact(Braucht.Xkbcommon)]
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

    [LinuxTheory(Braucht.Xkbcommon)]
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

    [LinuxFact(Braucht.Xkbcommon)]
    public void Ohne_Belegung_hat_keine_Taste_eine_Beschriftung()
    {
        Greife();

        Assert.Equal((string.Empty, string.Empty), (_methode.Grundzeichen(30), _methode.Zeichen(30)));
    }

    [LinuxFact(Braucht.Xkbcommon)]
    public void Bei_kyrillischer_Belegung_zaehlt_fuer_die_Namen_die_erste()
    {
        Greife();
        Belegung("pc+us+ru:2+inet(evdev)");

        Zusatz(gedrueckt: 0, gruppe: 1);

        Assert.Equal(("a", "ф"), (_methode.Grundzeichen(30), _methode.Zeichen(30)));
    }

    [LinuxFact(Braucht.Xkbcommon)]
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

    // ---- Akzent-Tasten (Compose) ----

    private const int Akut = 13; // tote Taste neben der Rücktaste: ´, mit Umschalt `
    private const int Zirkumflex = 41; // tote Taste links der 1: ^
    private const int TasteE = 18;

    private void Deutsch()
    {
        Greife();
        Belegung("pc+de+inet(evdev)");
    }

    [LinuxTheory(Braucht.Xkbcommon)]
    [InlineData(Akut, 0u, TasteE, 0u, "é")]
    [InlineData(Akut, 1u, TasteE, 0u, "è")]
    [InlineData(Zirkumflex, 0u, TasteE, 0u, "ê")]
    [InlineData(Zirkumflex, 0u, TasteE, 1u, "Ê")]
    [InlineData(Zirkumflex, 0u, 57, 0u, "^")]
    [InlineData(Akut, 1u, 57, 0u, "`")]
    [InlineData(Akut, 0u, Akut, 0u, "´")]
    [InlineData(Zirkumflex, 0u, Zirkumflex, 0u, "^")]
    [InlineData(Akut, 0u, 45, 0u, "")] // „´x“ gibt es nicht: die Folge bricht ab
    public void Eine_tote_Taste_setzt_mit_der_naechsten_zusammen(int erste, uint maskeErste, int zweite, uint maske, string zeichen)
    {
        Deutsch();
        Zusatz(maskeErste);

        Assert.Equal("", _methode.Tippe(erste));
        Assert.True(_methode.Folge);
        Zusatz(maske);

        Assert.Equal(zeichen, _methode.Tippe(zweite));
        Assert.False(_methode.Folge);
        Zusatz(0);
        Assert.Equal("e", _methode.Tippe(TasteE)); // danach wieder wie gewohnt
    }

    [LinuxFact(Braucht.Xkbcommon)]
    public void Zusatztasten_lassen_die_Folge_stehen_und_Vergiss_beendet_sie()
    {
        Deutsch();
        _methode.Tippe(Akut);

        Assert.Equal("", _methode.Tippe(Tastencodes.UmschaltLinks));
        Assert.True(_methode.Folge);
        _methode.Vergiss();

        Assert.False(_methode.Folge);
        Assert.Equal("e", _methode.Tippe(TasteE));
    }

    // Die Suche fragt „Zeichen“: daran ändert eine angefangene Folge nichts, und sie führt sie nicht fort.
    [LinuxFact(Braucht.Xkbcommon)]
    public void Das_Zeichen_der_Suche_bleibt_von_der_Folge_unberuehrt()
    {
        Deutsch();

        Assert.Equal("", _methode.Zeichen(Akut));
        Assert.False(_methode.Folge);
        _methode.Tippe(Akut);
        Assert.Equal("e", _methode.Zeichen(TasteE));
        Assert.True(_methode.Folge);
    }

    [LinuxFact(Braucht.Xkbcommon)]
    public void Ohne_Belegung_schreibt_keine_Taste_etwas()
    {
        Greife();

        Assert.Equal("", _methode.Tippe(TasteE));
        Assert.False(_methode.Folge);
    }

    [LinuxFact(Braucht.Xkbcommon)]
    public void Ein_unbekannter_Sprachraum_nimmt_die_Folgen_von_en_US()
    {
        var warnungen = new List<string>();
        using var draht = new Gegenstelle();
        using var fremd = new Eingabemethode(draht.Verbindung, "xx_XX.unbekannt", warnungen.Add);
        draht.Lege(2, 0, new Schreiber().U(1).S("zwp_input_method_v1").U(1));
        draht.Lege(3, 0, new Schreiber().U(0));
        fremd.Binde(new Ereignisse());
        draht.Melde(Methode, 0, new Schreiber().U(Kontext));
        fremd.Greife();
        draht.Keymap(Tastatur, """
            xkb_keymap {
              xkb_keycodes { include "evdev+aliases(qwerty)" };
              xkb_types { include "complete" };
              xkb_compat { include "complete" };
              xkb_symbols { include "pc+de+inet(evdev)" };
            };
            """);

        fremd.Tippe(Akut);

        Assert.Equal("é", fremd.Tippe(TasteE));
        Assert.Empty(warnungen);
    }

    // ---- Abläufe: Tasten beim Namen, Rücksetzen, Griff ----

    private static Ablauftaste Name(string name, bool strg = false, bool umschalt = false, bool alt = false) =>
        new(strg, umschalt, alt, name);

    [LinuxFact(Braucht.Xkbcommon)]
    public void Eine_Taste_geht_in_einem_Zug_mit_ihren_Zusatztasten_und_danach_gilt_wieder_der_Stand_von_Hand()
    {
        Greife();
        Belegung("pc+de+inet(evdev)");
        _draht.Melde(Tastatur, 4, new Schreiber().U(1).U(0).U(0).U(2).U(0)); // Feststelltaste eingerastet
        _draht.Gesendet();

        _methode.Druecke(Name("z", strg: true, umschalt: true));

        var gesendet = _draht.Gesendet();
        Assert.Equal([11, 10, 10, 11], gesendet.Select(n => n.Opcode));
        Assert.Equal([0u, 5u, 0u, 0u, 0u], Zahlen(gesendet[0])); // Umschalt und Strg, ohne die Sperre
        Assert.Equal((21u, 1u), (Zahlen(gesendet[1])[2], Zahlen(gesendet[1])[3])); // „z“ liegt deutsch auf 21
        Assert.Equal((21u, 0u), (Zahlen(gesendet[2])[2], Zahlen(gesendet[2])[3]));
        Assert.Equal([0u, 0u, 0u, 2u, 0u], Zahlen(gesendet[3]));
    }

    [LinuxTheory(Braucht.Xkbcommon)]
    [InlineData("enter", 28)]
    [InlineData("tab", 15)]
    [InlineData("links", 105)]
    [InlineData("f4", 62)]
    [InlineData("leertaste", 57)]
    [InlineData("ö", 39)]
    [InlineData("1", 2)]
    public void Ein_Name_findet_seine_Taste(string name, int code)
    {
        Greife();
        Belegung("pc+de+inet(evdev)");

        _methode.Druecke(Name(name));

        Assert.True(_methode.Kann(Name(name)));
        Assert.Equal((uint)code, Zahlen(_draht.Gesendet()[1])[2]);
    }

    [LinuxFact(Braucht.Xkbcommon)]
    public void Was_die_Belegung_nicht_hat_wird_nicht_gesendet()
    {
        Greife();
        Assert.False(_methode.Kann(Name("a"))); // ohne Belegung gibt es keine Taste
        Belegung("pc+us+inet(evdev)");

        _methode.Druecke(Name("ö"));

        Assert.False(_methode.Kann(Name("ö")));
        Assert.Empty(_draht.Gesendet());
    }

    [LinuxFact(Braucht.Xkbcommon)]
    public void Bei_kyrillischer_Belegung_gilt_fuer_einen_Buchstaben_die_erste()
    {
        Greife();
        Belegung("pc+us+ru:2+inet(evdev)");
        Zusatz(gedrueckt: 0, gruppe: 1);
        _draht.Gesendet();

        _methode.Druecke(Name("a"));

        var maske = Zahlen(_draht.Gesendet()[0]);
        Assert.Equal(0u, maske[4]); // mit der Belegung, in der die Taste so heißt
    }

    [LinuxFact(Braucht.Xkbcommon)]
    public void Der_Griff_steht_erst_mit_der_Belegung_und_kennt_gehaltene_Tasten()
    {
        Greife();
        Assert.False(_methode.Steht);
        Belegung("pc+de+inet(evdev)");
        Assert.Equal((true, false), (_methode.Steht, _methode.TastenGehalten));

        _draht.Melde(Tastatur, 3, new Schreiber().U(1).U(5).U(30).U(1));
        Assert.True(_methode.TastenGehalten);
        _draht.Melde(Tastatur, 3, new Schreiber().U(1).U(6).U(30).U(0));
        Assert.False(_methode.TastenGehalten);
        Zusatz(gedrueckt: 4); // Strg, schon vor dem Griff gedrückt
        Assert.True(_methode.TastenGehalten);
        Zusatz(gedrueckt: 0);
        Assert.False(_methode.TastenGehalten);

        Aktiviere(Kontext + 1); // neues Feld: der Griff ist verfallen
        Assert.False(_methode.Steht);
    }

    [LinuxFact(Braucht.Xkbcommon)]
    public void Ruecksetzen_und_eine_geaenderte_Art_melden_sich_dieselbe_Art_nicht()
    {
        Aktiviere();
        _an.Folge.Clear();

        _draht.Melde(Kontext, 2, new Schreiber().U(0).U(7)); // die erste Meldung der Art
        _draht.Melde(Kontext, 2, new Schreiber().U(0).U(7));
        Assert.Empty(_an.Folge);
        _draht.Melde(Kontext, 1, new Schreiber()); // reset
        _draht.Melde(Kontext, 2, new Schreiber().U(72).U(0)); // jetzt verdeckt

        Assert.Equal(["geändert", "geändert"], _an.Folge);
        Assert.True(_an.Passwort);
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

        public void FeldGeaendert() => Folge.Add("geändert");

        public void Taste(uint zeit, int code, bool gedrueckt) => Folge.Add($"taste {code} {gedrueckt}");

        public void Modifikatoren(Modifikatoren stand) => Folge.Add($"maske {stand.Gedrueckt}");

        public bool DruckStoppt() => false;

        public void Klick(double x, double y)
        {
        }

        public bool GreifeText(double x, double y) => false;

        public void ZieheText(double x, double y)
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
