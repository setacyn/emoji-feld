namespace EmojiFeld.Zeichnen;

/// <summary>Was sich am Aussehen einstellen lässt.</summary>
public sealed record Aussehen
{
    public Farbschema Farben { get; init; } = Farbschema.Dunkel;

    /// <summary>Deckkraft des Grundes in Prozent; 100 lässt nichts durchscheinen.</summary>
    public int Deckkraft { get; init; } = 100;

    public float Schriftgrad { get; init; } = 13;

    /// <summary>Größe eines Emojis in Prozent der Zelle.</summary>
    public int EmojiProzent { get; init; } = 66;

    public float Eckenradius { get; init; } = 8;
}
