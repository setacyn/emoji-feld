using EmojiFeld.Anwendung.Ablaeufe;

namespace EmojiFeld.Anwendung;

/// <summary>Der Stopp-Weg eines Laufs ist der Tastengriff des Feldes.</summary>
internal sealed class Stoppgriff(Feldsitzung sitzung, ITastengriff griff) : IStoppweg
{
    public bool Scharf => sitzung.Griff && griff.Steht;

    public bool TastenFrei => !griff.TastenGehalten;

    public void Sichere()
    {
        if (!sitzung.Griff)
        {
            griff.Greife();
            sitzung.Griff = true;
        }
    }

    // Der Griff lässt sich nicht loslassen; nach dem Lauf reicht er wie nach dem Schließen alles durch.
    public void GibFrei()
    {
    }
}
