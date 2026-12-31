using System.Runtime.InteropServices;
using EmojiFeld.Anwendung;
using EmojiFeld.Kern.Bausteine;
using Microsoft.Win32.SafeHandles;

namespace EmojiFeld.Wayland;

/// <summary>
/// Die Tastaturbelegung des Tastengriffs, ausgewertet mit libxkbcommon. Sie sagt nur, was eine Taste
/// gerade schreiben würde; gespeichert wird nichts davon.
/// </summary>
internal sealed unsafe partial class Belegung(string sprachraum, Action<string> warne) : IDisposable
{
    private const string Bibliothek = "libxkbcommon.so.0";
    private const uint TextFassung1 = 1;
    private const int EvdevVersatz = 8;
    private const int HoechsterCode = 248; // darüber trägt keine xkb-Belegung mehr Tasten
    private const char LateinischBis = (char)0x24F; // Ende von „Latin Extended-B“

    private readonly nint _kontext = KontextNeu(0);
    private readonly Zusammensetzung _zusammensetzung = new(sprachraum, warne);
    private nint _keymap;
    private nint _zustand;
    private Modifikatoren _stand;

    public void Lade(SafeFileHandle datei, int groesse)
    {
        var inhalt = new byte[groesse];
        var gelesen = 0;

        while (gelesen < groesse && RandomAccess.Read(datei, inhalt.AsSpan(gelesen), gelesen) is > 0 and var stueck)
        {
            gelesen += stueck;
        }

        var ende = Array.IndexOf(inhalt, (byte)0);

        fixed (byte* anfang = inhalt)
        {
            var keymap = KeymapAusPuffer(_kontext, anfang, (nuint)(ende < 0 ? gelesen : ende), TextFassung1, 0);

            if (keymap != 0)
            {
                Gib();
                _keymap = keymap;
                _zustand = ZustandNeu(keymap);
                Uebernimm(_stand);
            }
        }
    }

    public void Uebernimm(Modifikatoren stand)
    {
        _stand = stand;

        if (_zustand != 0)
        {
            SetzeMaske(_zustand, stand.Gedrueckt, stand.Eingerastet, stand.Gesperrt, 0, 0, stand.Gruppe);
        }
    }

    public string Zeichen(int code)
    {
        if (_zustand == 0)
        {
            return string.Empty;
        }

        const int Platz = 16;
        var puffer = stackalloc byte[Platz];
        var laenge = Utf8DerTaste(_zustand, (uint)(code + EvdevVersatz), puffer, Platz);
        return laenge is > 0 and < Platz ? System.Text.Encoding.UTF8.GetString(puffer, laenge) : string.Empty;
    }

    /// <summary>Ob eine Akzent-Folge angefangen ist.</summary>
    public bool Folge => _zusammensetzung.Folge;

    public void Vergiss() => _zusammensetzung.Vergiss();

    /// <summary>Wie <see cref="Zeichen"/>, mit den Akzent-Tasten zusammengesetzt. Jeder Aufruf führt die Folge fort.</summary>
    public string Tippe(int code) => _zustand == 0
        ? string.Empty
        : _zusammensetzung.Fuettere(_kontext, SymbolDerTaste(_zustand, (uint)(code + EvdevVersatz)), Zeichen(code));

    /// <summary>
    /// Die Beschriftung der Taste: Grundebene der gerade gewählten Belegung, klein. Schreibt diese keine
    /// lateinischen Zeichen (etwa kyrillisch), gilt die erste Belegung.
    /// </summary>
    public string Grundzeichen(int code) => Beschriftet(code).Zeichen;

    /// <summary>
    /// Die Taste zu einem Namen, wie „bausteine.json“ und Abläufe ihn schreiben: ihr Code und die Belegung, in der
    /// sie so heißt; nichts, wenn es sie hier nicht gibt.
    /// </summary>
    public (int Code, uint Gruppe)? Finde(string name)
    {
        for (var code = 1; code < HoechsterCode && _zustand != 0; code++)
        {
            if (Tastennamen.NichtBelegbar(code))
            {
                continue;
            }

            if (Tastennamen.Fest(code) is { } fest)
            {
                if (fest == name)
                {
                    return (code, _stand.Gruppe);
                }
            }
            else if (Beschriftet(code) is var (zeichen, gruppe) && zeichen == name)
            {
                return (code, gruppe);
            }
        }

        return null;
    }

