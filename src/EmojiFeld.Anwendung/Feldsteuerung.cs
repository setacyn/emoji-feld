using EmojiFeld.Kern;

namespace EmojiFeld.Anwendung;

/// <summary>Momentaufnahme für die Zustandsabfrage; enthält weder Tasten noch Text.</summary>
public sealed record Feldstand(
    bool Textfeld, bool Passwort, bool Offen, bool Griff, string Ansicht, int Abschnitt, int Index);

/// <summary>Die Ausgänge, an denen die Anwendung wirkt.</summary>
public sealed record Feldausgaenge(
    ITextziel Textziel,
    ITastenziel Tastenziel,
    ITastengriff Tastengriff,
    ITastenbelegung Belegung,
    IFeldanzeige Anzeige,
    IFeldzeichner Zeichner,
    IEmojikatalog Katalog,
    IEigeneNamen EigeneNamen,
    IVerlaufspeicher Verlauf,
    IErsatzauswahl Ersatz);

/// <summary>Eingang der Anwendung: verteilt Ereignisse auf die Anwendungsfälle.</summary>
public sealed class Feldsteuerung : IEingabeereignisse
{
    private readonly int _radZeilen;
    private readonly Feldausgaenge _aus;
    private readonly Feldmass _mass;
    private readonly Feldsitzung _sitzung = new();
    private readonly Feldbuehne _buehne;
    private readonly Tastenwiederholung _wiederholung;
    private readonly Feldbefehle _befehle;
    private readonly Umschalten _umschalten;
    private readonly TasteVerarbeiten _taste;

    public Feldsteuerung(Feldausgaenge ausgaenge, Feldeinstellungen einstellungen, Feldmass mass, TimeProvider uhr)
    {
        _aus = ausgaenge;
        _radZeilen = einstellungen.RadZeilen;
        _mass = mass;
        _buehne = new(ausgaenge.Zeichner, ausgaenge.Anzeige, ausgaenge.EigeneNamen, _sitzung, einstellungen);
        _wiederholung = new(uhr, einstellungen.WiederholVerzoegerung, einstellungen.WiederholAbstand);
        var einsetzen = new Einsetzen(_sitzung, _buehne, ausgaenge.Textziel, ausgaenge.Verlauf);
        var schliessen = new Schliessen(_sitzung, _buehne, _wiederholung);
        _befehle = new(
            einsetzen,
            new Hautton(_sitzung, _buehne, einsetzen),
            new Anheften(_sitzung, _buehne, ausgaenge.Verlauf),
            new Suchen(_sitzung, _buehne, einstellungen.TrefferAnzahl),
            schliessen);
        _umschalten = new(_sitzung, _buehne, schliessen, ausgaenge.Tastengriff, ausgaenge.Ersatz);
        _taste = new(
            _sitzung, _buehne, _befehle, _wiederholung, ausgaenge.Tastenziel, ausgaenge.Belegung, einstellungen);
    }

    public Feldstand Stand => new(
        _sitzung.Textfeld,
        _sitzung.Passwort,
        _sitzung.Offen,
        _sitzung.Griff,
        _sitzung.Auswahl?.Aktuell.Art.ToString() ?? string.Empty,
        _sitzung.Auswahl?.Abschnitt ?? 0,
        _sitzung.Auswahl?.Index ?? 0);

    /// <summary>Zeit bis zum nächsten fälligen <see cref="Takt"/>.</summary>
    public TimeSpan? Wartezeit => _buehne.Faellig ? TimeSpan.Zero : _wiederholung.Wartezeit;

    /// <summary>Lädt Katalog und Verlauf und zeichnet das erste Bild im Voraus.</summary>
    public Ergebnis<Katalog> Starte()
    {
        var geladen = _aus.Katalog.Lade();

        if (!geladen.Ok)
        {
            return geladen;
        }

        var katalog = geladen.Wert.Nur(_aus.Zeichner.KannDarstellen);
        _buehne.Katalog(katalog);
        _sitzung.Verlauf = _aus.Verlauf.Lade();
        _buehne.Bereite();
        return Ergebnis<Katalog>.Gut(katalog);
    }

    public Umschaltergebnis Umschalten() => _umschalten.Ausfuehren();

    public void Takt()
    {
        if (_buehne.Faellig)
        {
            _buehne.Bereite();
        }

        if (_wiederholung.Faellig() is { } deutung)
        {
            _taste.Wende(deutung);
        }
    }

    public void TextfeldAktiviert()
    {
        Verlasse();
        _sitzung.Textfeld = true;
    }

    public void TextfeldDeaktiviert() => Verlasse();

    public void Inhaltstyp(bool passwort)
    {
        _sitzung.Passwort = passwort;

        if (passwort)
        {
            _befehle.Schliessen.Ausfuehren();
        }
    }

    public void Taste(uint zeit, int code, bool gedrueckt) => _taste.Ausfuehren(zeit, code, gedrueckt);

    public void Modifikatoren(Modifikatoren stand)
    {
        _sitzung.Spur.Maske(stand.Gedrueckt);
        _aus.Tastenziel.Modifikatoren(stand);
    }

    public void Klick(double x, double y)
    {
        if (_sitzung.Auswahl is not { } auswahl)
        {
            return;
        }

        var platz = _mass.Treffer(x, y, auswahl);

        switch (platz.Art)
        {
            case Zielart.Ansicht:
                _buehne.Zeige(auswahl.ZeigeAnsicht(platz.Index));
                break;
            case Zielart.Abschnitt:
                _buehne.Zeige(auswahl.ZeigeAbschnitt(platz.Index));
                break;
            case Zielart.Eintrag:
                _buehne.Zeige(auswahl.Waehle(platz.Index));

                if (_sitzung.Spur.Haltung.Umschalt)
                {
                    _befehle.Hautton.Ausfuehren();
                }
                else
                {
                    _befehle.Einsetzen.Ausfuehren();
                }

                break;
        }
    }

    public void Rechtsklick(double x, double y)
    {
        if (_sitzung.Auswahl is { } auswahl && _mass.Treffer(x, y, auswahl) is { Art: Zielart.Eintrag } platz)
        {
            _buehne.Zeige(auswahl.Waehle(platz.Index));
            _befehle.Anheften.Ausfuehren();
        }
    }

    public void Rollen(int schritte)
    {
        if (_sitzung.Auswahl is not { } auswahl)
        {
            return;
        }

        var richtung = schritte > 0 ? Bewegung.Runter : Bewegung.Hoch;

        for (var i = 0; i < Math.Abs(schritte) * _radZeilen; i++)
        {
            auswahl = auswahl.Bewege(richtung);
        }

        _buehne.Zeige(auswahl);
    }

    public void SkalierungGeaendert() => _buehne.NeuZeichnen();

    // Fokuswechsel: Kontext und Tastengriff verfallen, das Feld ist zu.
    private void Verlasse()
    {
        _befehle.Schliessen.Ausfuehren();
        _sitzung.Textfeld = false;
        _sitzung.Passwort = false;
        _sitzung.Griff = false;
        _sitzung.Spur.Leeren();
    }
}
