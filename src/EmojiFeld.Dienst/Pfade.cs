namespace EmojiFeld.Dienst;

/// <summary>Ablageorte nach der XDG-Regel.</summary>
internal static class Pfade
{
    private const string Name = "emoji-feld";

    public static string Konfiguration =>
        Path.Combine(Basis("XDG_CONFIG_HOME", ".config"), Name, Name + ".json");

    public static string Verlauf => Path.Combine(Basis("XDG_STATE_HOME", ".local/state"), Name, "verlauf.json");

    public static string Groesse => Path.Combine(Basis("XDG_STATE_HOME", ".local/state"), Name, "groesse.json");

    public static string Freigaben => Path.Combine(Basis("XDG_STATE_HOME", ".local/state"), Name, "freigaben.json");

    public static string Entwurf => Path.Combine(Basis("XDG_STATE_HOME", ".local/state"), Name, "entwurf.json");

    public static string Bearbeiten => Path.Combine(Basis("XDG_STATE_HOME", ".local/state"), Name, "bearbeiten.json");

    public static string FruehereListe => Path.Combine(Basis("XDG_STATE_HOME", ".local/state"), Name, "zuletzt.txt");

    public static string EigeneNamen => Path.Combine(Basis("XDG_CONFIG_HOME", ".config"), Name, "namen.txt");

    public static string Startbestand =>
        Path.Combine(Basis("XDG_STATE_HOME", ".local/state"), "plasma.emojierstaterc");

    public static string KdeFarben => Path.Combine(Basis("XDG_CONFIG_HOME", ".config"), "kdeglobals");

    public static string Steuersocket =>
        Path.Combine(Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR") ?? Path.GetTempPath(), Name + ".sock");

    /// <summary>Löst ein führendes „~/“ auf.</summary>
    public static string Aufgeloest(string pfad) =>
        pfad.StartsWith("~/", StringComparison.Ordinal) ? Path.Combine(Heim, pfad[2..]) : pfad;

    private static string Heim => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    private static string Basis(string variable, string unterHeim)
    {
        var wert = Environment.GetEnvironmentVariable(variable);
        return string.IsNullOrEmpty(wert) ? Path.Combine(Heim, unterHeim) : wert;
    }
}
