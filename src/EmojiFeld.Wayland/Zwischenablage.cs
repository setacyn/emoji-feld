using System.ComponentModel;
using System.Diagnostics;
using EmojiFeld.Anwendung;
using EmojiFeld.Kern.Bausteine;
using Microsoft.Win32.SafeHandles;

namespace EmojiFeld.Wayland;

/// <summary>
/// Liest die Zwischenablage über ext_data_control_manager_v1, das keinen Tastaturfokus braucht. Nur lesend: es gibt
/// hier keine Anfrage, die die Auswahl setzt. Das Datengerät entsteht erst beim Verlangen und wird gleich wieder
/// abgebaut. Gewartet wird nie: <see cref="Takt"/> holt ab, was die Quelle inzwischen geschrieben hat.
/// </summary>
public sealed class Zwischenablage(Verbindung verbindung) : IZwischenablage, IDisposable
{
    private const string Schnittstelle = "ext_data_control_manager_v1";
    private const string Kennworthinweis = "x-kde-passwordManagerHint";

    // Die Anfragen, die hier gebraucht werden, mit ihrer Nummer im Protokoll.
    private const ushort HoleGeraet = 1; // Verwaltung: get_data_device
    private const ushort Empfange = 0; // Angebot: receive
    private const ushort GibAngebotFrei = 1; // Angebot: destroy
    private const ushort GibGeraetFrei = 1; // Gerät: destroy

    private static readonly string[] Textarten = ["text/plain;charset=utf-8", "UTF8_STRING", "text/plain"];
    private static readonly TimeSpan Frist = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan Nachsehen = TimeSpan.FromMilliseconds(5);

    private readonly byte[] _stueck = new byte[4096];
    private uint _verwaltung;
    private uint _sitz;
    private Vorgang? _vorgang;

    /// <summary>Zeit, bis <see cref="Takt"/> wieder nachsehen soll; nichts, solange nicht gelesen wird.</summary>
    public TimeSpan? Wartezeit => _vorgang is null ? null : Nachsehen;

    public void Lies(Action<Ablagelesung> fertig)
    {
        Beende();

        if (!Binde())
        {
            fertig(new Ablagelesung.Gescheitert(Ablagefehler.KeinZugang));
            return;
        }

        var vorgang = _vorgang = new Vorgang(fertig);
        uint geraet = 0;
        geraet = verbindung.Neu((opcode, leser) => AufGeraet(vorgang, opcode, leser));
        vorgang.Geraet = geraet;
        verbindung.Sende(_verwaltung, HoleGeraet, new Schreiber().U(geraet).U(_sitz));
        // Bis zur Antwort darauf hat der Compositor Angebote und Auswahl gemeldet.
        verbindung.Danach(() => Fordere(vorgang));
    }

    public void Takt()
    {
        if (_vorgang is not { } vorgang)
        {
            return;
        }

        try
        {
            if (vorgang.Text is { } text && Sammle(text) && (vorgang.Hinweis is not { } hinweis || Sammle(hinweis)))
            {
                var kennwort = vorgang.Hinweis?.Bytes.SequenceEqual("secret"u8.ToArray()) == true;
                Melde(new Ablagelesung.Gelesen(text.Bytes.ToArray(), kennwort));
            }
            else if (vorgang.Text?.Bytes.Count > Textpruefung.HoechstensByte)
            {
                Melde(new Ablagelesung.Gescheitert(Ablagefehler.ZuGross));
            }
            else if (Stopwatch.GetElapsedTime(vorgang.Beginn) > Frist)
            {
                Melde(new Ablagelesung.Gescheitert(Ablagefehler.Zeitgrenze));
            }
        }
        catch (Win32Exception)
        {
            Melde(new Ablagelesung.Gescheitert(Ablagefehler.Gescheitert));
        }
    }

    public void Dispose() => Beende();

    private bool Binde()
    {
        if (_verwaltung != 0)
        {
            return true;
        }

        if (verbindung.Angebote.FirstOrDefault(a => a.Schnittstelle == Schnittstelle) is not { } angebot)
        {
            return false;
        }

        _verwaltung = verbindung.Binde(angebot, 1);
        _sitz = verbindung.Binde("wl_seat");
        return true;
    }

