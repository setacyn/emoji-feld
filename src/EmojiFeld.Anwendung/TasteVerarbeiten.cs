using EmojiFeld.Anwendung.Ablaeufe;
using EmojiFeld.Kern;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Anwendung;

/// <summary>Die Anwendungsfälle, die eine Taste des Feldes auslösen kann.</summary>
internal sealed record Feldbefehle(
    Einsetzen Einsetzen,
    Hautton Hautton,
    Anheften Anheften,
    Suchen Suchen,
    Schliessen Schliessen,
    BausteinEinsetzen Baustein,
    Bausteinpflege Pflege,
    Blaetter Blaetter,
    Groessenwahl Groesse);

/// <summary>Die Uhren der Tasten: Wiederholung beim Halten und Strg allein für das Tastenbild.</summary>
internal sealed record Tastenuhren(Tastenwiederholung Wiederholung, Haltefrist Strg);

/// <summary>
/// Entscheidet für jede abgefangene Taste, ob das Feld sie verbraucht oder das Programm sie bekommt.
/// Tasten werden weder protokolliert noch gespeichert.
/// </summary>
internal sealed class TasteVerarbeiten(
    Feldsitzung sitzung,
    Feldbuehne buehne,
    Feldbefehle befehle,
    Tastenuhren uhren,
    ITastenziel ziel,
    ITastenbelegung belegung,
    Feldeinstellungen einstellungen,
    Ablauflauf lauf,
    IZeichenbildung zeichenbildung)
{
    // F2, Einfg und das Tastenbild gibt es nur mit Ansicht „Bausteine“ und eingeschalteten Kürzeln.
    private bool Funktionen => einstellungen.Bausteine && einstellungen.Kuerzel != Kuerzelmodus.Aus;

    public void Ausfuehren(uint zeit, int code, bool gedrueckt)
    {
        sitzung.Tastenzeit = zeit;

        if (!gedrueckt)
        {
            Loslassen(zeit, code);
            return;
        }

        if (lauf.Aktiv)
        {
            WaehrendDesLaufs(zeit, code);
            return;
        }

        BeachteStrg(code);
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

        // Eine verschluckte Zusatztaste stört eine laufende Wiederholung nicht.
        if (Tastencodes.IstHaltetaste(code))
        {
            return;
        }

        uhren.Wiederholung.Stoppe();

        if (Wende(deutung))
        {
            uhren.Wiederholung.Starte(code, deutung);
        }
    }

    // Läuft ein Ablauf, hält die Taste ihn an (dann erreicht sie das Programm nicht) oder geht unberührt hindurch.
    private void WaehrendDesLaufs(uint zeit, int code)
    {
        uhren.Wiederholung.Stoppe();
        uhren.Strg.Stoppe();
        var verschluckt = lauf.NimmTaste(code == Tastencodes.Esc);
        sitzung.Spur.Gedrueckt(code, verschluckt);

        if (!verschluckt)
        {
            ziel.Taste(zeit, code, gedrueckt: true);
        }
    }

    /// <summary>Führt einen Befehl des Feldes aus (auch als Tastenwiederholung).</summary>
    /// <returns>Ob das Halten der Taste ihn wiederholen darf.</returns>
    public bool Wende(Deutung deutung)
    {
        if (sitzung.Auswahl is null)
        {
            return false;
        }

        switch (deutung.Befehl)
        {
            case Tastenbefehl.Baustein:
                return befehle.Baustein.Ausfuehren(deutung.Schluessel!);
            case Tastenbefehl.Menue:
                befehle.Blaetter.OeffneMenue();
                return false;
            case Tastenbefehl.NeuerBaustein:
                befehle.Blaetter.NeuerBaustein();
                return false;
            case Tastenbefehl.OrdnerOeffnen:
                befehle.Pflege.OeffneOrdner();
                return false;
            // Die Größe lässt Blatt und Meldung stehen, soweit sie noch passen.
            case Tastenbefehl.Groesser or Tastenbefehl.Kleiner:
                befehle.Groesse.Zoome(deutung.Befehl == Tastenbefehl.Groesser ? 1 : -1);
                return false;
            case Tastenbefehl.Standardgroesse:
                befehle.Groesse.Standard();
                return false;
            case Tastenbefehl.BlattBewegen or Tastenbefehl.BlattWert or Tastenbefehl.BlattZurueck
                or Tastenbefehl.TasteGewaehlt or Tastenbefehl.TasteLoesen or Tastenbefehl.Bearbeiten
                or Tastenbefehl.Umbenennen or Tastenbefehl.Puffer or Tastenbefehl.Zwischenablage or Tastenbefehl.Zeile
                or Tastenbefehl.FeldWechsel or Tastenbefehl.Speichern or Tastenbefehl.Verwerfen
                or Tastenbefehl.ZwischenablageEinfuegen or Tastenbefehl.Spaeter or Tastenbefehl.ExternOeffnen
                or Tastenbefehl.ListeWaehlen or Tastenbefehl.ListeOeffnen or Tastenbefehl.ListeSchliessen
                or Tastenbefehl.ArtWechseln or Tastenbefehl.ZeileNeu or Tastenbefehl.ZeileLoeschen
                or Tastenbefehl.ZeileSchieben or Tastenbefehl.ListeZeichen or Tastenbefehl.ListeRuecktaste
                or Tastenbefehl.ZumFehler or Tastenbefehl.AnsichtWechseln:
                return befehle.Blaetter.Wende(deutung);
            case Tastenbefehl.Weiterschreiben:
                befehle.Blaetter.Weiterschreiben();
                return false;
            case Tastenbefehl.Verschlucken:
                return false;
            case Tastenbefehl.Einsetzen when sitzung.Blatt is not null:
                return befehle.Blaetter.Wende(deutung);
            default:
                buehne.Raeume(); // jeder andere Befehl verlässt Blatt und Meldung
                return Raster(deutung);
        }
    }

    private bool Raster(Deutung deutung)
    {
        var auswahl = sitzung.Auswahl!;

        switch (deutung.Befehl)
        {
            case Tastenbefehl.Bewegen:
                buehne.Zeige(auswahl.Bewege(deutung.Bewegung));
                return true;
            case Tastenbefehl.NaechsterAbschnitt:
                buehne.Zeige(auswahl.WechsleAbschnitt(1));
                return false;
            case Tastenbefehl.VorigerAbschnitt:
                buehne.Zeige(auswahl.WechsleAbschnitt(-1));
                return false;
            case Tastenbefehl.NaechsteAnsicht:
                buehne.Zeige(auswahl.WechsleAnsicht(1));
                return false;
            case Tastenbefehl.VorigeAnsicht:
                buehne.Zeige(auswahl.WechsleAnsicht(-1));
                return false;
            default:
                Befehl(deutung, auswahl);
                return deutung.Befehl is Tastenbefehl.Schreiben or Tastenbefehl.Loeschen;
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

        var haltung = sitzung.Spur.Haltung;
        var blatt = Blaetter.Art(sitzung.Blatt);

        if (blatt == Blattart.Schreiben)
        {
            return DeuteBeimSchreiben(code, haltung);
        }

        var funktionen = Funktionen;
        var lage = new Tastenlage(haltung, einstellungen.Tippen, auswahl.Suche.Length == 0, einstellungen.Schliesstaste)
        {
            LeertasteVerschlucken = einstellungen.LeertasteVerschlucken,
            Blatt = blatt,
            Umbenennbar = sitzung.Blatt is Menue { Eintrag: Baustein eintrag } && Menue.Umbenennbar(eintrag),
            Funktionen = funktionen,
            Entwurf = sitzung.Ungespeichert is not null,
            Anlegen = funktionen && auswahl.Aktuell.Art is Ansichtsart.Bausteine or Ansichtsart.Suche,
            Belegt = haltung.Strg ? Belegt(code, haltung.Umschalt) : null,
            Taste = blatt == Blattart.Belegen ? Taste(code, haltung.Umschalt) : null,
            Groessentaste = Groessentaste(code, haltung),
        };
        // Im Menü zählt „e“ auch ohne Suche.
        var zeichen = einstellungen.Tippen == Tippmodus.Suchen || blatt == Blattart.Menue ? belegung.Zeichen(code) : null;

        return Tastendeutung.Deute(code, lage, zeichen);
    }

    // Jede Taste geht durch die Zeichenbildung, auch Zusatztasten: auf einer kann die Compose-Taste liegen.
    private Deutung DeuteBeimSchreiben(int code, Haltung haltung)
    {
        var folge = zeichenbildung.Folge;
        var zeichen = zeichenbildung.Tippe(code);
        var editor = sitzung.Blatt as Editorblatt;
        var lage = new Schreiblage(haltung, einstellungen.Schliesstaste)
        {
            Beschriftung = haltung.Strg ? belegung.Grundzeichen(code) : null,
            Groessentaste = Groessentaste(code, haltung),
            Folge = folge,
            ImEditor = editor is not null,
            ImTitel = editor is { Entwurf.ImTitel: true },
            Rueckfrage = editor is { Frage: not Editorfrage.Keine },
            Liste = Lage(editor),
        };

        if (folge && code is Tastencodes.Esc or Tastencodes.Ruecktaste)
        {
            zeichenbildung.Vergiss();
        }

        return Schreibtasten.Deute(code, lage, zeichen);
    }

    // Nur im Editor eines Ablaufs: als Text oder als Liste, und dort bei der Zeile oder in ihrem Wert.
    private static Listenlage Lage(Editorblatt? editor) =>
        editor?.Entwurf is not { Inhalt.Art: Herkunft.Ablauf } entwurf ? Listenlage.Keine
        : !entwurf.AlsListe ? Listenlage.Text
        : entwurf.Liste().ImWert ? Listenlage.Wert
        : Listenlage.Zeile;

    private Tastenbefehl? Groessentaste(int code, Haltung haltung) =>
        einstellungen.GroesseAenderbar && haltung.Strg
            ? Tastendeutung.Groessentaste(code, belegung.Grundzeichen(code))
            : null;

    // Die Beschriftung der Taste wird nur gefragt, wenn Strg gehalten ist und Kürzel gelten.
    private string? Belegt(int code, bool umschalt) =>
        einstellungen.Kuerzel != Kuerzelmodus.Aus && Taste(code, umschalt) is { } taste
            ? sitzung.Bestand.Tasten.Finde(taste, einstellungen.Kuerzel)
            : null;

    private Kuerzel? Taste(int code, bool umschalt)
    {
        if (Tastennamen.NichtBelegbar(code))
        {
            return null;
        }

        var name = Tastennamen.Fest(code) ?? belegung.Grundzeichen(code);
        return name.Length == 0 ? null : new Kuerzel(name, umschalt);
    }

    // Strg allein gehalten zeigt nach der Frist das Tastenbild; jede andere Taste bricht das ab.
    private void BeachteStrg(int code)
    {
        if (code is Tastencodes.StrgLinks or Tastencodes.StrgRechts && sitzung is { Offen: true, Blatt: null } && Funktionen)
        {
            uhren.Strg.Starte();
        }
        else
        {
            uhren.Strg.Stoppe();
        }
    }

    private void Loslassen(uint zeit, int code)
    {
        uhren.Wiederholung.Stoppe(code);

        if (code is Tastencodes.StrgLinks or Tastencodes.StrgRechts)
        {
            uhren.Strg.Stoppe();

            if (sitzung.Blatt is Tastenbild { Gehalten: true })
            {
                buehne.Raeume();
            }
        }

        if (!sitzung.Spur.Losgelassen(code))
        {
            ziel.Taste(zeit, code, gedrueckt: false);
        }
    }
}
