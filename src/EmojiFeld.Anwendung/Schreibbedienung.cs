using EmojiFeld.Anwendung.Ablaeufe;
using EmojiFeld.Kern;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Anwendung;

/// <summary>Was das Schreiben im Feld braucht.</summary>
internal sealed record Schreibwege(
    IZeichenbildung Zeichenbildung, IEintragsschreiber Eintraege, IFeldzeichner Zeichner, IFreigaben Freigaben);

/// <summary>
/// Schreiben im Feld: der Titel beim Anlegen und Umbenennen. Die Wahrheit ist der Entwurf der Sitzung; das Blatt
/// zeigt ihn nur und darf jederzeit verschwinden. Gespeichert wird erst beim Bestätigen.
/// </summary>
internal sealed class Schreibbedienung(
    Feldsitzung sitzung,
    Feldbuehne buehne,
    Schliessen schliessen,
    Tastenwiederholung wiederholung,
    Bausteinpflege pflege,
    Anheften anheften,
    Schreibwege wege,
    Action<Baustein, Menuewahl> zahnrad)
{
    // Länger wird ein Titel durch Tippen nicht; so lang darf ein Dateiname sein.
    private const int LaengsterTitel = 255;

    private const string ZwischenablageHinweis = "Zwischenablage geht im Editor noch nicht";

    // Nur ein geänderter Entwurf wird aufgehoben; es gibt nur einen.
    private Entwurf? Gehalten => sitzung.Entwurf is { Geaendert: true } entwurf ? entwurf : null;

    /// <summary>Fragt nach dem Titel eines neuen Eintrags; vorgegeben ist das Gesuchte.</summary>
    public void Neu(bool ablauf)
    {
        if (sitzung.Auswahl is { } auswahl)
        {
            var ziel = ablauf ? Titelziel.NeuerAblauf : Titelziel.NeuerBaustein;
            Beginne(new Entwurf(ziel, auswahl.Gewaehlt as Baustein, auswahl.Suche.Trim()));
        }
    }

    public void Umbenenne(Baustein eintrag)
    {
        if (Gehalten is { } gehalten)
        {
            Beginne(gehalten);
            return;
        }

        var name = wege.Eintraege.Name(eintrag);

        if (name.Ok)
        {
            Beginne(new Entwurf(Titelziel.Umbenennen, eintrag, name.Wert));
        }
        else
        {
            buehne.Melde(name.Fehler);
        }
    }

    /// <summary>Beim Öffnen: ein geänderter Entwurf steht gleich wieder da.</summary>
    public void Wiederaufnehmen()
    {
        sitzung.Entwurf = Gehalten;

        if (sitzung.Entwurf is { } entwurf)
        {
            wege.Zeichenbildung.Vergiss();
            sitzung.Blatt = Blatt(entwurf, sitzung.Meldung);
            sitzung.Meldung = null;
        }
    }

    /// <returns>Ob das Halten der Taste den Befehl wiederholen darf.</returns>
    public bool Wende(Titelblatt blatt, Deutung deutung)
    {
        switch (deutung.Befehl)
        {
            case Tastenbefehl.Puffer when deutung.Schritt is { } schritt:
                Aendere(blatt, blatt.Entwurf.Titel.Wende(schritt));
                return !deutung.Einmalig;
            case Tastenbefehl.Zwischenablage:
                buehne.Zeige(blatt with { Hinweis = ZwischenablageHinweis });
                return false;
            case Tastenbefehl.Einsetzen:
                Bestaetige(blatt);
                return false;
            case Tastenbefehl.BlattZurueck:
                Verwirf(blatt.Entwurf);
                return false;
            default:
                return false;
        }
    }

    public void Klick(Titelblatt blatt, Platz platz, double x)
    {
        switch (platz.Art)
        {
            case Zielart.Schliessen:
                schliessen.Ausfuehren(); // der Entwurf bleibt
                break;
            case Zielart.Titelfeld:
                wege.Zeichenbildung.Vergiss();
                Aendere(blatt, blatt.Entwurf.Titel.Setze(wege.Zeichner.Schreibstelle(blatt, x)));
                break;
            case Zielart.Einsetzen:
                Bestaetige(blatt);
                break;
            case Zielart.Zurueck:
                Verwirf(blatt.Entwurf);
                break;
        }
    }

    private void Beginne(Entwurf neu)
    {
        var entwurf = Gehalten ?? neu;
        wiederholung.Stoppe(); // eine gehaltene Taste des Rasters wirkt hier nicht weiter
        wege.Zeichenbildung.Vergiss();
        sitzung.Entwurf = entwurf;
        buehne.Zeige(Blatt(entwurf, null));
    }

    private Titelblatt Blatt(Entwurf entwurf, string? hinweis) =>
        new(entwurf) { Sammlung = Sammlung(entwurf), Hinweis = hinweis };

    private string? Sammlung(Entwurf entwurf) => entwurf.Ziel == Titelziel.Umbenennen
        ? entwurf.Bezug is { Kategorie.Length: > 0 } eintrag ? eintrag.Kategorie : null
        : wege.Eintraege.Sammlung(entwurf.Bezug, entwurf.Ziel == Titelziel.NeuerAblauf);

    private void Aendere(Titelblatt blatt, Editierpuffer titel)
    {
        var bisher = blatt.Entwurf.Titel;

        if (titel == bisher || titel.Text.Length > Math.Max(LaengsterTitel, bisher.Text.Length))
        {
            return;
        }

        var entwurf = blatt.Entwurf with { Titel = titel };
        sitzung.Entwurf = entwurf;
        buehne.Zeige(blatt with { Entwurf = entwurf, Hinweis = null });
    }

    private void Bestaetige(Titelblatt blatt)
    {
        var entwurf = blatt.Entwurf;
        wiederholung.Stoppe(); // nach einem Klick auf den Knopf tippt eine noch gehaltene Taste nicht weiter
        wege.Zeichenbildung.Vergiss();

        if (entwurf is { Ziel: Titelziel.Umbenennen, Bezug: { } eintrag })
        {
            Benenne(blatt, eintrag);
        }
        else
        {
            LegeAn(entwurf);
        }
    }

    private void LegeAn(Entwurf entwurf)
    {
        var (gespeichert, neu) = pflege.LegeAn(entwurf.Ziel == Titelziel.NeuerAblauf, entwurf.Name, entwurf.Bezug);

        // Nur nach dem Speichern weg: scheitert es, steht der Titel beim nächsten „Neu“ wieder da.
        if (!gespeichert)
        {
            return;
        }

        sitzung.Entwurf = null;

        if (neu is not null)
        {
            zahnrad(neu, Menuewahl.Bearbeiten);
        }
    }

    // Abgelehntes lässt das Blatt stehen, damit man den Namen gleich ändern kann.
    private void Benenne(Titelblatt blatt, Baustein eintrag)
    {
        var name = blatt.Entwurf.Name;

        if (name == blatt.Entwurf.Anfang.Trim())
        {
            sitzung.Entwurf = null;
            ZurueckZum(eintrag.Schluessel);
            return;
        }

        if (name.Length == 0)
        {
            buehne.Zeige(blatt with { Hinweis = "Der Name darf nicht leer sein." });
            return;
        }

        var umbenannt = wege.Eintraege.Benenne(eintrag, name);

        if (!umbenannt.Ok)
        {
            buehne.Zeige(blatt with { Hinweis = umbenannt.Fehler });
            return;
        }

        sitzung.Entwurf = null;
        ZieheNach(eintrag, umbenannt.Wert);
    }

    // Der Name ist geschrieben: was am alten Schlüssel hing, zieht mit. Was nicht gelingt, wird gesagt.
    private void ZieheNach(Baustein alt, Umbenannt neu)
    {
        var umgezogen = alt.Schluessel != neu.Schluessel;
        var verlauf = !umgezogen || anheften.Benenne(alt.Schluessel, neu.Schluessel);
        var freigabe = !umgezogen || alt.Herkunft != Herkunft.Ablauf
            || wege.Freigaben.Ziehe(alt.Schluessel, neu.Schluessel);
        pflege.Erneuere();

        string?[] offen =
        [
            neu.Warnung,
            verlauf ? null : "Favorit und Zählstand sind nicht gespeichert.",
            freigabe ? null : "Die Freigabe ging nicht mit.",
        ];

        if (offen.Any(o => o is not null))
        {
            buehne.Melde("Umbenannt, aber: " + string.Join(' ', offen.OfType<string>()));
        }
        else
        {
            ZurueckZum(neu.Schluessel);
        }
    }

    private void Verwirf(Entwurf entwurf)
    {
        wiederholung.Stoppe();
        wege.Zeichenbildung.Vergiss();
        sitzung.Entwurf = null;

        if (entwurf is { Ziel: Titelziel.Umbenennen, Bezug: { } eintrag })
        {
            ZurueckZum(eintrag.Schluessel);
        }
        else
        {
            buehne.Raeume();
        }
    }

    // Ins Zahnrad des Eintrags, „Umbenennen“ vorgewählt; gibt es ihn nicht mehr, ins Raster.
    private void ZurueckZum(string schluessel)
    {
        if (sitzung.Bestand.Finde(schluessel) is { } eintrag)
        {
            zahnrad(eintrag, Menuewahl.Umbenennen);
        }
        else
        {
            buehne.Raeume();
        }
    }
}
