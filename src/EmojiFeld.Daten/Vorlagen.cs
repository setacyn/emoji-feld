using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Daten;

/// <summary>
/// Die mitgelieferten Bausteine aus „daten/vorlagen.md“. Eine eigene Fassung ist eine Datei im Datenordner.
/// </summary>
internal static class Vorlagen
{
    private static readonly Lazy<IReadOnlyList<Quelleneintrag>> Gelesen = new(Lies);

    public static IReadOnlyList<Quelleneintrag> Alle => Gelesen.Value;

    // Die Marke nennt „Kennung | Name | Gruppe“.
    private static List<Quelleneintrag> Lies()
    {
        using var strom = typeof(Vorlagen).Assembly.GetManifestResourceStream("vorlagen.md")!;
        using var leser = new StreamReader(strom);
        var eintraege = new List<Quelleneintrag>();

        foreach (var teil in Sammlung.Lies(Textpruefung.Normalisiert(leser.ReadToEnd())))
        {
            var angaben = teil.Name!.Split('|', StringSplitOptions.TrimEntries);
            var baustein = new Baustein("vorlage:" + angaben[0], angaben[1], angaben[2], Herkunft.Vorlage);
            eintraege.Add(Quelleneintrag.Fest(baustein, teil.Text));
        }

        return eintraege;
    }
}
