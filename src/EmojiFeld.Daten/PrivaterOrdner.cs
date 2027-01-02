namespace EmojiFeld.Daten;

/// <summary>Ordner nur für den Benutzer.</summary>
internal static class PrivaterOrdner
{
    /// <summary>
    /// Legt jede fehlende Ebene einzeln an; mit einem Aufruf bekäme nur die letzte die engen Rechte. Vorhandenes
    /// bleibt, wie es ist.
    /// </summary>
    public static void LegeAn(string pfad)
    {
        if (Directory.Exists(pfad))
        {
            return;
        }

        if (Path.GetDirectoryName(Path.GetFullPath(pfad)) is { } eltern)
        {
            LegeAn(eltern);
        }

        Dateirechte.Hier.LegeOrdnerAn(pfad);
    }
}
