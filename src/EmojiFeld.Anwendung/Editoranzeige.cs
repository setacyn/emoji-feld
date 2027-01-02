using EmojiFeld.Kern;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Anwendung;

/// <summary>
/// Zeigt einen neuen Stand des Editors: der Entwurf geht in die Sitzung, der Cursor bzw. die gewählte Zeile bleibt
/// sichtbar.
/// </summary>
internal sealed class Editoranzeige(Feldsitzung sitzung, Feldbuehne buehne, IFeldzeichner zeichner)
{
    /// <summary>Mit <c>nurImWert</c> wurde allein in einem Wert der Liste geschrieben.</summary>
    public void Uebernimm(
        Editorblatt blatt, Entwurf entwurf, string? hinweis = null, double? spalte = null, bool nurImWert = false)
    {
        // Jedes andere Schreiben kann Zeilen verrücken. Gezählt wird hier, wo jede Änderung vorbeikommt: ein neuer Weg
        // gilt so von selbst als einer, der sie verrückt.
        if (!nurImWert && entwurf.Inhalt!.Puffer.HatGeschrieben(blatt.Entwurf.Inhalt!.Puffer))
        {
            sitzung.Zeilenfolge++;
        }

        var neu = blatt with { Entwurf = entwurf, Hinweis = hinweis, Spalte = spalte, FolgtCursor = true };
        sitzung.Entwurf = entwurf;
        buehne.Zeige(neu with { ErsteZeile = Erste(neu), Versatz = Versatz(neu) });
    }

    /// <summary>
    /// Wie <see cref="Uebernimm"/>, ohne zu rollen und ohne Hinweis: was unter dem Zeiger steht, bleibt dort.
    /// </summary>
    /// <returns>Das gezeigte Blatt.</returns>
    public Editorblatt UebernimmAnOrt(Editorblatt blatt, Entwurf entwurf)
    {
        var neu = blatt with { Entwurf = entwurf, Hinweis = null };
        sitzung.Entwurf = entwurf;
        buehne.Zeige(neu);
        return neu;
    }

    /// <summary>Die oberste gezeigte Zeile des Texts bzw. der Liste.</summary>
    public int Erste(Editorblatt blatt)
    {
        if (blatt.Entwurf.AlsListe)
        {
            var liste = blatt.Entwurf.Liste();
            return blatt.Erste(liste.Gewaehlt, sitzung.Mass.Listenzeilen, liste.Eintraege);
        }

        var puffer = blatt.Entwurf.Inhalt!.Puffer;
        var bild = zeichner.Setze(puffer.Text, blatt.Entwurf.Inhalt.Art == Herkunft.Ablauf);
        return blatt.Erste(bild.ZeileVon(puffer.Cursor), bild.Sichtbar, bild.Zeilen);
    }

    /// <summary>Wie weit der Wert der gewählten Zeile geschoben ist, solange in ihm geschrieben wird.</summary>
    public double Versatz(Editorblatt blatt)
    {
        if (!blatt.Entwurf.AlsListe || blatt.Entwurf.Liste() is not { ImWert: true, Zeile: { } zeile } liste)
        {
            return 0;
        }

        var puffer = blatt.Entwurf.Inhalt!.Puffer;
        var wert = zeile.Wert(puffer.Text);
        var cursor = Math.Clamp(puffer.Cursor - zeile.WertAnfang, 0, wert.Length);
        return Feldmass.Wertversatz(
            blatt.Versatz, zeichner.Wertbreite(wert, cursor), zeichner.Wertbreite(wert, wert.Length),
            sitzung.Mass.Wertfeld(zeile.Art, liste.Schritte).Breite - (2 * Feldmass.Wertrand));
    }
}
