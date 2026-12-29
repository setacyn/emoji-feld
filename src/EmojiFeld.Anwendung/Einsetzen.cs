using EmojiFeld.Kern;

namespace EmojiFeld.Anwendung;

/// <summary>Setzt den gewählten Eintrag ein und merkt ihn sich; das Feld bleibt offen.</summary>
internal sealed class Einsetzen(Feldsitzung sitzung, Feldbuehne buehne, ITextziel textziel, IVerlaufspeicher speicher)
{
    public void Ausfuehren()
    {
        if (sitzung.Auswahl is not { Gewaehlt: { } eintrag } auswahl)
        {
            return;
        }

        var text = sitzung.Verlauf.Fassung(eintrag);
        textziel.Einsetzen(text);
        sitzung.Verlauf = sitzung.Verlauf.Benutzt(eintrag.Schluessel);

        if (eintrag.Basis is { } basis)
        {
            sitzung.Verlauf = sitzung.Verlauf.MitTon(basis, eintrag.Zeichen);
        }

        speicher.Speichere(sitzung.Verlauf);

        buehne.Uebernimm(auswahl.Sonder?.Art == Ansichtsart.Toene ? auswahl.OhneSonder() : auswahl);
    }
}
