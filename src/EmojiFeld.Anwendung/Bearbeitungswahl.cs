namespace EmojiFeld.Anwendung;

/// <summary>Wo ein Eintrag bearbeitet wird.</summary>
public enum Bearbeitungsart
{
    Feld,
    Extern,
}

/// <summary>
/// Das Häkchen „extern öffnen“: es gilt für alle Einträge. Gemerkt wird nur, was von der Konfiguration abweicht.
/// </summary>
internal sealed class Bearbeitungswahl(IBearbeitungsspeicher speicher, Bearbeitungsart standard)
{
    private Bearbeitungsart? _gemerkt;

    public bool Aussen => (_gemerkt ?? standard) == Bearbeitungsart.Extern;

    public void Lade() => _gemerkt = speicher.Lade();

    public void Merke(Bearbeitungsart art)
    {
        _gemerkt = art == standard ? null : art;
        speicher.Speichere(_gemerkt);
    }
}
