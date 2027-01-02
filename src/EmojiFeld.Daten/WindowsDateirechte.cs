using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;

namespace EmojiFeld.Daten;

/// <summary>
/// Dieselbe Zusage als Zugriffsliste (DACL): „nur für mich“ heißt nichts vom Elternordner geerbt und Vollzugriff
/// allein für den angemeldeten Benutzer und SYSTEM.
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

    public void NurFuerMich(string pfad) =>
        new FileInfo(pfad).SetAccessControl(NurIchUndSystem(new FileSecurity(), InheritanceFlags.None));

    public void Uebernimm(string vorbild, FileStream datei) => Uebernimm(vorbild, datei.Name);

    public void Uebernimm(string vorbild, string pfad)
    {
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

    // Nichts zu tun: ohne XDG_RUNTIME_DIR liegt die Datei im Temp-Ordner des Benutzerprofils und erbt dessen Rechte.
    // AF_UNIX-Dateien sind Reparse-Punkte, an denen die Aufrufe für Zugriffslisten scheitern können (ungeprüft).
    public void SchuetzeSocket(string pfad)
    {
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
