namespace EmojiFeld.Daten;

/// <summary>Woran eine Änderung zu erkennen ist: Zeit und Größe, bei einem Link die seines Ziels.</summary>
internal static class Dateistand
{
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
