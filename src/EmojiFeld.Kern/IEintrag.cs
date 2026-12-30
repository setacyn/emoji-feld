namespace EmojiFeld.Kern;

/// <summary>Was in einem Raster stehen und angeheftet werden kann.</summary>
public interface IEintrag
{
    /// <summary>Unter diesem Zeichen wird gezählt, angeheftet und gemerkt.</summary>
    string Schluessel { get; }

    string Name { get; }
}
