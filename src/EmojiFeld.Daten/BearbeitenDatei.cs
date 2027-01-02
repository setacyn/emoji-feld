using System.Text.Json;
using System.Text.Json.Serialization;
using EmojiFeld.Anwendung;

namespace EmojiFeld.Daten;

/// <summary>Die Datei mit der Wahl „im Feld oder extern bearbeiten“.</summary>
internal sealed class Bearbeiteninhalt
{
    public const int AktuelleFassung = 1;

    public int Fassung { get; set; } = AktuelleFassung;

    public Bearbeitungsart? Bearbeiten { get; set; }
}

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true,
    WriteIndented = true)]
[JsonSerializable(typeof(Bearbeiteninhalt))]
internal sealed partial class BearbeitenJson : JsonSerializerContext;

/// <summary>
/// Was das Häkchen „extern öffnen“ gemerkt hat, geschrieben wie die Größe: atomar, Unlesbares und Neueres bleiben
/// unangetastet, Beschädigtes wird beiseitegelegt. Gleicht die Wahl der Konfiguration, entfällt die Datei.
/// </summary>
public sealed class BearbeitenDatei(string pfad, Action<string> warne) : IBearbeitungsspeicher
{
    private bool _gesperrt;

    public Bearbeitungsart? Lade()
    {
        try
        {
            if (!File.Exists(pfad))
            {
                return null;
            }

            var inhalt = JsonSerializer.Deserialize(File.ReadAllBytes(pfad), BearbeitenJson.Default.Bearbeiteninhalt)
                ?? throw new JsonException("leer");

            if (inhalt.Fassung > Bearbeiteninhalt.AktuelleFassung)
            {
                _gesperrt = true;
                warne($"{pfad} stammt von einer neueren Version; sie bleibt unverändert.");
                return null;
            }

            return inhalt.Bearbeiten is { } wahl && Enum.IsDefined(wahl) ? wahl : null;
        }
        catch (JsonException e)
        {
            warne($"{pfad} ist beschädigt: {e.Message}");

            if (Beiseite.Lege(pfad, "kaputt") is { } ziel)
            {
                warne($"Beschädigte Datei aufbewahrt als {ziel}.");
            }
            else
            {
                _gesperrt = true;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _gesperrt = true;
            warne($"{pfad} ist nicht lesbar, die Wahl wird nicht gemerkt: {e.Message}");
        }

        return null;
    }

    public void Speichere(Bearbeitungsart? wahl)
    {
        if (_gesperrt)
        {
            return;
        }

        try
        {
            if (wahl is { } art)
            {
                var inhalt = new Bearbeiteninhalt { Bearbeiten = art };
                SichereDatei.Schreibe(
                    pfad, datei => JsonSerializer.Serialize(datei, inhalt, BearbeitenJson.Default.Bearbeiteninhalt));
            }
            else if (File.Exists(pfad))
            {
                Dateirechte.Hier.Entferne(pfad);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            warne($"Wahl „extern öffnen“ nicht speicherbar: {e.Message}");
        }
    }
}
