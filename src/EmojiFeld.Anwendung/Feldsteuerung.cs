using EmojiFeld.Anwendung.Ablaeufe;
using EmojiFeld.Kern;
using EmojiFeld.Kern.Ablaeufe;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Anwendung;

/// <summary>Momentaufnahme für die Zustandsabfrage; enthält weder Tasten noch Text.</summary>
public sealed record Feldstand(
    bool Textfeld, bool Passwort, bool Offen, bool Griff, string Ansicht, int Abschnitt, int Index)
{
    /// <summary>Statt des Rasters ist die Vorschau eines Textes oder eines Ablaufs zu sehen.</summary>
    public bool Vorschau { get; init; }

    public bool Menue { get; init; }

    public bool Tastenbild { get; init; }

    /// <summary>Das Titelblatt ist offen; der Titel selbst gehört nicht in den Zustand.</summary>
    public bool Titel { get; init; }

    /// <summary>Der Editor ist offen; Titel und Text gehören nicht in den Zustand.</summary>
    public bool Editor { get; init; }

    /// <summary>Ein Ablauf läuft.</summary>
    public bool Ablauf { get; init; }

    /// <summary>In der Fußzeile steht eine Meldung; ihr Wortlaut gehört nicht in den Zustand.</summary>
    public bool Meldung { get; init; }
}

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
    IErsatzauswahl Ersatz,
    IBausteinverzeichnis Bausteine,
    IBausteininhalt Inhalt,
    IZielerkennung Ziel,
    IBausteinablage Ablage,
    IEditor Editor,
    IGroessenspeicher Groesse,
    IAblaufinhalt Ablaufinhalt,
    IAblaufausgabe Ablaufausgabe,
    IFreigaben Freigaben,
    IZeichenbildung Zeichenbildung,
    IEintragsschreiber Eintraege,
    IEintragstexte Texte,
    IEntwurfsspeicher Entwurf,
    IBearbeitungsspeicher Wahl,
    IZwischenablage Zwischenablage);

/// <summary>Eingang der Anwendung: verteilt Ereignisse auf die Anwendungsfälle.</summary>
public sealed class Feldsteuerung : IEingabeereignisse
{
    private readonly int _radZeilen;
    private readonly Feldausgaenge _aus;
    private readonly bool _groesseAenderbar;
    private readonly Feldsitzung _sitzung;
    private readonly Groessenwahl _groesse;
    private readonly Feldbuehne _buehne;
    private readonly Tastenwiederholung _wiederholung;
    private readonly Haltefrist _strg;
    private readonly Feldbefehle _befehle;
    private readonly Umschalten _umschalten;
    private readonly TasteVerarbeiten _taste;
    private readonly Ablaufbedienung _ablauf;
    private readonly Direkteinsatz _direkt;
    private readonly Entwurfshalter _entwurf;
    private readonly Bearbeitungswahl _wahl;
    private readonly Schreibbedienung _schreiben;

    // Wo eben durch einen Klick ein Titelblatt oder Editor erschien, verschwand oder wechselte: was dort jetzt liegt,
    // soll der zweite Klick eines Doppelklicks nicht treffen.
    private readonly Klickfolge _flaechenwechsel;

    // Die Maus meldet schneller, als gezeichnet wird: gemerkt wird nur, wohin zuletzt gezogen wurde. Angewandt wird
    // das einmal je Takt, und vor jeder anderen Eingabe, damit die Reihenfolge bleibt.
    private (double X, double Y)? _zug;

