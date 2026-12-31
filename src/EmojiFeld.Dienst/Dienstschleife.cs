using System.Diagnostics;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using EmojiFeld.Anwendung;
using EmojiFeld.Wayland;

namespace EmojiFeld.Dienst;

/// <summary>Antwort auf „stand“: Zustand und Zeitmessung, nie Tasten oder Text.</summary>
internal sealed record Standantwort(
    bool Textfeld,
    bool Passwort,
    bool Offen,
    bool Griff,
    bool Flaeche,
    bool Frei,
    string Nachbild,
    string Ansicht,
    int Abschnitt,
    int Index,
    int Oeffnungen,
    double? OeffnungMs,
    int Pid,
    bool Vorschau,
    bool Meldung,
    bool Menue,
    bool Tastenbild,
    bool Ablauf,
    bool Titel,
    bool Editor);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(Standantwort))]
internal sealed partial class StandJson : JsonSerializerContext;

/// <summary>Ein Faden für alles: Compositor, Befehlszeile, Tastenwiederholung.</summary>
internal sealed class Dienstschleife
{
    private static readonly TimeSpan LaengsteRuhe = TimeSpan.FromMilliseconds(500);

    // So lange wartet ein Signal höchstens darauf, dass die Schleife den Entwurf geschrieben hat.
    private static readonly TimeSpan Signalfrist = TimeSpan.FromSeconds(1);

    private readonly ManualResetEventSlim _gesichert = new();
    private volatile bool _signal;

    private readonly Verbindung _wayland;
    private readonly Feldflaeche _flaeche;
    private readonly Zwischenablage _ablage;
    private readonly Feldsteuerung _steuerung;
    private readonly Steuersocket _socket;
    private long _oeffnetSeit;
    private double? _oeffnungMs;
    private int _oeffnungen;
    private bool _ende;

    public Dienstschleife(
        Verbindung wayland, Feldflaeche flaeche, Zwischenablage ablage, Feldsteuerung steuerung, Steuersocket socket)
    {
        _wayland = wayland;
        _flaeche = flaeche;
        _ablage = ablage;
        _steuerung = steuerung;
        _socket = socket;
        flaeche.Dargestellt += AufDargestellt;
    }

    public void Laufe(Wachhund wachhund, Absturzschutz schutz)
    {
        _wayland.Fehlerfang = schutz.Fange;
        wachhund.Starte();

        // Ohne Angabe beendet ein Signal den Prozess sofort, was ungeschrieben wäre, ginge verloren.
        using var beenden = PosixSignalRegistration.Create(PosixSignal.SIGTERM, AufSignal);
        using var abbrechen = PosixSignalRegistration.Create(PosixSignal.SIGINT, AufSignal);
        using var auflegen = PosixSignalRegistration.Create(PosixSignal.SIGHUP, AufSignal);

        while (!_ende)
        {
            schutz.Schuetze(() => Runde(wachhund, schutz));
        }
    }

    private void Runde(Wachhund wachhund, Absturzschutz schutz)
    {
        var bereit = new List<Socket> { _wayland.Socket, _socket.Lauscher };
        var ruhe = Kuerzeste(_steuerung.Wartezeit, _flaeche.Wartezeit, _ablage.Wartezeit);

        wachhund.Ruht();
        Socket.Select(bereit, null, null, (int)ruhe.TotalMicroseconds);
        wachhund.Arbeitet();

        if (bereit.Contains(_wayland.Socket))
        {
            _wayland.Lies();
        }

        if (bereit.Contains(_socket.Lauscher))
        {
            _socket.Bediene(befehl => schutz.Beantworte(() => Antworte(befehl)));
        }

        _steuerung.Takt();
        _flaeche.Takt();
        _ablage.Takt();

        if (_signal)
        {
            _signal = false;
            _steuerung.SichereEntwurf();
            _gesichert.Set();
        }
    }

    // Läuft auf einem anderen Faden: hier wird nur gewartet, geschrieben wird in der Schleife. Danach gilt, was das
    // Signal ohne uns täte: der Prozess endet daran, und KWin startet die Eingabemethode neu.
    private void AufSignal(PosixSignalContext signal)
    {
        _gesichert.Reset();
        _signal = true;
        _gesichert.Wait(Signalfrist);
    }

    private static TimeSpan Kuerzeste(params ReadOnlySpan<TimeSpan?> fristen)
    {
        var ruhe = LaengsteRuhe;

        foreach (var frist in fristen)
        {
            if (frist < ruhe)
            {
                ruhe = frist.Value;
            }
        }

        return ruhe;
    }

    private string Antworte(string befehl)
    {
        switch (befehl)
        {
            case "umschalten":
                return Schalte();
            case "stand":
                return Stand();
            case "stopp":
                return _steuerung.Stoppe() ? "gestoppt" : "kein-ablauf";
            case var _ when befehl.StartsWith(Befehle.Einsetzen, StringComparison.Ordinal):
                return Befehle.Antwort(_steuerung.Einsetzen(befehl[Befehle.Einsetzen.Length..]));
            case "ende":
                _steuerung.Stoppe(); // nach „ende“ geht kein Schritt mehr hinaus
                _steuerung.SichereEntwurf();
                _ende = true;
                return "ende";
            case "nachbild aus" or "nachbild puffer" or "nachbild bildschirm":
                _flaeche.Nachputzen = Optionen.NachputzenVon(befehl["nachbild ".Length..])!.Value;
                return befehl;
            default:
                return "unbekannt";
        }
    }

    private string Schalte()
    {
        var beginn = Stopwatch.GetTimestamp();
        var ergebnis = _steuerung.Umschalten();

        if (ergebnis == Umschaltergebnis.Geoeffnet)
        {
            _oeffnetSeit = beginn;
            _oeffnungen++;
            _oeffnungMs = null;
        }

        return ergebnis switch
        {
            Umschaltergebnis.Geoeffnet => "geoeffnet",
            Umschaltergebnis.Geschlossen => "geschlossen",
            Umschaltergebnis.Ersatz => "ersatz",
            Umschaltergebnis.Passwortfeld => "passwortfeld",
            Umschaltergebnis.Gestoppt => "gestoppt",
            _ => "ersatz-fehlt",
        };
    }

    private string Stand()
    {
        var feld = _steuerung.Stand;
        var antwort = new Standantwort(
            feld.Textfeld, feld.Passwort, feld.Offen, feld.Griff, _flaeche.Abgebildet, _flaeche.Frei,
            _flaeche.Nachputzen.ToString().ToLowerInvariant(), feld.Ansicht, feld.Abschnitt, feld.Index,
            _oeffnungen, _oeffnungMs, Environment.ProcessId, feld.Vorschau, feld.Meldung,
            feld.Menue, feld.Tastenbild, feld.Ablauf, feld.Titel, feld.Editor);

        return JsonSerializer.Serialize(antwort, StandJson.Default.Standantwort);
    }

    private void AufDargestellt()
    {
        if (_oeffnetSeit != 0)
        {
            _oeffnungMs = Math.Round(Stopwatch.GetElapsedTime(_oeffnetSeit).TotalMilliseconds, 1);
            _oeffnetSeit = 0;
        }
    }
}
