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
    Stopp,
    FreigabeEntziehen,
    Umbenennen,
    Oeffnen,
}

public sealed record Menuepunkt(Menuewahl Wahl, string Text);

/// <summary>Was das Zahnrad eines Ablaufs zusätzlich zeigt.</summary>
/// <param name="Stopp">Welche Taste ihn gerade stoppt.</param>
/// <param name="Freigegeben">Ob es eine Freigabe zum Zurücknehmen gibt.</param>
public sealed record Ablaufpunkte(Stoppart Stopp, bool Freigegeben);

/// <summary>Das Zahnrad eines Eintrags.</summary>
public sealed record Menue(IEintrag Eintrag, IReadOnlyList<Menuepunkt> Punkte) : Blatt
{
    public int Index { get; init; }

    public Menuepunkt Gewaehlt => Punkte[Math.Clamp(Index, 0, Punkte.Count - 1)];

    public Menue Bewege(int schritt) => this with { Index = ((Index + schritt) % Punkte.Count + Punkte.Count) % Punkte.Count };

    /// <summary>
    /// Bausteine haben alle Punkte; andere Einträge (Emojis, Zeichen) lassen sich belegen und anheften.
    /// <paramref name="aussen"/> sagt, warum „Text bearbeiten“ nicht im Feld geschieht. Nur wo der Editor geht, gibt
    /// es den Punkt „Öffnen“, der <paramref name="aussenGewaehlt"/> („extern öffnen“) zeigt.
    /// </summary>
    public static Menue Fuer(
        IEintrag eintrag, bool belegt, bool favorit, Ablaufpunkte? ablauf = null, Aussengrund? aussen = null,
        bool aussenGewaehlt = false)
    {
        var baustein = eintrag as Baustein;
        var punkte = new List<Menuepunkt> { new(Menuewahl.TasteLegen, "Auf eine Taste legen …") };

        if (belegt)
        {
            punkte.Add(new(Menuewahl.TasteLoesen, "Taste lösen   (Entf)"));
        }

        if (ablauf is not null)
        {
            punkte.AddRange(FuerAblauf(ablauf, aussen, aussenGewaehlt));
        }
        else if (baustein is not null)
        {
            var angaben = baustein.Angaben;
            punkte.Add(Bearbeitenpunkt(aussen));

            if (Umbenennbar(baustein))
            {
                punkte.Add(Umbenennpunkt);
            }

            punkte.Add(new(Menuewahl.Vorschau, "Vorschau"));

            if (aussen is null)
            {
                punkte.Add(Oeffnenpunkt(aussenGewaehlt));
            }

            punkte.Add(new(Menuewahl.Art, $"Einfügen als ‹ {Artname(angaben.Einfuegen)} ›"));
            punkte.Add(new(Menuewahl.Sofort, "Ohne Vorschau einsetzen: " + (angaben.Sofort ? "an" : "aus")));
            punkte.Add(new(Menuewahl.Danach, $"Danach ‹ {Danachname(angaben.Danach)} ›"));
        }

        punkte.Add(new(Menuewahl.Favorit, "Favorit: " + (favorit ? "an" : "aus")));
        return new Menue(eintrag, punkte);
    }

    /// <summary>
    /// Nur was im Datenordner einen eigenen Namen hat: Dateien, Abläufe und Verweise. Vorlagen gehören zum
    /// Programm, eine Texttaste heißt nach ihrer Taste.
    /// </summary>
    public static bool Umbenennbar(Baustein baustein) =>
        baustein.Herkunft is Herkunft.Datei or Herkunft.Ablauf or Herkunft.Verweis;

    private static Menuepunkt Umbenennpunkt => new(Menuewahl.Umbenennen, "Umbenennen   (U)");

    // Der Weg zurück, wenn „extern öffnen“ gewählt ist: die Wahl gilt für alle Einträge.
    private static Menuepunkt Oeffnenpunkt(bool aussenGewaehlt) =>
        new(Menuewahl.Oeffnen, $"Öffnen ‹ {(aussenGewaehlt ? "außen" : "im Feld")} ›");

    // Geht der Text nach außen, steht schon hier, warum.
    private static Menuepunkt Bearbeitenpunkt(Aussengrund? aussen) => new(
        Menuewahl.Bearbeiten,
        aussen is { } grund ? $"Text bearbeiten ↗ {grund.Kurz()}   (E)" : "Text bearbeiten   (E)");

    // Ein Ablauf hat weder Einfügeart noch „ohne Vorschau“: vor dem ersten Lauf wird er immer gezeigt.
    private static IEnumerable<Menuepunkt> FuerAblauf(Ablaufpunkte ablauf, Aussengrund? aussen, bool aussenGewaehlt)
    {
        yield return new(Menuewahl.Vorschau, "Ansehen (alle Schritte)");
        yield return Bearbeitenpunkt(aussen);
        yield return Umbenennpunkt;

        if (aussen is null)
        {
            yield return Oeffnenpunkt(aussenGewaehlt);
        }

        yield return new(Menuewahl.Stopp, $"Stopp ‹ {(ablauf.Stopp == Stoppart.Esc ? "nur Esc" : "jede Taste")} ›");

        if (ablauf.Freigegeben)
        {
            yield return new(Menuewahl.FreigabeEntziehen, "Freigabe zurücknehmen");
        }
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
