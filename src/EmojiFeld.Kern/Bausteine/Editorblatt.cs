namespace EmojiFeld.Kern.Bausteine;

/// <summary>Was der Editor gerade fragt.</summary>
public enum Editorfrage
{
    Keine,

    /// <summary>Geändert und Esc oder „Verwerfen“: speichern, verwerfen oder weiter?</summary>
    Verwerfen,

    /// <summary>Die Datei ist inzwischen eine andere: als neuen Eintrag anlegen, verwerfen oder weiter?</summary>
    Konflikt,

    /// <summary>
    /// „Extern öffnen“ angehakt, aber noch nicht alles geschrieben: speichern bzw. anlegen und öffnen, oder zurück?
    /// </summary>
    Oeffnen,
}

/// <summary>Wohin der Editor nach dem Verwerfen führt.</summary>
public enum Rueckweg
{
    Raster,
    Zahnrad,
    Vorschau,
}

/// <summary>Der Editor zeigt einen Entwurf; er selbst liegt in der Sitzung und überlebt das Blatt.</summary>
public sealed record Editorblatt(Entwurf Entwurf) : Blatt
{
    /// <summary>Die oberste gezeigte Zeile.</summary>
    public int ErsteZeile { get; init; }

    /// <summary>Ob der Cursor sichtbar bleiben muss; wer mit dem Rad rollt, will das nicht.</summary>
    public bool FolgtCursor { get; init; } = true;

    /// <summary>Die Spalte, an die Auf und Ab zurückkehren.</summary>
    public double? Spalte { get; init; }

    /// <summary>In der Liste eines Ablaufs: so weit ist der Wert im Wertfeld nach links geschoben.</summary>
    public double Versatz { get; init; }

    public Editorfrage Frage { get; init; }

    /// <summary>Warum eben nichts geschah.</summary>
    public string? Hinweis { get; init; }

    public string? Sammlung { get; init; }

    public Rueckweg Rueckweg { get; init; }

    /// <summary>Das Häkchen „extern öffnen“: so ist es gerade gewählt.</summary>
    public bool Extern { get; init; }

    /// <summary>Die oberste Zeile, die tatsächlich gezeigt wird.</summary>
    /// <param name="cursorzeile">Die Zeile mit dem Cursor.</param>
    /// <param name="sichtbar">So viele Zeilen passen ins Textfeld.</param>
    /// <param name="zeilen">So viele hat der Text.</param>
    public int Erste(int cursorzeile, int sichtbar, int zeilen)
    {
        var erste = Math.Clamp(ErsteZeile, 0, Math.Max(0, zeilen - sichtbar));
        return FolgtCursor ? Math.Clamp(erste, Math.Max(0, cursorzeile - sichtbar + 1), cursorzeile) : erste;
    }
}
