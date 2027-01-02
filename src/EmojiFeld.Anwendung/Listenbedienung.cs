using EmojiFeld.Kern;
using EmojiFeld.Kern.Ablaeufe;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Anwendung;

/// <summary>
/// Der Ablauf als Liste im Editor: Zeilen wählen, anlegen, löschen, schieben, die Art wechseln und im Wert
/// schreiben. Jede Änderung ist eine Ersetzung im Text des Entwurfs; die Liste selbst merkt sich nur die Wahl.
/// </summary>
internal sealed class Listenbedienung(
    Feldsitzung sitzung, Feldbuehne buehne, Editoranzeige anzeige, IFeldzeichner zeichner)
{
    public void Wende(Editorblatt blatt, Deutung deutung)
    {
        var liste = blatt.Entwurf.Liste();
        var richtung = deutung.Bewegung is Bewegung.Hoch or Bewegung.Links ? -1 : 1;

        switch (deutung.Befehl)
        {
            case Tastenbefehl.ListeWaehlen:
                Waehle(blatt, Ziel(liste, deutung.Bewegung));
                break;
            case Tastenbefehl.ListeOeffnen:
                Oeffne(blatt, liste);
                break;
            case Tastenbefehl.ListeSchliessen:
                anzeige.Uebernimm(blatt, blatt.Entwurf with { ImWert = false });
                break;
            case Tastenbefehl.ArtWechseln:
                WechsleArt(blatt, liste, richtung);
                break;
            case Tastenbefehl.ZeileNeu:
                Lege(blatt, liste, liste.Zeile);
                break;
            case Tastenbefehl.ZeileLoeschen:
                Loesche(blatt, liste);
                break;
            case Tastenbefehl.ZeileSchieben:
                Schiebe(blatt, liste, richtung);
                break;
            case Tastenbefehl.ListeZeichen:
                Beginne(blatt, liste, deutung.Zeichen!);
                break;
            case Tastenbefehl.ListeRuecktaste when liste.Zeile is not null:
                Zeige(blatt, Editorhinweise.RueckLoescht);
                break;
            case Tastenbefehl.ZumFehler:
                ZeigeFehler(blatt, liste);
                break;
        }
    }

    /// <summary>Tippen, Löschen und Bewegen im Wert; Rückgängig und Wiederholen gelten immer.</summary>
    public void Puffer(Editorblatt blatt, Pufferschritt schritt)
    {
        var entwurf = blatt.Entwurf;
        var puffer = entwurf.Inhalt!.Puffer;

        if (schritt.Befehl is Pufferbefehl.Rueckgaengig or Pufferbefehl.Wiederholen)
        {
            NimmZurueck(blatt, puffer.Wende(schritt));
            return;
        }

        if (entwurf.Liste() is not { ImWert: true, Zeile: { } zeile })
        {
            return;
        }

        if (schritt.Text is { } text && !Listenbearbeitung.Schreibbar(text))
        {
            Zeige(blatt, Editorhinweise.Unlesbar);
            return;
        }

        SchreibeWert(blatt, entwurf, zeile, Listenbearbeitung.Schreibe(puffer, zeile, schritt));
    }

    // Ein Umbruch am Ende fällt weg; sonst passt nur eine Zeile ohne Tabulator in einen Wert.
    public void FuegeEin(Editorblatt blatt, string text, string? warnung)
    {
        if (blatt.Entwurf.Liste() is not { ImWert: true, Zeile: { } zeile })
        {
            return;
        }

        var wert = text.EndsWith('\n') ? text[..^1] : text;
        var grund = wert.Contains('\n') ? Editorhinweise.MehrAlsEineZeile
            : wert.Contains('\t') ? Editorhinweise.MitTabulator
            : Listenbearbeitung.Schreibbar(wert) ? null
            : Editorhinweise.Unlesbar;

        if (grund is not null)
        {
            Zeige(blatt, grund);
        }
        else if (wert.Length > 0)
        {
            var puffer = Listenbearbeitung.FuegeEin(blatt.Entwurf.Inhalt!.Puffer, zeile, wert);
            SchreibeWert(blatt, blatt.Entwurf, zeile, puffer, warnung);
        }
    }

    /// <summary>
    /// Ein Klick in die Liste: auf eine Zeile, ihre Knöpfe, „＋ Schritt“, die Prüfzeile oder ins Leere darunter.
    /// </summary>
    public void Klick(Editorblatt blatt, Platz platz, double x)
    {
        blatt = NimmDenTitelAb(blatt);
        var liste = blatt.Entwurf.Liste();

        switch (platz.Art)
        {
            case Zielart.Listenzeile:
                Waehle(blatt, platz.Index);
                break;
            case Zielart.Zeilenart:
                WechsleArt(blatt, liste, x < platz.Feld.X + (platz.Feld.Breite / 2.0) ? -1 : 1);
                break;
            case Zielart.ZeileHoch:
                Schiebe(blatt, liste, -1);
                break;
            case Zielart.ZeileRunter:
                Schiebe(blatt, liste, 1);
                break;
            case Zielart.ZeileLoeschen:
                Loesche(blatt, liste);
                break;
            case Zielart.SchrittNeu:
                Lege(blatt, liste, null);
                break;
            case Zielart.Pruefung:
                ZeigeFehler(blatt, liste);
                break;
        }
    }

    /// <summary>Druck auf einen Wert: dort steht danach der Cursor, und die Maus darf markieren.</summary>
    /// <returns>Dass der Druck angenommen ist: er wirkt nicht noch als Klick.</returns>
    public bool Greife(Editorblatt blatt, Platz platz, double x, bool doppelt)
    {
        blatt = NimmDenTitelAb(blatt);
        var liste = blatt.Entwurf.Liste();
        var zeile = liste.Zeilen[platz.Index];

        if (!zeile.Aenderbar)
        {
            Waehle(blatt, platz.Index, Editorhinweise.Gesperrt);
            return true;
        }

        var schonDort = liste.ImWert && liste.Gewaehlt == platz.Index;
        // Ein anderer Wert steht ungeschoben da.
        var ab = schonDort ? blatt : blatt with { Versatz = 0 };
        var stelle = Stelle(ab, zeile, x - platz.Feld.X, schonDort ? anzeige.Versatz(blatt) : 0);
        var puffer = blatt.Entwurf.Inhalt!.Puffer;
        puffer = doppelt
            ? puffer.MarkiereWort(stelle, zeile.WertAnfang, zeile.WertEnde)
            : puffer.Setze(
                stelle, schonDort && sitzung.Spur.Haltung.Umschalt, zeile.WertAnfang, zeile.WertEnde);
        var entwurf = blatt.Entwurf with
        {
            ImWert = true,
            AufPlus = false,
            Gemerkt = platz.Index == liste.Gewaehlt ? blatt.Entwurf.Gemerkt : null,
        };
        anzeige.Uebernimm(ab, Mit(entwurf, puffer));
        return true;
    }

    // Wer in die Liste klickt oder drückt, ist dort, auch wenn eben im Titel geschrieben wurde und der Klick sonst
    // nichts bewirkt. Gerollt wird dabei nicht: unter dem Zeiger bleibt, was dort stand.
    private Editorblatt NimmDenTitelAb(Editorblatt blatt) => blatt.Entwurf.ImTitel
        ? anzeige.UebernimmAnOrt(blatt, blatt.Entwurf with { ImTitel = false })
        : blatt;

    /// <summary>Die Maus zieht im Wert.</summary>
    public void Ziehe(Editorblatt blatt, double x)
    {
        if (blatt.Entwurf.Liste() is not { ImWert: true, Zeile: { } zeile } liste)
        {
            return;
        }

        var puffer = blatt.Entwurf.Inhalt!.Puffer;
        var feld = sitzung.Mass.Wertfeld(zeile.Art, liste.Schritte);
        var stelle = Stelle(blatt, zeile, x - feld.X, anzeige.Versatz(blatt));
        var neu = puffer.Setze(stelle, markierend: true, zeile.WertAnfang, zeile.WertEnde);

        if ((neu.Cursor, neu.Anker) != (puffer.Cursor, puffer.Anker))
        {
            anzeige.Uebernimm(blatt, Mit(blatt.Entwurf, neu));
        }
    }

    public void Rolle(Editorblatt blatt, int zeilen)
    {
        var liste = blatt.Entwurf.Liste();
        var sichtbar = sitzung.Mass.Listenzeilen;
        var erste = blatt.Erste(liste.Gewaehlt, sichtbar, liste.Eintraege) + zeilen;
        var neu = blatt with
        {
            ErsteZeile = Math.Clamp(erste, 0, Math.Max(0, liste.Eintraege - sichtbar)),
            FolgtCursor = false,
        };

        if (neu != blatt)
        {
            buehne.Zeige(neu);
        }
    }

    private int Ziel(Listenbild liste, Bewegung bewegung)
    {
        var seite = Math.Max(1, sitzung.Mass.Listenzeilen - 1);
        var ziel = bewegung switch
        {
            Bewegung.Hoch => liste.Gewaehlt - 1,
            Bewegung.Runter => liste.Gewaehlt + 1,
            Bewegung.SeiteHoch => liste.Gewaehlt - seite,
            Bewegung.SeiteRunter => liste.Gewaehlt + seite,
            Bewegung.Anfang => 0,
            _ => liste.Eintraege - 1,
        };
        return Math.Clamp(ziel, 0, liste.Eintraege - 1);
    }

    // Wählt einen Eintrag; aus dem Wert heraus wird er verlassen. Wer die Zeile verlässt, vergisst ihre Werte.
    private void Waehle(Editorblatt blatt, int index, string? hinweis = null)
    {
        var liste = blatt.Entwurf.Liste();
        var entwurf = blatt.Entwurf with { ImWert = false };

        if (index != liste.Gewaehlt)
        {
            entwurf = index < liste.Zeilen.Count
                ? Mit(entwurf, entwurf.Inhalt!.Puffer.Setze(liste.Zeilen[index].Ende)) with
                {
                    AufPlus = false,
                    Gemerkt = null,
                }
                : entwurf with { AufPlus = true, Gemerkt = null };
        }

        anzeige.Uebernimm(blatt, entwurf, hinweis);
    }

    // Enter und Tab: in den Wert, Cursor am Ende. Was niemand geschrieben hat, ist markiert, Tippen ersetzt es: der
    // Wert einer unveränderten Vorlage und die Vorgabe nach einem Artwechsel.
    private void Oeffne(Editorblatt blatt, Listenbild liste)
    {
        if (liste.Zeile is not { } zeile)
        {
            Lege(blatt, liste, null);
            return;
        }

        if (!zeile.Aenderbar)
        {
            Zeige(blatt, Editorhinweise.Gesperrt);
            return;
        }

        var entwurf = blatt.Entwurf;
        var puffer = entwurf.Inhalt!.Puffer.Setze(zeile.WertEnde, markierend: false, zeile.WertAnfang, zeile.WertEnde);

        int? markiertBis = entwurf.Neu && !entwurf.Inhalt.Geaendert ? zeile.WertEnde
            : Listenbearbeitung.IstVorgabe(entwurf.Gemerkt, zeile, puffer.Text)
                ? zeile.WertAnfang + Listenbearbeitung.Vorgabe(zeile.Art).Length
                : null;

        if (markiertBis is { } bis)
        {
            puffer = puffer.Setze(zeile.WertAnfang, markierend: false, zeile.WertAnfang, zeile.WertEnde)
                .Setze(bis, markierend: true, zeile.WertAnfang, zeile.WertEnde);
        }

        anzeige.Uebernimm(blatt, Mit(entwurf, puffer) with { ImWert = true });
    }

    // Ein getipptes Zeichen bei gewählter Zeile: nur ein leerer Wert nimmt es gleich an.
    private void Beginne(Editorblatt blatt, Listenbild liste, string zeichen)
    {
        var grund = liste.Zeile switch
        {
            null => Editorhinweise.ErstAnlegen,
            { Aenderbar: false } => Editorhinweise.Gesperrt,
            { } z when z.WertAnfang != z.WertEnde => Editorhinweise.ErstOeffnen,
            _ => null,
        };

        if (grund is not null)
        {
            Zeige(blatt, grund);
        }
        else if (!Listenbearbeitung.Schreibbar(zeichen))
        {
            Zeige(blatt, Editorhinweise.Unlesbar);
        }
        else
        {
            var zeile = liste.Zeile!;
            var entwurf = blatt.Entwurf with { ImWert = true };
            var puffer = entwurf.Inhalt!.Puffer.Setze(
                zeile.WertEnde, markierend: false, zeile.WertAnfang, zeile.WertEnde);
            var schritt = new Pufferschritt(Pufferbefehl.Einfuegen) { Text = zeichen };
            SchreibeWert(blatt, entwurf, zeile, Listenbearbeitung.Schreibe(puffer, zeile, schritt));
        }
    }

    private void WechsleArt(Editorblatt blatt, Listenbild liste, int richtung)
    {
        if (liste.Zeile is not { } zeile || zeile.Art == Zeilenart.Notiz)
        {
            return;
        }

        if (!zeile.Aenderbar)
        {
            Zeige(blatt, Editorhinweise.Gesperrt);
            return;
        }

        var entwurf = blatt.Entwurf;
        var (puffer, gemerkt) = Listenbearbeitung.WechsleArt(
            entwurf.Inhalt!.Puffer, liste.Zeilen, zeile, richtung, entwurf.Gemerkt);
        Uebernimm(blatt, entwurf with { Gemerkt = gemerkt }, puffer);
    }

    // Ein neuer Textschritt, gewählt: erst die Art, dann Enter.
    private void Lege(Editorblatt blatt, Listenbild liste, Listenzeile? nach)
    {
        var puffer = Listenbearbeitung.Neu(blatt.Entwurf.Inhalt!.Puffer, liste.Zeilen, nach);

        // Am Ende angelegt, bleibt „＋ Schritt“ im Bild: sonst braucht die Maus nach jedem Schritt erst das Rad.
        if (nach is null || nach == liste.Zeilen[^1])
        {
            var eintraege = liste.Eintraege + 1;
            blatt = blatt with { ErsteZeile = Math.Max(0, eintraege - sitzung.Mass.Listenzeilen) };
        }

        Uebernimm(blatt, blatt.Entwurf with { ImWert = false, AufPlus = false, Gemerkt = null }, puffer);
    }

    // Gewählt ist danach die nachgerückte Zeile, sonst die davor, sonst „＋ Schritt“.
    private void Loesche(Editorblatt blatt, Listenbild liste)
    {
        if (liste.Zeile is not { } zeile)
        {
            return;
        }

        if (!zeile.Aenderbar)
        {
            Zeige(blatt, Editorhinweise.Gesperrt);
            return;
        }

        var puffer = Listenbearbeitung.Loesche(blatt.Entwurf.Inhalt!.Puffer, zeile);
        var rest = Ablaufliste.Lies(puffer.Text);
        var index = Math.Min(liste.Gewaehlt, rest.Count - 1);
        var entwurf = blatt.Entwurf with { ImWert = false, AufPlus = index < 0, Gemerkt = null };
        var danach = index < 0 ? puffer : puffer.Setze(rest[index].Ende);
        anzeige.Uebernimm(blatt, Mit(entwurf, danach), Editorhinweise.Geloescht);
    }

    // Tauscht mit der sichtbaren Nachbarzeile; an gesperrten geht es vorbei, ihr Inhalt bleibt.
    private void Schiebe(Editorblatt blatt, Listenbild liste, int richtung)
    {
        var ziel = liste.Gewaehlt + richtung;

        if (liste.Zeile is not { } zeile || ziel < 0 || ziel >= liste.Zeilen.Count)
        {
            return;
        }

        if (!zeile.Aenderbar)
        {
            Zeige(blatt, Editorhinweise.Gesperrt);
            return;
        }

        var nachbar = liste.Zeilen[ziel];
        var entwurf = blatt.Entwurf;
        var puffer = Listenbearbeitung.Tausche(entwurf.Inhalt!.Puffer, zeile, nachbar);
        var gemerkt = entwurf.Gemerkt?.Zeile == zeile.Nummer ? entwurf.Gemerkt with { Zeile = nachbar.Nummer } : null;
        Uebernimm(blatt, entwurf with { AufPlus = false, Gemerkt = gemerkt }, puffer);
    }

    private void ZeigeFehler(Editorblatt blatt, Listenbild liste)
    {
        if (liste.Fehlerzeile is { } index && index != liste.Gewaehlt)
        {
            Waehle(blatt, index);
        }
    }

    // Im Wert bleibt nur, wer nach dem Zurücknehmen noch im Wert derselben Zeile steht.
    private void NimmZurueck(Editorblatt blatt, Editierpuffer puffer)
    {
        var entwurf = blatt.Entwurf;

        if (ReferenceEquals(puffer, entwurf.Inhalt!.Puffer))
        {
            return;
        }

        var neu = Mit(entwurf, puffer) with { AufPlus = false, Gemerkt = null };
        var imWert = entwurf.ImWert && neu.Liste().Zeile is { Aenderbar: true } zeile
            && puffer.Cursor >= zeile.WertAnfang && puffer.Cursor <= zeile.WertEnde
            && entwurf.Liste().Zeile is { } bisher
            && Dieselbe(bisher.Nummer, entwurf.Inhalt.Puffer.Text, zeile.Nummer, puffer.Text);
        anzeige.Uebernimm(blatt, neu with { ImWert = imWert });
    }

    // Dieselbe Zeile: außer ihr ist alles, wie es war, oder sie hat nur mit der getauscht, an deren Stelle sie jetzt
    // steht (zurückgenommenes Schieben). Dieselbe Nummer allein sagt nichts: nach einem zurückgeholten Löschen steht
    // dort eine andere.
    private static bool Dieselbe(int bisher, string alt, int jetzt, string neu)
    {
        var (vorher, nachher) = (alt.Split('\n'), neu.Split('\n'));

        return vorher.Length == nachher.Length
            && (bisher == jetzt || (vorher[bisher] == nachher[jetzt] && vorher[jetzt] == nachher[bisher]))
            && Enumerable.Range(0, vorher.Length).All(i => i == bisher || i == jetzt || vorher[i] == nachher[i]);
    }

    // Wo im Wert der Punkt liegt; „x“ zählt ab dem linken Rand seines Felds.
    private int Stelle(Editorblatt blatt, Listenzeile zeile, double x, double versatz)
    {
        var wert = zeile.Wert(blatt.Entwurf.Inhalt!.Puffer.Text);
        return zeile.WertAnfang + zeichner.Wertstelle(wert, x - Feldmass.Wertrand + versatz);
    }

    // Alles, was in einem Wert schreibt, geht hier durch. Was dann dasteht, ist ein Wert der Zeile und keine Vorgabe
    // mehr, und keine Zeile ist verrückt.
    private void SchreibeWert(
        Editorblatt blatt, Entwurf entwurf, Listenzeile zeile, Editierpuffer puffer, string? hinweis = null)
    {
        if (puffer.HatGeschrieben(entwurf.Inhalt!.Puffer))
        {
            entwurf = entwurf with { Gemerkt = Listenbearbeitung.Geschrieben(entwurf.Gemerkt, zeile) };
        }

        Uebernimm(blatt, entwurf, puffer, hinweis, nurImWert: true);
    }

    // Größer, als sich einsetzen ließe, wird der Text nicht; vorher war er nie so groß.
    private void Uebernimm(
        Editorblatt blatt, Entwurf entwurf, Editierpuffer puffer, string? hinweis = null, bool nurImWert = false)
    {
        if (Textpruefung.IstZuGross(puffer.Text))
        {
            Zeige(blatt, Editorhinweise.ZuLang);
            return;
        }

        anzeige.Uebernimm(blatt, Mit(entwurf, puffer), hinweis, nurImWert: nurImWert);
    }

    private void Zeige(Editorblatt blatt, string hinweis) => buehne.Zeige(blatt with { Hinweis = hinweis });

    private static Entwurf Mit(Entwurf entwurf, Editierpuffer puffer) =>
        entwurf with { Inhalt = entwurf.Inhalt! with { Puffer = puffer } };
}
