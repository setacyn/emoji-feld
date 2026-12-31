using EmojiFeld.Kern;
using EmojiFeld.Kern.Ablaeufe;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Anwendung;

/// <summary>
/// Was statt des Rasters liegt: öffnet Zahnrad und Tastenbild und reicht Tasten und Klicks an die Bedienung
/// des offenen Blatts weiter.
/// </summary>
internal sealed class Blaetter(
    Feldsitzung sitzung, Vorschaubedienung vorschauen, Menuebedienung menues, Tastenbedienung tasten,
    Ablaufvorschaubedienung ablaufschauen, Schreibbedienung schreiben, Editorbedienung editor)
{
    public static Blattart Art(Blatt? blatt) => blatt switch
    {
        Vorschau or Ablaufvorschau => Blattart.Vorschau,
        Menue => Blattart.Menue,
        Tastenbild { Modus: Tastenbildmodus.Belegen } => Blattart.Belegen,
        Tastenbild => Blattart.Tastenbild,
        Titelblatt or Editorblatt => Blattart.Schreiben,
        _ => Blattart.Keines,
    };

    /// <summary>Zahnrad der Vorschau oder des gewählten Eintrags.</summary>
    public void OeffneMenue() => menues.Oeffne(sitzung.Blatt switch
    {
        Vorschau vorschau => vorschau.Baustein,
        Ablaufvorschau ablauf => ablauf.Baustein,
        _ => sitzung.Auswahl?.Gewaehlt,
    });

    public void OeffneTastenbild(bool gehalten) => tasten.Oeffne(gehalten);

    /// <summary>Eine Aktion der Liste: neu anlegen oder den Ordner öffnen.</summary>
    public void Fuehre(Aktion aktion) => menues.Fuehre(aktion);

    public void NeuerBaustein() => menues.NeuerBaustein();

    public void Weiterschreiben() => schreiben.Weiter();

    /// <returns>Ob das Halten der Taste den Befehl wiederholen darf.</returns>
    public bool Wende(Deutung deutung)
    {
        switch (sitzung.Blatt)
        {
            case Vorschau vorschau:
                return vorschauen.Wende(vorschau, deutung);
            case Ablaufvorschau ablauf:
                return ablaufschauen.Wende(ablauf, deutung);
            case Menue menue:
                menues.Wende(menue, deutung);
                return deutung.Befehl == Tastenbefehl.BlattBewegen;
            case Tastenbild bild:
                tasten.Wende(bild, deutung);
                return false;
            case Titelblatt titel:
                return schreiben.Wende(titel, deutung);
            case Editorblatt text:
                return editor.Wende(text, deutung);
            default:
                return false;
        }
    }

    public void Klick(Platz platz, double x, double y)
    {
        switch (sitzung.Blatt)
        {
            case Vorschau vorschau:
                vorschauen.Klick(vorschau, platz.Art);
                break;
            case Ablaufvorschau ablauf:
                ablaufschauen.Klick(ablauf, platz.Art);
                break;
            case Menue menue when platz.Art == Zielart.Punkt:
                menues.Waehle(menue with { Index = platz.Index }, 1);
                break;
            case Tastenbild bild:
                tasten.Klick(bild, platz);
                break;
            case Titelblatt titel:
                schreiben.Klick(titel, platz, x, y);
                break;
            case Editorblatt text:
                editor.Klick(text, platz, x, y);
                break;
        }
    }

    /// <returns>Ob dort geschrieben wird: dann markiert die Maus, solange die Taste unten ist.</returns>
    public bool Greife(Platz platz, double x, double y) => sitzung.Blatt switch
    {
        Titelblatt titel => schreiben.Greife(titel, platz, x, y),
        Editorblatt text => editor.Greife(text, platz, x, y),
        _ => false,
    };

    public void Ziehe(double x, double y)
    {
        switch (sitzung.Blatt)
        {
            case Titelblatt titel:
                schreiben.Ziehe(titel, x);
                break;
            case Editorblatt text:
                editor.Ziehe(text, x, y);
                break;
        }
    }

    public void Rolle(int schritte)
    {
        switch (sitzung.Blatt)
        {
            case Vorschau vorschau:
                vorschauen.Rolle(vorschau, schritte);
                break;
            case Ablaufvorschau ablauf:
                ablaufschauen.Rolle(ablauf, schritte);
                break;
            case Menue menue:
                menues.Rolle(menue, schritte);
                break;
            case Editorblatt text:
                editor.Rolle(text, schritte);
                break;
        }
    }
}
