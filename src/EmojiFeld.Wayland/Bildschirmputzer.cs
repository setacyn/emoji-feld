namespace EmojiFeld.Wayland;

/// <summary>
/// Lässt den Compositor eine ganze Ausgabe einmal neu zeichnen: eine vollständig durchsichtige Fläche auf
/// der obersten Ebene, ohne Tastaturfokus und ohne Eingabebereich, für genau ein Bild.
/// </summary>
internal sealed class Bildschirmputzer(Ebenenzubehoer zubehoer, uint keineEingabe)
{
    private Ebenenflaeche? _flaeche;

    public bool Aktiv => _flaeche is { Flaeche: not 0 };

    // ausgabe: die Ausgabe, auf der das Feld stand; 0 überlässt die Wahl dem Compositor.
    public void Putze(uint ausgabe)
    {
        Entferne();
        _flaeche = new Ebenenflaeche(
            zubehoer,
            new Ebenenform(ausgabe, "emoji-feld-nachbild", Eingabe: keineEingabe),
            flaeche => flaeche.FuelleDurchsichtig(flaeche.Zerstoere));
    }

    public void Entferne() => _flaeche?.Zerstoere();
}
