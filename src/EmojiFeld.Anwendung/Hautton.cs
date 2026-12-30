using EmojiFeld.Kern;

namespace EmojiFeld.Anwendung;

/// <summary>Zeigt die Hautton-Fassungen des gewählten Emojis; ohne solche wird es eingesetzt.</summary>
internal sealed class Hautton(Feldsitzung sitzung, Feldbuehne buehne, Einsetzen einsetzen)
{
    public void Ausfuehren()
    {
        if (sitzung.Auswahl is not { } auswahl)
        {
            return;
        }

        if (auswahl.Gewaehlt is not Emoji { Toene.Count: > 0 } eintrag)
        {
            einsetzen.Ausfuehren();
            return;
        }

        var fassungen = eintrag.Toene.Select(z => eintrag with { Zeichen = z, Basis = eintrag.Zeichen, Toene = [] }).ToList();
        var gemerkt = sitzung.Verlauf.Fassung(eintrag);
        var abschnitt = new Abschnitt("Hautton: " + eintrag.Name, "✋", fassungen, auswahl.Mass.Spalten);
        var ansicht = new Ansicht(Ansichtsart.Toene, [abschnitt]);
        buehne.Zeige(auswahl.MitSonder(ansicht, auswahl.Suche, fassungen.FindIndex(f => f.Zeichen == gemerkt)));
    }
}
