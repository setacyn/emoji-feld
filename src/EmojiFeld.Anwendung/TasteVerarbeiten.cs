using EmojiFeld.Kern;

namespace EmojiFeld.Anwendung;

/// <summary>Die Anwendungsfälle, die eine Taste des Feldes auslösen kann.</summary>
internal sealed record Feldbefehle(
    Einsetzen Einsetzen,
    Hautton Hautton,
    Anheften Anheften,
    Suchen Suchen,
    Schliessen Schliessen);

/// <summary>
/// Entscheidet für jede abgefangene Taste, ob das Feld sie verbraucht oder das Programm sie bekommt.
/// Tasten werden weder protokolliert noch gespeichert.
/// </summary>
internal sealed class TasteVerarbeiten(
    Feldsitzung sitzung,
    Feldbuehne buehne,
    Feldbefehle befehle,
    Tastenwiederholung wiederholung,
    ITastenziel ziel,
    ITastenbelegung belegung,
    Feldeinstellungen einstellungen)
{
    public void Ausfuehren(uint zeit, int code, bool gedrueckt)
    {
        if (!gedrueckt)
        {
            Loslassen(zeit, code);
            return;
        }

        var deutung = Deute(code);
        var verbraucht = deutung.Befehl is not (Tastenbefehl.Durchreichen or Tastenbefehl.Haltetaste);
        sitzung.Spur.Gedrueckt(code, verbraucht);

        if (!verbraucht)
        {
            // Erst schließen, dann weiterreichen: das Programm bekommt die Taste mit geschlossenem Feld.
            if (deutung.Befehl == Tastenbefehl.Durchreichen)
            {
                befehle.Schliessen.Ausfuehren();
            }

            ziel.Taste(zeit, code, gedrueckt: true);
            return;
        }

        wiederholung.Stoppe();
        Wende(deutung);

        if (deutung.Befehl is Tastenbefehl.Bewegen or Tastenbefehl.Schreiben or Tastenbefehl.Loeschen)
        {
            wiederholung.Starte(code, deutung);
        }
    }

    /// <summary>Führt einen Befehl des Feldes aus (auch als Tastenwiederholung).</summary>
    public void Wende(Deutung deutung)
    {
        if (sitzung.Auswahl is not { } auswahl)
        {
            return;
        }

        switch (deutung.Befehl)
        {
            case Tastenbefehl.Bewegen:
                buehne.Zeige(auswahl.Bewege(deutung.Bewegung));
                break;
            case Tastenbefehl.NaechsterAbschnitt:
                buehne.Zeige(auswahl.WechsleAbschnitt(1));
                break;
            case Tastenbefehl.VorigerAbschnitt:
                buehne.Zeige(auswahl.WechsleAbschnitt(-1));
                break;
            case Tastenbefehl.NaechsteAnsicht:
                buehne.Zeige(auswahl.WechsleAnsicht(1));
                break;
            case Tastenbefehl.VorigeAnsicht:
                buehne.Zeige(auswahl.WechsleAnsicht(-1));
                break;
            default:
                Befehl(deutung, auswahl);
                break;
        }
    }

    private void Befehl(Deutung deutung, Auswahl auswahl)
    {
        switch (deutung.Befehl)
        {
            case Tastenbefehl.Einsetzen:
                befehle.Einsetzen.Ausfuehren();
                break;
            case Tastenbefehl.Hautton:
                befehle.Hautton.Ausfuehren();
                break;
            case Tastenbefehl.Anheften:
                befehle.Anheften.Ausfuehren();
                break;
            case Tastenbefehl.Schreiben:
                befehle.Suchen.Schreibe(deutung.Zeichen!);
                break;
            case Tastenbefehl.Loeschen:
                befehle.Suchen.Loesche();
                break;
            case Tastenbefehl.Schliessen when auswahl.Sonder?.Art == Ansichtsart.Toene:
                buehne.Zeige(auswahl.OhneSonder()); // zuerst nur die Hautton-Wahl schließen
                break;
            case Tastenbefehl.Schliessen:
                befehle.Schliessen.Ausfuehren();
                break;
        }
    }

    private Deutung Deute(int code)
    {
        if (sitzung.Auswahl is not { } auswahl)
        {
            return new Deutung(Tastenbefehl.Durchreichen);
        }

        var lage = new Tastenlage(
            sitzung.Spur.Haltung, einstellungen.Tippen, auswahl.Suche.Length == 0, einstellungen.Schliesstaste)
        {
            LeertasteVerschlucken = einstellungen.LeertasteVerschlucken,
        };
        var zeichen = einstellungen.Tippen == Tippmodus.Suchen ? belegung.Zeichen(code) : null;

        return Tastendeutung.Deute(code, lage, zeichen);
    }

    private void Loslassen(uint zeit, int code)
    {
        wiederholung.Stoppe(code);

        if (!sitzung.Spur.Losgelassen(code))
        {
            ziel.Taste(zeit, code, gedrueckt: false);
        }
    }
}
