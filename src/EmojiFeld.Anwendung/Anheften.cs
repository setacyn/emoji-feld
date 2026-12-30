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

    /// <summary>Zieht den Favoriten eines Eintrags auf seinen neuen Schlüssel; ohne einen verfällt er.</summary>
    public void Ziehe(string von, string? nach)
    {
        var verlauf = sitzung.Verlauf.Umgezogen(von, nach);

        if (verlauf != sitzung.Verlauf)
        {
            sitzung.Verlauf = verlauf;
            speicher.Speichere(verlauf);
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
