namespace EmojiFeld.Daten;

/// <summary>Die Dateirechte dieses Systems. Gewählt wird nur hier.</summary>
public static class Dateirechte
{
    public static IDateirechte Hier { get; } =
        OperatingSystem.IsWindows() ? new WindowsDateirechte() : new UnixDateirechte();
}
