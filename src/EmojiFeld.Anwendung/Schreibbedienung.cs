using EmojiFeld.Anwendung.Ablaeufe;
using EmojiFeld.Kern;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Anwendung;

/// <summary>Was das Schreiben im Feld braucht.</summary>
internal sealed record Schreibwege(
    IZeichenbildung Zeichenbildung, IEintragsschreiber Eintraege, IEintragstexte Texte, IBausteinablage Ablage,
    IFeldzeichner Zeichner, IFreigaben Freigaben);

/// <summary>Wohin es nach dem Schreiben zurückgeht: ins Zahnrad eines Eintrags oder in seine Vorschau.</summary>
internal sealed record Rueckziele(Action<Baustein, Menuewahl> Zahnrad, Action<Baustein> Vorschau);

/// <summary>
/// Schreiben im Feld: was es öffnet, das Titelblatt beim Anlegen und Umbenennen und was nach dem Schreiben gilt. Die
/// Wahrheit ist der Entwurf der Sitzung; das Blatt zeigt ihn nur und darf jederzeit verschwinden. Gespeichert wird
/// erst beim Bestätigen.
/// </summary>
internal sealed class Schreibbedienung(
    Feldsitzung sitzung,
    Feldbuehne buehne,
    Schliessen schliessen,
    Tastenwiederholung wiederholung,
    Bausteinpflege pflege,
    Anheften anheften,
    Schreibwege wege,
    Rueckziele zurueck,
    Klickfolge klicks,
    Bearbeitungswahl wahl,
    Ablageholer ablage,
    Feldeinstellungen einstellungen)
{
    private const string Zuerst = "Zuerst das Ungespeicherte hier: speichern oder verwerfen.";

    // Nur ein geänderter Entwurf wird aufgehoben; es gibt nur einen.
    private Entwurf? Gehalten => sitzung.Entwurf is { Geaendert: true } entwurf ? entwurf : null;

    /// <summary>
    /// Öffnet den Editor für einen neuen Eintrag; als Titel vorgegeben ist das Gesuchte. Wird außen bearbeitet,
    /// fragt zuerst das Titelblatt nach dem Titel.
    /// </summary>
    public void Neu(bool ablauf)
    {
        if (sitzung.Auswahl is not { } auswahl)
        {
            return;
        }

        if (Gehalten is { } gehalten)
        {
            Beginne(gehalten, Zuerst);
            return;
        }

        var ziel = ablauf ? Titelziel.NeuerAblauf : Titelziel.NeuerBaustein;
        var art = ablauf ? Herkunft.Ablauf : Herkunft.Datei;
        var bezug = (auswahl.Gewaehlt as Baustein)?.Schluessel;
        var vorlage = !ablauf ? string.Empty
            : einstellungen.AblaufAnsicht == Ablaufansicht.Liste ? wege.Ablage.Listenvorlage
            : wege.Ablage.Ablaufvorlage;
        Beginne(ErsterSchrittGewaehlt(MitAnsicht(new Entwurf(ziel, bezug, auswahl.Suche.Trim())
        {
            Inhalt = wahl.Aussen ? null : new Schreibtext(art, vorlage),
            ImTitel = true,
        })));
    }

    /// <summary>Am zurückgestellten Entwurf weiterschreiben.</summary>
    public void Weiter()
    {
        if (Gehalten is { } gehalten)
        {
            Beginne(gehalten, rueckweg: Rueckweg.Raster);
        }
    }

    /// <summary>
    /// Öffnet außen und merkt sich „extern öffnen“, aber nur, wenn das Programm wirklich startet.
    /// </summary>
    /// <returns>Warum es nicht ging; nichts, wenn das Programm startet. Gemeldet ist es dann nicht.</returns>
    public string? OeffneAussen(Baustein eintrag)
    {
        var fehler = pflege.BearbeiteAussen(eintrag);

        if (fehler is null)
        {
            wahl.Merke(Bearbeitungsart.Extern);
        }

        return fehler;
    }

    /// <summary>Zeigt das Raster mit diesem Eintrag gewählt: Enter setzt ihn ein.</summary>
    public void Waehle(string schluessel)
    {
        if (sitzung.Auswahl is { } auswahl)
        {
            buehne.Zeige(auswahl.WaehleEintrag(schluessel));
        }
    }

    public void Umbenenne(Baustein eintrag)
    {
        if (Gehalten is { } gehalten)
        {
            Beginne(gehalten, gehalten.Bezug == eintrag.Schluessel ? null : Zuerst);
            return;
        }

        var name = wege.Eintraege.Name(eintrag);

        if (name.Ok)
        {
            Beginne(new Entwurf(Titelziel.Umbenennen, eintrag.Schluessel, name.Wert) { ImTitel = true });
        }
        else
        {
            buehne.Melde(name.Fehler);
        }
    }

    /// <summary>Öffnet den Text eines Eintrags im Editor; was der nicht kann, geht wie bisher nach außen.</summary>
    public void Bearbeite(Baustein eintrag, Rueckweg rueckweg)
    {
        if (Gehalten is { } gehalten)
        {
            Beginne(gehalten, gehalten.Bezug == eintrag.Schluessel ? null : Zuerst);
            return;
        }

        if (wahl.Aussen)
        {
            if (pflege.BearbeiteAussen(eintrag) is { } fehler)
            {
                buehne.Melde(fehler);
            }

            return;
        }

        switch (wege.Texte.Oeffne(eintrag))
        {
            case Oeffnung.Gelesen gelesen:
                var inhalt = new Schreibtext(eintrag.Herkunft, gelesen.Text) { Stand = gelesen.Stand };
                var entwurf = new Entwurf(Titelziel.Bearbeiten, eintrag.Schluessel, gelesen.Name)
                {
                    Titel = Editierpuffer.Am(gelesen.Name),
                    Inhalt = inhalt,
                };
                Beginne(ErsterSchrittGewaehlt(MitAnsicht(entwurf)), rueckweg: rueckweg);
                break;
            case Oeffnung.NurAussen aussen:
                // Das Feld ist danach zu: warum es nicht der eigene Editor war, steht beim nächsten Öffnen da.
                if (pflege.BearbeiteAussen(eintrag) is { } misslungen)
                {
                    buehne.Melde(misslungen);
                }
                else
                {
                    sitzung.Nachricht = "Außen geöffnet: " + aussen.Grund.Satz();
                }

                break;
            case Oeffnung.Gescheitert gescheitert:
                buehne.Melde(gescheitert.Grund);
                break;
        }
    }

    /// <summary>Warum sich dieser Eintrag nur außen bearbeiten lässt; nichts, wenn der Editor ihn kann.</summary>
    public Aussengrund? Aussengrund(Baustein eintrag) =>
        wege.Texte.Oeffne(eintrag) is Oeffnung.NurAussen aussen ? aussen.Grund : null;

    /// <summary>
    /// Beim Öffnen: ein geänderter Entwurf steht gleich wieder da, ein zurückgestellter als Marke im Raster.
    /// </summary>
    public void Wiederaufnehmen()
    {
        sitzung.Entwurf = Gehalten is { } gehalten ? MitAnsicht(gehalten) : null;

        if (sitzung.Entwurf is { Zurueckgestellt: false } entwurf)
        {
            wege.Zeichenbildung.Vergiss();
            sitzung.Blatt = Blatt(entwurf, sitzung.Meldung, Herkunftsort(entwurf));
            sitzung.Meldung = null;
        }
    }

    /// <returns>Ob das Halten der Taste den Befehl wiederholen darf.</returns>
    public bool Wende(Titelblatt blatt, Deutung deutung)
    {
        switch (deutung.Befehl)
        {
            case Tastenbefehl.Puffer when deutung.Schritt is { } schritt && Schreibregeln.NimmtDerTitel(schritt):
                Aendere(blatt, blatt.Entwurf.Titel.Wende(schritt));
                return !deutung.Einmalig;
            case Tastenbefehl.Zwischenablage:
                buehne.Zeige(blatt with { Hinweis = Schreibregeln.ZwischenablageHinweis });
                return false;
            case Tastenbefehl.ZwischenablageEinfuegen:
                FuegeAusZwischenablageEin();
                return false;
            case Tastenbefehl.Einsetzen:
                Bestaetige(blatt);
                return false;
            case Tastenbefehl.BlattZurueck:
                Verwirf(blatt.Entwurf, Herkunftsort(blatt.Entwurf));
                return false;
            default:
                return false;
        }
    }

    public void Klick(Titelblatt blatt, Platz platz, double x, double y)
    {
        switch (platz.Art)
        {
            case Zielart.Schliessen:
                schliessen.Ausfuehren(); // der Entwurf bleibt
                break;
            case Zielart.Titelfeld:
                Greife(blatt, platz, x, y);
                break;
            case Zielart.Einfuegen:
                FuegeAusZwischenablageEin();
                break;
            case Zielart.Einsetzen:
                Bestaetige(blatt);
                break;
            case Zielart.Zurueck:
                Verwirf(blatt.Entwurf, Herkunftsort(blatt.Entwurf));
                break;
        }
    }

    /// <returns>Ob dort geschrieben wird und die Maus markieren darf.</returns>
    public bool Greife(Titelblatt blatt, Platz platz, double x, double y)
    {
        if (platz.Art != Zielart.Titelfeld)
        {
            return false;
        }

        wiederholung.Stoppe(); // eine noch gehaltene Taste wirkt nicht dort weiter, wohin die Maus den Cursor setzt
        wege.Zeichenbildung.Vergiss();
        var doppelt = klicks.Doppelt(x, y);
        var bisher = blatt.Entwurf.Titel;
        var stelle = wege.Zeichner.Schreibstelle(bisher, x);
        Aendere(blatt, doppelt
            ? bisher.MarkiereWort(stelle)
            : bisher.Setze(stelle, markierend: sitzung.Spur.Haltung.Umschalt));
        return true;
    }

    public void Ziehe(Titelblatt blatt, double x) => Aendere(
        blatt, blatt.Entwurf.Titel.Setze(wege.Zeichner.Schreibstelle(blatt.Entwurf.Titel, x), markierend: true));

    private void Aendere(Titelblatt blatt, Editierpuffer titel)
    {
        if (titel == blatt.Entwurf.Titel || Schreibregeln.TitelZuLang(blatt.Entwurf.Titel, titel))
        {
            return;
        }

        var entwurf = blatt.Entwurf with { Titel = titel };
        sitzung.Entwurf = entwurf;
        buehne.Zeige(blatt with { Entwurf = entwurf, Hinweis = null });
    }

    private void FuegeAusZwischenablageEin() => ablage.Hole((blatt, lesung) => Fuege((Titelblatt)blatt, lesung));

    // Wie im Titelfeld des Editors: einzeilig, ganz oder gar nicht, als ein Schritt.
    private void Fuege(Titelblatt blatt, Ablagelesung lesung)
    {
        var gelesen = Ablageholer.Text(lesung);

        if (!gelesen.Ok)
        {
            buehne.Zeige(blatt with { Hinweis = gelesen.Fehler });
            return;
        }

        var text = Schreibregeln.Einzeilig(gelesen.Wert);

        if (text.Length == 0)
        {
            return;
        }

        var titel = blatt.Entwurf.Titel.FuegeEin(text);

        if (Schreibregeln.TitelZuLang(blatt.Entwurf.Titel, titel))
        {
            buehne.Zeige(blatt with { Hinweis = Schreibregeln.TitelLaenger });
            return;
        }

        wege.Zeichenbildung.Vergiss();
        var entwurf = blatt.Entwurf with { Titel = titel };
        sitzung.Entwurf = entwurf;
        buehne.Zeige(blatt with { Entwurf = entwurf, Hinweis = Ablageholer.Warnung(lesung) });
    }

    /// <summary>
    /// Verwirft den Entwurf. Danach steht, wo er herkam: Zahnrad oder Vorschau des Eintrags, solange es ihn gibt,
    /// sonst das Raster.
    /// </summary>
    public void Verwirf(Entwurf entwurf, Rueckweg rueckweg)
    {
        wiederholung.Stoppe();
        wege.Zeichenbildung.Vergiss();
        sitzung.Entwurf = null;
        var eintrag = entwurf.Bezug is { } bezug ? sitzung.Bestand.Finde(bezug) : null;

        if (eintrag is null || rueckweg == Rueckweg.Raster)
        {
            buehne.Raeume();
        }
        else if (rueckweg == Rueckweg.Vorschau)
        {
            buehne.Raeume();
            zurueck.Vorschau(eintrag);
        }
        else
        {
            zurueck.Zahnrad(
                eintrag, entwurf.Ziel == Titelziel.Umbenennen ? Menuewahl.Umbenennen : Menuewahl.Bearbeiten);
        }
    }

    /// <summary>
    /// Geschrieben ist geschrieben: was am alten Schlüssel hing, zieht mit, und der Bestand wird neu gelesen.
    /// </summary>
    /// <returns>Was nicht gelang; nichts, wenn alles mitging.</returns>
    public string? ZieheNach(Baustein alt, string schluessel, string? warnung)
    {
        var umgezogen = alt.Schluessel != schluessel;
        var verlauf = !umgezogen || anheften.Benenne(alt.Schluessel, schluessel);
        var freigabe = !umgezogen || alt.Herkunft != Herkunft.Ablauf
            || wege.Freigaben.Ziehe(alt.Schluessel, schluessel);
        pflege.Erneuere();

        string?[] offen =
        [
            warnung,
            verlauf ? null : "Favorit und Zählstand sind nicht gespeichert.",
            freigabe ? null : "Die Freigabe ging nicht mit.",
        ];
        return offen.Any(o => o is not null) ? string.Join(' ', offen.OfType<string>()) : null;
    }

    private void Beginne(Entwurf entwurf, string? hinweis = null, Rueckweg? rueckweg = null)
    {
        wiederholung.Stoppe(); // eine gehaltene Taste des Rasters wirkt hier nicht weiter
        wege.Zeichenbildung.Vergiss();
        var offen = entwurf.Zurueckgestellt ? entwurf with { Zurueckgestellt = false } : entwurf;
        offen = MitAnsicht(offen);
        sitzung.Entwurf = offen;
        buehne.Zeige(Blatt(offen, hinweis, rueckweg ?? Herkunftsort(offen)));
    }

    // Woher man kommt, wenn nichts anderes bekannt ist: ein neuer Eintrag hat noch kein Zahnrad.
    private static Rueckweg Herkunftsort(Entwurf entwurf) => entwurf.Neu ? Rueckweg.Raster : Rueckweg.Zahnrad;

    // Titelblatt oder Editor, je nachdem, ob ein Text dazugehört.
    private Blatt Blatt(Entwurf entwurf, string? hinweis, Rueckweg rueckweg) => entwurf.Inhalt is null
        ? new Titelblatt(entwurf) { Sammlung = Sammlung(entwurf), Hinweis = hinweis }
        : new Editorblatt(entwurf)
        {
            Sammlung = Sammlung(entwurf),
            Hinweis = hinweis,
            Rueckweg = rueckweg,
            Extern = wahl.Aussen,
            ErsteZeile = entwurf.AlsListe ? entwurf.Liste().ErsteAnweisung : 0,
        };

    // Ein Ablauf zeigt sich, wie eingestellt, bis „als Text“ oder „als Liste“ etwas anderes wählt. Ein Entwurf von
    // früher, ohne Angabe, folgt der Einstellung.
    private Entwurf MitAnsicht(Entwurf entwurf) =>
        entwurf.Inhalt is { Art: Herkunft.Ablauf } && entwurf.Ansicht is null
            ? entwurf with { Ansicht = einstellungen.AblaufAnsicht }
            : entwurf;

    // In der Liste ist beim Öffnen der erste Schritt gewählt; der Text bleibt, wie er ist.
    private static Entwurf ErsterSchrittGewaehlt(Entwurf entwurf)
    {
        if (!entwurf.AlsListe)
        {
            return entwurf;
        }

        var liste = entwurf.Liste();
        var erster = liste.ErsterSchritt();
        return erster < liste.Zeilen.Count
            ? entwurf with
            {
                Inhalt = entwurf.Inhalt! with { Puffer = entwurf.Inhalt.Puffer.Setze(liste.Zeilen[erster].Ende) },
            }
            : entwurf;
    }

    // Wo der Eintrag steht oder stehen wird; eine geänderte Vorlage kommt als eigene Fassung in die eigene.
    private string? Sammlung(Entwurf entwurf)
    {
        var eintrag = entwurf.Bezug is { } bezug ? sitzung.Bestand.Finde(bezug) : null;

        if (entwurf.Neu)
        {
            return wege.Eintraege.Sammlung(eintrag, entwurf.Ziel == Titelziel.NeuerAblauf);
        }

        return entwurf.Inhalt is { Art: Herkunft.Vorlage }
            ? wege.Eintraege.Sammlung(null, ablauf: false)
            : eintrag is { Kategorie.Length: > 0 } ? eintrag.Kategorie : null;
    }

    // Abgelehntes lässt das Blatt stehen, damit man den Namen gleich ändern kann.
    private void Bestaetige(Titelblatt blatt)
    {
        var entwurf = blatt.Entwurf;
        wiederholung.Stoppe(); // nach einem Klick auf den Knopf tippt eine noch gehaltene Taste nicht weiter
        wege.Zeichenbildung.Vergiss();

        if (entwurf.Neu)
        {
            LegeAn(blatt);
            return;
        }

        var eintrag = sitzung.Bestand.Finde(entwurf.Bezug!);
        var name = entwurf.Name;

        if (eintrag is null)
        {
            buehne.Zeige(blatt with { Hinweis = "Diesen Eintrag gibt es nicht mehr." });
        }
        else if (name == entwurf.Anfang.Trim())
        {
            sitzung.Entwurf = null;
            zurueck.Zahnrad(eintrag, Menuewahl.Umbenennen);
        }
        else if (name.Length == 0)
        {
            buehne.Zeige(blatt with { Hinweis = Schreibregeln.LeererName });
        }
        else
        {
            Benenne(blatt, eintrag, name);
        }
    }

    // Das Titelblatt eines neuen Eintrags, der außen bearbeitet wird: jetzt anlegen und gleich öffnen.
    private void LegeAn(Titelblatt blatt)
    {
        var entwurf = blatt.Entwurf;
        var ablauf = entwurf.Ziel == Titelziel.NeuerAblauf;
        var nahe = entwurf.Bezug is { } bezug ? sitzung.Bestand.Finde(bezug) : null;
        var angelegt = pflege.LegeAn(ablauf, entwurf.Name, nahe, ablauf ? wege.Ablage.Ablaufvorlage : string.Empty);

        if (!angelegt.Ok)
        {
            buehne.Zeige(blatt with { Hinweis = angelegt.Fehler });
            return;
        }

        sitzung.Entwurf = null;
        Waehle(angelegt.Wert);

        if (sitzung.Bestand.Finde(angelegt.Wert) is not { } neu)
        {
            return;
        }

        if (!wahl.Aussen)
        {
            Bearbeite(neu, Rueckweg.Raster); // inzwischen ist „im Feld“ gewählt
        }
        else if (OeffneAussen(neu) is { } fehler)
        {
            buehne.Melde("Angelegt. " + fehler);
        }
    }

    private void Benenne(Titelblatt blatt, Baustein eintrag, string name)
    {
        var umbenannt = wege.Eintraege.Benenne(eintrag, name);

        if (!umbenannt.Ok)
        {
            buehne.Zeige(blatt with { Hinweis = umbenannt.Fehler });
            return;
        }

        sitzung.Entwurf = null;

        if (ZieheNach(eintrag, umbenannt.Wert.Schluessel, umbenannt.Wert.Warnung) is { } offen)
        {
            buehne.Melde("Umbenannt, aber: " + offen);
        }
        else if (sitzung.Bestand.Finde(umbenannt.Wert.Schluessel) is { } neu)
        {
            zurueck.Zahnrad(neu, Menuewahl.Umbenennen);
        }
        else
        {
            buehne.Raeume();
        }
    }
}
