using System.IO.Enumeration;
using EmojiFeld.Kern;
using EmojiFeld.Kern.Ablaeufe;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Daten;

/// <summary>
/// Die eigenen Bausteine: jede „.txt“- und „.md“-Datei unter „bausteine/“, mit Marken mehrere je Datei. Sind
/// Abläufe an, dazu jede „.ablauf“-Datei; allein die Endung macht einen Ablauf, aus Text wird nie einer.
/// Gelesen wird neu, sobald sich Dateien ändern.
/// </summary>
internal sealed class Ordnerquelle(string wurzel, Action<string> warne, bool mitAblaeufen = false)
{
    public const string Ablaufendung = ".ablauf";

    private const int HoechstensDateien = 2000;

    private static readonly EnumerationOptions Suche = new()
    {
        RecurseSubdirectories = true,
        MaxRecursionDepth = 8,
        // Unter Linux heißt „versteckt“ allein: der Name beginnt mit einem Punkt. Das prüft Versteckt.
        AttributesToSkip = OperatingSystem.IsWindows() ? FileAttributes.Hidden | FileAttributes.System : FileAttributes.System,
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
    private FileSystemEnumerable<(string Pfad, DateTime Zeit, long Laenge)> Dateien()
    {
        var ablaeufe = mitAblaeufen;
        return new(
            wurzel,
            (ref FileSystemEntry e) => e.Attributes.HasFlag(FileAttributes.ReparsePoint)
                ? Dateistand.Von(e.ToFullPath())
                : (e.ToFullPath(), e.LastWriteTimeUtc.UtcDateTime, e.Length),
            Suche)
        {
            ShouldIncludePredicate = (ref FileSystemEntry e) =>
                !e.IsDirectory && !Versteckt(e.FileName) && (e.FileName.EndsWith(".txt", StringComparison.OrdinalIgnoreCase)
                    || e.FileName.EndsWith(".md", StringComparison.OrdinalIgnoreCase)
                    || (ablaeufe && e.FileName.EndsWith(Ablaufendung, StringComparison.OrdinalIgnoreCase))),
            ShouldRecursePredicate = (ref FileSystemEntry e) =>
                !Versteckt(e.FileName) && !e.Attributes.HasFlag(FileAttributes.ReparsePoint),
        };
    }

    // Dateien und Ordner mit führendem Punkt zählen auf jedem System nicht, etwa „.git“.
    private static bool Versteckt(ReadOnlySpan<char> name) => name.StartsWith('.');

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
        if (relativ.EndsWith(Ablaufendung, StringComparison.OrdinalIgnoreCase))
        {
            return Ablaeufe(pfad, relativ, gelesen, teile);
        }

        return teile.Select(teil =>
        {
            var baustein = Eintrag(pfad, relativ, teil.Name, "datei:", Herkunft.Datei);
            var text = gelesen.Ok ? Ergebnis<string>.Gut(teil.Text) : gelesen;
            return new Quelleneintrag(
                Quelleneintrag.MitAngaben(baustein.Gekappt(), text), () => Text(pfad, teil.Name), pfad);
        });
    }

    // Ohne Marke ist die ganze Datei einer; die Gruppe ist der Ordner, mit Marken die Datei.
    private static Baustein Eintrag(string pfad, string relativ, string? name, string praefix, Herkunft herkunft)
    {
        var ordner = relativ.LastIndexOf('/') is var strich and >= 0 ? relativ[..strich] : string.Empty;
        return name is null
            ? new Baustein(praefix + relativ, Path.GetFileNameWithoutExtension(pfad), ordner, herkunft)
            : new Baustein($"{praefix}{relativ}#{name}", name, relativ[..^Path.GetExtension(relativ).Length], herkunft);
    }

    // Ein Ablauf trägt keinen Text: was hier als Text gefragt wird, wird nie eingesetzt.
    private static IEnumerable<Quelleneintrag> Ablaeufe(
        string pfad, string relativ, Ergebnis<string> gelesen, IReadOnlyList<Sammlungsteil> teile)
    {
        var anfaenge = gelesen.Ok ? Sammlung.Anfangszeilen(gelesen.Wert) : [1];

        return teile.Select((teil, i) =>
        {
            var baustein = Eintrag(pfad, relativ, teil.Name, "ablauf:", Herkunft.Ablauf);
            var ablauf = gelesen.Ok
                ? Ablaufleser.Lies(teil.Text, anfaenge[i])
                : Ergebnis<Ablauf>.Schlecht(gelesen.Fehler);
            return new Quelleneintrag(
                Quelleneintrag.MitSchritten(baustein.Gekappt(), ablauf),
                () => Ergebnis<string>.Schlecht("Das ist ein Ablauf, kein Text."),
                pfad,
                () => Ablauf(pfad, teil.Name));
        });
    }

    // Frisch von der Platte: freigegeben und ausgeführt wird, was jetzt dasteht.
    private static Ergebnis<Ablauf> Ablauf(string pfad, string? name)
    {
        var gelesen = Textdatei.Lies(pfad);

        if (!gelesen.Ok)
        {
            return Ergebnis<Ablauf>.Schlecht(gelesen.Fehler);
        }

        var teile = Sammlung.Lies(gelesen.Wert);
        var anfaenge = Sammlung.Anfangszeilen(gelesen.Wert);

        for (var i = 0; i < teile.Count; i++)
        {
            if (teile[i].Name == name)
            {
                return Ablaufleser.Lies(teile[i].Text, anfaenge[i]);
            }
        }

        return Ergebnis<Ablauf>.Schlecht("Diesen Ablauf gibt es in der Datei nicht mehr.");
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
