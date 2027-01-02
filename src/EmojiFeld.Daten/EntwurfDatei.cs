using System.Text.Json;
using System.Text.Json.Serialization;
using EmojiFeld.Anwendung;
using EmojiFeld.Kern;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Daten;

/// <summary>Die Entwurfsdatei auf der Platte.</summary>
internal sealed class Entwurfsinhalt
{
    public const int AktuelleFassung = 1;

    public int Fassung { get; set; } = AktuelleFassung;

    public Titelziel? Ziel { get; set; }

    public string? Bezug { get; set; }

    public string? Anfang { get; set; }

    public Pufferinhalt? Titel { get; set; }

    public bool ImTitel { get; set; }

    public bool Zurueckgestellt { get; set; }

    // Nur bei Abläufen; fehlen sie, gelten die Einstellung und die gewählte Zeile.
    public Ablaufansicht? Ansicht { get; set; }

    public bool? ImWert { get; set; }

    public bool? AufPlus { get; set; }

    public Textinhalt? Inhalt { get; set; }
}

internal sealed class Pufferinhalt
{
    public string? Text { get; set; }

    public int Cursor { get; set; }

    public int Anker { get; set; }
}

internal sealed class Textinhalt
{
    public Herkunft? Art { get; set; }

    public string? Anfang { get; set; }

    public Pufferinhalt? Puffer { get; set; }

    public string? Stand { get; set; }
}

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    UseStringEnumConverter = true,
    WriteIndented = true)]
[JsonSerializable(typeof(Entwurfsinhalt))]
internal sealed partial class EntwurfJson : JsonSerializerContext;

/// <summary>
/// Der ungespeicherte Entwurf, nur für den Benutzer lesbar (0600). Geschrieben atomar; ohne Entwurf gibt es weder
/// die Datei noch ihre Vorfassung. Was sich nicht lesen lässt oder von einer neueren Version stammt, wird
/// beiseitegelegt statt überschrieben; geht auch das nicht, wird nichts mehr geschrieben.
/// </summary>
public sealed class EntwurfDatei(string pfad, Action<string> warne) : IEntwurfsspeicher
{
    private const UnixFileMode NurIch = UnixFileMode.UserRead | UnixFileMode.UserWrite;

    private bool _gesperrt;

    private string Vorher => pfad + ".vorher";

    public Entwurfsladung Lade()
    {
        try
        {
            if (!File.Exists(pfad))
            {
                return new Entwurfsladung();
            }

            var inhalt = JsonSerializer.Deserialize(File.ReadAllBytes(pfad), EntwurfJson.Default.Entwurfsinhalt)
                ?? throw new JsonException("leer");

            if (inhalt.Fassung > Entwurfsinhalt.AktuelleFassung)
            {
                return Weg("neuer", "stammt von einer neueren Version");
            }

            return Aus(inhalt) is { } entwurf
                ? new Entwurfsladung(entwurf)
                : Weg("kaputt", "ist unvollständig");
        }
        catch (JsonException e)
        {
            // Nur die Stelle: die Meldung könnte Text aus dem Entwurf nennen.
            return Weg("kaputt", $"ist beschädigt (Zeile {e.LineNumber + 1})");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return Weg("kaputt", $"ist nicht lesbar ({e.GetType().Name})");
        }
    }

    public bool Speichere(Entwurf? entwurf)
    {
        if (_gesperrt)
        {
            return false;
        }

        try
        {
            if (entwurf is null)
            {
                File.Delete(pfad);
                File.Delete(Vorher);
                File.Delete(pfad + ".neu");
            }
            else
            {
                PrivaterOrdner.LegeAn(Path.GetDirectoryName(Path.GetFullPath(pfad))!);
                var inhalt = Von(entwurf);
                SichereDatei.Schreibe(
                    pfad, datei => JsonSerializer.Serialize(datei, inhalt, EntwurfJson.Default.Entwurfsinhalt), NurIch);
            }

            return true;
        }
        catch (DirectoryNotFoundException) when (entwurf is null)
        {
            return true; // ohne Ordner gibt es auch keine Datei
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            warne($"Entwurf nicht speicherbar: {e.GetType().Name}");
            return false;
        }
    }

