using EmojiFeld.Kern;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Anwendung;

/// <summary>Das Tastenbild: ansehen, einsetzen, lösen, belegen.</summary>
internal sealed class Tastenbedienung(
    Feldsitzung sitzung,
    Feldbuehne buehne,
    BausteinEinsetzen einsetzen,
    Bausteinpflege pflege,
    ITastenbelegung belegung,
    Feldeinstellungen einstellungen)
{
    public void Oeffne(bool gehalten) => buehne.Zeige(Bild(Tastenbildmodus.Zeigen) with { Gehalten = gehalten });

    /// <summary>Wartet auf die Taste für diesen Eintrag.</summary>
    public void Belege(IEintrag eintrag) => buehne.Zeige(Bild(Tastenbildmodus.Belegen) with { Eintrag = eintrag });

    public void Wende(Tastenbild bild, Deutung deutung)
    {
        switch (deutung.Befehl)
        {
            case Tastenbefehl.BlattZurueck when bild.Frage is not null:
                buehne.Zeige(bild with { Frage = null });
                break;
            case Tastenbefehl.BlattZurueck:
                buehne.Raeume();
                break;
            case Tastenbefehl.Einsetzen when bild is { Frage: { } frage, Eintrag: { } eintrag }:
                pflege.Belege(frage.Kuerzel, eintrag);
                break;
            case Tastenbefehl.TasteGewaehlt when deutung.Kuerzel is { } kuerzel && bild.Frage is null:
                Lege(bild, kuerzel);
                break;
        }
    }

    public void Klick(Tastenbild bild, Platz platz)
    {
        switch (platz.Art)
        {
            case Zielart.Einsetzen when bild is { Frage: { } frage, Eintrag: { } eintrag }:
                pflege.Belege(frage.Kuerzel, eintrag);
                break;
            case Zielart.Zurueck when platz.Index == 1: // „Nein“ bei einer Rückfrage
                buehne.Zeige(bild with { Frage = null });
                break;
            case Zielart.Zurueck:
                buehne.Raeume();
                break;
            case Zielart.Loesen:
                var modus = bild.Modus == Tastenbildmodus.Loesen ? Tastenbildmodus.Zeigen : Tastenbildmodus.Loesen;
                buehne.Zeige(bild with { Modus = modus });
                break;
            case Zielart.Kappe when bild.Frage is null && Name(platz.Index) is { Length: > 0 } taste:
                KlickAufKappe(bild, new Kuerzel(taste, sitzung.Spur.Haltung.Umschalt));
                break;
        }
    }

    private Tastenbild Bild(Tastenbildmodus modus) =>
        Tastenbild.Baue(sitzung.Bestand, einstellungen.Kuerzel, Name, modus);

    private string Name(int code) => Tastennamen.Fest(code) ?? belegung.Grundzeichen(code);

    private void KlickAufKappe(Tastenbild bild, Kuerzel kuerzel)
    {
        if (bild.Modus == Tastenbildmodus.Belegen)
        {
            Lege(bild, kuerzel);
        }
        else if (sitzung.Bestand.Tasten.Finde(kuerzel, einstellungen.Kuerzel) is { } schluessel)
        {
            if (bild.Modus == Tastenbildmodus.Loesen)
            {
                pflege.Loese([kuerzel]);
                buehne.Zeige(Bild(Tastenbildmodus.Loesen));
            }
            else
            {
                einsetzen.Ausfuehren(schluessel);
            }
        }
    }

    // Eine freie, unbedenkliche Taste wird gleich belegt, sonst fragt das Bild zurück.
    private void Lege(Tastenbild bild, Kuerzel kuerzel)
    {
        if (bild.Eintrag is not { } eintrag)
        {
            return;
        }

        if (Kuerzelregeln.IstReserviert(kuerzel))
        {
            buehne.Zeige(bild with { Hinweis = $"Strg+{kuerzel} gehört dem Feld." });
            return;
        }

        var gruende = Bedenken(kuerzel, eintrag);

        if (gruende.Count == 0)
        {
            pflege.Belege(kuerzel, eintrag);
        }
        else
        {
            buehne.Zeige(bild with { Frage = new Rueckfrage(kuerzel, string.Join(' ', gruende) + " Trotzdem belegen?") });
        }
    }

    private List<string> Bedenken(Kuerzel kuerzel, IEintrag eintrag)
    {
        var gruende = new List<string>();

        if (Gehoert(kuerzel) is { } andere && andere.Schluessel != eintrag.Schluessel
            && !pflege.TastenVon(eintrag).Contains(kuerzel))
        {
            var name = andere is { Herkunft: Herkunft.Text } ? andere.Auszug : andere.Name;
            gruende.Add($"Strg+{kuerzel} gehört „{name}“.");
        }

        if (Kuerzelregeln.IstRiskant(kuerzel))
        {
            gruende.Add($"Strg+{kuerzel} brauchen Programme selbst.");
        }

        return gruende;
    }

    private Baustein? Gehoert(Kuerzel kuerzel) =>
        sitzung.Bestand.Tasten.Finde(kuerzel, Kuerzelmodus.Alle) is { } schluessel
            ? sitzung.Bestand.Finde(schluessel)
            : null;
}
