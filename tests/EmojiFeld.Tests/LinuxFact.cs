namespace EmojiFeld.Tests;

/// <summary>Was außerhalb von Linux fehlt; steht im Grund eines übersprungenen Falls.</summary>
internal static class Braucht
{
    public const string Libc = "libc.so.6";
    public const string Xkbcommon = "libxkbcommon.so.0 und libc.so.6";
    public const string Rechtebits = "den Fehlschlag erzwingt chmod";
}

/// <summary>Läuft nur unter Linux; anderswo übersprungen mit dem Grund.</summary>
public sealed class LinuxFactAttribute : FactAttribute
{
    public LinuxFactAttribute(string braucht)
    {
        if (!OperatingSystem.IsLinux())
        {
            Skip = "Nur unter Linux: " + braucht;
        }
    }
}

/// <summary>Wie <see cref="LinuxFactAttribute"/>, für Fälle mit mehreren Werten.</summary>
public sealed class LinuxTheoryAttribute : TheoryAttribute
{
    public LinuxTheoryAttribute(string braucht) => Skip = new LinuxFactAttribute(braucht).Skip;
}
