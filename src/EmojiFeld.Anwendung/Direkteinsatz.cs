using EmojiFeld.Kern.Ablaeufe;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Anwendung;

/// <summary>Was „einsetzen &lt;Name&gt;“ getan hat.</summary>
public enum Einsetzausgang
{
    Eingesetzt,
    Laeuft,
    Vorschau,
    Gestoppt,

    /// <summary>Gleich nach einem Abbruch startet nichts.</summary>
    Verworfen,
    KeinTextfeld,
    Passwortfeld,
    Unbekannt,
    Mehrdeutig,

    /// <summary>Es gibt ihn, aber er lässt sich nicht lesen.</summary>
    Unlesbar,

    /// <summary>Im Feld wird gerade ein Titel geschrieben.</summary>
    TitelOffen,

    /// <summary>Der Editor des Feldes ist offen.</summary>
    EditorOffen,
}

/// <summary>
/// Ein Baustein oder Ablauf beim Namen, etwa für die Taste einer Maus: verhält sich wie die belegte Strg-Taste.
/// Ein Ablauf ohne Freigabe wird nur gezeigt.
/// </summary>
internal sealed class Direkteinsatz(
    Feldsitzung sitzung,
    IBausteinverzeichnis verzeichnis,
    BausteinEinsetzen einsetzen,
    Ablaufbedienung ablaeufe,
    Umschalten umschalten)
{
    public Einsetzausgang Ausfuehren(string name)
    {
        if (ablaeufe.Lauf.Stoppe(Stoppgrund.Befehl))
        {
            return Einsetzausgang.Gestoppt;
        }

        if (ablaeufe.Lauf.KuerzlichGestoppt)
        {
            return Einsetzausgang.Verworfen;
        }

        if (!sitzung.Textfeld)
        {
            return Einsetzausgang.KeinTextfeld;
        }

        if (sitzung.Passwort)
        {
            return Einsetzausgang.Passwortfeld;
        }

        if (sitzung.Blatt is Titelblatt)
        {
            return Einsetzausgang.TitelOffen;
        }

        if (sitzung.Blatt is Editorblatt)
        {
            return Einsetzausgang.EditorOffen;
        }

        sitzung.Bestand = verzeichnis.Lies();
        var treffer = Finde(name);
        return treffer.Count == 1
            ? Setze(treffer[0])
            : treffer.Count == 0 ? Einsetzausgang.Unbekannt : Einsetzausgang.Mehrdeutig;
    }

    private Einsetzausgang Setze(Baustein baustein)
    {
        var (fehler, vorschau) = einsetzen.Pruefe(baustein);

        if (fehler is not null)
        {
            return Einsetzausgang.Unlesbar;
        }

        ablaeufe.RaeumeMeldung();

        if (vorschau && !sitzung.Offen)
        {
            umschalten.Ausfuehren(); // eine Vorschau braucht das offene Feld
        }

        einsetzen.Ausfuehren(baustein.Schluessel);

        if (ablaeufe.Lauf.Aktiv)
        {
            return Einsetzausgang.Laeuft;
        }

        return sitzung.Blatt is null ? Einsetzausgang.Eingesetzt : Einsetzausgang.Vorschau;
    }

    // Der Schlüssel ist eindeutig; ein Name kann es mehrfach geben.
    private List<Baustein> Finde(string name) => sitzung.Bestand.Finde(name) is { } genau
        ? [genau]
        : sitzung.Bestand.Bausteine.Values
            .Where(b => string.Equals(b.Name, name, StringComparison.OrdinalIgnoreCase))
            .ToList();
}
