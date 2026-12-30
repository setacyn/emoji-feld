using System.Text;
using EmojiFeld.Kern;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Anwendung;

/// <summary>Tippen im offenen Feld. Das Getippte bleibt im Speicher und verfällt mit dem Feld.</summary>
internal sealed class Suchen(Feldsitzung sitzung, Feldbuehne buehne, Feldeinstellungen einstellungen)
{
    private const int LaengsteSuche = 40;

    public void Schreibe(string zeichen)
    {
        if (sitzung.Auswahl is { } auswahl && auswahl.Suche.Length < LaengsteSuche)
        {
            Zeige(auswahl, auswahl.Suche + zeichen);
        }
    }

    public void Loesche()
    {
        if (sitzung.Auswahl is not { Suche.Length: > 0 } auswahl)
        {
            return;
        }

        Rune.DecodeLastFromUtf16(auswahl.Suche, out _, out var laenge);
        var rest = auswahl.Suche[..^laenge];

        if (rest.Length == 0)
        {
            buehne.Zeige(auswahl.OhneSonder());
        }
        else
        {
            Zeige(auswahl, rest);
        }
    }

    // Vorn, wenn ein Wort damit beginnt, sonst hinter den Zeichen.
    private void FuegeBausteineEin(List<Abschnitt> abschnitte, string suche)
    {
        var bausteine = Bausteinsuche.Finde(Bausteinansicht.Bausteine(sitzung.Bestand, einstellungen.Kuerzel), suche);

        if (bausteine.Treffer.Count > 0)
        {
            var abschnitt = new Abschnitt("Bausteine", "📁", bausteine.Treffer, 1);
            abschnitte.Insert(bausteine.Vorn ? 0 : abschnitte.Count, abschnitt);
        }
    }

    /// <summary>
    /// Nach geänderten Bausteinen: die Treffer neu suchen. Sie halten sonst den alten Stand, und das Zahnrad
    /// schriebe ihn zurück. Die Auswahl bleibt auf demselben Eintrag.
    /// </summary>
    public void Erneuere()
    {
        if (sitzung.Auswahl is not { Sonder.Art: Ansichtsart.Suche } auswahl)
        {
            return;
        }

        var ansicht = Treffer(auswahl, auswahl.Suche);
        var gewaehlt = auswahl.Gewaehlt?.Schluessel;
        var index = Enumerable.Range(0, ansicht.Anzahl)
            .FirstOrDefault(i => ansicht.Eintrag(i)!.Schluessel == gewaehlt, auswahl.Index);
        buehne.Zeige(auswahl.MitSonder(ansicht, auswahl.Suche, index));
    }

    private void Zeige(Auswahl auswahl, string suche) =>
        buehne.Zeige(auswahl.MitSonder(Treffer(auswahl, suche), suche));

    private Ansicht Treffer(Auswahl auswahl, string suche)
    {
        var treffer = sitzung.Suchindex.Finde(suche, sitzung.Verlauf, einstellungen.TrefferAnzahl);
        var kaomoji = sitzung.Katalog.Kaomoji.SelectMany(k => k.Emojis).Select(e => e.Zeichen).ToHashSet();

        Abschnitt[] abschnitte =
        [
            new("Treffer", "🔍", treffer.Where(t => !kaomoji.Contains(t.Zeichen)).ToList(), auswahl.Mass.Spalten),
            new("Kaomoji", "😀", treffer.Where(t => kaomoji.Contains(t.Zeichen)).ToList(), Ansichtenbau.KaomojiSpalten),
        ];

        var gefunden = abschnitte.Where(a => a.Eintraege.Count > 0).ToList();

        if (einstellungen.Bausteine)
        {
            FuegeBausteineEin(gefunden, suche);
        }

        return new Ansicht(Ansichtsart.Suche, gefunden);
    }
}
