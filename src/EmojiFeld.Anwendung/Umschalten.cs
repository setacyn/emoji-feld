namespace EmojiFeld.Anwendung;

public enum Umschaltergebnis
{
    Geoeffnet,
    Geschlossen,

    /// <summary>Kein Textfeld: die Ersatz-Auswahl wurde gestartet.</summary>
    Ersatz,
    ErsatzFehlt,

    /// <summary>Passwortfeld: kein Feld, kein Tastengriff.</summary>
    Passwortfeld,

    /// <summary>Win+. galt einem laufenden Ablauf: er ist angehalten, das Feld bleibt zu.</summary>
    Gestoppt,
}

/// <summary>Win+.: öffnet das Feld am Cursor oder schließt es wieder.</summary>
internal sealed class Umschalten(
    Feldsitzung sitzung,
    Feldbuehne buehne,
    Schliessen schliessen,
    Groessenwahl groesse,
    ITastengriff griff,
    IErsatzauswahl ersatz,
    IBausteinverzeichnis bausteine,
    Schreibbedienung schreiben)
{
    public Umschaltergebnis Ausfuehren()
    {
        if (sitzung.Offen)
        {
            schliessen.Ausfuehren();
            return Umschaltergebnis.Geschlossen;
        }

        if (!sitzung.Textfeld)
        {
            return ersatz.Oeffne() ? Umschaltergebnis.Ersatz : Umschaltergebnis.ErsatzFehlt;
        }

        if (sitzung.Passwort)
        {
            return Umschaltergebnis.Passwortfeld;
        }

        if (!sitzung.Griff)
        {
            griff.Greife();
            sitzung.Griff = true;
        }

        // Geänderte Bausteine und Tasten gelten ab dem Öffnen.
        sitzung.Bestand = bausteine.Lies();
        sitzung.Blatt = null;
        sitzung.Meldung = sitzung.Bestand.Hinweis ?? sitzung.Nachricht;
        sitzung.Nachricht = null;
        groesse.BeimOeffnen();
        schreiben.Wiederaufnehmen();
        buehne.Oeffne();
        return Umschaltergebnis.Geoeffnet;
    }
}
