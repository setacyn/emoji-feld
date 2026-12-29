using EmojiFeld.Kern;

namespace EmojiFeld.Anwendung;

/// <summary>Modifikator-Stand, wie ihn der Tastengriff meldet und das Programm ihn zurückbekommt.</summary>
public readonly record struct Modifikatoren(uint Gedrueckt, uint Eingerastet, uint Gesperrt, uint Gruppe);

/// <summary>
/// Gezeichnetes Feld: Maße in logischen Punkten, Pixel als vormultipliziertes BGRA in
/// Breite·Skalierung × Höhe·Skalierung.
/// </summary>
public sealed record Feldbild(int Breite, int Hoehe, int Skalierung, byte[] Pixel);

/// <summary>Das Textfeld, in dem der Cursor steht.</summary>
public interface ITextziel
{
    void Einsetzen(string text);
}

/// <summary>Weg der Tasten in das Programm, solange der Dienst sie abfängt.</summary>
public interface ITastenziel
{
    void Taste(uint zeit, int code, bool gedrueckt);

    void Modifikatoren(Modifikatoren stand);
}

public interface ITastengriff
{
    /// <summary>Lenkt die Tastatur bis zum Fokuswechsel durch den Dienst.</summary>
    void Greife();
}

public interface IFeldanzeige
{
    int Skalierung { get; }

    void Zeige(Feldbild bild);

    void Verbirg();
}

public interface IFeldzeichner
{
    bool KannDarstellen(string zeichen);

    Feldbild Zeichne(Auswahl auswahl, Verlauf verlauf, int skalierung);
}

public interface IEmojikatalog
{
    Ergebnis<Katalog> Lade();
}

public interface IVerlaufspeicher
{
    Verlauf Lade();

    void Speichere(Verlauf verlauf);
}

public interface IEigeneNamen
{
    /// <summary>Die von Hand gepflegten Namen; dieselbe Instanz, solange sich nichts geändert hat.</summary>
    IReadOnlyDictionary<string, Eigenname> Lade();
}

/// <summary>Die Tastaturbelegung; nur bei offenem Feld befragt, für die Suche.</summary>
public interface ITastenbelegung
{
    /// <summary>Was die Taste jetzt schreiben würde; leer, wenn nichts.</summary>
    string Zeichen(int code);
}

/// <summary>Auswahl für Programme, die kein Textfeld melden.</summary>
public interface IErsatzauswahl
{
    /// <returns>Ob sie gestartet werden konnte.</returns>
    bool Oeffne();
}

/// <summary>Eingang der Anwendung: was Compositor und Tastengriff melden.</summary>
public interface IEingabeereignisse
{
    void TextfeldAktiviert();

    void TextfeldDeaktiviert();

    void Inhaltstyp(bool passwort);

    void Taste(uint zeit, int code, bool gedrueckt);

    void Modifikatoren(Modifikatoren stand);

    void Klick(double x, double y);

    void Rechtsklick(double x, double y);

    /// <summary>Mausrad: positiv nach unten.</summary>
    void Rollen(int schritte);

    void SkalierungGeaendert();
}
