namespace EmojiFeld.Wayland;

/// <summary>
/// Das Bild des Feldes beim ersten Ziehen. Das Panel am Textcursor lässt sich nicht versetzen, und wo es steht,
/// verrät der Compositor erst nach dem Loslassen. Eine Unterfläche dagegen liegt relativ zum Panel: sie läuft mit
/// der Maus, ohne dass jemand die Lage auf dem Bildschirm kennen muss.
/// </summary>
internal sealed class Zugbild(Verbindung verbindung, uint compositor, uint unterflaechen, uint keineEingabe)
{
    private uint _unterflaeche;

    /// <summary>Die Fläche für das Bild; 0, solange nicht gezogen wird.</summary>
    public uint Flaeche { get; private set; }

    public void Beginne(uint panel)
    {
        Flaeche = verbindung.Neu();
        verbindung.Sende(compositor, 0, new Schreiber().U(Flaeche));
        _unterflaeche = verbindung.Neu();
        verbindung.Sende(unterflaechen, 1, new Schreiber().U(_unterflaeche).U(Flaeche).U(panel));
        verbindung.Sende(_unterflaeche, 5); // das Bild erscheint ohne Zutun des Panels
        verbindung.Sende(Flaeche, 5, new Schreiber().U(keineEingabe));
    }

    // Die Lage zählt ab dem Panel und gilt erst mit dessen nächstem Commit.
    public void Ruecke(int x, int y) => verbindung.Sende(_unterflaeche, 1, new Schreiber().I(x).I(y));

    public void Beende()
    {
        if (Flaeche == 0)
        {
            return;
        }

        Gib(_unterflaeche, 0);
        Gib(Flaeche, 0);
        (_unterflaeche, Flaeche) = (0, 0);
    }

    private void Gib(uint nummer, ushort opcode)
    {
        verbindung.Sende(nummer, opcode);
        verbindung.Vergiss(nummer);
    }
}