    private (string Zeichen, uint Gruppe) Beschriftet(int code)
    {
        if (_zustand == 0)
        {
            return (string.Empty, 0);
        }

        var taste = (uint)(code + EvdevVersatz);
        var gruppe = BelegungDerTaste(_zustand, taste);
        var zeichen = InEbeneNull(taste, gruppe);
        return zeichen.Length == 1 && zeichen[0] > LateinischBis ? (InEbeneNull(taste, 0), 0) : (zeichen, gruppe);
    }

    private string InEbeneNull(uint taste, uint belegung)
    {
        uint* symbole;

        if (SymboleDerEbene(_keymap, taste, belegung, 0, &symbole) != 1)
        {
            return string.Empty;
        }

        const int Platz = 16;
        var puffer = stackalloc byte[Platz];
        var laenge = SymbolAlsUtf8(symbole[0], puffer, Platz) - 1; // die Länge zählt die Abschlussnull mit
        var zeichen = laenge is > 0 and < Platz ? System.Text.Encoding.UTF8.GetString(puffer, laenge) : string.Empty;
        return zeichen.Length == 1 && !char.IsControl(zeichen[0]) && !char.IsWhiteSpace(zeichen[0])
            ? zeichen.ToLowerInvariant()
            : string.Empty;
    }

    public void Dispose()
    {
        _zusammensetzung.Dispose();
        Gib();
        KontextFrei(_kontext);
    }

    private void Gib()
    {
        if (_zustand != 0)
        {
            ZustandFrei(_zustand);
            KeymapFrei(_keymap);
            (_zustand, _keymap) = (0, 0);
        }
    }

    [LibraryImport(Bibliothek, EntryPoint = "xkb_context_new")]
    private static partial nint KontextNeu(int flags);

    [LibraryImport(Bibliothek, EntryPoint = "xkb_keymap_new_from_buffer")]
    private static partial nint KeymapAusPuffer(nint kontext, byte* puffer, nuint laenge, uint fassung, int flags);

    [LibraryImport(Bibliothek, EntryPoint = "xkb_state_new")]
    private static partial nint ZustandNeu(nint keymap);

    [LibraryImport(Bibliothek, EntryPoint = "xkb_state_update_mask")]
    private static partial int SetzeMaske(
        nint zustand, uint gedrueckt, uint eingerastet, uint gesperrt, uint gruppeGedrueckt, uint gruppeEingerastet, uint gruppeGesperrt);

    [LibraryImport(Bibliothek, EntryPoint = "xkb_state_key_get_utf8")]
    private static partial int Utf8DerTaste(nint zustand, uint taste, byte* puffer, nuint groesse);

    [LibraryImport(Bibliothek, EntryPoint = "xkb_state_key_get_one_sym")]
    private static partial uint SymbolDerTaste(nint zustand, uint taste);

    [LibraryImport(Bibliothek, EntryPoint = "xkb_state_key_get_layout")]
    private static partial uint BelegungDerTaste(nint zustand, uint taste);

    [LibraryImport(Bibliothek, EntryPoint = "xkb_keymap_key_get_syms_by_level")]
    private static partial int SymboleDerEbene(nint keymap, uint taste, uint belegung, uint ebene, uint** symbole);

    [LibraryImport(Bibliothek, EntryPoint = "xkb_keysym_to_utf8")]
    private static partial int SymbolAlsUtf8(uint symbol, byte* puffer, nuint groesse);

    [LibraryImport(Bibliothek, EntryPoint = "xkb_state_unref")]
    private static partial void ZustandFrei(nint zustand);

    [LibraryImport(Bibliothek, EntryPoint = "xkb_keymap_unref")]
    private static partial void KeymapFrei(nint keymap);

    [LibraryImport(Bibliothek, EntryPoint = "xkb_context_unref")]
    private static partial void KontextFrei(nint kontext);
}
