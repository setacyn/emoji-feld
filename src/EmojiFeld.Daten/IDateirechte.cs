namespace EmojiFeld.Daten;

/// <summary>
/// Dateirechte, wie das Programm sie zusagt: Eigenes darf nur der angemeldete Benutzer (unter Windows auch SYSTEM),
/// und was schon enger gesetzt ist, bleibt es. Gelöscht und überschrieben wird über denselben Anschluss, weil beides
/// von den Rechten abhängt. Die Umsetzung je System wählt <see cref="Dateirechte.Hier"/>.
/// </summary>
public interface IDateirechte
{
    /// <summary>
    /// Legt einen Ordner nur für den Benutzer an. Zugesagt ist das für diese eine Ebene: fehlende darüber legt der
    /// Aufrufer vorher einzeln an.
    /// </summary>
    void LegeOrdnerAn(string pfad);

    /// <summary>Die offene Datei nur für den Benutzer; vor dem ersten Byte aufzurufen.</summary>
    void NurFuerMich(FileStream datei);

    /// <summary>Die Datei nur für den Benutzer.</summary>
    void NurFuerMich(string pfad);

    /// <summary>Die offene Datei bekommt die Rechte des Vorbilds.</summary>
    void Uebernimm(string vorbild, FileStream datei);

    /// <summary>Die Datei bekommt die Rechte des Vorbilds.</summary>
    void Uebernimm(string vorbild, string pfad);

    /// <summary>Kopiert in eine neue Datei, die die Rechte des Vorbilds trägt.</summary>
    void Kopiere(string vorbild, string kopie);

    /// <summary>Setzt die neue Datei an die Stelle des Ziels, auch wenn dieses nur lesbar ist.</summary>
    void Ersetze(string neu, string ziel);

    /// <summary>Löscht die Datei, auch eine nur lesbare; fehlt sie, geschieht nichts.</summary>
    void Entferne(string pfad);

    /// <summary>Den eben gebundenen Steuersocket gegen andere Benutzer schützen.</summary>
    void SchuetzeSocket(string pfad);
}
