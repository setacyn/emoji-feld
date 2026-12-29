namespace EmojiFeld.Anwendung;

/// <summary>Heftet den gewählten Eintrag als Favoriten an oder löst ihn.</summary>
internal sealed class Anheften(Feldsitzung sitzung, Feldbuehne buehne, IVerlaufspeicher speicher)
{
    public void Ausfuehren()
    {
        if (sitzung.Auswahl is not { Gewaehlt: { } eintrag } auswahl)
        {
            return;
        }

        sitzung.Verlauf = sitzung.Verlauf.Hefte(eintrag.Schluessel);
        speicher.Speichere(sitzung.Verlauf);
        buehne.Uebernimm(auswahl);
    }
}
