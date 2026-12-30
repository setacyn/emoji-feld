using EmojiFeld.Kern;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Anwendung;

/// <summary>Die Vorschau eines langen Textes: rollen, Art wählen, einsetzen, bearbeiten, zurück.</summary>
internal sealed class Vorschaubedienung(
    Feldbuehne buehne, BausteinEinsetzen einsetzen, Bausteinpflege pflege, Feldeinstellungen einstellungen)
{
    /// <returns>Ob das Halten der Taste den Befehl wiederholen darf.</returns>
    public bool Wende(Vorschau vorschau, Deutung deutung)
    {
        switch (deutung.Befehl)
        {
            case Tastenbefehl.Einsetzen:
                einsetzen.Bestaetige();
                return false;
            case Tastenbefehl.BlattZurueck:
                buehne.Raeume();
                return false;
            case Tastenbefehl.BlattWert:
                Zeige(vorschau, vorschau.AndereArt(deutung.Bewegung == Bewegung.Links ? -1 : 1));
                return false;
            case Tastenbefehl.BlattBewegen:
                Zeige(vorschau, vorschau.Rolle(Zeilen(deutung.Bewegung, vorschau)));
                return true;
            default:
                return false;
        }
    }

    public void Klick(Vorschau vorschau, Zielart art)
    {
        switch (art)
        {
            case Zielart.Einsetzen:
                einsetzen.Bestaetige();
                break;
            case Zielart.Zurueck:
                buehne.Raeume();
                break;
            case Zielart.Bearbeiten:
                pflege.Bearbeite(vorschau.Baustein);
                break;
            case Zielart.Art:
                Zeige(vorschau, vorschau.AndereArt(1));
                break;
        }
    }

    public void Rolle(Vorschau vorschau, int schritte) =>
        Zeige(vorschau, vorschau.Rolle(schritte * einstellungen.RadZeilen));

    private void Zeige(Vorschau alt, Vorschau neu)
    {
        if (neu != alt)
        {
            buehne.Zeige(neu);
        }
    }

    private static int Zeilen(Bewegung bewegung, Vorschau vorschau) => bewegung switch
    {
        Bewegung.Hoch => -1,
        Bewegung.Runter => 1,
        Bewegung.SeiteHoch => -Math.Max(1, vorschau.SichtbareZeilen - 1),
        Bewegung.SeiteRunter => Math.Max(1, vorschau.SichtbareZeilen - 1),
        Bewegung.Anfang => -vorschau.Zeilen.Count,
        Bewegung.Ende => vorschau.Zeilen.Count,
        _ => 0,
    };
}
