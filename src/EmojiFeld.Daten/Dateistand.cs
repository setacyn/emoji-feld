namespace EmojiFeld.Daten;

/// <summary>Woran eine Änderung zu erkennen ist: Zeit und Größe, bei einem Link die seines Ziels.</summary>
internal static class Dateistand
{
    /// <summary>Eine Verknüpfung, die zu keiner lesbaren Datei führt (Ziel fehlt oder Link im Kreis).</summary>
    public static bool IstToterLink(string pfad) => Von(pfad).Laenge < 0 && new FileInfo(pfad).LinkTarget is not null;

    public static (string Pfad, DateTime Zeit, long Laenge) Von(string pfad)
    {
        try
        {
            var datei = new FileInfo(pfad);
            var ziel = datei.LinkTarget is null ? datei : datei.ResolveLinkTarget(returnFinalTarget: true) as FileInfo;

            if (ziel is { Exists: true })
            {
                return (pfad, ziel.LastWriteTimeUtc, ziel.Length);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Link im Kreis oder gesperrt: nur dieser Eintrag ist nicht lesbar.
        }

        return (pfad, default, -1);
    }
}