    private Entwurfsladung Weg(string warum, string was)
    {
        if (Beiseite.Lege(pfad, warum) is { } ziel)
        {
            // Die Vorfassung ist der letzte lesbare Stand: das nächste Speichern oder Verwerfen nähme sie mit.
            if (File.Exists(Vorher) && Beiseite.Lege(Vorher, warum) is null)
            {
                warne($"{Vorher} lässt sich nicht beiseitelegen.");
            }

            warne($"{pfad} {was}; aufbewahrt als {ziel}.");
            return new Entwurfsladung(Hinweis: "Der gemerkte Entwurf war nicht lesbar; er liegt beiseite.");
        }

        _gesperrt = true;
        warne($"{pfad} {was} und lässt sich nicht beiseitelegen: Entwürfe werden nicht gespeichert.");
        return new Entwurfsladung(Hinweis: "Entwurfsdatei nicht lesbar: Entwürfe werden nicht gespeichert.");
    }

    // Nur was zusammenpasst, wird wieder ein Entwurf; alles andere ist eine kaputte Datei.
    private static Entwurf? Aus(Entwurfsinhalt i)
    {
        if (i is not { Ziel: { } ziel, Anfang: { } anfang } || !Enum.IsDefined(ziel) || Puffer(i.Titel) is not { } titel
            || (i.Ansicht is { } ansicht && !Enum.IsDefined(ansicht)))
        {
            return null;
        }

        var inhalt = i.Inhalt is { } text ? Text(text) : null;
        var passt = ziel switch
        {
            Titelziel.Bearbeiten => i.Bezug is not null && inhalt is { Stand: not null },
            Titelziel.Umbenennen => i.Bezug is not null && i.Inhalt is null,
            _ => i.Inhalt is null || inhalt is not null,
        };

        return passt
            ? new Entwurf(ziel, i.Bezug, anfang)
            {
                Titel = titel,
                Inhalt = inhalt,
                ImTitel = i.ImTitel,
                Zurueckgestellt = i.Zurueckgestellt,
                Ansicht = i.Ansicht,
                ImWert = i.ImWert ?? false,
                AufPlus = i.AufPlus ?? false,
            }
            : null;
    }

    private static Schreibtext? Text(Textinhalt i) =>
        i is { Art: { } art, Anfang: { } anfang } && Enum.IsDefined(art) && Puffer(i.Puffer) is { } puffer
            ? new Schreibtext(art, anfang) { Puffer = puffer, Stand = i.Stand }
            : null;

    private static Editierpuffer? Puffer(Pufferinhalt? i) =>
        i?.Text is { } text ? Editierpuffer.Aus(text, i.Cursor, i.Anker) : null;

    private static Entwurfsinhalt Von(Entwurf entwurf) => new()
    {
        Ziel = entwurf.Ziel,
        Bezug = entwurf.Bezug,
        Anfang = entwurf.Anfang,
        Titel = Von(entwurf.Titel),
        ImTitel = entwurf.ImTitel,
        Zurueckgestellt = entwurf.Zurueckgestellt,
        Ansicht = entwurf.Ansicht,
        ImWert = entwurf.ImWert ? true : null,
        AufPlus = entwurf.AufPlus ? true : null,
        Inhalt = entwurf.Inhalt is { } inhalt
            ? new Textinhalt
            {
                Art = inhalt.Art,
                Anfang = inhalt.Anfang,
                Puffer = Von(inhalt.Puffer),
                Stand = inhalt.Stand,
            }
            : null,
    };

    private static Pufferinhalt Von(Editierpuffer puffer) =>
        new() { Text = puffer.Text, Cursor = puffer.Cursor, Anker = puffer.Anker };
}
