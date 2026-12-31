using EmojiFeld.Kern;
using EmojiFeld.Kern.Ablaeufe;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Anwendung.Ablaeufe;

/// <summary>Was ein laufender Ablauf ans Programm schickt. Tasten heißen beim Namen; Codes kennt nur der Adapter.</summary>
public interface IAblaufausgabe
{
    /// <summary>So lange braucht ein Programm nach einer Taste mindestens, ehe Text folgen darf.</summary>
    TimeSpan Mindestruhe { get; }

    /// <summary>Ob es die Taste auf dieser Tastatur gibt; erst sinnvoll, wenn der Stopp-Weg scharf ist.</summary>
    bool Kann(Ablauftaste taste);

    void Schreibe(string text);

    /// <summary>Zusatztasten setzen, drücken, loslassen und die von Hand gehaltenen wiederherstellen.</summary>
    void Druecke(Ablauftaste taste);
}

/// <summary>Worüber ein Mensch den Lauf anhält. Er bekommt nur fremde Tasten zu sehen, nie die des Laufs.</summary>
public interface IStoppweg
{
    /// <summary>Ob eine gedrückte Taste jetzt ankäme; sonst läuft nichts.</summary>
    bool Scharf { get; }

    /// <summary>Ob alle Tasten losgelassen sind.</summary>
    bool TastenFrei { get; }

    /// <summary>Richtet ihn für das Feld ein, das gerade den Cursor hat.</summary>
    void Sichere();

    void GibFrei();
}

/// <summary>Was auf diesem Rechner freigegeben ist: je Ablauf, sein Inhalt und das Programm.</summary>
public interface IFreigaben
{
    bool Gilt(string ablauf, string abdruck, string programm);

    /// <summary>Ob es für diesen Ablauf irgendeine Freigabe gibt.</summary>
    bool Erteilt(string ablauf);

    void Erteile(string ablauf, string abdruck, string programm);

    void Entziehe(string ablauf);

    /// <summary>Die Freigaben gehen mit dem Ablauf auf seinen neuen Schlüssel.</summary>
    /// <returns>Ob sie mitgegangen sind; auch ohne eine Freigabe ja.</returns>
    bool Ziehe(string von, string nach);
}

/// <summary>Die Schritte eines Ablaufs, frisch gelesen.</summary>
public interface IAblaufinhalt
{
    Ergebnis<Ablauf> LiesAblauf(Baustein baustein);
}
