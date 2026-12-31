namespace EmojiFeld.Kern;

/// <summary>
/// Merkt sich, welche gedrückten Tasten verbraucht wurden (dann wird auch ihr Loslassen verbraucht),
/// und welche Zusatztasten gehalten werden. Gespeichert wird nur der laufende Druck, nie eine Folge.
/// </summary>
public sealed class Tastenspur
{
    // Bits der Modifikator-Maske in den üblichen xkb-Belegungen.
    private const uint UmschaltBit = 1;
    private const uint StrgBit = 4;
    private const uint AltBit = 8;
    private const uint MetaBit = 64;
    private const uint AltGrBit = 128;

    private readonly HashSet<int> _verbraucht = [];
    private readonly HashSet<int> _gehalten = [];
    private uint _maske;

    // Die Maske deckt Zusatztasten ab, die schon vor dem Tastengriff gedrückt waren (Win+.).
    public Haltung Haltung => new(
        Haelt(Tastencodes.UmschaltLinks, Tastencodes.UmschaltRechts, UmschaltBit),
        Haelt(Tastencodes.StrgLinks, Tastencodes.StrgRechts, StrgBit),
        Haelt(Tastencodes.AltLinks, Tastencodes.AltLinks, AltBit), // AltGr wählt nur eine Zeichenebene
        Haelt(Tastencodes.MetaLinks, Tastencodes.MetaRechts, MetaBit))
    {
        AltGr = Haelt(Tastencodes.AltGr, Tastencodes.AltGr, AltGrBit),
    };

    /// <summary>Dieselbe Maske ohne Alt und Meta: so erfährt das Programm sie, solange im Feld geschrieben wird.</summary>
    public static uint OhneAltUndMeta(uint maske) => maske & ~(AltBit | MetaBit);

    public void Maske(uint gedrueckt) => _maske = gedrueckt;

    public void Gedrueckt(int code, bool verbraucht)
    {
        if (verbraucht)
        {
            _verbraucht.Add(code);
        }
        else
        {
            _verbraucht.Remove(code);
        }

        if (Tastencodes.IstHaltetaste(code))
        {
            _gehalten.Add(code);
        }
    }

    /// <returns>Ob der zugehörige Druck verbraucht wurde.</returns>
    public bool Losgelassen(int code)
    {
        _gehalten.Remove(code);
        return _verbraucht.Remove(code);
    }

    public void Leeren()
    {
        _verbraucht.Clear();
        _gehalten.Clear();
        _maske = 0;
    }

    private bool Haelt(int links, int rechts, uint bit) =>
        (_maske & bit) != 0 || _gehalten.Contains(links) || _gehalten.Contains(rechts);
}
