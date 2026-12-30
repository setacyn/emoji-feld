namespace EmojiFeld.Kern.Bausteine;

/// <summary>Die Ansicht „Bausteine“ (eine Spalte) und die Bausteine unter den Favoriten.</summary>
public static class Bausteinansicht
{
    private const string Vorlagen = "Vorlagen";
    private const string Prompts = "Prompts";

    /// <summary>
    /// Belegtes zuerst, dann die eigenen Gruppen, die Vorlagen und die zwei Aktionen. Die mitgelieferten
    /// Prompts stehen als Gruppe bei den eigenen, hinter den eigenen Einträgen gleichen Namens.
    /// </summary>
    public static Ansicht Baue(Bausteinbestand bestand, Kuerzelmodus modus, bool mitAblaeufen = false)
    {
        var alle = Bausteine(bestand, modus).ToList();
        var abschnitte = new List<Abschnitt>();

        void Fuege(string titel, string sinnbild, IEnumerable<IEintrag> eintraege)
        {
            var liste = eintraege.ToList();

            if (liste.Count > 0)
            {
                abschnitte.Add(new Abschnitt(titel, sinnbild, liste, 1));
            }
        }

        Fuege("Belegt", "⌨", alle.Where(b => b.Taste is not null)
            .OrderBy(b => b.Taste!.Value.Taste, StringComparer.Ordinal));

        static bool IstPrompt(Baustein b) => b.Herkunft == Herkunft.Vorlage && b.Kategorie == Prompts;

        foreach (var gruppe in alle
            .Where(b => b.Herkunft is Herkunft.Datei or Herkunft.Verweis or Herkunft.Ablauf)
            .Concat(alle.Where(IstPrompt))
            .GroupBy(b => b.Kategorie.Length == 0 ? "Eigene" : b.Kategorie, StringComparer.Ordinal))
        {
            Fuege(gruppe.Key, "📁", gruppe);
        }

        Fuege(Vorlagen, "★", alle.Where(b => b.Herkunft == Herkunft.Vorlage && !IstPrompt(b)));
        Fuege(string.Empty, "＋", mitAblaeufen ? [Aktion.Neu, Aktion.NeuerAblauf, Aktion.Ordner] : [Aktion.Neu, Aktion.Ordner]);
        return new Ansicht(Ansichtsart.Bausteine, abschnitte);
    }

    /// <summary>Die angehefteten Bausteine in der Reihenfolge des Anheftens.</summary>
    public static Abschnitt? Favoriten(Bausteinbestand bestand, Kuerzelmodus modus, IEnumerable<string> favoriten)
    {
        var nach = Bausteine(bestand, modus).ToDictionary(b => b.Schluessel, StringComparer.Ordinal);
        var liste = favoriten.Select(f => nach.GetValueOrDefault(f)).OfType<IEintrag>().ToList();
        return liste.Count == 0 ? null : new Abschnitt("Favoriten: Bausteine", "📌", liste, 1);
    }

    /// <summary>Jeder Baustein mit der Taste, die gerade für ihn gilt.</summary>
    public static IEnumerable<Baustein> Bausteine(Bausteinbestand bestand, Kuerzelmodus modus)
    {
        var tasten = new Dictionary<string, Kuerzel>(StringComparer.Ordinal);

        foreach (var (kuerzel, schluessel) in bestand.Tasten.Alle)
        {
            if (bestand.Tasten.Finde(kuerzel, modus) is not null)
            {
                tasten.TryAdd(schluessel, kuerzel);
            }
        }

        return bestand.Bausteine.Values.Select(b =>
            b with { Taste = tasten.TryGetValue(b.Schluessel, out var kuerzel) ? kuerzel : null });
    }
}
