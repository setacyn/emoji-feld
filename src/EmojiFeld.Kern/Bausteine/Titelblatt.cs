using EmojiFeld.Kern.Ablaeufe;

namespace EmojiFeld.Kern.Bausteine;

/// <summary>Wofür im Feld geschrieben wird.</summary>
public enum Titelziel
{
    NeuerBaustein,
    NeuerAblauf,
    Umbenennen,
    Bearbeiten,
}

/// <summary>Wie der Editor einen Ablauf zeigt.</summary>
public enum Ablaufansicht
{
    Liste,
    Text,
}

/// <summary>Was gerade geschrieben wird. Nichts davon ist gespeichert.</summary>
/// <param name="Ziel">Anlegen, umbenennen oder bearbeiten.</param>
/// <param name="Bezug">
/// Schlüssel eines Eintrags: beim Anlegen der, in dessen Sammlung der neue kommt (ohne ihn in die eigene), sonst
/// der Eintrag selbst. Gibt es ihn nicht mehr, bleibt das Geschriebene trotzdem.
/// </param>
/// <param name="Anfang">Was anfangs im Titelfeld stand.</param>
public sealed record Entwurf(Titelziel Ziel, string? Bezug, string Anfang)
{
    public Editierpuffer Titel { get; init; } = Editierpuffer.Markiert(Anfang);

    /// <summary>Der Text im Editor; beim Umbenennen nichts.</summary>
    public Schreibtext? Inhalt { get; init; }

    /// <summary>Im Editor: geschrieben wird gerade im Titel, nicht im Text.</summary>
    public bool ImTitel { get; init; }

    /// <summary>„Später“: beim Öffnen steht das Raster da, nicht der Entwurf.</summary>
    public bool Zurueckgestellt { get; init; }

    /// <summary>Bei einem Ablauf: als Liste oder als Text; nichts, solange der Editor ihn noch nicht zeigte.</summary>
    public Ablaufansicht? Ansicht { get; init; }

    /// <summary>In der Liste: geschrieben wird im Wert der gewählten Zeile. Sonst ist nur die Zeile gewählt.</summary>
    public bool ImWert { get; init; }

    /// <summary>In der Liste: gewählt ist „＋ Schritt“. Sonst ist es die Zeile mit dem Cursor des Texts.</summary>
    public bool AufPlus { get; init; }

    /// <summary>In der Liste: die Werte, die die gewählte Zeile unter ihren Arten hatte.</summary>
    public Artgedaechtnis? Gemerkt { get; init; }

    public bool AlsListe => Inhalt is { Art: Herkunft.Ablauf } && Ansicht == Ablaufansicht.Liste;

    /// <summary>Der Ablauf als Liste mit seiner Wahl; nur für einen Ablauf mit Text.</summary>
    public Listenbild Liste() => Listenbild.Von(Inhalt!.Puffer, AufPlus, ImWert);

    /// <summary>Nur ein geänderter Entwurf wird aufgehoben.</summary>
    public bool Geaendert => Titel.Text != Anfang || Inhalt is { Geaendert: true };

    public bool Neu => Ziel is Titelziel.NeuerBaustein or Titelziel.NeuerAblauf;

    /// <summary>Wie ein neuer Eintrag ohne Titel heißt; sonst nichts.</summary>
    public string Vorgabe => Ziel switch
    {
        Titelziel.NeuerBaustein => "Neuer Baustein",
        Titelziel.NeuerAblauf => "Neuer Ablauf",
        _ => string.Empty,
    };

    /// <summary>Der Titel ohne Leerraum am Rand; ist er leer, die Vorgabe.</summary>
    public string Name => Titel.Text.Trim() is { Length: > 0 } name ? name : Vorgabe;
}

/// <summary>Der Text im Editor und woran er hängt.</summary>
/// <param name="Art">Woher der Eintrag kommt, auch wenn es ihn inzwischen nicht mehr gibt.</param>
/// <param name="Anfang">Der Text beim Öffnen.</param>
public sealed record Schreibtext(Herkunft Art, string Anfang)
{
    public Editierpuffer Puffer { get; init; } = Editierpuffer.Am(Anfang);

    /// <summary>Prüfwert des Stands beim Öffnen; bei einem neuen Eintrag nichts.</summary>
    public string? Stand { get; init; }

    public bool Geaendert => Puffer.Text != Anfang;

    /// <summary>Vorlagen gehören zum Programm, eine Texttaste heißt nach ihrer Taste.</summary>
    public bool TitelFest => Art is Herkunft.Vorlage or Herkunft.Text;
}

/// <summary>Das Titelblatt zeigt einen Entwurf; er selbst liegt in der Sitzung und überlebt das Blatt.</summary>
public sealed record Titelblatt(Entwurf Entwurf) : Blatt
{
    /// <summary>In welcher Sammlung der Eintrag steht oder stehen wird.</summary>
    public string? Sammlung { get; init; }

    /// <summary>Warum eben nichts geschah.</summary>
    public string? Hinweis { get; init; }
}
