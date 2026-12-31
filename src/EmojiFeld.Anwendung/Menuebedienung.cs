using EmojiFeld.Kern;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Anwendung;

/// <summary>Das Zahnrad eines Eintrags.</summary>
internal sealed class Menuebedienung(
    Feldsitzung sitzung,
    Feldbuehne buehne,
    BausteinEinsetzen einsetzen,
    Bausteinpflege pflege,
    Anheften anheften,
    Tastenbedienung tasten,
    Ablaufbedienung ablaeufe,
    Schreibbedienung schreiben,
    Bearbeitungswahl wahlen)
{
    public void Oeffne(IEintrag? eintrag, Menuewahl? vorwahl = null)
    {
        if (eintrag is null or Aktion)
        {
            return;
        }

        var menue = Menue.Fuer(
            eintrag, pflege.TastenVon(eintrag).Count > 0, sitzung.Verlauf.Favoriten.Contains(eintrag.Schluessel),
            eintrag is Baustein { Herkunft: Herkunft.Ablauf } ablauf ? ablaeufe.Punkte(ablauf) : null,
            eintrag is Baustein baustein ? schreiben.Aussengrund(baustein) : null, wahlen.Aussen);
        var index = menue.Punkte.ToList().FindIndex(p => p.Wahl == vorwahl);
        buehne.Zeige(menue with { Index = Math.Max(0, index) });
    }

    /// <summary>Neu anlegen oder den Datenordner öffnen.</summary>
    public void Fuehre(Aktion aktion)
    {
        if (aktion == Aktion.Ordner)
        {
            pflege.OeffneOrdner();
        }
        else if (aktion == Aktion.NeuerAblauf)
        {
            schreiben.Neu(ablauf: true);
        }
        else
        {
            NeuerBaustein();
        }
    }

    /// <summary>Fragt im Feld nach dem Titel; angelegt wird erst mit der Bestätigung.</summary>
    public void NeuerBaustein() => schreiben.Neu(ablauf: false);

    public void Wende(Menue menue, Deutung deutung)
    {
        switch (deutung.Befehl)
        {
            case Tastenbefehl.BlattZurueck:
                buehne.Raeume();
                break;
            case Tastenbefehl.BlattBewegen when deutung.Bewegung is Bewegung.Hoch or Bewegung.Runter:
                Rolle(menue, deutung.Bewegung == Bewegung.Hoch ? -1 : 1);
                break;
            case Tastenbefehl.BlattWert when menue.Gewaehlt.Wahl
                is Menuewahl.Art or Menuewahl.Danach or Menuewahl.Sofort or Menuewahl.Favorit or Menuewahl.Stopp
                or Menuewahl.Oeffnen:
                Waehle(menue, deutung.Bewegung == Bewegung.Links ? -1 : 1);
                break;
            case Tastenbefehl.Einsetzen:
                Waehle(menue, 1);
                break;
            case Tastenbefehl.TasteLoesen:
                pflege.Loese(pflege.TastenVon(menue.Eintrag));
                break;
            case Tastenbefehl.Bearbeiten when menue.Eintrag is Baustein baustein:
                schreiben.Bearbeite(baustein, Rueckweg.Zahnrad);
                break;
            case Tastenbefehl.Umbenennen when menue.Eintrag is Baustein baustein:
                schreiben.Umbenenne(baustein);
                break;
        }
    }

    public void Rolle(Menue menue, int schritte)
    {
        var neu = menue.Bewege(Math.Sign(schritte));

        if (neu != menue)
        {
            buehne.Zeige(neu);
        }
    }

    /// <summary>Führt den gewählten Punkt aus; Werte wechseln um <paramref name="schritt"/>.</summary>
    public void Waehle(Menue menue, int schritt)
    {
        var wahl = menue.Gewaehlt.Wahl;

        switch (wahl)
        {
            case Menuewahl.TasteLegen:
                tasten.Belege(menue.Eintrag);
                break;
            case Menuewahl.TasteLoesen:
                pflege.Loese(pflege.TastenVon(menue.Eintrag));
                break;
            case Menuewahl.Oeffnen:
                wahlen.Merke(wahlen.Aussen ? Bearbeitungsart.Feld : Bearbeitungsart.Extern);
                Oeffne(menue.Eintrag, wahl);
                break;
            case Menuewahl.Favorit:
                anheften.Ausfuehren(menue.Eintrag);
                Oeffne(menue.Eintrag, wahl);
                break;
            case Menuewahl.Bearbeiten when menue.Eintrag is Baustein baustein:
                schreiben.Bearbeite(baustein, Rueckweg.Zahnrad);
                break;
            case Menuewahl.Umbenennen when menue.Eintrag is Baustein baustein:
                schreiben.Umbenenne(baustein);
                break;
            case Menuewahl.Vorschau when menue.Eintrag is Baustein baustein:
                einsetzen.Zeige(baustein);
                break;
            case Menuewahl.Stopp when menue.Eintrag is Baustein ablauf:
                Wechsle(ablauf);
                break;
            case Menuewahl.FreigabeEntziehen when menue.Eintrag is Baustein ablauf:
                ablaeufe.Entziehe(ablauf);
                Oeffne(ablauf, Menuewahl.Stopp);
                break;
            default:
                if (menue.Eintrag is Baustein geaendert
                    && pflege.Aendere(geaendert, Weiter(geaendert.Angaben, wahl, schritt)) is { } neu)
                {
                    Oeffne(neu, wahl);
                }

                break;
        }
    }

    // Die Stoppart eines Ablaufs steht in seiner Datei; hier wird sie je Eintrag überschrieben.
    private void Wechsle(Baustein ablauf)
    {
        var andere = ablaeufe.Punkte(ablauf).Stopp == Stoppart.Esc ? Stoppart.Taste : Stoppart.Esc;

        if (pflege.Aendere(ablauf, ablauf.Angaben with { Stopp = andere }) is { } neu)
        {
            Oeffne(neu, Menuewahl.Stopp);
        }
    }

    private static Angaben Weiter(Angaben angaben, Menuewahl wahl, int schritt) => wahl switch
    {
        Menuewahl.Art => angaben with { Einfuegen = Naechster(angaben.Einfuegen, schritt) },
        Menuewahl.Danach => angaben with { Danach = Naechster(angaben.Danach, schritt) },
        Menuewahl.Sofort => angaben with { Sofort = !angaben.Sofort },
        _ => angaben,
    };

    private static T Naechster<T>(T wert, int schritt)
        where T : struct, Enum
    {
        var alle = Enum.GetValues<T>();
        return alle[(Array.IndexOf(alle, wert) + Math.Sign(schritt) + alle.Length) % alle.Length];
    }
}
