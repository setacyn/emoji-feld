using System.Runtime.InteropServices;

namespace EmojiFeld.Wayland;

/// <summary>
/// Akzent-Tasten und Compose über libxkbcommon: aus „´“ und „e“ wird „é“. Die Folgen kommen aus der Tabelle des
/// Sprachraums (samt ~/.XCompose). Ohne Tabelle schreiben die Tasten nur ihr eigenes Zeichen.
/// </summary>
internal sealed unsafe partial class Zusammensetzung(string sprachraum, Action<string> warne) : IDisposable
{
    private const string Bibliothek = "libxkbcommon.so.0";
    private const string Ersatzraum = "en_US.UTF-8";
    private const int Laeuft = 1;
    private const int Fertig = 2;
    private const int Abgebrochen = 3;
    private const int Uebergangen = 0;

    private nint _tabelle;
    private nint _zustand;
    private bool _versucht;

    public bool Folge => _zustand != 0 && Status(_zustand) == Laeuft;

    public void Vergiss()
    {
        if (_zustand != 0)
        {
            SetzeZurueck(_zustand);
        }
    }

    /// <param name="kontext">Der xkbcommon-Kontext, für die Tabelle beim ersten Aufruf.</param>
    /// <param name="symbol">Das Zeichen (keysym) der gedrückten Taste.</param>
    /// <param name="direkt">Was die Taste allein schriebe.</param>
    /// <returns>Was jetzt geschrieben wird; leer, solange eine Folge läuft oder wenn sie abbrach.</returns>
    public string Fuettere(nint kontext, uint symbol, string direkt)
    {
        Lade(kontext);

        // Übergangen werden Zusatztasten: sie lassen die Folge, wie sie ist.
        if (_zustand == 0 || Nimm(_zustand, symbol) == Uebergangen)
        {
            return direkt;
        }

        return Status(_zustand) switch
        {
            Laeuft or Abgebrochen => string.Empty,
            Fertig => Ergebnis(),
            _ => direkt,
        };
    }

    public void Dispose()
    {
        if (_zustand != 0)
        {
            ZustandFrei(_zustand);
        }

        if (_tabelle != 0)
        {
            TabelleFrei(_tabelle);
        }

        (_zustand, _tabelle) = (0, 0);
    }

    private string Ergebnis()
    {
        const int Platz = 64;
        var puffer = stackalloc byte[Platz];
        var laenge = Utf8(_zustand, puffer, Platz);
        return laenge is > 0 and < Platz ? System.Text.Encoding.UTF8.GetString(puffer, laenge) : string.Empty;
    }

    // Erst beim ersten Schreiben: das Lesen der Tabelle soll den Start nicht bremsen.
    private void Lade(nint kontext)
    {
        if (_versucht)
        {
            return;
        }

        _versucht = true;
        _tabelle = TabelleAus(kontext, sprachraum, 0);

        if (_tabelle == 0)
        {
            _tabelle = TabelleAus(kontext, Ersatzraum, 0);
        }

        if (_tabelle == 0)
        {
            warne("Keine Compose-Tabelle: Akzent-Tasten schreiben nichts.");
            return;
        }

        _zustand = ZustandNeu(_tabelle, 0);
    }

    [LibraryImport(Bibliothek, EntryPoint = "xkb_compose_table_new_from_locale", StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint TabelleAus(nint kontext, string sprachraum, int flags);

    [LibraryImport(Bibliothek, EntryPoint = "xkb_compose_state_new")]
    private static partial nint ZustandNeu(nint tabelle, int flags);

    [LibraryImport(Bibliothek, EntryPoint = "xkb_compose_state_feed")]
    private static partial int Nimm(nint zustand, uint symbol);

    [LibraryImport(Bibliothek, EntryPoint = "xkb_compose_state_get_status")]
    private static partial int Status(nint zustand);

    [LibraryImport(Bibliothek, EntryPoint = "xkb_compose_state_get_utf8")]
    private static partial int Utf8(nint zustand, byte* puffer, nuint groesse);

    [LibraryImport(Bibliothek, EntryPoint = "xkb_compose_state_reset")]
    private static partial void SetzeZurueck(nint zustand);

    [LibraryImport(Bibliothek, EntryPoint = "xkb_compose_state_unref")]
    private static partial void ZustandFrei(nint zustand);

    [LibraryImport(Bibliothek, EntryPoint = "xkb_compose_table_unref")]
    private static partial void TabelleFrei(nint tabelle);
}
