using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using EmojiFeld.Anwendung.Ablaeufe;

namespace EmojiFeld.Daten;

/// <summary>Die Freigabendatei auf der Platte. Sie nennt Schlüssel, Abdrücke und Programme, keinen Schritt.</summary>
internal sealed class Freigabeninhalt
{
    public const int AktuelleFassung = 1;

    public int Fassung { get; set; } = AktuelleFassung;

    public List<Freigabe?>? Freigaben { get; set; }
}

internal sealed record Freigabe(string Ablauf, string Inhalt, string Programm);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = true)]
[JsonSerializable(typeof(Freigabeninhalt))]
internal sealed partial class FreigabenJson : JsonSerializerContext;

/// <summary>
/// Was auf diesem Rechner freigegeben ist. Liegt im Zustandsordner, nur für den Benutzer lesbar (0600), nie im
/// Datenordner: eine weitergegebene Datei kann sich so nicht selbst freigeben. Gelesen wird bei jeder Frage, damit
/// auch ein Löschen von Hand gilt. Was sich nicht lesen lässt, gibt nichts frei.
/// </summary>
public sealed class FreigabenDatei(string pfad, Action<string> warne) : IFreigaben
{
    private const UnixFileMode NurIch = UnixFileMode.UserRead | UnixFileMode.UserWrite;

    public bool Gilt(string ablauf, string abdruck, string programm) =>
        Lies().Liste.Contains(new Freigabe(ablauf, abdruck, programm));

    public bool Erteilt(string ablauf) => Lies().Liste.Exists(f => f.Ablauf == ablauf);

    public void Erteile(string ablauf, string abdruck, string programm)
    {
        var (liste, schreibbar) = Lies();
        var freigabe = new Freigabe(ablauf, abdruck, programm);

        if (schreibbar && !liste.Contains(freigabe))
        {
            liste.Add(freigabe);
            Speichere(liste);
        }
    }

    public void Entziehe(string ablauf)
    {
        var (liste, schreibbar) = Lies();

        if (schreibbar && liste.RemoveAll(f => f.Ablauf == ablauf) > 0)
        {
            Speichere(liste);
        }
    }

    public bool Ziehe(string von, string nach)
    {
        var (liste, schreibbar) = Lies();

        if (!schreibbar)
        {
            return false;
        }

        return !liste.Exists(f => f.Ablauf == von)
            || Speichere(liste.Select(f => f.Ablauf == von ? f with { Ablauf = nach } : f).Distinct().ToList());
    }

    // Neueres und Unlesbares bleibt, wie es ist; Beschädigtes wird beiseitegelegt.
    private (List<Freigabe> Liste, bool Schreibbar) Lies()
    {
        try
        {
            if (!File.Exists(pfad))
            {
                return ([], true);
            }

            var inhalt = JsonSerializer.Deserialize(File.ReadAllBytes(pfad), FreigabenJson.Default.Freigabeninhalt)
                ?? throw new JsonException("leer");

            if (inhalt.Fassung > Freigabeninhalt.AktuelleFassung)
            {
                warne($"{pfad} stammt von einer neueren Version; sie bleibt unverändert.");
                return ([], false);
            }

            return (inhalt.Freigaben?.OfType<Freigabe>().ToList() ?? [], true);
        }
        catch (JsonException)
        {
            warne($"{pfad} ist beschädigt: alle Freigaben sind neu zu erteilen.");
            return ([], LegeBeiseite());
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            warne($"{pfad} ist nicht lesbar: {e.GetType().Name}");
            return ([], false);
        }
    }

    private bool Speichere(List<Freigabe> liste)
    {
        try
        {
            PrivaterOrdner.LegeAn(Path.GetDirectoryName(Path.GetFullPath(pfad))!);
            var inhalt = new Freigabeninhalt { Freigaben = [.. liste] };
            SichereDatei.Schreibe(
                pfad, datei => JsonSerializer.Serialize(datei, inhalt, FreigabenJson.Default.Freigabeninhalt), NurIch);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            warne($"Freigaben nicht speicherbar: {e.GetType().Name}");
            return false;
        }
    }

    private bool LegeBeiseite()
    {
        var ziel = $"{pfad}.kaputt-{DateTime.Now.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture)}";

        try
        {
            File.Move(pfad, ziel);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            warne($"Beschädigte Datei lässt sich nicht beiseitelegen: {e.GetType().Name}");
            return false;
        }
    }
}
