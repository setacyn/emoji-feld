namespace EmojiFeld.Daten;

/// <summary>Schreiben, bei dem nichts verloren geht.</summary>
internal static class SichereDatei
{
    /// <summary>
    /// Erst daneben, auf die Platte, dann umbenennen; die Vorgängerfassung bleibt als „.vorher“ liegen. Ein Link
    /// bleibt ein Link (geschrieben wird in sein Ziel, „.vorher“ liegt beim Link), und enger gesetzte Rechte der
    /// bisherigen Datei bleiben.
    /// </summary>
    public static void Schreibe(string pfad, Action<Stream> inhalt)
    {
        var ziel = new FileInfo(pfad) is { LinkTarget: not null } link
            ? link.ResolveLinkTarget(returnFinalTarget: true)!.FullName
            : pfad;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(ziel))!);
        var neben = ziel + ".neu";

        using (var datei = new FileStream(neben, FileMode.Create, FileAccess.Write))
        {
            if (File.Exists(ziel))
            {
                File.SetUnixFileMode(datei.SafeFileHandle, File.GetUnixFileMode(ziel));
            }

            inhalt(datei);
            datei.Flush(flushToDisk: true);
        }

        if (File.Exists(ziel))
        {
            File.Copy(ziel, pfad + ".vorher", overwrite: true);
        }

        File.Move(neben, ziel, overwrite: true);
    }
}
