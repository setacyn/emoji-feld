using EmojiFeld.Kern;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Anwendung;

/// <summary>Was die Bausteine ändert: Tasten, Angaben, neue Einträge, der Weg zum Editor.</summary>
internal sealed record Bausteinquellen(
    IBausteinverzeichnis Verzeichnis, IBausteininhalt Inhalt, IBausteinablage Ablage, IEditor Editor);

/// <summary>
/// Speichern und Öffnen. Nach jeder Änderung wird der Bestand neu gelesen und die Ansicht nachgezogen.
/// </summary>
internal sealed class Bausteinpflege(
    Feldsitzung sitzung,
    Feldbuehne buehne,
    Schliessen schliessen,
    Suchen suchen,
    Bausteinquellen quellen,
    Feldeinstellungen einstellungen)
{
    private const string NeuerName = "Neuer Baustein";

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
        // Eine Texttaste ist selbst die Belegung: sie zieht samt Angaben um. Ein Baustein oder Zeichen
        // bekommt die Taste dazu.
        var ergebnis = eintrag is Baustein { Herkunft: Herkunft.Text } && TastenVon(eintrag) is [var alt, ..]
            ? quellen.Ablage.Verlege(alt, kuerzel)
            : quellen.Ablage.Belege(kuerzel, eintrag is Baustein baustein
                ? new Tasteninhalt(baustein.Schluessel, null)
                : new Tasteninhalt(null, Zeichen(eintrag)));

        Uebernimm(ergebnis, $"Strg+{kuerzel} gehört jetzt „{Benennung(eintrag)}“.");
    }

    public void Loese(IReadOnlyList<Kuerzel> tasten)
    {
        if (tasten.Count > 0)
        {
            var namen = string.Join(", ", tasten.Select(t => "Strg+" + t));
            Uebernimm(quellen.Ablage.Loese(tasten), $"{namen} ist wieder frei.");
        }
    }

    /// <returns>Der Baustein mit den neuen Angaben; null, wenn nicht gespeichert wurde.</returns>
    public Baustein? Aendere(Baustein baustein, Angaben angaben) =>
        Uebernimm(quellen.Ablage.Stelle(baustein.Schluessel, angaben), null)
            ? sitzung.Bestand.Finde(baustein.Schluessel)
            : null;

    /// <summary>Legt einen Baustein an; der Name ist das Gesuchte, sonst „Neuer Baustein“.</summary>
    public Baustein? Neu()
    {
        if (sitzung.Auswahl is not { } auswahl)
        {
            return null;
        }

        var name = auswahl.Suche.Trim().Length > 0 ? auswahl.Suche.Trim() : NeuerName;
        var angelegt = quellen.Ablage.LegeAn(name, auswahl.Gewaehlt as Baustein);
        return Uebernimm(angelegt, null) ? sitzung.Bestand.Finde(angelegt.Wert!) : null;
    }

    public void Bearbeite(Baustein baustein) => Oeffne(quellen.Ablage.Datei(baustein), quellen.Editor.Oeffne);

    public void OeffneOrdner() =>
        Oeffne(Ergebnis<string>.Gut(quellen.Ablage.Ordner), quellen.Editor.OeffneOrdner);

    private void Oeffne(Ergebnis<string> pfad, Func<string, bool> oeffne)
    {
        if (!pfad.Ok)
        {
            buehne.Melde(pfad.Fehler);
        }
        else if (oeffne(pfad.Wert))
        {
            schliessen.Ausfuehren(); // das Programm mit dem Editor soll die Tasten bekommen
        }
        else
        {
            buehne.Melde("Das Programm zum Öffnen startet nicht (siehe „editor“).");
        }
    }

    private bool Uebernimm(Ergebnis<string> ergebnis, string? meldung)
    {
        if (!ergebnis.Ok)
        {
            buehne.Melde(ergebnis.Fehler);
            return false;
        }

        sitzung.Bestand = quellen.Verzeichnis.Lies();
        sitzung.Blatt = null;
        sitzung.Meldung = meldung;

        if (einstellungen.Bausteine)
        {
            buehne.BaueNeu();
            suchen.Erneuere();
        }

        return true;
    }

    // Texttasten tragen keinen eigenen Namen: dann steht der Text selbst da.
    private static string Benennung(IEintrag eintrag) =>
        eintrag is Baustein { Herkunft: Herkunft.Text } text ? text.Auszug : eintrag.Name;

    private string Zeichen(IEintrag eintrag) => eintrag is Emoji emoji ? sitzung.Verlauf.Fassung(emoji) : eintrag.Name;
}
