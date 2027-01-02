using System.Runtime.Versioning;

namespace EmojiFeld.Daten;

/// <summary>Rechte als Unix-Modus: 0600 für Dateien, 0700 für Ordner.</summary>
[UnsupportedOSPlatform("windows")]
internal sealed class UnixDateirechte : IDateirechte
{
    private const UnixFileMode DateiNurIch = UnixFileMode.UserRead | UnixFileMode.UserWrite;
    private const UnixFileMode OrdnerNurIch = DateiNurIch | UnixFileMode.UserExecute;

    public void LegeOrdnerAn(string pfad) => Directory.CreateDirectory(pfad, OrdnerNurIch);

    public void NurFuerMich(FileStream datei) => File.SetUnixFileMode(datei.SafeFileHandle, DateiNurIch);

    public void NurFuerMich(string pfad) => File.SetUnixFileMode(pfad, DateiNurIch);

    public void Uebernimm(string vorbild, FileStream datei) =>
        File.SetUnixFileMode(datei.SafeFileHandle, File.GetUnixFileMode(vorbild));

    public void Uebernimm(string vorbild, string pfad) => File.SetUnixFileMode(pfad, File.GetUnixFileMode(vorbild));

    // „Copy“ nimmt den Modus mit.
    public void Kopiere(string vorbild, string kopie) => File.Copy(vorbild, kopie);

    // Ersetzen und Löschen richten sich hier nach den Rechten des Ordners, nicht nach denen der Datei.
    public void Ersetze(string neu, string ziel) => File.Move(neu, ziel, overwrite: true);

    public void Entferne(string pfad) => File.Delete(pfad);

    public void SchuetzeSocket(string pfad) => NurFuerMich(pfad);
}
