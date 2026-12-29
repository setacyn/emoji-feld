using EmojiFeld.Anwendung;
using EmojiFeld.Kern;

namespace EmojiFeld.Daten;

/// <summary>
/// Von Hand gepflegte Namen und Stichwörter. Die Datei wird neu gelesen, sobald sie sich ändert; fehlt sie,
/// entsteht eine Vorlage mit Erklärung.
/// </summary>
public sealed class EigeneNamenDatei(string pfad, Action<string> warne) : IEigeneNamen
{
    private const string Vorlage = """
        # Eigene Namen und Stichwörter. Sie gehen den mitgelieferten vor.
        # Eine Zeile je Zeichen:  Zeichen = Name, Stichwort, Stichwort
        # Ohne Name (mit Komma beginnen) kommen nur Stichwörter dazu.
        # Beispiele ohne das „#“:
        # 🚀 = Abflug, deploy, release
        # 👍 = , passt, erledigt

        """;

    private static readonly IReadOnlyDictionary<string, Eigenname> Keine = new Dictionary<string, Eigenname>();

    private IReadOnlyDictionary<string, Eigenname> _namen = Keine;
    private (DateTime Zeit, long Laenge) _stand;

    public IReadOnlyDictionary<string, Eigenname> Lade()
    {
        try
        {
            var datei = new FileInfo(pfad);

            if (!datei.Exists)
            {
                LegeVorlageAn();
                datei.Refresh();
            }

            var stand = datei.Exists ? (datei.LastWriteTimeUtc, datei.Length) : default;

            if (stand != _stand)
            {
                _namen = datei.Exists ? Lies() : Keine;
                _stand = stand;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            warne($"Eigene Namen nicht lesbar: {e.Message}");
        }

        return _namen;
    }

    private Dictionary<string, Eigenname> Lies()
    {
        using var quelle = File.OpenText(pfad);
        var namen = new Dictionary<string, Eigenname>(StringComparer.Ordinal);
        var zeilen = Zeichenliste.Lies(quelle, nummer => warne($"{pfad}, Zeile {nummer}: nicht verstanden."));

        foreach (var zeile in zeilen)
        {
            namen[Zeichenschluessel.Von(zeile.Zeichen)] = new Eigenname(zeile.Name, zeile.Stichwoerter);
        }

        return namen;
    }

    private void LegeVorlageAn()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(pfad))!);
        File.WriteAllText(pfad, Vorlage);
    }
}
