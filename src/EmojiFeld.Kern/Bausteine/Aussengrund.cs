namespace EmojiFeld.Kern.Bausteine;

/// <summary>Warum ein Text nicht im Feld, sondern außen bearbeitet wird.</summary>
public enum Aussengrund
{
    Verweis,
    ZuGross,
    KeinUtf8,
    Steuerzeichen,
}

public static class Aussengruende
{
    /// <summary>Kurz, für das Zahnrad.</summary>
    public static string Kurz(this Aussengrund grund) => grund switch
    {
        Aussengrund.Verweis => "Verweis",
        Aussengrund.ZuGross => "zu groß",
        Aussengrund.KeinUtf8 => "kein UTF-8",
        _ => "Steuerzeichen",
    };

    /// <summary>Ganz, für die Fußzeile.</summary>
    public static string Satz(this Aussengrund grund) => grund switch
    {
        Aussengrund.Verweis => "Verweise ändert das Feld nicht.",
        Aussengrund.ZuGross => "Der Text ist für das Feld zu groß (höchstens 64 KiB).",
        Aussengrund.KeinUtf8 => "Die Datei ist kein UTF-8-Text.",
        _ => "Der Text enthält Steuerzeichen.",
    };
}
