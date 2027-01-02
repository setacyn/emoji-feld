namespace EmojiFeld.Daten;

/// <summary>Wohin ein Weg über Verknüpfungen führt.</summary>
internal static class Verknuepfungen
{
    /// <summary>Ob der Weg von <paramref name="anfang"/> zum Inhalt über <paramref name="gesucht"/> führt.</summary>
    public static bool FuehrtUeber(string anfang, string gesucht)
    {
        var ziel = MitEchtemOrdner(gesucht);
        var stelle = MitEchtemOrdner(anfang);

        for (var schritte = 0; schritte < 40; schritte++)
        {
            if (stelle == ziel)
            {
                return true;
            }

            if (new FileInfo(stelle).LinkTarget is not { } weiter)
            {
                return false;
            }

            stelle = MitEchtemOrdner(Path.GetFullPath(weiter, Path.GetDirectoryName(stelle) ?? "/"));
        }

        return false;
    }

    // Verknüpfte Ordner aufgelöst; die Datei selbst bleibt, wie sie heißt.
    private static string MitEchtemOrdner(string pfad)
    {
        // Wurzel und Trennzeichen wie das System: „/“, unter Windows Laufwerk und „\“ oder „/“.
        var ordner = Path.GetPathRoot(pfad) ?? string.Empty;
        var teile = pfad[ordner.Length..].Split(
            [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);

        foreach (var teil in teile.SkipLast(1))
        {
            ordner = Path.Combine(ordner, teil);
            var eintrag = new DirectoryInfo(ordner);

            if (eintrag.LinkTarget is not null && eintrag.ResolveLinkTarget(returnFinalTarget: true) is { } ziel)
            {
                ordner = ziel.FullName;
            }
        }

        return teile.Length == 0 ? ordner : Path.Combine(ordner, teile[^1]);
    }
}
