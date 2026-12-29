using System.Text;

namespace EmojiFeld.Kern;

/// <summary>
/// Sucht in Namen und Stichwörtern (deutsch, englisch, eigene). Umlaute dürfen als ae, oe, ue getippt
/// werden; Groß und Klein zählt nicht.
/// </summary>
public sealed class Suchindex
{
    private static readonly char[] Trenner = [' ', '-', ':', ',', '(', ')', '/', '.', '„', '“'];

    private readonly List<Eintrag> _eintraege;

    public Suchindex(Katalog katalog)
    {
        _eintraege = katalog.Alle
            .Select(e => new Eintrag(
                e,
                e.Eigene.Select(Falte).ToArray(),
                Falte(e.Name),
                Worte([e.Name]),
                e.Woerter.Select(Falte).ToArray(),
                Worte(e.Woerter)))
            .ToList();
    }

    /// <summary>
    /// Die besten zuerst; bei gleicher Güte das häufiger benutzte, dann das geläufigere, sonst die
    /// Katalogreihenfolge.
    /// </summary>
    public IReadOnlyList<Emoji> Finde(string suche, Verlauf verlauf, int hoechstens)
    {
        var gesucht = Falte(suche);

        if (gesucht.Length == 0)
        {
            return [];
        }

        return _eintraege
            .Select(e => (e.Emoji, Benutzt: verlauf.Zaehler.GetValueOrDefault(e.Emoji.Schluessel), Guete: Guete(e, gesucht)))
            .Where(t => t.Guete < int.MaxValue)
            .OrderBy(t => Vorgezogen(t.Guete, t.Benutzt > 0 || t.Emoji.Rang < int.MaxValue))
            .ThenByDescending(t => t.Benutzt)
            .ThenBy(t => t.Emoji.Rang)
            .Take(hoechstens)
            .Select(t => t.Emoji)
            .ToList();
    }

    public static string Falte(string text)
    {
        var ergebnis = new StringBuilder(text.Length);

        foreach (var zeichen in text.ToLowerInvariant())
        {
            _ = zeichen switch
            {
                'ä' => ergebnis.Append("ae"),
                'ö' => ergebnis.Append("oe"),
                'ü' => ergebnis.Append("ue"),
                'ß' => ergebnis.Append("ss"),
                'é' or 'è' or 'ê' => ergebnis.Append('e'),
                'á' or 'à' or 'â' => ergebnis.Append('a'),
                _ => ergebnis.Append(zeichen),
            };
        }

        return ergebnis.ToString();
    }

    private static string[] Worte(IEnumerable<string> texte) =>
        texte.SelectMany(t => Falte(t).Split(Trenner, StringSplitOptions.RemoveEmptyEntries)).ToArray();

    // Ein benutztes oder geläufiges Emoji, dessen Name passt, kommt gleich nach den eigenen Namen: so steht
    // bei „herz“ das rote Herz vor der Spielkartenfarbe, die genau „Herz“ heißt.
    private static int Vorgezogen(int guete, bool vertraut) => vertraut && guete is >= 1 and <= 3 ? 1 : guete * 2;

    // Kleiner ist besser. Mitten im Wort wird erst ab drei Zeichen gesucht, sonst trifft alles.
    private static int Guete(Eintrag eintrag, string gesucht)
    {
        bool Beginnt(string s) => s.StartsWith(gesucht, StringComparison.Ordinal);
        bool Enthaelt(string s) => s.Contains(gesucht, StringComparison.Ordinal);

        if (Array.Exists(eintrag.Eigene, Beginnt))
        {
            return 0;
        }

        if (Beginnt(eintrag.Name))
        {
            return eintrag.Name == gesucht ? 1 : 2;
        }

        if (Array.Exists(eintrag.Namensworte, w => w == gesucht) || Array.Exists(eintrag.Woerter, w => w == gesucht))
        {
            return 3;
        }

        if (Array.Exists(eintrag.Namensworte, Beginnt))
        {
            return 4;
        }

        if (Array.Exists(eintrag.Stichworte, Beginnt))
        {
            return 5;
        }

        return gesucht.Length >= 3 && (Enthaelt(eintrag.Name) || Array.Exists(eintrag.Woerter, Enthaelt))
            ? 6
            : int.MaxValue;
    }

    private sealed record Eintrag(
        Emoji Emoji, string[] Eigene, string Name, string[] Namensworte, string[] Woerter, string[] Stichworte);
}
