using EmojiFeld.Zeichnen;

namespace EmojiFeld.Dienst;

/// <summary>Übernimmt die Farben des laufenden KDE-Farbschemas; was fehlt, bleibt bei der Vorgabe.</summary>
internal static class KdeFarben
{
    public static Farbschema Lade(string pfad, Action<string> warne)
    {
        var werte = new Dictionary<string, string>(StringComparer.Ordinal);

        try
        {
            if (File.Exists(pfad))
            {
                var abschnitt = string.Empty;

                foreach (var zeile in File.ReadLines(pfad))
                {
                    if (zeile.StartsWith('['))
                    {
                        abschnitt = zeile;
                    }
                    else if (zeile.IndexOf('=', StringComparison.Ordinal) is var gleich and > 0)
                    {
                        werte[abschnitt + zeile[..gleich]] = zeile[(gleich + 1)..];
                    }
                }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            warne($"Farbschema nicht lesbar: {e.Message}");
        }

        var vorgabe = Farbschema.Dunkel;
        return new Farbschema(
            Farbschema.Lies(werte.GetValueOrDefault("[Colors:View]BackgroundNormal")) ?? vorgabe.Grund,
            Farbschema.Lies(werte.GetValueOrDefault("[Colors:View]ForegroundNormal")) ?? vorgabe.Schrift,
            Farbschema.Lies(werte.GetValueOrDefault("[Colors:Selection]BackgroundNormal")) ?? vorgabe.Markierung);
    }
}
