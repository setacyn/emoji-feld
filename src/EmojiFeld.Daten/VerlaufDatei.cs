using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using EmojiFeld.Anwendung;
using EmojiFeld.Kern;

namespace EmojiFeld.Daten;

/// <summary>Die Verlaufsdatei auf der Platte.</summary>
internal sealed class Verlaufsinhalt
{
    public const int AktuelleFassung = 1;

    public int Fassung { get; set; } = AktuelleFassung;

    public List<string>? Zuletzt { get; set; }

    public List<string>? Favoriten { get; set; }

    public Dictionary<string, int>? Haeufigkeit { get; set; }

    public Dictionary<string, string>? Hauttoene { get; set; }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = true)]
[JsonSerializable(typeof(Verlaufsinhalt))]
internal sealed partial class VerlaufJson : JsonSerializerContext;

/// <summary>
/// Zuletzt, Häufig, Favoriten und Hauttöne in einer Datei. Der Verlauf soll nie verloren gehen: atomar
/// geschrieben, die Vorgängerfassung bleibt als „.vorher“ liegen, und was nicht lesbar ist, wird beiseitegelegt
/// statt überschrieben.
/// </summary>
public sealed class VerlaufDatei(string pfad, string? startbestandPfad, Action<string> warne) : IVerlaufspeicher
{
    private bool _gesperrt;

    private string Vorher => pfad + ".vorher";

    /// <summary>Die Liste der Fassung 0.1 (ein Zeichen je Zeile, neuestes oben); sie bleibt liegen.</summary>
    public string? FruehereListe { get; init; }

    public Verlauf Lade()
    {
        if (!File.Exists(pfad) && !File.Exists(Vorher))
        {
            return Startbestand();
        }

        if (Versuche(pfad, beiseite: true) is { } aktuell)
        {
            return aktuell;
        }

        if (!_gesperrt && Versuche(Vorher, beiseite: false) is { } vorher)
        {
            warne($"Verlauf aus der Vorgängerfassung {Vorher} geladen.");
            return vorher;
        }

        return Verlauf.Leer;
    }

    public void Speichere(Verlauf verlauf)
    {
        if (_gesperrt)
        {
            return;
        }

        var inhalt = new Verlaufsinhalt
        {
            Zuletzt = [.. verlauf.Zuletzt],
            Favoriten = [.. verlauf.Favoriten],
            Haeufigkeit = new(verlauf.Zaehler),
            Hauttoene = new(verlauf.Toene),
        };

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(pfad))!);
            var neben = pfad + ".neu";

            using (var datei = new FileStream(neben, FileMode.Create, FileAccess.Write))
            {
                JsonSerializer.Serialize(datei, inhalt, VerlaufJson.Default.Verlaufsinhalt);
                datei.Flush(flushToDisk: true);
            }

            if (File.Exists(pfad))
            {
                File.Copy(pfad, Vorher, overwrite: true);
            }

            File.Move(neben, pfad, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            warne($"Verlauf nicht speicherbar: {e.Message}");
        }
    }

    private Verlauf? Versuche(string datei, bool beiseite)
    {
        if (!File.Exists(datei))
        {
            return null;
        }

        try
        {
            var inhalt = JsonSerializer.Deserialize(File.ReadAllBytes(datei), VerlaufJson.Default.Verlaufsinhalt)
                ?? throw new JsonException("leer");

            if (inhalt.Fassung > Verlaufsinhalt.AktuelleFassung)
            {
                _gesperrt = true;
                warne($"{datei} stammt von einer neueren Version; sie bleibt unverändert.");
                return null;
            }

            return Aus(inhalt);
        }
        catch (JsonException e)
        {
            warne($"{datei} ist beschädigt: {e.Message}");

            if (beiseite)
            {
                LegeBeiseite(datei);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Unlesbar heißt nicht kaputt: dann wird auch nichts darüber geschrieben.
            _gesperrt = true;
            warne($"{datei} ist nicht lesbar, der Verlauf wird nicht gespeichert: {e.Message}");
        }

        return null;
    }

    private void LegeBeiseite(string datei)
    {
        var ziel = $"{datei}.kaputt-{DateTime.Now.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture)}";

        try
        {
            File.Move(datei, ziel);
            warne($"Beschädigte Datei aufbewahrt als {ziel}.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _gesperrt = true;
            warne($"Beschädigte Datei lässt sich nicht beiseitelegen, der Verlauf wird nicht gespeichert: {e.Message}");
        }
    }

    private static Verlauf Aus(Verlaufsinhalt inhalt) => new()
    {
        Zuletzt = Sauber(inhalt.Zuletzt),
        Favoriten = Sauber(inhalt.Favoriten),
        Zaehler = (inhalt.Haeufigkeit ?? []).Where(p => p.Value > 0).ToDictionary(StringComparer.Ordinal),
        Toene = (inhalt.Hauttoene ?? []).Where(p => !string.IsNullOrEmpty(p.Value)).ToDictionary(StringComparer.Ordinal),
    };

    private static List<string> Sauber(List<string>? liste) =>
        (liste ?? []).Where(z => !string.IsNullOrEmpty(z)).Distinct(StringComparer.Ordinal).ToList();

    // Solange es keinen Verlauf gibt: die Liste der früheren Fassung, dahinter der Bestand der KDE-Auswahl.
    private Verlauf Startbestand() =>
        Verlauf.Leer with { Zuletzt = Sauber([.. Zeilen(FruehereListe), .. AusKde()]) };

    // „recent=“ im Abschnitt [Emojier] der Zustandsdatei.
    private List<string> AusKde()
    {
        var imAbschnitt = false;

        foreach (var zeile in Zeilen(startbestandPfad))
        {
            if (zeile.StartsWith('['))
            {
                imAbschnitt = zeile == "[Emojier]";
            }
            else if (imAbschnitt && zeile.StartsWith("recent=", StringComparison.Ordinal))
            {
                return [.. zeile["recent=".Length..].Split(',')];
            }
        }

        return [];
    }

    private string[] Zeilen(string? datei)
    {
        try
        {
            return datei is not null && File.Exists(datei) ? File.ReadAllLines(datei) : [];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            warne($"Startbestand {datei} nicht lesbar: {e.Message}");
            return [];
        }
    }
}
