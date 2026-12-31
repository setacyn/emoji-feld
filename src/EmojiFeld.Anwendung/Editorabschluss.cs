using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Anwendung;

/// <summary>
/// Wie der Editor endet: speichern, bei einem Konflikt als neuen Eintrag anlegen, verwerfen oder außen öffnen.
/// Scheitert etwas, bleibt der Editor mit dem Grund stehen und der Entwurf erhalten.
/// </summary>
internal sealed class Editorabschluss(
    Feldsitzung sitzung,
    Feldbuehne buehne,
    Tastenwiederholung wiederholung,
    Bausteinpflege pflege,
    Schreibbedienung schreiben,
    Schreibwege wege,
    Bearbeitungswahl wahl)
{
    private const string Weg = "Diesen Eintrag gibt es nicht mehr.";

    public void Verwirf(Editorblatt blatt) => schreiben.Verwirf(blatt.Entwurf, blatt.Rueckweg);

    /// <summary>
    /// Das Häkchen „extern öffnen“. Angehakt geht der Eintrag sofort außen auf; steht noch etwas Ungeschriebenes
    /// im Editor oder ist der Eintrag neu, wird zuerst gefragt. Abgehakt wird nur die Wahl zurückgenommen.
    /// </summary>
    public void Extern(Editorblatt blatt)
    {
        wiederholung.Stoppe(); // eine noch gehaltene Taste tippt nicht in die Rückfrage
        wege.Zeichenbildung.Vergiss();
        var entwurf = blatt.Entwurf;

        if (blatt.Frage != Editorfrage.Keine)
        {
            return;
        }

        if (blatt.Extern)
        {
            wahl.Merke(Bearbeitungsart.Feld);
            buehne.Zeige(blatt with { Extern = false, Hinweis = null });
        }
        else if (entwurf.Neu || entwurf.Geaendert)
        {
            buehne.Zeige(blatt with { Frage = Editorfrage.Oeffnen, Hinweis = null });
        }
        else if (Bezug(entwurf) is not { } eintrag)
        {
            buehne.Zeige(blatt with { Hinweis = Weg });
        }
        else if (schreiben.OeffneAussen(eintrag) is { } fehler)
        {
            buehne.Zeige(blatt with { Hinweis = fehler });
        }
        else
        {
            sitzung.Entwurf = null;
        }
    }

    public void Speichere(Editorblatt blatt)
    {
        wiederholung.Stoppe(); // nach einem Klick auf den Knopf tippt eine noch gehaltene Taste nicht weiter
        wege.Zeichenbildung.Vergiss();
        var entwurf = blatt.Entwurf;
        var oeffnen = blatt.Frage == Editorfrage.Oeffnen;

        if (blatt.Frage == Editorfrage.Konflikt)
        {
            LegeAlsNeuAn(blatt);
        }
        else if (entwurf.Neu)
        {
            LegeAn(blatt, entwurf.Inhalt!.Art, entwurf.Name, Bezug(entwurf), oeffnen);
        }
        else
        {
            Schreibe(blatt, oeffnen);
        }
    }

    private Baustein? Bezug(Entwurf entwurf) =>
        entwurf.Bezug is { } bezug ? sitzung.Bestand.Finde(bezug) : null;

    // Neu und noch nirgends: angehängt wie bisher, mit dem Text.
    private void LegeAn(Editorblatt blatt, Herkunft art, string name, Baustein? nahe, bool oeffnen)
    {
        var angelegt = pflege.LegeAn(art == Herkunft.Ablauf, name, nahe, blatt.Entwurf.Inhalt!.Puffer.Text);

        if (angelegt.Ok)
        {
            sitzung.Entwurf = null;
            Fertig(angelegt.Wert, oeffnen);
        }
        else
        {
            buehne.Zeige(blatt with { Hinweis = angelegt.Fehler, Frage = Editorfrage.Keine });
        }
    }

    // Die Datei ist eine andere geworden oder der Eintrag weg: das Geschriebene kommt unter eigenem Namen dazu.
    private void LegeAlsNeuAn(Editorblatt blatt)
    {
        var entwurf = blatt.Entwurf;
        var art = entwurf.Inhalt!.Art;
        var name = art == Herkunft.Text ? "Text von " + entwurf.Anfang : entwurf.Titel.Text.Trim();
        LegeAn(blatt, art, name.Length > 0 ? name : entwurf.Anfang, Bezug(entwurf), oeffnen: false);
    }

    private void Schreibe(Editorblatt blatt, bool oeffnen)
    {
        var entwurf = blatt.Entwurf;
        var inhalt = entwurf.Inhalt!;
        var titel = entwurf.Titel.Text.Trim();
        var umbenannt = !inhalt.TitelFest && titel != entwurf.Anfang.Trim();

        // Ohne Änderung wird nicht geschrieben.
        if (!umbenannt && !inhalt.Geaendert)
        {
            sitzung.Entwurf = null;
            buehne.Raeume();
            Fertig(entwurf.Bezug!, oeffnen);
        }
        else if (Bezug(entwurf) is not { } eintrag)
        {
            Frage(blatt, Weg);
        }
        else if (umbenannt && titel.Length == 0)
        {
            // Aus der Rückfrage heraus, sonst sähe man den Grund nicht.
            buehne.Zeige(blatt with { Hinweis = Schreibregeln.LeererName, Frage = Editorfrage.Keine });
        }
        else
        {
            Ueberschreibe(blatt, eintrag, umbenannt ? titel : null, oeffnen);
        }
    }

    private void Ueberschreibe(Editorblatt blatt, Baustein eintrag, string? name, bool oeffnen)
    {
        var inhalt = blatt.Entwurf.Inhalt!;

        switch (wege.Texte.Speichere(eintrag, name, inhalt.Puffer.Text, inhalt.Stand!))
        {
            case Speicherung.Gespeichert gespeichert:
                sitzung.Entwurf = null;
                var offen = schreiben.ZieheNach(eintrag, gespeichert.Schluessel, gespeichert.Warnung);
                Fertig(gespeichert.Schluessel, oeffnen, offen is null ? null : "Gespeichert, aber: " + offen);
                break;
            case Speicherung.Konflikt konflikt:
                Frage(blatt, konflikt.Grund);
                break;
            case Speicherung.Gescheitert gescheitert:
                buehne.Zeige(blatt with { Hinweis = gescheitert.Grund, Frage = Editorfrage.Keine });
                break;
        }
    }

    private void Frage(Editorblatt blatt, string grund) =>
        buehne.Zeige(blatt with { Frage = Editorfrage.Konflikt, Hinweis = grund });

    // Geschrieben ist geschrieben: zurück ins Raster, der Eintrag gewählt, bei „öffnen“ weiter nach außen.
    private void Fertig(string schluessel, bool oeffnen, string? warnung = null)
    {
        schreiben.Waehle(schluessel);
        var eintrag = oeffnen ? sitzung.Bestand.Finde(schluessel) : null;
        var fehler = eintrag is null ? null : schreiben.OeffneAussen(eintrag);

        if (fehler is not null)
        {
            buehne.Melde("Gespeichert. " + fehler);
        }
        else if (warnung is not null && sitzung.Offen)
        {
            buehne.Melde(warnung);
        }
        else if (warnung is not null)
        {
            sitzung.Nachricht = warnung; // das Feld ist zu: beim nächsten Öffnen
        }
    }
}
