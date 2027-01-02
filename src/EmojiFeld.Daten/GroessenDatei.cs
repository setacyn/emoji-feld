using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using EmojiFeld.Anwendung;
using EmojiFeld.Kern;

namespace EmojiFeld.Daten;

/// <summary>Die Größendatei auf der Platte.</summary>
internal sealed class Groesseninhalt
{
    public const int AktuelleFassung = 1;

    public int Fassung { get; set; } = AktuelleFassung;

    public int? Spalten { get; set; }

    public int? Zeilen { get; set; }

    public int? Zoom { get; set; }
}

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    WriteIndented = true)]
[JsonSerializable(typeof(Groesseninhalt))]
internal sealed partial class GroessenJson : JsonSerializerContext;

/// <summary>
/// Die gemerkte Größe, geschrieben wie der Verlauf: atomar, mit „.vorher“, Unlesbares und Neueres bleiben
/// unangetastet, Beschädigtes wird beiseitegelegt. Der Standard entfernt die Datei.
/// </summary>
public sealed class GroessenDatei(string pfad, Action<string> warne) : IGroessenspeicher
{
    private bool _gesperrt;

    public Groesse Lade()
    {
        try
        {
            if (!File.Exists(pfad))
            {
                return new Groesse();
            }

            var inhalt = JsonSerializer.Deserialize(File.ReadAllBytes(pfad), GroessenJson.Default.Groesseninhalt)
                ?? throw new JsonException("leer");

            if (inhalt.Fassung > Groesseninhalt.AktuelleFassung)
            {
                _gesperrt = true;
                warne($"{pfad} stammt von einer neueren Version; sie bleibt unverändert.");
                return new Groesse();
            }

            return new Groesse(inhalt.Spalten, inhalt.Zeilen, inhalt.Zoom);
        }
        catch (JsonException e)
        {
            warne($"{pfad} ist beschädigt: {e.Message}");
            LegeBeiseite();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _gesperrt = true;
            warne($"{pfad} ist nicht lesbar, die Größe wird nicht gemerkt: {e.Message}");
        }

        return new Groesse();
    }

    public void Speichere(Groesse groesse)
    {
        if (_gesperrt)
        {
            return;
        }

        try
        {
            if (!groesse.IstStandard)
            {
                var inhalt = new Groesseninhalt { Spalten = groesse.Spalten, Zeilen = groesse.Zeilen, Zoom = groesse.Zoom };
                SichereDatei.Schreibe(
                    pfad, datei => JsonSerializer.Serialize(datei, inhalt, GroessenJson.Default.Groesseninhalt));
            }
            else if (File.Exists(pfad))
            {
                Dateirechte.Hier.Entferne(pfad);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            warne($"Größe nicht speicherbar: {e.Message}");
        }
    }

    private void LegeBeiseite()
    {
        var ziel = $"{pfad}.kaputt-{DateTime.Now.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture)}";

        try
        {
            File.Move(pfad, ziel);
            warne($"Beschädigte Datei aufbewahrt als {ziel}.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _gesperrt = true;
            warne($"Beschädigte Datei lässt sich nicht beiseitelegen, die Größe wird nicht gemerkt: {e.Message}");
        }
    }
}
