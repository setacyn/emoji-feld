using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;

namespace EmojiFeld.Daten;

/// <summary>
/// Dieselbe Zusage als Zugriffsliste (DACL): „nur für mich“ heißt nichts vom Elternordner geerbt und Vollzugriff
/// allein für den angemeldeten Benutzer und SYSTEM. Das Attribut „schreibgeschützt“ steht daneben: es entspricht dem
/// fehlenden Schreibrecht (0400) und sperrt hier auch das Ersetzen und Löschen.
/// </summary>
[SupportedOSPlatform("windows")]
internal sealed class WindowsDateirechte : IDateirechte
{
    // Was im Ordner entsteht, erbt seine Liste.
    public void LegeOrdnerAn(string pfad) =>
        NurIchUndSystem(new DirectorySecurity(), InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit)
            .CreateDirectory(pfad);

    // Über den Pfad: der Griff eines zum Schreiben geöffneten Stroms darf die Liste nicht ändern (kein WRITE_DAC).
    public void NurFuerMich(FileStream datei) => NurFuerMich(datei.Name);

    // „Nur für mich“ heißt wie 0600 auch: beschreibbar.
    public void NurFuerMich(string pfad)
    {
        new FileInfo(pfad).SetAccessControl(NurIchUndSystem(new FileSecurity(), InheritanceFlags.None));
        Schreibschutz(pfad, false);
    }

    public void Uebernimm(string vorbild, FileStream datei) => Uebernimm(vorbild, datei.Name);

    public void Uebernimm(string vorbild, string pfad)
    {
        // Vor der Liste: die des Vorbilds könnte das Ändern der Attribute verwehren.
        Schreibschutz(pfad, IstSchreibgeschuetzt(vorbild));
        var gelesen = new FileInfo(vorbild).GetAccessControl(AccessControlSections.Access);

        // Ein gelesenes Objekt unverändert zurückzuschreiben tut nichts: erst in ein neues gesetzt, gilt es als
        // geändert.
        var neu = new FileSecurity();
        neu.SetSecurityDescriptorBinaryForm(gelesen.GetSecurityDescriptorBinaryForm(), AccessControlSections.Access);
        new FileInfo(pfad).SetAccessControl(neu);
    }

    // „Copy“ nimmt die Liste nicht mit.
    public void Kopiere(string vorbild, string kopie)
    {
        File.Copy(vorbild, kopie);
        Uebernimm(vorbild, kopie);
    }

    public void Ersetze(string neu, string ziel) =>
        TrotzSchreibschutz(ziel, () => File.Move(neu, ziel, overwrite: true));

    public void Entferne(string pfad) => TrotzSchreibschutz(pfad, () => File.Delete(pfad));

    // Nichts zu tun: ohne XDG_RUNTIME_DIR liegt die Datei im Temp-Ordner des Benutzerprofils und erbt dessen Rechte.
    // AF_UNIX-Dateien sind Reparse-Punkte, an denen die Aufrufe für Zugriffslisten scheitern können (ungeprüft).
    public void SchuetzeSocket(string pfad)
    {
    }

    // Das Attribut kommt vorher weg; scheitert der Vorgang, steht es wieder da.
    private static void TrotzSchreibschutz(string pfad, Action vorgang)
    {
        var geschuetzt = File.Exists(pfad) && IstSchreibgeschuetzt(pfad);

        if (geschuetzt)
        {
            Schreibschutz(pfad, false);
        }

        try
        {
            vorgang();
        }
        catch
        {
            if (geschuetzt)
            {
                Schreibschutz(pfad, true);
            }

            throw;
        }
    }

    private static bool IstSchreibgeschuetzt(string pfad) => File.GetAttributes(pfad).HasFlag(FileAttributes.ReadOnly);

    private static void Schreibschutz(string pfad, bool gesetzt)
    {
        var bisher = File.GetAttributes(pfad);
        var neu = gesetzt ? bisher | FileAttributes.ReadOnly : bisher & ~FileAttributes.ReadOnly;

        if (neu != bisher)
        {
            File.SetAttributes(pfad, neu);
        }
    }

    private static T NurIchUndSystem<T>(T rechte, InheritanceFlags vererbung)
        where T : FileSystemSecurity
    {
        using var angemeldet = WindowsIdentity.GetCurrent();
        var ich = angemeldet.User
            ?? throw new InvalidOperationException("Der angemeldete Benutzer hat keine Kennung.");
        rechte.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);

        foreach (var wer in new[] { ich, new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null) })
        {
            rechte.AddAccessRule(new FileSystemAccessRule(
                wer, FileSystemRights.FullControl, vererbung, PropagationFlags.None, AccessControlType.Allow));
        }

        return rechte;
    }
}
