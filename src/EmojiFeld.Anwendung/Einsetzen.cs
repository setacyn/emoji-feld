using EmojiFeld.Kern;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Anwendung;

/// <summary>
/// Der gewählte Eintrag: ein Zeichen wird eingesetzt und gemerkt (das Feld bleibt offen), ein Baustein nach
/// seinen Regeln eingesetzt, eine Aktion ausgeführt.
/// </summary>
internal sealed class Einsetzen(
    Feldsitzung sitzung,
    Feldbuehne buehne,
    ITextziel textziel,
    IVerlaufspeicher speicher,
    BausteinEinsetzen bausteine,
    Action<Aktion> aktion)
{
    public void Ausfuehren()
    {
        switch (sitzung.Auswahl?.Gewaehlt)
        {
            case Emoji eintrag:
                Zeichen(sitzung.Auswahl, eintrag);
                break;
            case Baustein baustein:
                bausteine.Ausfuehren(baustein.Schluessel);
                break;
            case Aktion gewaehlt:
                aktion(gewaehlt);
                break;
        }
    }

    private void Zeichen(Auswahl auswahl, Emoji eintrag)
    {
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
