using EmojiFeld.Kern;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Anwendung;

/// <summary>Was die Bausteine ändert: Tasten, Angaben, neue Einträge, der Weg zum Editor.</summary>
internal sealed record Bausteinquellen(
    IBausteinverzeichnis Verzeichnis, IBausteininhalt Inhalt, IBausteinablage Ablage, IEditor Editor);

/// <summary>Was nach einer Änderung mitgehen muss: die Treffer der Suche und die Favoriten.</summary>
internal sealed record Nachzug(Suchen Suchen, Anheften Anheften);

/// <summary>
/// Speichern und Öffnen. Nach jeder Änderung wird der Bestand neu gelesen und die Ansicht nachgezogen.
/// </summary>
internal sealed class Bausteinpflege(
    Feldsitzung sitzung,
    Feldbuehne buehne,
    Schliessen schliessen,
    Nachzug nachzug,
    Bausteinquellen quellen,
    Feldeinstellungen einstellungen)
{
    /// <summary>Die Tasten, auf denen ein Eintrag liegt; bei Zeichen zählt der Text der Taste.</summary>
    public IReadOnlyList<Kuerzel> TastenVon(IEintrag eintrag)
    {
        var tafel = sitzung.Bestand.Tasten;

        if (eintrag is Baustein baustein)
        {
            return tafel.TastenFuer(baustein.Schluessel).ToList();
        }

        return tafel.Alle
            .Where(t => sitzung.Bestand.Finde(t.Value) is { Herkunft: Herkunft.Text } text
                && quellen.Inhalt.Lies(text) is { Ok: true } gelesen && gelesen.Wert == Zeichen(eintrag))
            .Select(t => t.Key)
            .ToList();
    }

    public void Belege(Kuerzel kuerzel, IEintrag eintrag)
    {
        // Eine Texttaste ist selbst die Belegung: sie zieht samt Angaben und Favorit um. Ein Baustein oder
        // Zeichen bekommt die Taste dazu.
        var meldung = $"Strg+{kuerzel} gehört jetzt „{Benennung(eintrag)}“.";

        if (eintrag is Baustein { Herkunft: Herkunft.Text } && TastenVon(eintrag) is [var alt, ..])
        {
            // Auf sich selbst gelegt ändert sich nichts: weder Datei noch Favorit.
            var verlegt = alt == kuerzel ? Ergebnis<string>.Gut(meldung) : quellen.Ablage.Verlege(alt, kuerzel);

            if (verlegt.Ok && alt != kuerzel)
            {
                Vergiss(kuerzel); // was dort lag, gibt es nicht mehr
                nachzug.Anheften.Ziehe(Baustein.Textschluessel(alt), Baustein.Textschluessel(kuerzel));
            }

            Uebernimm(verlegt, meldung);
            return;
        }

        var inhalt = eintrag is Baustein baustein
            ? new Tasteninhalt(baustein.Schluessel, null)
            : new Tasteninhalt(null, Zeichen(eintrag));

        // Liegt genau das schon dort, wird nicht geschrieben: die Angaben und der Favorit einer Texttaste blieben
        // sonst auf der Strecke. Verglichen wird mit dem jetzigen Stand, die Datei kann sich bei offenem Feld ändern.
        sitzung.Bestand = quellen.Verzeichnis.Lies();

        if (LiegtSchon(kuerzel, inhalt))
        {
            Uebernimm(Ergebnis<string>.Gut(meldung), meldung);
            return;
        }

        var belegt = quellen.Ablage.Belege(kuerzel, inhalt);

        if (belegt.Ok)
        {
            Vergiss(kuerzel);
        }

        Uebernimm(belegt, meldung);
    }

    public void Loese(IReadOnlyList<Kuerzel> tasten)
    {
        if (tasten.Count > 0)
        {
            var namen = string.Join(", ", tasten.Select(t => "Strg+" + t));
            var geloest = quellen.Ablage.Loese(tasten);

            if (geloest.Ok)
            {
                foreach (var kuerzel in tasten)
                {
                    Vergiss(kuerzel);
                }
            }

            Uebernimm(geloest, $"{namen} ist wieder frei.");
        }
    }

    /// <returns>Der Baustein mit den neuen Angaben; null, wenn nicht gespeichert wurde.</returns>
    public Baustein? Aendere(Baustein baustein, Angaben angaben) =>
        Uebernimm(quellen.Ablage.Stelle(baustein.Schluessel, angaben), null)
            ? sitzung.Bestand.Finde(baustein.Schluessel)
            : null;

    /// <summary>Legt einen Baustein bzw. einen Ablauf an.</summary>
    /// <param name="ablauf">Ob es ein Ablauf wird.</param>
    /// <param name="name">Sein Name; ist er vergeben, hängt eine Zahl daran.</param>
    /// <param name="nahe">In dessen Sammlung er kommt; ohne ihn in die eigene.</param>
    /// <param name="text">Sein Inhalt.</param>
    /// <returns>Der Schlüssel des neuen Eintrags; ein Fehler geht an den Aufrufer, gemeldet ist er nicht.</returns>
    public Ergebnis<string> LegeAn(bool ablauf, string name, Baustein? nahe, string text)
    {
        var angelegt = ablauf
            ? quellen.Ablage.LegeAnAblauf(name, nahe, text)
            : quellen.Ablage.LegeAn(name, nahe, text);

        if (angelegt.Ok)
        {
            Erneuere();
        }

        return angelegt;
    }

    /// <summary>Öffnet die Datei dahinter im eingestellten Programm und schließt das Feld.</summary>
    /// <returns>Warum das nicht ging; nichts, wenn das Programm startet. Gemeldet ist es dann nicht.</returns>
    public string? BearbeiteAussen(Baustein baustein) => Oeffne(quellen.Ablage.Datei(baustein), quellen.Editor.Oeffne);

    public void OeffneOrdner()
    {
        if (Oeffne(Ergebnis<string>.Gut(quellen.Ablage.Ordner), quellen.Editor.OeffneOrdner) is { } fehler)
        {
            buehne.Melde(fehler);
        }
    }

    private string? Oeffne(Ergebnis<string> pfad, Func<string, bool> oeffne)
    {
        if (!pfad.Ok)
        {
            return pfad.Fehler;
        }

        if (!oeffne(pfad.Wert))
        {
            return "Das Programm zum Öffnen startet nicht (siehe „editor“).";
        }

        schliessen.Ausfuehren(); // das Programm mit dem Editor soll die Tasten bekommen
        return null;
    }

    private bool Uebernimm(Ergebnis<string> ergebnis, string? meldung)
    {
        if (!ergebnis.Ok)
        {
            buehne.Melde(ergebnis.Fehler);
            return false;
        }

        Erneuere(meldung);
        return true;
    }

    /// <summary>Nach geschriebenen Bausteinen: Bestand und Ansichten neu, ohne Blatt.</summary>
    public void Erneuere(string? meldung = null)
    {
        sitzung.Bestand = quellen.Verzeichnis.Lies();
        sitzung.Blatt = null;
        sitzung.Meldung = meldung;

        if (einstellungen.Bausteine)
        {
            buehne.BaueNeu();
            nachzug.Suchen.Erneuere();
        }
    }

    // Der Favorit einer Texttaste verfällt mit ihr: der nächste Text dort erbt ihn nicht.
    private void Vergiss(Kuerzel kuerzel) => nachzug.Anheften.Ziehe(Baustein.Textschluessel(kuerzel), null);

    private bool LiegtSchon(Kuerzel kuerzel, Tasteninhalt inhalt) => inhalt.Baustein is { } schluessel
        ? sitzung.Bestand.Tasten.Finde(kuerzel, Kuerzelmodus.Alle) == schluessel
        : sitzung.Bestand.Finde(Baustein.Textschluessel(kuerzel)) is { } text
            && quellen.Inhalt.Lies(text) is { Ok: true } gelesen && gelesen.Wert == inhalt.Text;

    // Texttasten tragen keinen eigenen Namen: dann steht der Text selbst da.
    private static string Benennung(IEintrag eintrag) =>
        eintrag is Baustein { Herkunft: Herkunft.Text } text ? text.Auszug : eintrag.Name;

    private string Zeichen(IEintrag eintrag) => eintrag is Emoji emoji ? sitzung.Verlauf.Fassung(emoji) : eintrag.Name;
}
