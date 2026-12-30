using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace EmojiFeld.Daten;

/// <summary>Der Inhalt von „bausteine.json“.</summary>
internal sealed class Bausteineinstellungen
{
    public const int AktuelleFassung = 1;

    public int Fassung { get; set; } = AktuelleFassung;

    public Dictionary<string, Tasteneintrag?>? Tasten { get; set; }

    public List<Verweiseintrag?>? Verweise { get; set; }

    public Dictionary<string, Angabeneintrag?>? Angaben { get; set; }
}

/// <summary>Was auf einer Taste liegt: ein Baustein oder ein Text.</summary>
internal sealed class Tasteneintrag
{
    public string? Baustein { get; set; }

    public string? Text { get; set; }
}

/// <summary>Eine verlinkte Datei.</summary>
internal sealed class Verweiseintrag
{
    public string? Id { get; set; }

    public string? Name { get; set; }

    public string? Kategorie { get; set; }

    public string? Datei { get; set; }
}

internal sealed class Angabeneintrag
{
    public List<string?>? Stichworte { get; set; }

    public string? Einfuegen { get; set; }

    public bool? Sofort { get; set; }

    public bool? Platzhalter { get; set; }

    public string? Danach { get; set; }

    /// <summary>Nur bei Abläufen: „taste“ oder „esc“.</summary>
    public string? Stopp { get; set; }
}

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true,
    AllowDuplicateProperties = false,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true)]
[JsonSerializable(typeof(Bausteineinstellungen))]
internal sealed partial class BausteinJson : JsonSerializerContext;

/// <summary>
/// „bausteine.json“: gelesen, sobald sie sich ändert. Eine beschädigte oder neuere Datei bleibt, wie sie ist;
/// dann gilt der letzte gute Stand, sonst die Tasten ab Werk.
/// </summary>
internal sealed class BausteinDatei
{
    /// <summary>So entsteht die Datei beim ersten Start; so gilt auch, was in ihr fehlt.</summary>
    public const string Anfang = """
        {
          "fassung": 1,
          "tasten": {
            "links":  { "text": "←" },
            "hoch":   { "text": "↑" },
            "rechts": { "text": "→" },
            "runter": { "text": "↓" },
            ".":      { "text": "…" }
          },
          "verweise": [],
          "angaben": {}
        }

        """;

    private readonly string _pfad;
    private readonly Action<string> _warne;
    private readonly Bausteineinstellungen _vorgabe = Gelesen(System.Text.Encoding.UTF8.GetBytes(Anfang));
    private Bausteineinstellungen _gut;
    private (string Pfad, DateTime Zeit, long Laenge)? _stand;

    public BausteinDatei(string pfad, Action<string> warne)
    {
        _pfad = pfad;
        _warne = warne;
        _gut = _vorgabe;
    }

    public void Vergiss() => _stand = null;

    /// <summary>Was mit der Datei nicht stimmt.</summary>
    public string? Hinweis { get; private set; }

    /// <summary>Dieselbe Instanz, solange sich nichts geändert hat.</summary>
    public Bausteineinstellungen Gelten()
    {
        try
        {
            // Bei einem Link zählt sein Ziel, sonst fiele eine Änderung dort nicht auf.
            var stand = Dateistand.Von(_pfad);

            // Nur wirklich Fehlendes ergibt die Tasten ab Werk: ein Link ins Leere behält den letzten guten Stand.
            if (Dateistand.IstToterLink(_pfad))
            {
                Melde("bausteine.json ist nicht lesbar: die Verknüpfung führt zu keiner Datei.");
                _stand = null;
                return _gut;
            }

            if (stand.Laenge < 0)
            {
                (_stand, Hinweis) = (null, null);
                return _gut = _vorgabe;
            }

            if (stand != _stand)
            {
                // Länge 0 wird nicht gelesen: so sieht auch eine Pipe aus, an der das Lesen hängen bliebe.
                Uebernimm(stand.Laenge == 0 ? [] : File.ReadAllBytes(_pfad));
                _stand = stand;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Hinweis = "bausteine.json ist nicht lesbar.";
            _warne($"{_pfad} ist nicht lesbar: {e.GetType().Name}");
        }

        return _gut;
    }

    // Ins Protokoll nur, wenn es neu ist; gelesen wird bei jedem Öffnen.
    private void Melde(string hinweis)
    {
        if (Hinweis != hinweis)
        {
            Hinweis = hinweis;
            _warne($"{_pfad}: die Verknüpfung führt zu keiner Datei.");
        }
    }

    private void Uebernimm(byte[] inhalt)
    {
        Bausteineinstellungen gelesen;

        try
        {
            gelesen = Gelesen(inhalt);
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException)
        {
            // Die Meldung der Ausnahme könnte Inhalt nennen; genannt wird nur die Zeile.
            var zeile = (e as JsonException)?.LineNumber is { } nummer ? $" (Zeile {nummer + 1})" : string.Empty;
            Hinweis = $"bausteine.json ist beschädigt{zeile}.";
            _warne($"{_pfad} ist beschädigt{zeile}; sie bleibt unverändert.");
            BewahreKopie(_pfad, inhalt, "kaputt", _warne);
            return;
        }

        if (gelesen.Fassung > Bausteineinstellungen.AktuelleFassung)
        {
            Hinweis = "bausteine.json stammt von einer neueren Version.";
            _warne($"{_pfad} stammt von einer neueren Version; sie bleibt unverändert.");
            return;
        }

        Hinweis = null;
        gelesen.Tasten ??= _vorgabe.Tasten;
        _gut = gelesen;
    }

    /// <summary>
    /// Der eine Maßstab für „bausteine.json“: was er ablehnt, gilt als beschädigt und wird nie überschrieben.
    /// </summary>
    public static Bausteineinstellungen Gelesen(byte[] inhalt) =>
        JsonSerializer.Deserialize(OhneKennung(inhalt), BausteinJson.Default.Bausteineinstellungen)
        ?? throw new JsonException("leer");

    public static ReadOnlySpan<byte> OhneKennung(byte[] inhalt) =>
        inhalt.AsSpan(inhalt is [0xEF, 0xBB, 0xBF, ..] ? 3 : 0);

    /// <summary>
    /// Eine Kopie neben der Datei, je Stand einmal, damit Handarbeit nicht verloren geht („.kaputt-&lt;Zeit&gt;“,
    /// „.kommentiert-&lt;Zeit&gt;“).
    /// </summary>
    public static void BewahreKopie(string pfad, byte[] inhalt, string art, Action<string> warne)
    {
        try
        {
            var ordner = Path.GetDirectoryName(Path.GetFullPath(pfad))!;
            var vorhanden = Directory.EnumerateFiles(ordner, $"{Path.GetFileName(pfad)}.{art}-*")
                .Any(kopie => File.ReadAllBytes(kopie).AsSpan().SequenceEqual(inhalt));

            if (!vorhanden)
            {
                var zeit = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture);
                var kopie = $"{pfad}.{art}-{zeit}";
                File.WriteAllBytes(kopie, inhalt);

                if (File.Exists(pfad))
                {
                    File.SetUnixFileMode(kopie, File.GetUnixFileMode(pfad));
                }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            warne($"Kopie von {pfad} nicht möglich: {e.GetType().Name}");
        }
    }
}
