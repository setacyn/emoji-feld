using EmojiFeld.Kern;

namespace EmojiFeld.Anwendung;

/// <summary>
/// Zeichnet und zeigt das Feld. Das Bild für das nächste Öffnen entsteht vorab, damit beim Tastendruck
/// nur noch angezeigt werden muss.
/// </summary>
internal sealed class Feldbuehne(
    IFeldzeichner zeichner,
    IFeldanzeige anzeige,
    IEigeneNamen namen,
    Feldsitzung sitzung,
    Feldeinstellungen einstellungen)
{
    private Auswahl? _naechste;
    private Feldbild? _bild;
    private bool _faellig;
    private Katalog _grund = new([]);
    private IReadOnlyDictionary<string, Eigenname>? _eigene;

    /// <summary>Der geladene Katalog ohne eigene Namen.</summary>
    public void Katalog(Katalog grund)
    {
        _grund = grund;
        _eigene = null;
    }

    /// <summary>
    /// Nach einer Änderung am Verlauf: mit „sofort“ werden die Ansichten neu gebaut, sonst bleibt bis zum
    /// nächsten Öffnen alles an seinem Platz (nur Marken und Hautton werden nachgezogen).
    /// </summary>
    public void Uebernimm(Auswahl auswahl)
    {
        if (einstellungen.Reihenfolge == Reihenfolge.Sofort)
        {
            Zeige(auswahl.MitAnsichten(Ansichten()));
        }
        else
        {
            sitzung.Auswahl = auswahl;
            Male(auswahl);
        }
    }

    private IReadOnlyList<Ansicht> Ansichten() =>
        Ansichtenbau.Baue(
            sitzung.Katalog, sitzung.Verlauf, einstellungen.Raster, einstellungen.HaeufigAnzahl, einstellungen.ZuletztAnzahl);

    /// <summary>Nach dem Schließen steht das Vorzeichnen noch aus.</summary>
    public bool Faellig => _faellig;

    /// <summary>Zeichnet den Stand beim nächsten Öffnen im Voraus.</summary>
    public void Bereite()
    {
        _faellig = false;
        UebernimmEigeneNamen();
        _naechste = Auswahl.Oeffne(Ansichten(), einstellungen.Raster);
        _bild = zeichner.Zeichne(_naechste, sitzung.Verlauf, anzeige.Skalierung);
    }

    public void Oeffne()
    {
        // Hat sich die Namensdatei seit dem Vorzeichnen geändert, gilt die neue.
        if (_faellig || _naechste is null || _bild is null || _bild.Skalierung != anzeige.Skalierung
            || !ReferenceEquals(namen.Lade(), _eigene))
        {
            Bereite();
        }

        sitzung.Auswahl = _naechste!;
        anzeige.Zeige(_bild!);
    }

    public void Zeige(Auswahl auswahl)
    {
        if (auswahl == sitzung.Auswahl)
        {
            return;
        }

        sitzung.Auswahl = auswahl;
        Male(auswahl);
    }

    public void NeuZeichnen()
    {
        if (sitzung.Auswahl is { } auswahl)
        {
            Male(auswahl);
        }
        else
        {
            Bereite();
        }
    }

    // Vorgezeichnet wird erst danach: die Taste, die das Feld schließt, soll nicht darauf warten.
    public void Verbirg()
    {
        sitzung.Auswahl = null;
        anzeige.Verbirg();
        _faellig = true;
    }

    private void Male(Auswahl auswahl) => anzeige.Zeige(zeichner.Zeichne(auswahl, sitzung.Verlauf, anzeige.Skalierung));

    private void UebernimmEigeneNamen()
    {
        var eigene = namen.Lade();

        if (ReferenceEquals(eigene, _eigene))
        {
            return;
        }

        _eigene = eigene;
        sitzung.Katalog = _grund.MitEigenen(eigene);
        sitzung.Suchindex = new Suchindex(sitzung.Katalog);
    }
}
