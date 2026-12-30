using System.Globalization;
using EmojiFeld.Dienst;

const string Hilfe = """
    emoji-feld umschalten   Feld öffnen oder schließen (Win+.)
    emoji-feld einsetzen <Name>
                            Baustein oder Ablauf wie seine Strg-Taste (etwa für eine Maustaste);
                            ein Ablauf ohne Freigabe wird nur gezeigt
    emoji-feld stopp        einen laufenden Ablauf anhalten
    emoji-feld stand        Zustand des Dienstes
    emoji-feld ende         Dienst beenden
    emoji-feld nachbild aus|puffer|bildschirm
                            zum Vergleichen: was beim Schließen gegen ein Nachbild geschieht (bis Dienstende)

    Ohne Befehl läuft der Dienst; KWin startet ihn als Eingabemethode (WAYLAND_SOCKET).
    """;

static void Melde(string text) => Console.Error.WriteLine($"emoji-feld: {text}");

var befehl = args.Length > 0 ? args[0] : "dienst";

if (befehl is "dienst")
{
    var vererbt = Environment.GetEnvironmentVariable("WAYLAND_SOCKET");

    if (!int.TryParse(vererbt, NumberStyles.None, CultureInfo.InvariantCulture, out var deskriptor))
    {
        Console.Error.WriteLine(Hilfe);
        return 2;
    }

    // Kindprozesse sollen die Verbindung nicht erben.
    Environment.SetEnvironmentVariable("WAYLAND_SOCKET", null);

    try
    {
        return Zusammenbau.Dienst(deskriptor, Melde);
    }
    catch (Exception e)
    {
        // Nur der Start: in der Schleife fängt der Absturzschutz. Nach diesem Ende startet KWin nicht neu,
        // Win+. führt dann zur Ersatz-Auswahl.
        Melde($"{e.GetType().Name}: {e.Message}");
        return 1;
    }
}

if (befehl == "nachbild" && args.Length == 2)
{
    befehl = $"nachbild {args[1]}";
}
else if (befehl == "einsetzen" && args.Length >= 2 && !args[1..].Any(a => a.Contains('\n')))
{
    befehl = Befehle.Einsetzen + string.Join(' ', args[1..]);
}
else if (befehl is not ("umschalten" or "stand" or "stopp" or "ende"))
{
    Console.Error.WriteLine(Hilfe);
    return 2;
}

var antwort = Steuersocket.Sende(Pfade.Steuersocket, befehl);

if (antwort.Ok && antwort.Wert != Absturzschutz.Fehlerantwort)
{
    if (Befehle.Grund(antwort.Wert) is { } warum)
    {
        Melde(warum);
        return 1;
    }

    Console.WriteLine(antwort.Wert);
    return antwort.Wert is "ersatz-fehlt" or "unbekannt" ? 1 : 0;
}

var grund = antwort.Ok ? "Der Dienst meldet einen Fehler" : $"Dienst nicht erreichbar ({antwort.Fehler})";

// Win+. soll nie ins Leere gehen.
if (befehl == "umschalten" && Zusammenbau.Ersatz(Optionen.Lade(Pfade.Konfiguration, Melde), Melde).Oeffne())
{
    Melde($"{grund}: Ersatz-Auswahl gestartet.");
    return 0;
}

Melde($"{grund}.");
return 1;
