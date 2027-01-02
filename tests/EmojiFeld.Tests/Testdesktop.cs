using System.Diagnostics;
using System.Text.Json;
using EmojiFeld.Wayland;

namespace EmojiFeld.Tests;

/// <summary>Läuft nur, wo ein verschachteltes KWin samt Testprogrammen vorhanden ist.</summary>
public class DesktopFactAttribute : FactAttribute
{
    public DesktopFactAttribute()
    {
        var fehlt = new[] { "kwin_wayland", "dbus-run-session", "kdialog", "konsole", "qdbus6" }
            .FirstOrDefault(p => !File.Exists("/usr/bin/" + p));

        if (fehlt is not null)
        {
            Skip = $"{fehlt} ist nicht installiert";
        }
    }
}

/// <summary>Wie <see cref="DesktopFactAttribute"/>, für Fälle mit mehreren Programmen.</summary>
public sealed class DesktopTheoryAttribute : TheoryAttribute
{
    public DesktopTheoryAttribute() => Skip = new DesktopFactAttribute().Skip;
}

/// <summary>Braucht zusätzlich spectacle, um mitten in einem Zug auf den Bildschirm zu sehen.</summary>
public sealed class SchirmfotoFactAttribute : DesktopFactAttribute
{
    public SchirmfotoFactAttribute()
    {
        if (!File.Exists("/usr/bin/spectacle"))
        {
            Skip = "spectacle ist nicht installiert";
        }
    }
}

/// <summary>Braucht zusätzlich den veröffentlichten Ordner (EMOJI_FELD_BINARY) für das Einbauskript.</summary>
public sealed class EinbauFactAttribute : DesktopFactAttribute
{
    public EinbauFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("EMOJI_FELD_BINARY") is null)
        {
            Skip = "EMOJI_FELD_BINARY nennt keine veröffentlichte Datei";
        }
    }
}

/// <summary>
/// Ein unsichtbarer Desktop für einen Test: KWin mit virtuellem Bildschirm, eigenem D-Bus und eigenen
/// XDG-Verzeichnissen (auch XDG_RUNTIME_DIR). Der laufende Desktop ist von hier aus nicht erreichbar.
/// KWin startet den echten Dienst als Eingabemethode; EMOJI_FELD_BINARY wählt z. B. die AOT-Datei.
///
/// Der D-Bus kennt absichtlich kein servicedir: sonst startet er die echten Dienste des Systems
/// (Portal, Schlüsselbund …), die ohne richtigen Desktop abstürzen und das dem Benutzer melden.
/// </summary>
internal sealed class Testdesktop : IDisposable
{
    private static readonly string[] Fremd =
        ["WAYLAND_DISPLAY", "WAYLAND_SOCKET", "DISPLAY", "XAUTHORITY", "DBUS_SESSION_BUS_ADDRESS", "GTK_IM_MODULE",
            "QT_IM_MODULE", "XMODIFIERS", "XKB_DEFAULT_LAYOUT", "XKB_DEFAULT_VARIANT", "XKB_DEFAULT_MODEL",
            "XKB_DEFAULT_OPTIONS"];

    private readonly Dictionary<string, string> _umgebung = [];
    private readonly Dictionary<string, string> _sitzung = [];
    private readonly List<Process> _programme = [];
    private readonly System.Collections.Concurrent.ConcurrentBag<string?> _fehler = [];
    private readonly Process _desktop;
    private readonly bool _einbau;
    private readonly bool _waylandProtokoll;
    private readonly bool _rechtepruefung;
    private Verbindung? _eingabe;
    private uint _fake;

