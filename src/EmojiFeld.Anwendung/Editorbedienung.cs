using EmojiFeld.Kern;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Anwendung;

/// <summary>
/// Der Editor mit Titel und Text: Tasten, Maus und Rollen. Jede Änderung geht in den Entwurf der Sitzung, das
/// Blatt zeigt ihn nur. Einen Ablauf als Liste führt die <see cref="Listenbedienung"/>.
/// </summary>
internal sealed class Editorbedienung(
    Feldsitzung sitzung,
    Feldbuehne buehne,
    Schliessen schliessen,
    Tastenwiederholung wiederholung,
    Editorabschluss abschluss,
    Schreibwege wege,
    Feldeinstellungen einstellungen,
    Klickfolge klicks,
    Ablageholer ablage,
    Editoranzeige anzeige,
    Listenbedienung liste)
{
    /// <returns>Ob das Halten der Taste den Befehl wiederholen darf.</returns>
    public bool Wende(Editorblatt blatt, Deutung deutung)
    {
        var zuvor = Lage(blatt);
        var wiederholbar = Fuehre(blatt, deutung);

        // Jeder Wechsel zwischen Zeile, Wert, Titel und Ansicht beendet das Wiederholen, auch ein laufendes: die
        // gehaltene Taste gälte sonst dem Neuen.
        if (sitzung.Blatt is Editorblatt danach && Lage(danach) == zuvor)
        {
            return wiederholbar;
        }

        wiederholung.Stoppe();
        return false;
    }

    private static (bool Liste, bool Titel, bool Wert, Editorfrage Frage) Lage(Editorblatt blatt) =>
        (blatt.Entwurf.AlsListe, blatt.Entwurf.ImTitel, blatt.Entwurf.ImWert, blatt.Frage);

    private bool Fuehre(Editorblatt blatt, Deutung deutung)
    {
        switch (deutung.Befehl)
        {
            case Tastenbefehl.Puffer when deutung.Schritt is { } schritt:
                Tippe(blatt, schritt);
                return !deutung.Einmalig;
            case Tastenbefehl.Zeile:
                Senkrecht(blatt, deutung.Bewegung, deutung.Markierend);
                return true;
            case Tastenbefehl.ListeWaehlen or Tastenbefehl.ZeileSchieben:
                liste.Wende(blatt, deutung);
                return true;
            case Tastenbefehl.ListeOeffnen or Tastenbefehl.ListeSchliessen or Tastenbefehl.ArtWechseln
                or Tastenbefehl.ZeileNeu or Tastenbefehl.ZeileLoeschen or Tastenbefehl.ListeZeichen
                or Tastenbefehl.ListeRuecktaste or Tastenbefehl.ZumFehler:
                liste.Wende(blatt, deutung);
                return false;
            case Tastenbefehl.AnsichtWechseln:
                WechsleAnsicht(blatt);
                return false;
            case Tastenbefehl.FeldWechsel:
                Wechsle(blatt);
                return false;
            case Tastenbefehl.Speichern:
                abschluss.Speichere(blatt);
                return false;
            // „Speichern und öffnen?“ bietet kein Verwerfen an.
            case Tastenbefehl.Verwerfen when blatt.Frage != Editorfrage.Oeffnen:
                abschluss.Verwirf(blatt);
                return false;
            case Tastenbefehl.Spaeter:
                StelleZurueck(blatt);
                return false;
            case Tastenbefehl.ExternOeffnen:
                abschluss.Extern(blatt);
                return false;
            case Tastenbefehl.BlattZurueck:
                Zurueck(blatt);
                return false;
            case Tastenbefehl.Zwischenablage:
                buehne.Zeige(blatt with { Hinweis = Schreibregeln.ZwischenablageHinweis });
                return false;
            case Tastenbefehl.ZwischenablageEinfuegen:
                FuegeAusZwischenablageEin();
                return false;
            default:
                return false;
        }
    }

    public void Klick(Editorblatt blatt, Platz platz, double x, double y)
    {
        // Der zweite Klick eines Doppelklicks beantwortet nicht, was der erste eben erst gefragt hat. „Weiter“ ändert
        // nichts und gilt immer.
        if (blatt.Frage != Editorfrage.Keine && platz.Art != Zielart.Weiter && klicks.Folgt(x, y))
        {
            return;
        }

        var zuvor = Lage(blatt);
        Bediene(blatt, platz, x, y);

        // Auch mit der Maus: wechselt die Lage, wiederholt eine noch gehaltene Taste nicht weiter.
        if (sitzung.Blatt is not Editorblatt gewechselt || Lage(gewechselt) != zuvor)
        {
            wiederholung.Stoppe();
        }

        if (sitzung.Blatt is Editorblatt { Frage: not Editorfrage.Keine } danach && danach.Frage != blatt.Frage)
        {
            klicks.Merke(x, y); // erst jetzt: die Frist läuft ab dem Erscheinen der Frage, auch nach langem Speichern
        }
    }

    private void Bediene(Editorblatt blatt, Platz platz, double x, double y)
    {
        switch (platz.Art)
        {
            case Zielart.Schliessen:
                schliessen.Ausfuehren(); // der Entwurf bleibt
                break;
            case Zielart.Einsetzen:
                abschluss.Speichere(blatt);
                break;
            case Zielart.Zurueck when blatt.Frage != Editorfrage.Keine:
                abschluss.Verwirf(blatt);
                break;
            case Zielart.Zurueck or Zielart.Weiter:
                Zurueck(blatt);
                break;
            case Zielart.Spaeter when blatt.Frage == Editorfrage.Keine:
                StelleZurueck(blatt);
                break;
            case Zielart.Extern:
                abschluss.Extern(blatt);
                break;
            case Zielart.Einfuegen:
                FuegeAusZwischenablageEin();
                break;
            case Zielart.Rueckgaengig when blatt.Frage == Editorfrage.Keine:
                Tippe(blatt, new(Pufferbefehl.Rueckgaengig));
                break;
            case Zielart.Wiederholen when blatt.Frage == Editorfrage.Keine:
                Tippe(blatt, new(Pufferbefehl.Wiederholen));
                break;
            case Zielart.Titelfeld or Zielart.Textfeld or Zielart.Wertfeld:
                Greife(blatt, platz, x, y);
                break;
            case Zielart.Ansichtswahl when blatt.Frage == Editorfrage.Keine:
                WechsleAnsicht(blatt);
                break;
            case Zielart.Listenzeile or Zielart.Zeilenart or Zielart.ZeileHoch or Zielart.ZeileRunter
                or Zielart.ZeileLoeschen or Zielart.SchrittNeu or Zielart.Pruefung
                when blatt.Frage == Editorfrage.Keine:
            // Auch unter der letzten Zeile ist man in der Liste.
            case Zielart.Nichts when blatt.Frage == Editorfrage.Keine && blatt.Entwurf.AlsListe
                && sitzung.Mass.Textflaeche(ablauf: true).Enthaelt(x, y):
                wiederholung.Stoppe();
                wege.Zeichenbildung.Vergiss();
                liste.Klick(blatt, platz, x);
                break;
        }
    }

    // „als Text“ ⇄ „als Liste“: derselbe Text, dieselbe Zeile; gewählt ist in der Liste die Zeile des Cursors.
    private void WechsleAnsicht(Editorblatt blatt)
    {
        wiederholung.Stoppe();
        wege.Zeichenbildung.Vergiss();

        if (blatt.Frage != Editorfrage.Keine || !IstAblauf(blatt))
        {
            return;
        }

        var entwurf = blatt.Entwurf with
        {
            Ansicht = blatt.Entwurf.AlsListe ? Ablaufansicht.Text : Ablaufansicht.Liste,
            ImWert = false,
            AufPlus = false,
            Gemerkt = null,
        };
        var erste = entwurf.AlsListe ? entwurf.Liste().ErsteAnweisung : 0;
        anzeige.Uebernimm(blatt with { ErsteZeile = erste }, entwurf);
    }

    /// <returns>Ob dort geschrieben wird und die Maus markieren darf.</returns>
    public bool Greife(Editorblatt blatt, Platz platz, double x, double y)
    {
        if (blatt.Frage != Editorfrage.Keine
            || platz.Art is not (Zielart.Titelfeld or Zielart.Textfeld or Zielart.Wertfeld))
        {
            return false;
        }

        wiederholung.Stoppe(); // eine noch gehaltene Taste schreibt nicht dort weiter, wohin die Maus den Cursor setzt
        var doppelt = klicks.Doppelt(x, y);
        wege.Zeichenbildung.Vergiss();

        if (platz.Art == Zielart.Wertfeld)
        {
            return liste.Greife(blatt, platz, x, doppelt);
        }

        var imTitel = platz.Art == Zielart.Titelfeld;
        var gewechselt = blatt with { Entwurf = blatt.Entwurf with { ImTitel = imTitel, ImWert = false } };
        var bisher = Puffer(gewechselt);
        var stelle = Stelle(gewechselt, x, y);
        var neu = doppelt
            ? bisher.MarkiereWort(stelle)
            : bisher.Setze(stelle, markierend: sitzung.Spur.Haltung.Umschalt);
        Uebernimm(gewechselt, neu, imTitel);
        return true;
    }

    /// <summary>Die Maus zieht in dem Feld, in dem sie gedrückt wurde.</summary>
    public void Ziehe(Editorblatt blatt, double x, double y)
    {
        if (blatt.Frage != Editorfrage.Keine)
        {
            return;
        }

        if (blatt.Entwurf is { AlsListe: true, ImTitel: false })
        {
            liste.Ziehe(blatt, x);
            return;
        }

        var bisher = Puffer(blatt);
        var neu = bisher.Setze(Stelle(blatt, x, y), markierend: true);

        // Bewegt sich die Maus auf demselben Zeichen, ist nichts neu zu zeichnen.
        if ((neu.Cursor, neu.Anker) != (bisher.Cursor, bisher.Anker))
        {
            Uebernimm(blatt, neu, blatt.Entwurf.ImTitel);
        }
    }

    public void Rolle(Editorblatt blatt, int schritte)
    {
        if (blatt.Entwurf.AlsListe)
        {
            liste.Rolle(blatt, schritte * einstellungen.RadZeilen);
            return;
        }

        var bild = Bild(blatt);
        var erste = Erste(blatt, bild) + (schritte * einstellungen.RadZeilen);
        var neu = blatt with { ErsteZeile = Math.Clamp(erste, 0, Math.Max(0, bild.Zeilen - bild.Sichtbar)), FolgtCursor = false };

        if (neu != blatt)
        {
            buehne.Zeige(neu);
        }
    }

    private static Editierpuffer Puffer(Editorblatt blatt) =>
        blatt.Entwurf.ImTitel ? blatt.Entwurf.Titel : blatt.Entwurf.Inhalt!.Puffer;

    private ITextbild Bild(Editorblatt blatt) =>
        wege.Zeichner.Setze(blatt.Entwurf.Inhalt!.Puffer.Text, IstAblauf(blatt));

    private static bool IstAblauf(Editorblatt blatt) => blatt.Entwurf.Inhalt!.Art == Herkunft.Ablauf;

    private int Erste(Editorblatt blatt, ITextbild bild) =>
        blatt.Erste(bild.ZeileVon(blatt.Entwurf.Inhalt!.Puffer.Cursor), bild.Sichtbar, bild.Zeilen);

    private int Stelle(Editorblatt blatt, double x, double y)
    {
        if (blatt.Entwurf.ImTitel)
        {
            return wege.Zeichner.Schreibstelle(blatt.Entwurf.Titel, x);
        }

        var bild = Bild(blatt);
        var feld = sitzung.Mass.Textflaeche(IstAblauf(blatt));
        return bild.Treffer(x - feld.X, y - feld.Y, Erste(blatt, bild));
    }

    private void Tippe(Editorblatt blatt, Pufferschritt schritt)
    {
        var entwurf = blatt.Entwurf;

        if (entwurf.ImTitel)
        {
            var titel = entwurf.Titel.Wende(schritt);

            if (!entwurf.Inhalt!.TitelFest && Schreibregeln.NimmtDerTitel(schritt)
                && !Schreibregeln.TitelZuLang(entwurf.Titel, titel))
            {
                Uebernimm(blatt, titel, imTitel: true);
            }

            return;
        }

        if (entwurf.AlsListe)
        {
            liste.Puffer(blatt, schritt);
            return;
        }

        var bisher = entwurf.Inhalt!.Puffer;

        // Pos1 und Ende gelten ohne Strg der sichtbaren Zeile.
        if (schritt is { Befehl: Pufferbefehl.Anfang or Pufferbefehl.Ende, Wortweise: false })
        {
            var bild = Bild(blatt);
            var zeile = bild.ZeileVon(bisher.Cursor);
            var stelle = schritt.Befehl == Pufferbefehl.Anfang ? bild.Anfang(zeile) : bild.Ende(zeile);
            Uebernimm(blatt, bisher.Setze(stelle, schritt.Markierend), imTitel: false);
            return;
        }

        var neu = bisher.Wende(schritt);

        // Was größer wäre, ließe sich nicht mehr einsetzen; vorher war der Text nie so groß.
        if (Textpruefung.IstZuGross(neu.Text))
        {
            buehne.Zeige(blatt with { Hinweis = Editorhinweise.ZuLang });
            return;
        }

        Uebernimm(blatt, neu, imTitel: false);
    }

    // Auf und Ab gehen nach sichtbaren Zeilen und kehren an die gemerkte Spalte zurück.
    private void Senkrecht(Editorblatt blatt, Bewegung bewegung, bool markierend)
    {
        var bild = Bild(blatt);
        var puffer = blatt.Entwurf.Inhalt!.Puffer;
        var seite = Math.Max(1, bild.Sichtbar - 1);
        var ziel = bild.ZeileVon(puffer.Cursor) + bewegung switch
        {
            Bewegung.Hoch => -1,
            Bewegung.Runter => 1,
            Bewegung.SeiteHoch => -seite,
            _ => seite,
        };
        var spalte = blatt.Spalte ?? bild.X(puffer.Cursor);
        var stelle = ziel < 0 ? 0 : ziel >= bild.Zeilen ? puffer.Text.Length : bild.Stelle(ziel, spalte);
        Uebernimm(blatt, puffer.Setze(stelle, markierend), imTitel: false, spalte);
    }

    private void Wechsle(Editorblatt blatt)
    {
        var imTitel = !blatt.Entwurf.ImTitel;

        if (imTitel && blatt.Entwurf.Inhalt!.TitelFest)
        {
            return;
        }

        var neu = blatt with { Entwurf = blatt.Entwurf with { ImTitel = imTitel, ImWert = false } };
        Uebernimm(neu, Puffer(neu), imTitel);
    }

    // Der neue Stand geht in den Entwurf; der Cursor des Textes bleibt sichtbar.
    private void Uebernimm(
        Editorblatt blatt, Editierpuffer puffer, bool imTitel, double? spalte = null, string? hinweis = null)
    {
        var entwurf = imTitel
            ? blatt.Entwurf with { Titel = puffer, ImTitel = true }
            : blatt.Entwurf with { Inhalt = blatt.Entwurf.Inhalt! with { Puffer = puffer }, ImTitel = false };
        anzeige.Uebernimm(blatt, entwurf, hinweis, spalte);
    }

    // Esc und „Verwerfen“ bzw. „Weiter“: aus der Rückfrage zurück; unverändert geht der Editor gleich zu.
    private void Zurueck(Editorblatt blatt)
    {
        wiederholung.Stoppe(); // nach einem Klick tippt eine noch gehaltene Taste nicht in die Rückfrage
        wege.Zeichenbildung.Vergiss();

        if (blatt.Frage != Editorfrage.Keine)
        {
            buehne.Zeige(blatt with { Frage = Editorfrage.Keine, Hinweis = null });
        }
        else if (blatt.Entwurf.Geaendert)
        {
            buehne.Zeige(blatt with { Frage = Editorfrage.Verwerfen, Hinweis = null });
        }
        else
        {
            abschluss.Verwirf(blatt);
        }
    }

    // „Später“: das Raster mit der Marke in der Fußzeile. Ohne Änderung gibt es nichts aufzuheben.
    private void StelleZurueck(Editorblatt blatt)
    {
        wiederholung.Stoppe();
        wege.Zeichenbildung.Vergiss();
        sitzung.Entwurf = blatt.Entwurf.Geaendert ? blatt.Entwurf with { Zurueckgestellt = true } : null;
        buehne.Raeume();
    }

    // In der Liste nur in einen Wert: bei gewählter Zeile sagt das Feld, wie man hineinkommt.
    private void FuegeAusZwischenablageEin()
    {
        if (sitzung.Blatt is Editorblatt { Frage: Editorfrage.Keine, Entwurf: { AlsListe: true, ImTitel: false } } blatt
            && !blatt.Entwurf.Liste().ImWert)
        {
            buehne.Zeige(blatt with { Hinweis = Editorhinweise.ErstInDenWert });
            return;
        }

        ablage.Hole((ziel, lesung) => Fuege((Editorblatt)ziel, lesung));
    }

    // Ganz oder gar nicht, als ein Schritt; in den Titel einzeilig.
    private void Fuege(Editorblatt blatt, Ablagelesung lesung)
    {
        var entwurf = blatt.Entwurf;
        var imTitel = entwurf.ImTitel;
        var gelesen = Ablageholer.Text(lesung);

        if (!gelesen.Ok)
        {
            buehne.Zeige(blatt with { Hinweis = gelesen.Fehler });
            return;
        }

        var text = imTitel ? Schreibregeln.Einzeilig(gelesen.Wert) : gelesen.Wert;

        if (text.Length == 0 || (imTitel && entwurf.Inhalt!.TitelFest))
        {
            return;
        }

        if (!imTitel && entwurf.AlsListe)
        {
            wege.Zeichenbildung.Vergiss();
            liste.FuegeEin(blatt, text, Ablageholer.Warnung(lesung));
            return;
        }

        var neu = Puffer(blatt).FuegeEin(text);

        if (imTitel && Schreibregeln.TitelZuLang(entwurf.Titel, neu))
        {
            buehne.Zeige(blatt with { Hinweis = Schreibregeln.TitelLaenger });
        }
        else if (!imTitel && Textpruefung.IstZuGross(neu.Text))
        {
            buehne.Zeige(blatt with { Hinweis = Editorhinweise.ZuLang });
        }
        else
        {
            wege.Zeichenbildung.Vergiss();
            Uebernimm(blatt, neu, imTitel, hinweis: Ablageholer.Warnung(lesung));
        }
    }
}
