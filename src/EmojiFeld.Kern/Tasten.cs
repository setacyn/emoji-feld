using System.Text;

namespace EmojiFeld.Kern;

/// <summary>Tastencodes aus linux/input-event-codes.h. Sie hängen nicht an der Tastaturbelegung.</summary>
public static class Tastencodes
{
    public const int Esc = 1;
    public const int Ruecktaste = 14;
    public const int Tab = 15;
    public const int Enter = 28;
    public const int StrgLinks = 29;
    public const int UmschaltLinks = 42;
    public const int Punkt = 52;
    public const int UmschaltRechts = 54;
    public const int AltLinks = 56;
    public const int Leertaste = 57;
    public const int Feststell = 58;
    public const int NumLock = 69;
    public const int ScrollLock = 70;
    public const int ZiffernblockEnter = 96;
    public const int StrgRechts = 97;
    public const int AltGr = 100;
    public const int Pos1 = 102;
    public const int Hoch = 103;
    public const int BildHoch = 104;
    public const int Links = 105;
    public const int Rechts = 106;
    public const int Ende = 107;
    public const int Runter = 108;
    public const int BildRunter = 109;
    public const int MetaLinks = 125;
    public const int MetaRechts = 126;

    /// <summary>Tasten, die allein nichts tun: Umschalten, Strg, Alt, Meta und die Sperrtasten.</summary>
    public static bool IstHaltetaste(int code) => code is UmschaltLinks or UmschaltRechts or StrgLinks or StrgRechts
        or AltLinks or AltGr or MetaLinks or MetaRechts or Feststell or NumLock or ScrollLock;
}

/// <summary>Welche Zusatztasten gerade gehalten werden.</summary>
public readonly record struct Haltung(bool Umschalt, bool Strg, bool Alt, bool Meta);

/// <summary>Was Buchstaben bei offenem Feld tun.</summary>
public enum Tippmodus
{
    /// <summary>Buchstaben und Ziffern suchen.</summary>
    Suchen,

    /// <summary>Jedes Zeichen schließt das Feld und geht ins Programm.</summary>
    Durchreichen,
}

public enum Tastenbefehl
{
    /// <summary>Gehört dem Programm: Feld schließen und die Taste weiterreichen.</summary>
    Durchreichen,

    /// <summary>Zusatztaste allein: weiterreichen, Feld bleibt.</summary>
    Haltetaste,
    Bewegen,
    NaechsterAbschnitt,
    VorigerAbschnitt,
    NaechsteAnsicht,
    VorigeAnsicht,
    Einsetzen,
    Hautton,
    Anheften,
    Schreiben,
    Loeschen,

    /// <summary>Feld schließen, die Taste erreicht das Programm nicht.</summary>
    Schliessen,
}

public readonly record struct Deutung(Tastenbefehl Befehl, Bewegung Bewegung = default, string? Zeichen = null);

/// <summary>Der Zustand, von dem die Bedeutung einer Taste abhängt.</summary>
public readonly record struct Tastenlage(Haltung Haltung, Tippmodus Modus, bool SucheLeer, int Schliesstaste)
{
    /// <summary>Die Leertaste schließt nur, statt auch ins Programm zu gehen.</summary>
    public bool LeertasteVerschlucken { get; init; }
}

/// <summary>Was eine gedrückte Taste bei offenem Feld bedeutet.</summary>
public static class Tastendeutung
{
    // zeichen: was die Taste in der aktuellen Belegung schreibt; nur für die Suche gebraucht.
    public static Deutung Deute(int code, Tastenlage lage, string? zeichen = null)
    {
        if (Tastencodes.IstHaltetaste(code))
        {
            return new(Tastenbefehl.Haltetaste);
        }

        var haltung = lage.Haltung;

        // Win+. schließt, falls KWin den Kurzbefehl an den Griff liefert.
        if (haltung.Meta && code == lage.Schliesstaste)
        {
            return new(Tastenbefehl.Schliessen);
        }

        if (haltung.Meta || haltung.Alt)
        {
            return new(Tastenbefehl.Durchreichen);
        }

        if (haltung.Strg)
        {
            return MitStrg(code, haltung.Umschalt);
        }

        return Ansteuerung(code, haltung.Umschalt) ?? Eingabe(code, lage, zeichen);
    }

    private static Deutung MitStrg(int code, bool umschalt) => code switch
    {
        Tastencodes.Tab => new(umschalt ? Tastenbefehl.VorigeAnsicht : Tastenbefehl.NaechsteAnsicht),
        Tastencodes.Enter or Tastencodes.ZiffernblockEnter => new(Tastenbefehl.Anheften),
        _ => new(Tastenbefehl.Durchreichen),
    };

    private static Deutung? Ansteuerung(int code, bool umschalt) => code switch
    {
        Tastencodes.Links => new(Tastenbefehl.Bewegen, Bewegung.Links),
        Tastencodes.Rechts => new(Tastenbefehl.Bewegen, Bewegung.Rechts),
        Tastencodes.Hoch => new(Tastenbefehl.Bewegen, Bewegung.Hoch),
        Tastencodes.Runter => new(Tastenbefehl.Bewegen, Bewegung.Runter),
        Tastencodes.Pos1 => new(Tastenbefehl.Bewegen, Bewegung.Anfang),
        Tastencodes.Ende => new(Tastenbefehl.Bewegen, Bewegung.Ende),
        Tastencodes.BildHoch => new(Tastenbefehl.Bewegen, Bewegung.SeiteHoch),
        Tastencodes.BildRunter => new(Tastenbefehl.Bewegen, Bewegung.SeiteRunter),
        Tastencodes.Tab => new(umschalt ? Tastenbefehl.VorigerAbschnitt : Tastenbefehl.NaechsterAbschnitt),
        Tastencodes.Enter or Tastencodes.ZiffernblockEnter =>
            new(umschalt ? Tastenbefehl.Hautton : Tastenbefehl.Einsetzen),
        Tastencodes.Esc => new(Tastenbefehl.Schliessen),
        _ => null,
    };

    private static Deutung Eingabe(int code, Tastenlage lage, string? zeichen)
    {
        if (lage.Modus != Tippmodus.Suchen)
        {
            return new(Tastenbefehl.Durchreichen);
        }

        // Sonst ist das Leerzeichen ein Zeichen wie jedes andere: Feld zu, ab ins Programm.
        if (code == Tastencodes.Leertaste && lage.LeertasteVerschlucken)
        {
            return new(Tastenbefehl.Schliessen);
        }

        if (code == Tastencodes.Ruecktaste)
        {
            return new(lage.SucheLeer ? Tastenbefehl.Durchreichen : Tastenbefehl.Loeschen);
        }

        return zeichen is { Length: > 0 } && Rune.TryGetRuneAt(zeichen, 0, out var rune) && Rune.IsLetterOrDigit(rune)
            ? new(Tastenbefehl.Schreiben, Zeichen: zeichen)
            : new(Tastenbefehl.Durchreichen);
    }
}