    // data_offer(0), selection(1), finished(2)
    private void AufGeraet(Vorgang vorgang, ushort opcode, Leser leser)
    {
        if (opcode == 0)
        {
            var nummer = leser.U();
            var arten = vorgang.Angebote[nummer] = [];
            verbindung.Lausche(nummer, (ereignis, inhalt) =>
            {
                if (ereignis == 0)
                {
                    arten.Add(inhalt.S());
                }
            });
        }
        else if (opcode == 1)
        {
            vorgang.Auswahl = leser.U();
        }
        else if (opcode == 2 && vorgang == _vorgang)
        {
            Melde(new Ablagelesung.Gescheitert(Ablagefehler.Gescheitert));
        }
    }

    // Angebote und Gerät werden hier immer abgebaut, auch wenn der Vorgang inzwischen hinfällig ist.
    private void Fordere(Vorgang vorgang)
    {
        try
        {
            if (vorgang == _vorgang)
            {
                Bestelle(vorgang);
            }
        }
        catch (Win32Exception)
        {
            Melde(new Ablagelesung.Gescheitert(Ablagefehler.Gescheitert));
        }
        finally
        {
            foreach (var angebot in vorgang.Angebote.Keys)
            {
                verbindung.Sende(angebot, GibAngebotFrei);
                verbindung.Vergiss(angebot);
            }

            verbindung.Sende(vorgang.Geraet, GibGeraetFrei);
            verbindung.Vergiss(vorgang.Geraet);
        }
    }

    private void Bestelle(Vorgang vorgang)
    {
        if (!vorgang.Angebote.TryGetValue(vorgang.Auswahl, out var arten))
        {
            Melde(new Ablagelesung.Gescheitert(Ablagefehler.Leer));
            return;
        }

        if (Textarten.FirstOrDefault(arten.Contains) is not { } art)
        {
            Melde(new Ablagelesung.Gescheitert(Ablagefehler.KeinText));
            return;
        }

        if (arten.Contains(Kennworthinweis))
        {
            vorgang.Hinweis = Bestelle(vorgang.Auswahl, Kennworthinweis);
        }

        vorgang.Text = Bestelle(vorgang.Auswahl, art);
    }

    private Empfang Bestelle(uint angebot, string art)
    {
        var (lesen, schreiben) = Libc.Pipe();

        using (schreiben)
        {
            verbindung.Sende(angebot, Empfange, new Schreiber().S(art), schreiben);
        }

        return new Empfang(lesen);
    }

    // Ob alles da ist. Über der Grenze wird nicht weitergelesen.
    private bool Sammle(Empfang empfang)
    {
        while (!empfang.Fertig && empfang.Bytes.Count <= Textpruefung.HoechstensByte)
        {
            var gelesen = Libc.LiesSofort(empfang.Ende, _stueck);

            if (gelesen < 0)
            {
                break;
            }

            empfang.Fertig = gelesen == 0;
            empfang.Bytes.AddRange(_stueck.AsSpan(0, gelesen));
        }

        return empfang.Fertig && empfang.Bytes.Count <= Textpruefung.HoechstensByte;
    }

    private void Melde(Ablagelesung lesung)
    {
        var fertig = _vorgang?.Fertig;
        Beende();
        fertig?.Invoke(lesung);
    }

    private void Beende()
    {
        _vorgang?.Text?.Ende.Dispose();
        _vorgang?.Hinweis?.Ende.Dispose();
        _vorgang = null;
    }

    private sealed class Vorgang(Action<Ablagelesung> fertig)
    {
        public Action<Ablagelesung> Fertig { get; } = fertig;

        public long Beginn { get; } = Stopwatch.GetTimestamp();

        public uint Geraet { get; set; }

        /// <summary>Je Angebot seine Arten.</summary>
        public Dictionary<uint, List<string>> Angebote { get; } = [];

        /// <summary>Das Angebot, das die Zwischenablage gerade ist; 0: sie ist leer.</summary>
        public uint Auswahl { get; set; }

        public Empfang? Text { get; set; }

        public Empfang? Hinweis { get; set; }
    }

    private sealed class Empfang(SafeFileHandle ende)
    {
        public SafeFileHandle Ende { get; } = ende;

        public List<byte> Bytes { get; } = [];

        public bool Fertig { get; set; }
    }
}
