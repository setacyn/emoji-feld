using System.Globalization;

namespace EmojiFeld.Daten;

/// <summary>Eine Zustandsdatei, die nicht gelesen werden kann, bleibt erhalten: unter einem eigenen Namen.</summary>
internal static class Beiseite
{
    /// <param name="pfad">Die Datei.</param>
    /// <param name="warum">Steht im neuen Namen, etwa „kaputt“ oder „neuer“.</param>
    /// <returns>Der neue Name; nichts, wenn sie sich nicht verschieben lässt.</returns>
    public static string? Lege(string pfad, string warum)
    {
        var ziel = $"{pfad}.{warum}-{DateTime.Now.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture)}";

        try
        {
            File.Move(pfad, ziel);
            return ziel;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
