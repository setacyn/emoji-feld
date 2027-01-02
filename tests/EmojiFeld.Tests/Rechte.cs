using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;

namespace EmojiFeld.Tests;

/// <summary>
/// Dateirechte setzen und prüfen, ohne den Weg des Programms zu benutzen: unter Linux der Modus, unter Windows die
/// Zugriffsliste. „Nur für mich“ heißt dort: die Liste erbt nichts, jede Erlaubnis gilt dem angemeldeten Benutzer oder
/// SYSTEM, der Benutzer ist dabei, und beim Ordner geht jede an die Kinder weiter.
/// </summary>
internal static class Rechte
{
    private const UnixFileMode Datei = UnixFileMode.UserRead | UnixFileMode.UserWrite;
    private const UnixFileMode Ordner = Datei | UnixFileMode.UserExecute;

    /// <summary>Setzt die Datei enger, als eine neue entsteht.</summary>
    public static void Enger(string pfad)
    {
        if (OperatingSystem.IsWindows())
        {
            new FileInfo(pfad).SetAccessControl(NurIchUndSystem());
        }
        else
        {
            File.SetUnixFileMode(pfad, Datei);
        }
    }

    /// <summary>Lässt auch andere lesen.</summary>
    public static void Lockerer(string pfad)
    {
        if (OperatingSystem.IsWindows())
        {
            var liste = NurIchUndSystem();
            liste.AddAccessRule(Regel(WellKnownSidType.WorldSid, FileSystemRights.Read));
            new FileInfo(pfad).SetAccessControl(liste);
        }
        else
        {
            File.SetUnixFileMode(pfad, Datei | UnixFileMode.OtherRead);
        }
    }

    /// <summary>Nimmt das Schreiben weg: unter Linux 0400, unter Windows das Attribut „schreibgeschützt“.</summary>
    public static void NurLesen(string pfad)
    {
        if (OperatingSystem.IsWindows())
        {
            File.SetAttributes(pfad, File.GetAttributes(pfad) | FileAttributes.ReadOnly);
        }
        else
        {
            File.SetUnixFileMode(pfad, UnixFileMode.UserRead);
        }
    }

    public static void PruefeSchreibbar(string pfad)
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.False(File.GetAttributes(pfad).HasFlag(FileAttributes.ReadOnly), pfad + " ist schreibgeschützt");
        }
        else
        {
            Assert.True(File.GetUnixFileMode(pfad).HasFlag(UnixFileMode.UserWrite), pfad + " ist schreibgeschützt");
        }
    }

    public static void PruefeNurLesen(string pfad)
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.True(File.GetAttributes(pfad).HasFlag(FileAttributes.ReadOnly), pfad + " ist beschreibbar");
        }
        else
        {
            Assert.Equal(UnixFileMode.UserRead, File.GetUnixFileMode(pfad));
        }
    }

    /// <summary>
    /// Vor dem Aufräumen: unter Windows lässt sich Schreibgeschütztes nicht löschen. Verknüpfungen bleiben unberührt.
    /// </summary>
    public static void Beschreibbar(string ordner)
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var alle = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint };

        foreach (var datei in Directory.EnumerateFiles(ordner, "*", alle))
        {
            File.SetAttributes(datei, File.GetAttributes(datei) & ~FileAttributes.ReadOnly);
        }
    }

    public static void NurIch(string pfad)
    {
        if (OperatingSystem.IsWindows())
        {
            PruefeNurIch(new FileInfo(pfad).GetAccessControl(AccessControlSections.Access));
        }
        else
        {
            Assert.Equal(Datei, File.GetUnixFileMode(pfad));
        }
    }

    public static void NurIchOrdner(string pfad)
    {
        if (OperatingSystem.IsWindows())
        {
            PruefeNurIch(new DirectoryInfo(pfad).GetAccessControl(AccessControlSections.Access));
        }
        else
        {
            Assert.Equal(Ordner, File.GetUnixFileMode(pfad));
        }
    }

    [SupportedOSPlatform("windows")]
    private static SecurityIdentifier Ich()
    {
        using var angemeldet = WindowsIdentity.GetCurrent();
        return Assert.IsType<SecurityIdentifier>(angemeldet.User);
    }

    [SupportedOSPlatform("windows")]
    private static FileSystemAccessRule Regel(WellKnownSidType wer, FileSystemRights was) =>
        new(new SecurityIdentifier(wer, null), was, AccessControlType.Allow);

    [SupportedOSPlatform("windows")]
    private static FileSecurity NurIchUndSystem()
    {
        var liste = new FileSecurity();
        liste.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        liste.AddAccessRule(new FileSystemAccessRule(Ich(), FileSystemRights.FullControl, AccessControlType.Allow));
        liste.AddAccessRule(Regel(WellKnownSidType.LocalSystemSid, FileSystemRights.FullControl));
        return liste;
    }

    [SupportedOSPlatform("windows")]
    private static void PruefeNurIch(FileSystemSecurity liste)
    {
        var ich = Ich();
        var system = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
        var erlaubt = liste.GetAccessRules(includeExplicit: true, includeInherited: true, typeof(SecurityIdentifier))
            .Cast<FileSystemAccessRule>()
            .Where(regel => regel.AccessControlType == AccessControlType.Allow)
            .ToList();

        Assert.True(liste.AreAccessRulesProtected, "die Liste erbt vom Elternordner");
        Assert.Contains(ich, erlaubt.Select(regel => regel.IdentityReference));
        Assert.All(erlaubt, regel => Assert.True(
            ich.Equals(regel.IdentityReference) || system.Equals(regel.IdentityReference),
            $"darf auch: {regel.IdentityReference.Value}"));

        if (liste is DirectorySecurity)
        {
            const InheritanceFlags AnKinder = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;
            Assert.All(erlaubt, regel => Assert.Equal(AnKinder, regel.InheritanceFlags));
        }
    }
}
