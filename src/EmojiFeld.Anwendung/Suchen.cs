using System.Text;
using EmojiFeld.Kern;

namespace EmojiFeld.Anwendung;

/// <summary>Tippen im offenen Feld. Das Getippte bleibt im Speicher und verfällt mit dem Feld.</summary>
internal sealed class Suchen(Feldsitzung sitzung, Feldbuehne buehne, int meisteTreffer)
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

    private void Zeige(Auswahl auswahl, string suche)
    {
        var treffer = sitzung.Suchindex.Finde(suche, sitzung.Verlauf, meisteTreffer);
        var kaomoji = sitzung.Katalog.Kaomoji.SelectMany(k => k.Emojis).Select(e => e.Zeichen).ToHashSet();

        Abschnitt[] abschnitte =
        [
            new("Treffer", "🔍", treffer.Where(t => !kaomoji.Contains(t.Zeichen)).ToList(), auswahl.Mass.Spalten),
            new("Kaomoji", "😀", treffer.Where(t => kaomoji.Contains(t.Zeichen)).ToList(), Ansichtenbau.KaomojiSpalten),
        ];

        var ansicht = new Ansicht(Ansichtsart.Suche, abschnitte.Where(a => a.Eintraege.Count > 0).ToList());
        buehne.Zeige(auswahl.MitSonder(ansicht, suche));
    }
}
