using System.IO.Enumeration;
using EmojiFeld.Kern;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Daten;

/// <summary>
/// Die eigenen Bausteine: jede „.txt“- und „.md“-Datei unter „bausteine/“, mit Marken mehrere je Datei.
/// Gelesen wird neu, sobald sich Dateien ändern.
/// </summary>
internal sealed class Ordnerquelle(string wurzel, Action<string> warne)
{
    private const int HoechstensDateien = 2000;

    private static readonly EnumerationOptions Suche = new()
    {
        RecurseSubdirectories = true,
        MaxRecursionDepth = 8,
        AttributesToSkip = FileAttributes.Hidden | FileAttributes.System,
        IgnoreInaccessible = true,
    };

    private IReadOnlyList<(string Pfad, DateTime Zeit, long Laenge)> _stand = [];
    private IReadOnlyList<Quelleneintrag> _eintraege = [];

    /// <summary>Ein doppelter Name, falls es einen gibt.</summary>
    public string? Hinweis { get; private set; }

    public void Vergiss() => _stand = [(string.Empty, default, -2)];

    /// <summary>Dieselbe Liste, solange sich an den Dateien nichts geändert hat.</summary>
    public IReadOnlyList<Quelleneintrag> Lies()
    {
        var stand = Finde();

        if (!stand.SequenceEqual(_stand))
        {
            _stand = stand;
            Baue();
        }

        return _eintraege;
    }

    private List<(string Pfad, DateTime Zeit, long Laenge)> Finde()
    {
        try
        {
            if (!Directory.Exists(wurzel))
            {
                return [];
            }

            return Dateien()
                .Take(HoechstensDateien)
                .OrderBy(d => d.Pfad, StringComparer.Ordinal)
                .ToList();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            warne($"Bausteine unter {wurzel} nicht lesbar: {e.GetType().Name}");
            return [];
        }
    }

    // Verknüpfte Ordner werden nicht durchsucht: ihr Inhalt gehört nicht in den Datenordner, kann beliebig groß
    // sein, und geschrieben würde dort auch. Einzelne Dateien dürfen Links sein, „bausteine“ selbst ebenso.
    // Gelesen wird bei jedem Öffnen: Zeit und Größe kennt die Auflistung schon, nur ein Link braucht Nachfragen.
    private FileSystemEnumerable<(string Pfad, DateTime Zeit, long Laenge)> Dateien() => new(
        wurzel,
        (ref FileSystemEntry e) => e.Attributes.HasFlag(FileAttributes.ReparsePoint)
            ? Dateistand.Von(e.ToFullPath())
            : (e.ToFullPath(), e.LastWriteTimeUtc.UtcDateTime, e.Length),
        Suche)
    {
        ShouldIncludePredicate = (ref FileSystemEntry e) =>
            !e.IsDirectory && (e.FileName.EndsWith(".txt", StringComparison.OrdinalIgnoreCase)
                || e.FileName.EndsWith(".md", StringComparison.OrdinalIgnoreCase)),
        ShouldRecursePredicate = (ref FileSystemEntry e) => !e.Attributes.HasFlag(FileAttributes.ReparsePoint),
    };

    private void Baue()
    {
        var eintraege = new List<Quelleneintrag>();
        var schluessel = new HashSet<string>(StringComparer.Ordinal);
        Hinweis = null;

        foreach (var (pfad, _, _) in _stand)
        {
            var relativ = Path.GetRelativePath(wurzel, pfad).Replace(Path.DirectorySeparatorChar, '/');

            foreach (var eintrag in Aus(pfad, relativ))
            {
                if (schluessel.Add(eintrag.Baustein.Schluessel))
                {
                    eintraege.Add(eintrag);
                }
                else
                {
                    // Der Name ist Dateiinhalt: er steht nur im Feld, nicht im Protokoll.
                    Hinweis = $"Doppelter Name „{eintrag.Baustein.Name}“ in {relativ}: der erste gilt.";
                    warne($"Doppelter Name in {relativ}: der erste gilt.");
                }
            }
        }

        _eintraege = eintraege;
    }

    private static IEnumerable<Quelleneintrag> Aus(string pfad, string relativ)
    {
        var gelesen = Textdatei.Lies(pfad);

        // Unlesbares bleibt als ein Baustein stehen; beim Einsetzen nennt er den Grund.
        var teile = gelesen.Ok ? Sammlung.Lies(gelesen.Wert) : [new(null, string.Empty)];
        var ohneEndung = relativ[..^Path.GetExtension(relativ).Length];
        var ordner = relativ.LastIndexOf('/') is var strich and >= 0 ? relativ[..strich] : string.Empty;

        return teile.Select(teil =>
        {
            var baustein = teil.Name is null
                ? new Baustein("datei:" + relativ, Path.GetFileNameWithoutExtension(pfad), ordner, Herkunft.Datei)
                : new Baustein($"datei:{relativ}#{teil.Name}", teil.Name, ohneEndung, Herkunft.Datei);
            var text = gelesen.Ok ? Ergebnis<string>.Gut(teil.Text) : gelesen;
            return new Quelleneintrag(
                Quelleneintrag.MitAngaben(baustein.Gekappt(), text), () => Text(pfad, teil.Name), pfad);
        });
    }

    private static Ergebnis<string> Text(string pfad, string? name)
    {
        var gelesen = Textdatei.Lies(pfad);

        if (!gelesen.Ok)
        {
            return gelesen;
        }

        foreach (var teil in Sammlung.Lies(gelesen.Wert))
        {
            if (teil.Name == name)
            {
                return Ergebnis<string>.Gut(teil.Text);
            }
        }

        return Ergebnis<string>.Schlecht("Diesen Baustein gibt es in der Datei nicht mehr.");
    }
}
