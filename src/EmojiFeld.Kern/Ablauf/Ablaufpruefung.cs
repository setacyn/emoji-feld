namespace EmojiFeld.Kern.Ablaeufe;

/// <summary>Die Prüfzeile unter dem Editor eines Ablaufs: wie viele Schritte er hat oder wo er nicht verstanden wird.</summary>
/// <param name="Gilt">Ob er sich starten ließe.</param>
/// <param name="Zeile">Was dasteht; nie Inhalt des Ablaufs.</param>
public readonly record struct Ablaufpruefung(bool Gilt, string Zeile)
{
    /// <param name="text">Der Text im Editor; seine erste Zeile zählt als Zeile 1.</param>
    public static Ablaufpruefung Von(string text)
    {
        var gelesen = Ablaufleser.Lies(text);

        if (!gelesen.Ok)
        {
            return new(false, gelesen.Fehler);
        }

        var anzahl = gelesen.Wert.Schritte.Count;
        return new(true, anzahl == 1 ? "✓ 1 Schritt" : $"✓ {anzahl} Schritte");
    }
}
