using EmojiFeld.Kern;
using EmojiFeld.Kern.Ablaeufe;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Anwendung;

/// <summary>Woher die Bausteine kommen und wohin ihr Text geht.</summary>
internal sealed record Bausteinwege(
    IBausteininhalt Inhalt, IZielerkennung Ziel, ITextziel Textziel, ITastenziel Tastenziel, IFeldzeichner Zeichner);

/// <summary>
/// Setzt den Baustein einer Taste ein; lange Texte zeigt es zuerst. Bausteine zählen nicht zu „Zuletzt“ und
/// „Häufig“, und ihr Text wird nirgends festgehalten.
/// </summary>
internal sealed class BausteinEinsetzen(
    Feldsitzung sitzung,
    Feldbuehne buehne,
    Schliessen schliessen,
    Bausteinwege wege,
    Feldeinstellungen einstellungen,
    Ablaufbedienung ablaeufe,
    TimeProvider uhr)
{
    /// <summary>Taste gedrückt: einsetzen, bei langem Text erst zeigen, beim zweiten Druck einsetzen.</summary>
    /// <returns>Ob das Halten der Taste wiederholen darf.</returns>
    public bool Ausfuehren(string schluessel)
    {
        if (sitzung.Blatt is Vorschau offen && offen.Baustein.Schluessel == schluessel)
        {
            Bestaetige();
            return false;
        }

        // Bei einem Ablauf bestätigt die auslösende Taste nicht: nur Enter und der Knopf.
        if (sitzung.Blatt is Ablaufvorschau gezeigt && gezeigt.Baustein.Schluessel == schluessel)
        {
            return false;
        }

        buehne.Raeume(); // ein anderes Blatt oder eine alte Meldung weicht

        if (sitzung.Bestand.Finde(schluessel) is not { } baustein)
        {
            buehne.Melde("Auf dieser Taste liegt ein Baustein, den es nicht (mehr) gibt.");
            return false;
        }

        if (baustein.Herkunft == Herkunft.Ablauf)
        {
            ablaeufe.Ausfuehren(baustein);
            return false;
        }

        if (Lies(baustein) is not { } text)
        {
            return false;
        }

        if (Einfuegen.IstLang(text) && !baustein.Angaben.Sofort)
        {
            Zeige(baustein, text);
            return false;
        }

        return Gib(baustein, text, baustein.Angaben.Einfuegen, wege.Ziel.Aktuell) && Einfuegen.IstEinZeichen(text);
    }

    /// <summary>Zeigt die Vorschau, auch für kurze Texte.</summary>
    public void Zeige(Baustein baustein)
    {
        if (baustein.Herkunft == Herkunft.Ablauf)
        {
            ablaeufe.Zeige(baustein);
        }
        else if (Lies(baustein) is { } text)
        {
            Zeige(baustein, text);
        }
    }

    /// <summary>Was <see cref="Ausfuehren"/> täte, ohne etwas zu tun.</summary>
    /// <returns>Warum er sich nicht lesen lässt, sonst ob erst eine Vorschau käme.</returns>
    public (string? Fehler, bool Vorschau) Pruefe(Baustein baustein)
    {
        if (baustein.Herkunft == Herkunft.Ablauf)
        {
            var (fehler, freigegeben) = ablaeufe.Pruefe(baustein);
            return (fehler, !freigegeben);
        }

        var gelesen = wege.Inhalt.Lies(baustein);
        return gelesen.Ok
            ? (null, Einfuegen.IstLang(gelesen.Wert) && !baustein.Angaben.Sofort)
            : (gelesen.Fehler, false);
    }

    /// <summary>Setzt den Text der Vorschau ein, genau wie er gezeigt wurde, auch für das gezeigte Ziel.</summary>
    public void Bestaetige()
    {
        if (sitzung.Blatt is Vorschau vorschau)
        {
            Gib(vorschau.Baustein, vorschau.Text, vorschau.Art, vorschau.Ziel);
        }
    }

    private void Zeige(Baustein baustein, string text)
    {
        var zeilen = wege.Zeichner.Umbreche(Einfuegen.Ohne(text));
        buehne.Zeige(new Vorschau(
            baustein, text, baustein.Angaben.Einfuegen, wege.Ziel.Aktuell, zeilen, wege.Zeichner.Vorschauzeilen));
    }

    // Geprüft und mit ersetzten Platzhaltern; bei Fehlern eine Meldung.
    private string? Lies(Baustein baustein)
    {
        var gelesen = wege.Inhalt.Lies(baustein);

        if (!gelesen.Ok)
        {
            buehne.Melde(gelesen.Fehler);
            return null;
        }

        return baustein.MitPlatzhaltern ? Platzhalter.Setze(gelesen.Wert, uhr.GetLocalNow()) : gelesen.Wert;
    }

    /// <returns>Ob das Feld offen geblieben ist.</returns>
    private bool Gib(Baustein baustein, string text, Einfuegeart art, Ziel ziel)
    {
        var plan = Einfuegen.Plane(text, art, ziel, baustein.MitPlatzhaltern);
        wege.Textziel.Einsetzen(plan.Text);
        Zurueck(plan.CursorZurueck);

        if (Schliesst(baustein, text))
        {
            schliessen.Ausfuehren();
            return false;
        }

        buehne.Raeume(); // nur neu zeichnen, wenn sich am Bild etwas ändert
        return true;
    }

    private bool Schliesst(Baustein baustein, string text) => baustein.Angaben.Danach switch
    {
        Danach.Zu => true,
        Danach.Offen => false,
        _ => einstellungen.NachLangemSchliessen && Einfuegen.IstLang(text),
    };

    // {cursor}: Pfeil-links an das Programm, die gehaltenen Zusatztasten (Strg) dafür kurz gelöst. Ohne Tastengriff
    // ist ihr Stand unbekannt: ihn zu schreiben, schaltete Sperrtasten um.
    private void Zurueck(int schritte)
    {
        if (schritte == 0)
        {
            return;
        }

        var stand = sitzung.Modifikatoren;

        if (sitzung.Griff)
        {
            wege.Tastenziel.Modifikatoren(new Modifikatoren(0, 0, stand.Gesperrt, stand.Gruppe));
        }

        for (var i = 0; i < schritte; i++)
        {
            wege.Tastenziel.Taste(sitzung.Tastenzeit, Tastencodes.Links, gedrueckt: true);
            wege.Tastenziel.Taste(sitzung.Tastenzeit, Tastencodes.Links, gedrueckt: false);
        }

        if (sitzung.Griff)
        {
            wege.Tastenziel.Modifikatoren(stand);
        }
    }
}
