namespace EmojiFeld.Daten;

/// <summary>Schreiben, bei dem nichts verloren geht.</summary>
internal static class SichereDatei
{
    /// <summary>
    /// Erst daneben, auf die Platte, dann umbenennen; die Vorgängerfassung bleibt als „.vorher“ liegen. Ein Link
    /// bleibt ein Link (geschrieben wird in sein Ziel, „.vorher“ liegt beim Link), und enger gesetzte Rechte der
    /// bisherigen Datei bleiben.
    /// </summary>
    /// <param name="pfad">Die Datei.</param>
    /// <param name="inhalt">Schreibt den neuen Inhalt.</param>
    /// <param name="rechte">Genau diese Rechte, was immer vorher galt.</param>
    public static void Schreibe(string pfad, Action<Stream> inhalt, UnixFileMode? rechte = null)
    {
        var ziel = new FileInfo(pfad) is { LinkTarget: not null } link
            ? link.ResolveLinkTarget(returnFinalTarget: true)!.FullName
            : pfad;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(ziel))!);
        var neben = ziel + ".neu";
        File.Delete(neben); // ein nur lesbarer Rest ließe sich nicht überschreiben

        using (var datei = new FileStream(neben, FileMode.Create, FileAccess.Write))
        {
            if (rechte is { } feste)
            {
                File.SetUnixFileMode(datei.SafeFileHandle, feste);
            }
            else if (File.Exists(ziel))
            {
                File.SetUnixFileMode(datei.SafeFileHandle, File.GetUnixFileMode(ziel));
            }

            inhalt(datei);
            datei.Flush(flushToDisk: true);
        }

        if (File.Exists(ziel))
        {
            // Die Vorfassung trägt die Rechte der Datei, womöglich nur lesend: erst weg, dann neu.
            File.Delete(pfad + ".vorher");
            File.Copy(ziel, pfad + ".vorher");

            if (rechte is { } feste)
            {
                File.SetUnixFileMode(pfad + ".vorher", feste);
            }
        }

        File.Move(neben, ziel, overwrite: true);
    }
}