    public Feldsteuerung(Feldausgaenge ausgaenge, Feldeinstellungen einstellungen, Feldmass mass, TimeProvider uhr)
    {
        _aus = ausgaenge;
        _radZeilen = einstellungen.RadZeilen;
        _groesseAenderbar = einstellungen.GroesseAenderbar;
        var standard = mass with { Raster = einstellungen.Raster };
        _sitzung = new() { Mass = standard };
        _buehne = new(ausgaenge.Zeichner, ausgaenge.Anzeige, ausgaenge.EigeneNamen, _sitzung, einstellungen);
        _wiederholung = new(uhr, einstellungen.WiederholVerzoegerung, einstellungen.WiederholAbstand);
        _strg = new(uhr, einstellungen.TastenbildNach);
        var schliessen = new Schliessen(_sitzung, _buehne, _wiederholung);
        var lauf = new Ablauflauf(
            ausgaenge.Ablaufausgabe, new Stoppgriff(_sitzung, ausgaenge.Tastengriff), ausgaenge.Ziel,
            new Laufregeln(einstellungen.AblaufNachTaste, einstellungen.AblaufHoechstdauer), uhr);
        _ablauf = new(
            _sitzung, _buehne, schliessen, lauf,
            new Ablaufwege(
                ausgaenge.Ablaufinhalt, ausgaenge.Freigaben, ausgaenge.Ziel, ausgaenge.Zeichner, ausgaenge.Anzeige),
            einstellungen, uhr);
        var wege = new Bausteinwege(
            ausgaenge.Inhalt, ausgaenge.Ziel, ausgaenge.Textziel, ausgaenge.Tastenziel, ausgaenge.Zeichner);
        var baustein = new BausteinEinsetzen(_sitzung, _buehne, schliessen, wege, einstellungen, _ablauf, uhr);
        var quellen = new Bausteinquellen(ausgaenge.Bausteine, ausgaenge.Inhalt, ausgaenge.Ablage, ausgaenge.Editor);
        _groesse = new(
            _sitzung, _buehne, ausgaenge.Groesse, ausgaenge.Anzeige, standard, _groesseAenderbar, uhr);
        var suchen = new Suchen(_sitzung, _buehne, einstellungen);
        var anheften = new Anheften(_sitzung, _buehne, ausgaenge.Verlauf);
        var pflege = new Bausteinpflege(
            _sitzung, _buehne, schliessen, new Nachzug(suchen, anheften), quellen, einstellungen);
        var einsetzen = new Einsetzen(
            _sitzung, _buehne, ausgaenge.Textziel, ausgaenge.Verlauf, baustein, aktion => _befehle!.Blaetter.Fuehre(aktion));
        var tasten = new Tastenbedienung(_sitzung, _buehne, baustein, pflege, ausgaenge.Belegung, einstellungen);
        Menuebedienung? menues = null; // Schreiben und Zahnrad rufen einander
        var wegeZumSchreiben = new Schreibwege(
            ausgaenge.Zeichenbildung, ausgaenge.Eintraege, ausgaenge.Texte, ausgaenge.Ablage, ausgaenge.Zeichner,
            ausgaenge.Freigaben);
        var klicks = new Klickfolge(uhr);
        _flaechenwechsel = new(uhr);
        var holer = new Ablageholer(_sitzung, ausgaenge.Zwischenablage);
        var editoranzeige = new Editoranzeige(_sitzung, _buehne, ausgaenge.Zeichner);
        var liste = new Listenbedienung(_sitzung, _buehne, editoranzeige, ausgaenge.Zeichner);
        _wahl = new(ausgaenge.Wahl, einstellungen.Bearbeiten);
        _entwurf = new(_sitzung, _buehne, ausgaenge.Entwurf, uhr);
        var schreiben = _schreiben = new Schreibbedienung(
            _sitzung, _buehne, schliessen, _wiederholung, pflege, anheften, wegeZumSchreiben,
            new Rueckziele((eintrag, wahl) => menues!.Oeffne(eintrag, wahl), baustein.Zeige),
            klicks, _wahl, holer, einstellungen);
        var abschluss = new Editorabschluss(
            _sitzung, _buehne, _wiederholung, pflege, schreiben, wegeZumSchreiben, _wahl);
        var editor = new Editorbedienung(
            _sitzung, _buehne, schliessen, _wiederholung, abschluss, wegeZumSchreiben, einstellungen, klicks, holer,
            editoranzeige, liste);
        menues = new Menuebedienung(
            _sitzung, _buehne, baustein, pflege, anheften, tasten, _ablauf, schreiben, _wahl);
        var vorschauen = new Vorschaubedienung(_buehne, baustein, schreiben, einstellungen);
        var ablaufschauen = new Ablaufvorschaubedienung(_buehne, _ablauf, schreiben, einstellungen);
        _befehle = new(
            einsetzen,
            new Hautton(_sitzung, _buehne, einsetzen),
            anheften,
            suchen,
            schliessen,
            baustein,
            pflege,
            new Blaetter(_sitzung, vorschauen, menues, tasten, ablaufschauen, schreiben, editor),
            _groesse);
        _umschalten = new(
            _sitzung, _buehne, schliessen, _groesse, ausgaenge.Tastengriff, ausgaenge.Ersatz, ausgaenge.Bausteine,
            schreiben);
        _taste = new(
            _sitzung, _buehne, _befehle, new Tastenuhren(_wiederholung, _strg), ausgaenge.Tastenziel, ausgaenge.Belegung,
            einstellungen, lauf, ausgaenge.Zeichenbildung);
        _direkt = new(_sitzung, ausgaenge.Bausteine, baustein, _ablauf, _umschalten);
    }

