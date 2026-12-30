namespace EmojiFeld.Kern.Bausteine;

public enum Menuewahl
{
    TasteLegen,
    TasteLoesen,
    Bearbeiten,
    Vorschau,
    Art,
    Sofort,
    Danach,
    Favorit,
}

public sealed record Menuepunkt(Menuewahl Wahl, string Text);

/// <summary>Das Zahnrad eines Eintrags.</summary>
public sealed record Menue(IEintrag Eintrag, IReadOnlyList<Menuepunkt> Punkte) : Blatt
{
    public int Index { get; init; }

    public Menuepunkt Gewaehlt => Punkte[Math.Clamp(Index, 0, Punkte.Count - 1)];

    public Menue Bewege(int schritt) => this with { Index = ((Index + schritt) % Punkte.Count + Punkte.Count) % Punkte.Count };

    /// <summary>
    /// Bausteine haben alle Punkte; andere Einträge (Emojis, Zeichen) lassen sich belegen und anheften.
    /// </summary>
    public static Menue Fuer(IEintrag eintrag, bool belegt, bool favorit)
    {
        var baustein = eintrag as Baustein;
        var punkte = new List<Menuepunkt> { new(Menuewahl.TasteLegen, "Auf eine Taste legen …") };

        if (belegt)
        {
            punkte.Add(new(Menuewahl.TasteLoesen, "Taste lösen   (Entf)"));
        }

        if (baustein is not null)
        {
            var angaben = baustein.Angaben;
            punkte.Add(new(Menuewahl.Bearbeiten, "Text bearbeiten   (E)"));
            punkte.Add(new(Menuewahl.Vorschau, "Vorschau"));
            punkte.Add(new(Menuewahl.Art, $"Einfügen als ‹ {Artname(angaben.Einfuegen)} ›"));
            punkte.Add(new(Menuewahl.Sofort, "Ohne Vorschau einsetzen: " + (angaben.Sofort ? "an" : "aus")));
            punkte.Add(new(Menuewahl.Danach, $"Danach ‹ {Danachname(angaben.Danach)} ›"));
        }

        punkte.Add(new(Menuewahl.Favorit, "Favorit: " + (favorit ? "an" : "aus")));
        return new Menue(eintrag, punkte);
    }

    public static string Artname(Einfuegeart art) => art switch
    {
        Einfuegeart.Direkt => "direkt",
        Einfuegeart.WieEingefuegt => "wie eingefügt",
        Einfuegeart.EineZeile => "eine Zeile",
        _ => "automatisch",
    };

    private static string Danachname(Danach danach) => danach switch
    {
        Danach.Zu => "Feld zu",
        Danach.Offen => "Feld offen",
        _ => "wie eingestellt",
    };
}
