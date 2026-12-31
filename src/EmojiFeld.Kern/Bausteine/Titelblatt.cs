namespace EmojiFeld.Kern.Bausteine;

/// <summary>Wofür im Feld ein Titel geschrieben wird.</summary>
public enum Titelziel
{
    NeuerBaustein,
    NeuerAblauf,
    Umbenennen,
}

/// <summary>Was gerade benannt wird. Nichts davon ist gespeichert.</summary>
/// <param name="Ziel">Anlegen oder umbenennen.</param>
/// <param name="Bezug">
/// Beim Anlegen der Eintrag, in dessen Sammlung der neue kommt (ohne ihn in die eigene); beim Umbenennen der
/// Eintrag selbst.
/// </param>
/// <param name="Anfang">Was anfangs im Feld stand.</param>
public sealed record Entwurf(Titelziel Ziel, Baustein? Bezug, string Anfang)
{
    public Editierpuffer Titel { get; init; } = Editierpuffer.Markiert(Anfang);

    /// <summary>Nur ein geänderter Entwurf wird aufgehoben.</summary>
    public bool Geaendert => Titel.Text != Anfang;

    /// <summary>Wie ein neuer Eintrag ohne Titel heißt; beim Umbenennen nichts.</summary>
    public string Vorgabe => Ziel switch
    {
        Titelziel.NeuerBaustein => "Neuer Baustein",
        Titelziel.NeuerAblauf => "Neuer Ablauf",
        _ => string.Empty,
    };

    /// <summary>Der Titel ohne Leerraum am Rand; ist er leer, die Vorgabe.</summary>
    public string Name => Titel.Text.Trim() is { Length: > 0 } name ? name : Vorgabe;
}

/// <summary>Das Titelblatt zeigt einen Entwurf; er selbst liegt in der Sitzung und überlebt das Blatt.</summary>
public sealed record Titelblatt(Entwurf Entwurf) : Blatt
{
    /// <summary>In welcher Sammlung der Eintrag steht oder stehen wird.</summary>
    public string? Sammlung { get; init; }

    /// <summary>Warum eben nichts geschah.</summary>
    public string? Hinweis { get; init; }
}