    public Feldstand Stand => new(
        _sitzung.Textfeld,
        _sitzung.Passwort,
        _sitzung.Offen,
        _sitzung.Griff,
        _sitzung.Auswahl?.Aktuell.Art.ToString() ?? string.Empty,
        _sitzung.Auswahl?.Abschnitt ?? 0,
        _sitzung.Auswahl?.Index ?? 0)
    {
        Vorschau = _sitzung.Blatt is Vorschau or Ablaufvorschau,
        Menue = _sitzung.Blatt is Menue,
        Tastenbild = _sitzung.Blatt is Tastenbild,
        Titel = _sitzung.Blatt is Titelblatt,
        Editor = _sitzung.Blatt is Editorblatt,
        Meldung = _sitzung.Meldung is not null,
        Ablauf = _ablauf.Lauf.Aktiv,
    };

    /// <summary>Zeit bis zum nächsten fälligen <see cref="Takt"/>.</summary>
    public TimeSpan? Wartezeit => _buehne.Faellig || _zug is not null
        ? TimeSpan.Zero
        : Frueher(Frueher(_wiederholung.Wartezeit, _strg.Wartezeit), Frueher(_ablauf.Wartezeit, _entwurf.Wartezeit));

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
        _sitzung.Bestand = _aus.Bausteine.Lies();
        _wahl.Lade();
        _entwurf.Lade(); // vor dem ersten Textfeld: es zeigt den gemerkten Entwurf sofort
        _groesse.Lade();
        _buehne.Bereite();
        return Ergebnis<Katalog>.Gut(katalog);
    }

    public Umschaltergebnis Umschalten()
    {
        WendeZugAn();

        // Win+. hält einen Lauf an; die Meta-Taste davon hat das oft schon getan.
        if (_ablauf.Lauf.Stoppe(Stoppgrund.Befehl) || _ablauf.Lauf.KuerzlichGestoppt)
        {
            return Umschaltergebnis.Gestoppt;
        }

        _ablauf.RaeumeMeldung();
        return _umschalten.Ausfuehren();
    }

    /// <summary>Ein Baustein oder Ablauf beim Namen oder Schlüssel.</summary>
    public Einsetzausgang Einsetzen(string name) => _direkt.Ausfuehren(name);

    /// <returns>Ob ein Ablauf lief und jetzt angehalten ist.</returns>
    public bool Stoppe() => _ablauf.Lauf.Stoppe(Stoppgrund.Befehl);

    public void Takt()
    {
        WendeZugAn();

        if (_buehne.Faellig)
        {
            _buehne.Bereite();
        }

        if (_strg.Faellig() && _sitzung is { Offen: true, Blatt: null } && _sitzung.Spur.Haltung.Strg)
        {
            _befehle.Blaetter.OeffneTastenbild(gehalten: true);
        }

        if (_wiederholung.Faellig() is { } deutung)
        {
            if (NochGehalten(deutung))
            {
                _taste.Wende(deutung);
            }
            else
            {
                _wiederholung.Stoppe();
            }
        }

        _ablauf.Takt();
        _entwurf.Takt();
    }

    /// <summary>Vor dem Ende des Dienstes: der geänderte Entwurf steht sofort auf der Platte.</summary>
    public void SichereEntwurf()
    {
        WendeZugAn();
        _entwurf.Sichere();
    }

    // Wiederholt wird mit den Zusatztasten des ersten Drucks, aber nur, solange die gehalten sind, die er braucht:
    // Strg für einen Baustein, für Wortschritte und das Zurücknehmen beim Schreiben, Umschalt für das Markieren.
    private bool NochGehalten(Deutung deutung)
    {
        var haltung = _sitzung.Spur.Haltung;
        var brauchtStrg = deutung.Befehl is Tastenbefehl.Baustein or Tastenbefehl.ZeileSchieben
            || deutung.Schritt is { Wortweise: true }
                or { Befehl: Pufferbefehl.Rueckgaengig or Pufferbefehl.Wiederholen };
        var brauchtUmschalt = deutung.Markierend || deutung.Schritt is { Markierend: true };
        return (!brauchtStrg || haltung.Strg) && (!brauchtUmschalt || haltung.Umschalt);
    }

    /// <summary>Nach einem unerwarteten Fehler: Feld zu, ohne weiter zu zeichnen.</summary>
    public void Abbrechen()
    {
        _zug = null;
        _strg.Stoppe();
        _wiederholung.Stoppe();
        _ablauf.Verwirf();
        _buehne.Verwirf();
    }

    public void TextfeldAktiviert()
    {
        Verlasse();
        _sitzung.Textfeld = true;
        _ablauf.FeldNeu();
    }

    public void TextfeldDeaktiviert()
    {
        Verlasse();
        _ablauf.Lauf.FeldVerloren();
    }

    public void FeldGeaendert() => _ablauf.Lauf.FeldGeaendert();

    public void Inhaltstyp(bool passwort)
    {
        _sitzung.Passwort = passwort;

        if (passwort)
        {
            _befehle.Schliessen.Ausfuehren();
            _ablauf.Lauf.Kennwortfeld();
        }
        else
        {
            _ablauf.Lauf.FeldGemeldet();
        }
    }

    public void Taste(uint zeit, int code, bool gedrueckt)
    {
        WendeZugAn();
        _taste.Ausfuehren(zeit, code, gedrueckt);
    }

    public void Modifikatoren(Modifikatoren stand)
    {
        _sitzung.Spur.Maske(stand.Gedrueckt);
        _sitzung.Modifikatoren = stand;
        // Beim Schreiben im Feld soll das Programm weder Alt noch Meta sehen (sonst öffnet etwa sein Menü).
        _aus.Tastenziel.Modifikatoren(_sitzung.Blatt is Titelblatt or Editorblatt
            ? stand with
            {
                Gedrueckt = Tastenspur.OhneAltUndMeta(stand.Gedrueckt),
                Eingerastet = Tastenspur.OhneAltUndMeta(stand.Eingerastet),
            }
            : stand);
    }

    // Die Maus meldet Bildpunkte des gezeigten Feldes, die Maße gelten bei 100 %.
    private (double X, double Y) Ohnezoom(double x, double y) =>
        (x * 100 / _sitzung.Mass.Zoom, y * 100 / _sitzung.Mass.Zoom);

    public bool Groessengriff(double x, double y)
    {
        (x, y) = Ohnezoom(x, y);
        return _groesse.Trifft(x, y);
    }

    public bool GreifeGroesse(double x, double y)
    {
        _strg.Stoppe();
        return Groessengriff(x, y) && _groesse.Greife();
    }

    public void ZieheGroesse(double wegX, double wegY) => _groesse.Ziehe(wegX, wegY);

    public void LasseGroesse() => _groesse.Lasse();

    public bool DruckStoppt() => _ablauf.Klick();

    public void Klick(double x, double y)
    {
        WendeZugAn();

        if (_ablauf.Klick())
        {
            return;
        }

        (x, y) = Ohnezoom(x, y);

        if (_sitzung.Auswahl is not { } auswahl || _flaechenwechsel.Folgt(x, y))
        {
            return;
        }

        _strg.Stoppe();
        var zuvor = Unter(x, y);
        Verteile(auswahl, x, y);
        MerkeWechsel(zuvor, x, y);
    }

    // Die eine Regel gegen den zweiten Klick eines Doppelklicks: liegt an der Stelle jetzt etwas anderes als eben
    // noch, wirkt er dort kurz nicht.
    private void MerkeWechsel(object? zuvor, double x, double y)
    {
        if (!Equals(Unter(x, y), zuvor))
        {
            _flaechenwechsel.Merke(x, y);
        }
    }

    // Was an dieser Stelle liegt, soweit es darauf ankommt: Titelblatt oder Editor, und in einem Ablauf die Teile
    // der Liste und der Knopf für die Ansicht.
    private object? Unter(double x, double y) => _sitzung.Blatt switch
    {
        Titelblatt => typeof(Titelblatt),
        Editorblatt editor => (typeof(Editorblatt), Listenteil(editor, x, y)),
        _ => null,
    };

    // Knöpfe und „＋ Schritt“ gehören zum Stand des Texts: nach dem Löschen rückt eine andere Zeile darunter.
    private object? Listenteil(Editorblatt editor, double x, double y)
    {
        if (editor.Entwurf.Inhalt is not { Art: Herkunft.Ablauf } inhalt)
        {
            return null;
        }

        var platz = _sitzung.Mass.Blatttreffer(x, y, editor);
        return platz.Art switch
        {
            Zielart.Listenzeile or Zielart.Wertfeld or Zielart.Zeilenart => (platz.Art, platz.Index),
            Zielart.ZeileHoch or Zielart.ZeileRunter or Zielart.ZeileLoeschen or Zielart.SchrittNeu =>
                (platz.Art, platz.Index, inhalt.Puffer.Text),
            Zielart.Ansichtswahl => (platz.Art, editor.Entwurf.Ansicht),
            _ => null,
        };
    }

    private void Verteile(Auswahl auswahl, double x, double y)
    {
        if (_sitzung.Blatt is { } blatt)
        {
            _befehle.Blaetter.Klick(_sitzung.Mass.Blatttreffer(x, y, blatt), x, y);
            return;
        }

        // Die Marke steht nur da, wenn keine Meldung die Fußzeile ersetzt.
        if (_sitzung is { Meldung: null, Ungespeichert: not null } && _sitzung.Mass.Entwurfsfeld.Enthaelt(x, y))
        {
            _schreiben.Weiter();
            return;
        }

        _buehne.Raeume();
        Klick(auswahl, _sitzung.Mass.Treffer(x, y, auswahl), x, y);
    }

    public bool GreifeText(double x, double y)
    {
        WendeZugAn();

        if (_ablauf.Lauf.Aktiv || _sitzung.Blatt is not (Titelblatt or Editorblatt))
        {
            return false;
        }

        (x, y) = Ohnezoom(x, y);

        // Auch ein Druck aufs Schreibfeld zählt: abgelehnt kommt er als Klick an und wird dort verworfen.
        if (_flaechenwechsel.Folgt(x, y))
        {
            return false;
        }

        _strg.Stoppe();
        var zuvor = Unter(x, y);
        var greift = _befehle.Blaetter.Greife(_sitzung.Mass.Blatttreffer(x, y, _sitzung.Blatt), x, y);
        MerkeWechsel(zuvor, x, y);
        return greift;
    }

    public void ZieheText(double x, double y) => _zug = Ohnezoom(x, y);

    private void WendeZugAn()
    {
        if (_zug is { } zug)
        {
            _zug = null;
            _befehle.Blaetter.Ziehe(zug.X, zug.Y);
        }
    }

    public void Rechtsklick(double x, double y)
    {
        WendeZugAn();

        if (_ablauf.Klick())
        {
            return;
        }

        (x, y) = Ohnezoom(x, y);

        if (_sitzung.Blatt is null && _sitzung.Auswahl is { } auswahl
            && _sitzung.Mass.Treffer(x, y, auswahl) is { Art: Zielart.Eintrag or Zielart.Zahnrad, Index: >= 0 } platz)
        {
            _buehne.Zeige(auswahl.Waehle(platz.Index));
            _befehle.Anheften.Ausfuehren();
        }
    }

    public void Rollen(int schritte)
    {
        WendeZugAn();

        if (_sitzung.Auswahl is not { } auswahl)
        {
            return;
        }

        if (_groesseAenderbar && _sitzung.Spur.Haltung.Strg)
        {
            _strg.Stoppe(); // wer zoomt, will danach kein Tastenbild
            _groesse.Zoome(-schritte); // Rad vom Körper weg: größer
            return;
        }

        if (_sitzung.Blatt is not null)
        {
            _befehle.Blaetter.Rolle(schritte);
            return;
        }

        var richtung = schritte > 0 ? Bewegung.Runter : Bewegung.Hoch;

        for (var i = 0; i < Math.Abs(schritte) * _radZeilen; i++)
        {
            auswahl = auswahl.Bewege(richtung);
        }

        _buehne.Zeige(auswahl);
    }

    private void Klick(Auswahl auswahl, Platz platz, double x, double y)
    {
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
                KlickAufEintrag(platz, x, y);
                break;
            case Zielart.Schliessen:
                _befehle.Schliessen.Ausfuehren();
                break;
            case Zielart.Favorit:
                _befehle.Anheften.Ausfuehren();
                break;
            case Zielart.Tasten:
                _befehle.Blaetter.OeffneTastenbild(gehalten: false);
                break;
            case Zielart.Zahnrad:
                if (platz.Index >= 0)
                {
                    _buehne.Zeige(auswahl.Waehle(platz.Index));
                }

                _befehle.Blaetter.OeffneMenue();
                break;
        }
    }

    // Umschalt-Klick und, mit Knöpfen, ein Klick auf das Dreieck unten rechts öffnen die Hauttöne.
    private void KlickAufEintrag(Platz platz, double x, double y)
    {
        var feld = platz.Feld;
        var aufDemDreieck = _sitzung.Mass.Knoepfe && x >= feld.X + feld.Breite - 12 && y >= feld.Y + feld.Hoehe - 12;

        if (_sitzung.Spur.Haltung.Umschalt
            || (aufDemDreieck && _sitzung.Auswahl?.Gewaehlt is Emoji { Toene.Count: > 0 }))
        {
            _befehle.Hautton.Ausfuehren();
        }
        else
        {
            _befehle.Einsetzen.Ausfuehren();
        }
    }

    private static TimeSpan? Frueher(TimeSpan? eins, TimeSpan? zwei) =>
        eins is null || zwei < eins ? zwei : eins;

    public void SkalierungGeaendert()
    {
        _buehne.NeuZeichnen();
        _ablauf.NeuZeichnen();
    }

    // Fokuswechsel: Kontext und Tastengriff verfallen, das Feld ist zu.
    private void Verlasse()
    {
        WendeZugAn();
        _befehle.Schliessen.Ausfuehren();
        _sitzung.Textfeld = false;
        _sitzung.Passwort = false;
        _sitzung.Griff = false;
        _sitzung.Spur.Leeren();
        // Ohne Griff kommt kein Loslassen mehr an; Feststellen und Belegung gelten weiter.
        _sitzung.Modifikatoren = _sitzung.Modifikatoren with { Gedrueckt = 0, Eingerastet = 0 };
    }
}
