namespace EmojiFeld.Anwendung;

/// <summary>Schließt das Feld. Der Tastengriff bleibt bis zum Fokuswechsel und reicht alles durch.</summary>
internal sealed class Schliessen(Feldsitzung sitzung, Feldbuehne buehne, Tastenwiederholung wiederholung)
{
    public void Ausfuehren()
    {
        wiederholung.Stoppe();

        if (sitzung.Offen)
        {
            buehne.Verbirg();
        }
    }
}
