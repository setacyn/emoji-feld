namespace EmojiFeld.Kern.Bausteine;

/// <summary>Treffer unter den Bausteinen und ob sie vor den Emojis stehen sollen.</summary>
public sealed record Bausteintreffer(IReadOnlyList<Baustein> Treffer, bool Vorn);

/// <summary>Sucht in Name, Stichwörtern und Gruppe, nicht im Inhalt.</summary>
public static class Bausteinsuche
{
    /// <summary>Beginnt ein Wort eines Bausteins mit dem Getippten, stehen die Treffer vorn.</summary>
    public static Bausteintreffer Finde(IEnumerable<Baustein> bausteine, string suche)
    {
        var gesucht = Faltung.Von(suche);
        var treffer = new List<(Baustein Baustein, bool Wortanfang)>();

        foreach (var baustein in bausteine)
        {
            var texte = baustein.Angaben.Stichworte.Prepend(baustein.Kategorie).Prepend(baustein.Name)
                .Select(Faltung.Von)
                .ToList();
            var anfang = texte.Exists(t => t.StartsWith(gesucht, StringComparison.Ordinal)
                || t.Split(Faltung.Trenner, StringSplitOptions.RemoveEmptyEntries)
                    .Any(w => w.StartsWith(gesucht, StringComparison.Ordinal)));

            if (anfang || (gesucht.Length >= 3 && texte.Exists(t => t.Contains(gesucht, StringComparison.Ordinal))))
            {
                treffer.Add((baustein, anfang));
            }
        }

        return new Bausteintreffer(
            treffer.OrderByDescending(t => t.Wortanfang)
                .ThenBy(t => t.Baustein.Name, StringComparer.OrdinalIgnoreCase)
                .Select(t => t.Baustein)
                .ToList(),
            treffer.Exists(t => t.Wortanfang));
    }
}
