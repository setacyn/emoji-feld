using EmojiFeld.Kern;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Anwendung;

/// <summary>Heftet den gewählten Eintrag als Favoriten an oder löst ihn.</summary>
internal sealed class Anheften(Feldsitzung sitzung, Feldbuehne buehne, IVerlaufspeicher speicher)
{
    public void Ausfuehren()
    {
        if (sitzung.Auswahl?.Gewaehlt is { } eintrag and not Aktion)
        {
            Ausfuehren(eintrag);
        }
    }

    public void Ausfuehren(IEintrag eintrag)
    {
        if (sitzung.Auswahl is { } auswahl)
        {
            sitzung.Verlauf = sitzung.Verlauf.Hefte(eintrag.Schluessel);
            speicher.Speichere(sitzung.Verlauf);
            buehne.Uebernimm(auswahl);
        }
    }
}
