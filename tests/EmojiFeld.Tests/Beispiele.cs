using EmojiFeld.Kern;

namespace EmojiFeld.Tests;

internal static class Beispiele
{
    public static readonly Rastermass Klein = new(3, 2);

    /// <summary>Zwei Emoji-Kategorien (e0…e7, f0, f1), Symbole s0…s1, Kaomoji k0…k3. e1 hat Hauttöne.</summary>
    public static Katalog Katalog() => new(
        [Kategorie("Erste", "e", 8), Kategorie("Zweite", "f", 2)],
        [Kategorie("Zeichen", "s", 2)],
        [Kategorie("Gesichter", "k", 4)]);

    public static Kategorie Kategorie(string name, string kuerzel, int anzahl) => new(
        name,
        kuerzel,
        Enumerable.Range(0, anzahl)
            .Select(i => new Emoji(kuerzel + i, $"{name} {i}") { Toene = kuerzel + i == "e1" ? ["e1", "e1-hell", "e1-dunkel"] : [] })
            .ToList());

    public static Auswahl Offen(Verlauf? verlauf = null) =>
        Auswahl.Oeffne(Ansichtenbau.Baue(Katalog(), verlauf ?? Verlauf.Leer, Klein, 3, 500, haeufigZeilen: 0), Klein);

    public static Verlauf Benutzt(params string[] zeichen) =>
        zeichen.Aggregate(Verlauf.Leer, (v, z) => v.Benutzt(z));
}