    // einbau: ohne vorgewählte Eingabemethode, mit KWins Kurzbefehlen und eigenem HOME wie ab Werk.
    // waylandProtokoll: KWin schreibt jede Anfrage seiner Klienten ins Protokoll.
    // rechtepruefung: KWin prüft die Rechte wie am echten Desktop; nur die Test-Eingabe bekommt ihren Eintrag.
    // ausgaenge: Zahl der virtuellen Bildschirme nebeneinander.
    // sprache: LANG dieses Desktops, ohne LC_ALL und LC_CTYPE; sonst gilt die Umgebung des Testlaufs.
    public Testdesktop(
        string[]? zuletzt = null, int skalierung = 1, string konfiguration = "", string belegung = "us", bool einbau = false,
        bool waylandProtokoll = false, Dictionary<string, int>? haeufigkeit = null, bool rechtepruefung = false,
        int ausgaenge = 1, string? sprache = null)
    {
        _einbau = einbau;
        _waylandProtokoll = waylandProtokoll;
        _rechtepruefung = rechtepruefung;
        Ordner = Directory.CreateTempSubdirectory("ef-").FullName;

        foreach (var (variable, unter) in new[]
                 {
                     ("XDG_CONFIG_HOME", "config"), ("XDG_CACHE_HOME", "cache"), ("XDG_DATA_HOME", "data"),
                     ("XDG_STATE_HOME", "state"), ("XDG_RUNTIME_DIR", "run"),
                 })
        {
            _umgebung[variable] = Directory.CreateDirectory(Path.Combine(Ordner, unter)).FullName;
        }

        File.SetUnixFileMode(_umgebung["XDG_RUNTIME_DIR"], UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        // Eigenes HOME immer: der Dienst legt dort seinen Datenordner an.
        Heim = Directory.CreateDirectory(Path.Combine(Ordner, "home")).FullName;
        _umgebung["HOME"] = Heim;
        _umgebung["SHELL"] = "/bin/bash"; // Terminals in Kate und Dolphin: eine bekannte Shell

        if (sprache is not null)
        {
            _umgebung["LANG"] = sprache;
            _umgebung["LC_ALL"] = string.Empty; // leer zählt wie nicht gesetzt
            _umgebung["LC_CTYPE"] = string.Empty;
        }
        Schreibe("config/emoji-feld/emoji-feld.json", $$"""{ "ersatzbefehl": ["/usr/bin/touch", {{Testpfad.AlsJson(Marke)}}], {{konfiguration}} }""");
        Schreibe("config/emoji-feld/namen.txt", "🎯 = Volltreffer\n");
        Schreibe("config/kxkbrc", $"[Layout]\nLayoutList={belegung}\nUse=true\n");
        Schreibe("state/emoji-feld/verlauf.json",
            JsonSerializer.Serialize(new Dictionary<string, object>
            {
                ["zuletzt"] = zuletzt ?? [],
                ["haeufigkeit"] = haeufigkeit ?? [],
            }));
        if (rechtepruefung)
        {
            Schreibe("data/applications/ef-test-eingabe.desktop",
                $"[Desktop Entry]\nType=Application\nName=Test-Eingabe\nExec={Environment.ProcessPath}\n"
                + "X-KDE-Wayland-Interfaces=org_kde_kwin_fake_input\n");
        }

        if (einbau)
        {
            _umgebung["XDG_SESSION_TYPE"] = "wayland";
            Schreibe("config/kglobalshortcutsrc",
                "[services][org.kde.plasma.emojier.desktop]\n_launch=Meta+.\\tMeta+Ctrl+Alt+Shift+Space\n");
        }

        Schreibe("sitzung.sh", """
            #!/bin/sh
            for n in WAYLAND_DISPLAY DISPLAY XAUTHORITY DBUS_SESSION_BUS_ADDRESS; do
              eval "printf '%s=%s\n' $n \"\$$n\""
            done > "$1.neu"
            mv "$1.neu" "$1"
            i=0; while [ ! -e "$1.fertig" ] && [ $i -lt 600 ]; do sleep 0.2; i=$((i+1)); done
            """);
        _desktop = StarteDesktop(skalierung, ausgaenge);

        try
        {
            VerbindeEingabe();
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public string Ordner { get; }

    public string Marke => Path.Combine(Ordner, "ersatz-gestartet");

    public string Heim { get; }

    /// <summary>Der Datenordner des Dienstes in diesem Desktop.</summary>
    public string Datenordner => Path.Combine(Heim, "Emoji-Feld");

    public static string Dienstdatei =>
        Environment.GetEnvironmentVariable("EMOJI_FELD_BINARY") ?? Path.Combine(AppContext.BaseDirectory, "emoji-feld");

    public string Protokoll => Path.Combine(Ordner, "kwin.log") is var pfad && File.Exists(pfad) ? File.ReadAllText(pfad) : string.Empty;

    /// <summary>Ruft die Befehlszeile auf wie der Kurzbefehl.</summary>
    public string Feld(string befehl)
    {
        using var prozess = Rufe(Dienstdatei, "wayland", befehl.Split(' '));
        var ausgabe = prozess.StandardOutput.ReadToEnd().Trim();
        Assert.True(prozess.WaitForExit(10_000), "Befehlszeile hängt");
        return ausgabe;
    }

    /// <summary>Wie <see cref="Feld"/>, mit Endwert und Fehlerausgabe; der Name darf Leerzeichen tragen.</summary>
    public (int Endwert, string Ausgabe, string Fehler) Befehl(params string[] argumente)
    {
        var start = new ProcessStartInfo(Dienstdatei, argumente) { RedirectStandardOutput = true, RedirectStandardError = true };
        Setze(start);
        using var prozess = Process.Start(start)!;
        var fehler = prozess.StandardError.ReadToEndAsync();
        var ausgabe = prozess.StandardOutput.ReadToEnd().Trim();
        Assert.True(prozess.WaitForExit(10_000), "Befehlszeile hängt");
        return (prozess.ExitCode, ausgabe, fehler.Result.Trim());
    }

    /// <summary>Die Antwort auf „stand“ direkt am Socket, ohne einen Prozess zu starten: zum Messen.</summary>
    public string StandAmSocket()
    {
        using var socket = new System.Net.Sockets.Socket(
            System.Net.Sockets.AddressFamily.Unix, System.Net.Sockets.SocketType.Stream,
            System.Net.Sockets.ProtocolType.Unspecified);
        socket.ReceiveTimeout = 3000;
        socket.Connect(new System.Net.Sockets.UnixDomainSocketEndPoint(
            Path.Combine(_umgebung["XDG_RUNTIME_DIR"], "emoji-feld.sock")));
        socket.Send("stand\n"u8);
        using var strom = new System.Net.Sockets.NetworkStream(socket);
        using var leser = new StreamReader(strom);
        return leser.ReadLine() ?? string.Empty;
    }

    /// <summary>Führt ein KWin-Skript aus.</summary>
    public void KWinSkript(string inhalt)
    {
        var name = "ef-" + Guid.NewGuid().ToString("N");
        var skript = Schreibe(name + ".js", inhalt);
        var nummer = Ausgabe("qdbus6", "org.kde.KWin", "/Scripting", "org.kde.kwin.Scripting.loadScript", skript, name);
        Ausgabe("qdbus6", "org.kde.KWin", $"/Scripting/Script{nummer}", "org.kde.kwin.Script.run");
        Thread.Sleep(300);
    }

    public JsonElement Stand() => JsonDocument.Parse(Feld("stand")).RootElement;

    public bool Ist(string feld) => Feld("stand") is var s && s.StartsWith('{') && JsonDocument.Parse(s).RootElement.GetProperty(feld).GetBoolean();

    /// <summary>Startet ein Programm, das bis zum Ende des Tests laufen darf; Dispose räumt es ab.</summary>
    public Process Starte(string programm, string plattform, params string[] argumente)
    {
        var prozess = Rufe(programm, plattform, argumente);
        _programme.Add(prozess);
        return prozess;
    }

    // Kurzläufer: der Aufrufer gibt den Prozess selbst wieder frei.
    private Process Rufe(string programm, string plattform, params string[] argumente)
    {
        var prozess = Process.Start(Startangaben(programm, plattform, argumente))!;
        prozess.ErrorDataReceived += (_, e) => _fehler.Add(e.Data);
        prozess.BeginErrorReadLine();
        return prozess;
    }

    private ProcessStartInfo Startangaben(string programm, string plattform, params string[] argumente)
    {
        var start = new ProcessStartInfo(programm, argumente) { RedirectStandardOutput = true, RedirectStandardError = true };
        Setze(start);

        foreach (var (name, wert) in _sitzung)
        {
            start.Environment[name] = wert;
        }

        start.Environment["QT_QPA_PLATFORM"] = plattform;
        start.Environment["GDK_BACKEND"] = plattform == "xcb" ? "x11" : "wayland";
        return start;
    }

    /// <summary>Startet ein Programm mit Textfeld und wartet, bis es sich beim Dienst gemeldet hat.</summary>
    public Process MitTextfeld(string programm, params string[] argumente)
    {
        var prozess = Starte(programm, "wayland", argumente);
        Warte(() => Ist("textfeld"), "kein Textfeld gemeldet");
        Thread.Sleep(700);
        return prozess;
    }

    public string Merker => Path.Combine(Ordner, "state", "emoji-feld", "einbau-vorher");

    /// <summary>Führt ein Skript in diesem Desktop aus und verlangt Erfolg.</summary>
    public string Skript(string pfad, params string[] argumente)
    {
        using var prozess = Rufe("/bin/bash", "wayland", [pfad, .. argumente]);
        var ausgabe = prozess.StandardOutput.ReadToEnd();
        Assert.True(prozess.WaitForExit(60_000), "Skript hängt");
        Assert.True(prozess.ExitCode == 0, $"Skript {pfad} endete mit {prozess.ExitCode}: {ausgabe}\n--- Fehlerausgabe ---\n{string.Join('\n', _fehler)}\n--- kwin.log ---\n{Ende(Protokoll)}");
        return ausgabe.Trim();
    }

    /// <summary>Wie <see cref="Skript"/>, ohne Erfolg zu verlangen: mit Endwert und Fehlerausgabe.</summary>
    public (int Endwert, string Ausgabe, string Fehler) Versuche(string pfad, params string[] argumente)
    {
        using var prozess = Process.Start(Startangaben("/bin/bash", "wayland", [pfad, .. argumente]))!;
        var fehler = prozess.StandardError.ReadToEndAsync();
        var ausgabe = prozess.StandardOutput.ReadToEndAsync();
        Assert.True(prozess.WaitForExit(60_000), "Skript hängt");
        return (prozess.ExitCode, ausgabe.Result.Trim(), fehler.Result.Trim());
    }

    /// <summary>
    /// Ein Skript für <see cref="Versuche"/>, das das folgende ausführt, als verschluckte KWin neue Wahlen: die
    /// ersten <paramref name="schreibvorgaenge"/> Änderungen der Eingabemethode wirken nicht.
    /// </summary>
    public string VerschluckteWahl(int schreibvorgaenge) => Schreibe($"verschluckt-{schreibvorgaenge}.sh", $$"""
        #!/bin/bash
        uebrig={{schreibvorgaenge}}
        kwriteconfig6() {
          if [ "$uebrig" -gt 0 ]; then uebrig=$((uebrig - 1)); return 0; fi
          command kwriteconfig6 "$@"
        }
        source "$1" "${@:2}"
        """);

    /// <summary>Schaltet den n-ten Bildschirm ab oder an, so wie es die Bildschirmeinstellungen tun.</summary>
    public void Ausgang(int nummer, bool an)
    {
        using var verbindung = Verbindung.Zu(Path.Combine(_umgebung["XDG_RUNTIME_DIR"], "ef-test"));
        var geraete = verbindung.Angebote.Where(a => a.Schnittstelle == "kde_output_device_v2").ToList()
            .Select(g => verbindung.Binde(g, 2)).ToList();
        var verwaltung = verbindung.Binde("kde_output_management_v2", 2);
        verbindung.Rundreise();
        bool? angewendet = null;
        var aenderung = verbindung.Neu((opcode, _) => angewendet = opcode switch { 0 => true, 1 => false, _ => angewendet });
        verbindung.Sende(verwaltung, 0, new Schreiber().U(aenderung)); // create_configuration
        verbindung.Sende(aenderung, 0, new Schreiber().U(geraete[nummer]).I(an ? 1 : 0)); // enable
        verbindung.Sende(aenderung, 5); // apply
        Warte(() =>
        {
            verbindung.Rundreise();
            return angewendet is not null;
        }, "KWin antwortet nicht auf die Bildschirmeinstellung", 5000);
        Assert.True(angewendet, "KWin lehnt die Bildschirmeinstellung ab");
        Thread.Sleep(1000);
    }

    /// <summary>Eine eigene Verbindung zum Compositor dieses Desktops, als weiteres Programm.</summary>
    public Verbindung Verbinde() => Verbindung.Zu(Path.Combine(_umgebung["XDG_RUNTIME_DIR"], "ef-test"));

    public void Druecke(int code, bool gedrueckt)
    {
        _eingabe!.Sende(_fake, 10, new Schreiber().U((uint)code).U(gedrueckt ? 1u : 0u));
        _eingabe.Rundreise();
        Thread.Sleep(60);
    }

    public void Tippe(params int[] codes)
    {
        foreach (var code in codes)
        {
            Druecke(code, true);
            Druecke(code, false);
            Thread.Sleep(90);
        }
    }

    public void Klicke(double x, double y, bool rechts = false)
    {
        _eingabe!.Sende(_fake, 9, new Schreiber().Fix(x).Fix(y));
        _eingabe.Rundreise();
        Thread.Sleep(150);

        foreach (var zustand in new uint[] { 1, 0 })
        {
            _eingabe.Sende(_fake, 2, new Schreiber().U(rechts ? 0x111u : 0x110u).U(zustand));
            _eingabe.Rundreise();
            Thread.Sleep(60);
        }

        Thread.Sleep(200);
    }

    /// <summary>Zwei Klicks so dicht wie von Hand; <see cref="Klicke"/> wartet dafür zu lange.</summary>
    public void Doppelklicke(double x, double y)
    {
        _eingabe!.Sende(_fake, 9, new Schreiber().Fix(x).Fix(y));
        _eingabe.Rundreise();
        Thread.Sleep(150);

        foreach (var zustand in new uint[] { 1, 0, 1, 0 })
        {
            _eingabe.Sende(_fake, 2, new Schreiber().U(0x110).U(zustand));
            _eingabe.Rundreise();
            Thread.Sleep(60);
        }

        Thread.Sleep(300);
    }

    /// <summary>Setzt die Maus, ohne zu klicken.</summary>
    public void Maus(double x, double y)
    {
        _eingabe!.Sende(_fake, 9, new Schreiber().Fix(x).Fix(y));
        _eingabe.Rundreise();
        Thread.Sleep(150);
    }

    /// <summary>Wie <see cref="Maus"/>, ohne zu warten: so dicht kommen die Meldungen einer schnellen Maus.</summary>
    public void MausOhneWarten(double x, double y)
    {
        _eingabe!.Sende(_fake, 9, new Schreiber().Fix(x).Fix(y));
        _eingabe.Rundreise();
    }

    /// <summary>Drückt oder löst die linke Taste, um mitten in einem Zug nachzusehen.</summary>
    public void Maustaste(bool gedrueckt)
    {
        _eingabe!.Sende(_fake, 2, new Schreiber().U(0x110).U(gedrueckt ? 1u : 0u));
        _eingabe.Rundreise();
        Thread.Sleep(150);
    }

    /// <summary>Drückt links bei (x, y), führt die Maus in Schritten um (wegX, wegY) und lässt los.</summary>
    public void Ziehe(double x, double y, double wegX, double wegY)
    {
        void Nach(double zx, double zy)
        {
            _eingabe!.Sende(_fake, 9, new Schreiber().Fix(zx).Fix(zy));
            _eingabe.Rundreise();
            Thread.Sleep(120);
        }

        void Taste(uint zustand)
        {
            _eingabe!.Sende(_fake, 2, new Schreiber().U(0x110).U(zustand));
            _eingabe.Rundreise();
            Thread.Sleep(120);
        }

        Nach(x, y);
        Taste(1);

        for (var schritt = 1; schritt <= 5; schritt++)
        {
            Nach(x + (wegX * schritt / 5), y + (wegY * schritt / 5));
        }

        Taste(0);
        Thread.Sleep(500);
    }

    /// <summary>
    /// Wie <see cref="Ziehe"/>, aber die Maus bewegt sich wie eine echte: um Wege, nicht an Orte. Nur so meldet
    /// KWin eine relative Bewegung, an der das Ziehen am Größengriff hängt.
    /// </summary>
    public void ZieheWege(double x, double y, double wegX, double wegY, Action? mittendrin = null, int schritte = 8)
    {
        void Sende(ushort opcode, Schreiber argumente)
        {
            _eingabe!.Sende(_fake, opcode, argumente);
            _eingabe.Rundreise();
            Thread.Sleep(120);
        }

        Sende(9, new Schreiber().Fix(x).Fix(y));
        Sende(2, new Schreiber().U(0x110).U(1));

        for (var schritt = 0; schritt < schritte; schritt++)
        {
            Sende(1, new Schreiber().Fix(wegX / schritte).Fix(wegY / schritte));
        }

        mittendrin?.Invoke();
        Sende(2, new Schreiber().U(0x110).U(0));
        Thread.Sleep(500);
    }

    /// <summary>Dreht das Mausrad über (x, y) um so viele Rasten; negativ: vom Körper weg.</summary>
    public void Rad(double x, double y, int rasten)
    {
        _eingabe!.Sende(_fake, 9, new Schreiber().Fix(x).Fix(y));
        _eingabe.Rundreise();
        Thread.Sleep(150);

        for (var i = 0; i < Math.Abs(rasten); i++)
        {
            _eingabe.Sende(_fake, 3, new Schreiber().U(0).Fix(15 * Math.Sign(rasten)));
            _eingabe.Rundreise();
            Thread.Sleep(150);
        }

        Thread.Sleep(200);
    }

    /// <summary>Lage des Eingabe-Panels laut KWin (x, y, Breite, Höhe).</summary>
    public (double X, double Y, double Breite, double Hoehe) Panel() => Fenster("w.inputMethod");

    /// <summary>Lage des ersten Fensters, auf das die Bedingung (KWin-Skript, Fenster w) zutrifft.</summary>
    public (double X, double Y, double Breite, double Hoehe) Fenster(string bedingung)
    {
        var marke = "PANEL-" + Guid.NewGuid().ToString("N");
        var skript = Schreibe(marke + ".js",
            "for (const w of workspace.windowList()) { if (" + bedingung + ") { const g = w.frameGeometry; " +
            $"print('{marke} ' + g.x + ' ' + g.y + ' ' + g.width + ' ' + g.height); }} }}");
        var nummer = Ausgabe("qdbus6", "org.kde.KWin", "/Scripting", "org.kde.kwin.Scripting.loadScript", skript, marke);
        Ausgabe("qdbus6", "org.kde.KWin", $"/Scripting/Script{nummer}", "org.kde.kwin.Script.run");
        string? zeile = null;
        Warte(() => (zeile = Protokoll.Split('\n').FirstOrDefault(z => z.Contains(marke + " ", StringComparison.Ordinal))) is not null,
            $"KWin nennt kein Fenster mit {bedingung}");
        Assert.NotNull(zeile);
        var werte = zeile[(zeile.IndexOf(marke, StringComparison.Ordinal) + marke.Length + 1)..]
            .Split(' ').Select(w => double.Parse(w, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        return (werte[0], werte[1], werte[2], werte[3]);
    }

    public string Ausgabe(string programm, params string[] argumente)
    {
        using var prozess = Rufe(programm, "wayland", argumente);
        var ausgabe = prozess.StandardOutput.ReadToEnd().Trim();
        prozess.WaitForExit(20_000);
        return ausgabe;
    }

    /// <summary>Was der Dienst sich gemerkt hat.</summary>
    public JsonElement Verlauf() =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(Ordner, "state/emoji-feld/verlauf.json"))).RootElement;

    /// <summary>Wartet auf das Ende eines Eingabefeld-Programms und liefert, was darin stand.</summary>
    public static string Inhalt(Process programm)
    {
        Assert.True(programm.WaitForExit(10_000), "Das Programm hat die Eingabetaste nicht bekommen");
        return programm.StandardOutput.ReadToEnd().Trim();
    }

    public void Warte(Func<bool> bedingung, string sonst, int millisekunden = 20_000)
    {
        var uhr = Stopwatch.StartNew();

        while (!bedingung())
        {
            if (uhr.ElapsedMilliseconds >= millisekunden)
            {
                Assert.Fail($"{sonst}\n--- kwin.log ---\n{Ende(Protokoll)}");
            }

            Thread.Sleep(100);
        }
    }

    public void Dispose()
    {
        foreach (var programm in _programme.Where(p => !p.HasExited))
        {
            programm.Kill(entireProcessTree: true);
        }

        _eingabe?.Dispose();
        File.WriteAllText(Path.Combine(Ordner, "sitzung.env.fertig"), string.Empty);

        if (!_desktop.WaitForExit(15_000))
        {
            _desktop.Kill(entireProcessTree: true);
            _desktop.WaitForExit(5_000);
        }

        BeendeNachzuegler();

        // Nie durch eine Einhängung hindurch löschen.
        if (File.ReadLines("/proc/mounts").Any(z => z.Contains(Ordner + "/", StringComparison.Ordinal)))
        {
            return;
        }

        try
        {
            Directory.Delete(Ordner, recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Nachzügler des Desktops schreiben noch: der Ordner bleibt im Temp-Verzeichnis liegen.
        }
    }

    private static string Ende(string text) => text.Length > 3000 ? text[^3000..] : text;

    // Nur Prozesse, deren Umgebung auf den Laufzeitordner genau dieses Test-Desktops zeigt.
    private void BeendeNachzuegler()
    {
        var kennung = "XDG_RUNTIME_DIR=" + _umgebung["XDG_RUNTIME_DIR"];

        foreach (var ordner in Directory.EnumerateDirectories("/proc"))
        {
            if (!int.TryParse(Path.GetFileName(ordner), out var nummer) || nummer == Environment.ProcessId)
            {
                continue;
            }

            try
            {
                if (File.ReadAllText(Path.Combine(ordner, "environ")).Split('\0').Contains(kennung))
                {
                    using var prozess = Process.GetProcessById(nummer);
                    prozess.Kill();
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException
                                          or InvalidOperationException)
            {
                // Fremder oder inzwischen beendeter Prozess.
            }
        }
    }

    private void Setze(ProcessStartInfo start)
    {
        foreach (var name in Fremd)
        {
            start.Environment.Remove(name);
        }

        foreach (var (name, wert) in _umgebung)
        {
            start.Environment[name] = wert;
        }
    }

    private string Schreibe(string relativ, string inhalt)
    {
        var pfad = Path.Combine(Ordner, relativ);
        Directory.CreateDirectory(Path.GetDirectoryName(pfad)!);
        File.WriteAllText(pfad, inhalt.ReplaceLineEndings("\n"));
        File.SetUnixFileMode(pfad, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        return pfad;
    }

    private Process StarteDesktop(int skalierung, int ausgaenge)
    {
        var sitzungsdatei = Path.Combine(Ordner, "sitzung.env");
        var bus = Schreibe("bus.conf", $"""
            <!DOCTYPE busconfig PUBLIC "-//freedesktop//DTD D-Bus Bus Configuration 1.0//EN"
             "http://www.freedesktop.org/standards/dbus/1.0/busconfig.dtd">
            <busconfig>
              <type>session</type>
              <listen>unix:dir={_umgebung["XDG_RUNTIME_DIR"]}</listen>
              <policy context="default">
                <allow send_destination="*" eavesdrop="true"/>
                <allow eavesdrop="true"/>
                <allow own="*"/>
              </policy>
            </busconfig>
            """);
        var kwin = $"ulimit -c 0; exec timeout 120 dbus-run-session --config-file='{bus}' -- " +
                   $"kwin_wayland --virtual --output-count {ausgaenge} --width {1280 * skalierung} " +
                   $"--height {800 * skalierung} --scale {skalierung} --socket ef-test --xwayland --no-lockscreen " +
                   (_einbau ? "--no-kactivities " : "--no-global-shortcuts --no-kactivities --inputmethod \"$1\" ") +
                   "--exit-with-session \"$2\" > \"$3\" 2>&1";
        var sitzung = Schreibe("start.sh", $"#!/bin/sh\nexec \"{Path.Combine(Ordner, "sitzung.sh")}\" \"{sitzungsdatei}\"\n");
        var start = new ProcessStartInfo("/bin/sh", ["-c", kwin, "sh", Dienstdatei, sitzung, Path.Combine(Ordner, "kwin.log")]);
        Setze(start);
        if (!_rechtepruefung)
        {
            start.Environment["KWIN_WAYLAND_NO_PERMISSION_CHECKS"] = "1";
        }

        start.Environment["KWIN_SCREENSHOT_NO_PERMISSION_CHECKS"] = "1";
        start.Environment["KDE_DEBUG"] = "1"; // kein Absturzfenster, falls doch etwas abstürzt
        start.Environment["QT_LOGGING_RULES"] = "kwin_scripting.debug=true";

        if (_waylandProtokoll)
        {
            start.Environment["WAYLAND_DEBUG"] = "server";
        }
        return Process.Start(start)!;
    }

    private void VerbindeEingabe()
    {
        var sitzungsdatei = Path.Combine(Ordner, "sitzung.env");
        Warte(() => File.Exists(sitzungsdatei), "Der Test-Desktop startet nicht");

        foreach (var zeile in File.ReadAllLines(sitzungsdatei).Select(z => z.Split('=', 2)).Where(z => z.Length == 2))
        {
            _sitzung[zeile[0]] = zeile[1];
        }

        Assert.Equal("ef-test", _sitzung["WAYLAND_DISPLAY"]);
        _eingabe = Verbindung.Zu(Path.Combine(_umgebung["XDG_RUNTIME_DIR"], "ef-test"));
        _fake = _eingabe.Binde("org_kde_kwin_fake_input", 6);
        _eingabe.Sende(_fake, 0, new Schreiber().S("emoji-feld-test").S("Integrationstest"));
        _eingabe.Rundreise();

        if (!_einbau)
        {
            Warte(() => Feld("stand").StartsWith('{'), "Der Dienst antwortet nicht");
        }
    }
}
