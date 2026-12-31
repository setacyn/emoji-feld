using EmojiFeld.Kern;
using EmojiFeld.Kern.Ablaeufe;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Anwendung;

/// <summary>Die Vorschau eines Ablaufs: rollen, freigeben und starten, bearbeiten, zurück.</summary>
internal sealed class Ablaufvorschaubedienung(
    Feldbuehne buehne, Ablaufbedienung ablaeufe, Schreibbedienung schreiben, Feldeinstellungen einstellungen)
{
    /// <returns>Ob das Halten der Taste den Befehl wiederholen darf.</returns>
    public bool Wende(Ablaufvorschau vorschau, Deutung deutung)
    {
        switch (deutung.Befehl)
        {
            case Tastenbefehl.Einsetzen:
                ablaeufe.Bestaetige();
                return false;
            case Tastenbefehl.BlattZurueck:
                buehne.Raeume();
                return false;
            case Tastenbefehl.BlattBewegen:
                Zeige(vorschau, vorschau.Rolle(
                    Vorschaubedienung.Zeilen(deutung.Bewegung, vorschau.SichtbareZeilen, vorschau.Zeilen.Count)));
                return true;
            default:
                return false;
        }
    }

    public void Klick(Ablaufvorschau vorschau, Zielart art)
    {
        switch (art)
        {
            case Zielart.Einsetzen:
                ablaeufe.Bestaetige();
                break;
            case Zielart.Zurueck:
                buehne.Raeume();
                break;
            case Zielart.Bearbeiten:
                schreiben.Bearbeite(vorschau.Baustein, Rueckweg.Vorschau);
                break;
        }
    }

    public void Rolle(Ablaufvorschau vorschau, int schritte) =>
        Zeige(vorschau, vorschau.Rolle(schritte * einstellungen.RadZeilen));

    private void Zeige(Ablaufvorschau alt, Ablaufvorschau neu)
    {
        if (neu != alt)
        {
            buehne.Zeige(neu);
        }
    }
}
