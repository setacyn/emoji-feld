using EmojiFeld.Kern;
using EmojiFeld.Kern.Bausteine;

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
    private Bausteinbestand? _bestand;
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
            Male();
        }
    }

    private IReadOnlyList<Ansicht> Ansichten()
    {
        var (modus, bestand) = (einstellungen.Kuerzel, sitzung.Bestand);
        return Ansichtenbau.Baue(
            sitzung.Katalog, sitzung.Verlauf, sitzung.Mass.Raster, einstellungen.HaeufigAnzahl, einstellungen.ZuletztAnzahl,
            einstellungen.HaeufigZeilen,
            einstellungen.Bausteine ? Bausteinansicht.Favoriten(bestand, modus, sitzung.Verlauf.Favoriten) : null,
            einstellungen.Bausteine ? Bausteinansicht.Baue(bestand, modus, einstellungen.Ablaeufe) : null);
    }

    /// <summary>Nach geänderten Bausteinen: die Ansichten neu, die Auswahl bleibt nach Möglichkeit.</summary>
    public void BaueNeu()
    {
        if (sitzung.Auswahl is { } auswahl)
        {
            sitzung.Auswahl = auswahl.MitAnsichten(Ansichten());
            _naechste = null;
            Male();
        }
    }

    /// <summary>
    /// Neue Maße: ab jetzt wird so gezeichnet. Ein offenes Feld bleibt, wie es ist, nur neu umbrochen; ändert sich
    /// das Raster, weicht das Blatt, weil sein Text dafür umbrochen war. Titelblatt und Editor bleiben: sie werden
    /// beim Zeichnen umbrochen.
    /// </summary>
    public void Bemesse(Feldmass mass)
    {
        if (mass == sitzung.Mass)
        {
            return;
        }

        var neuesRaster = mass.Raster != sitzung.Mass.Raster;
        sitzung.Mass = mass;
        zeichner.Mass = mass;
        _naechste = null;

        if (neuesRaster)
        {
            sitzung.Blatt = sitzung.Blatt switch
            {
                Titelblatt titel => titel,
                Editorblatt editor => editor with { Spalte = null }, // die gemerkte Spalte gilt für die alte Breite
                _ => null,
            };
            sitzung.Auswahl = sitzung.Auswahl?.MitRaster(mass.Raster);
        }

        Male();
    }

    /// <summary>Nach dem Schließen steht das Vorzeichnen noch aus.</summary>
    public bool Faellig => _faellig;

    /// <summary>Zeichnet den Stand beim nächsten Öffnen im Voraus.</summary>
    public void Bereite()
    {
        _faellig = false;
        _bestand = sitzung.Bestand;
        UebernimmEigeneNamen();
        _naechste = Auswahl.Oeffne(Ansichten(), sitzung.Mass.Raster);
        _bild = zeichner.Zeichne(_naechste, sitzung.Verlauf, anzeige.Skalierung);
    }

    public void Oeffne()
    {
        // Hat sich die Namensdatei seit dem Vorzeichnen geändert, gilt die neue.
        // Dasselbe gilt für geänderte Bausteine.
        if (_faellig || _naechste is null || _bild is null || _bild.Skalierung != anzeige.Skalierung
            || !ReferenceEquals(namen.Lade(), _eigene) || !ReferenceEquals(sitzung.Bestand, _bestand))
        {
            Bereite();
        }

        sitzung.Auswahl = _naechste!;

        // Vorgezeichnet ist nur das Raster ohne Zusätze; Meldung, Blatt und Entwurfsmarke werden jetzt gemalt.
        if (sitzung.Meldung is null && sitzung.Blatt is null && sitzung.Ungespeichert is null)
        {
            anzeige.Zeige(_bild!);
        }
        else
        {
            Male();
        }
    }

    public void Zeige(Auswahl auswahl)
    {
        if (auswahl == sitzung.Auswahl)
        {
            return;
        }

        sitzung.Auswahl = auswahl;
        Male();
    }

    public void NeuZeichnen()
    {
        if (sitzung.Offen)
        {
            Male();
        }
        else
        {
            Bereite();
        }
    }

    /// <summary>Legt ein Blatt über das Raster.</summary>
    public void Zeige(Blatt blatt)
    {
        sitzung.Meldung = null;
        sitzung.Blatt = blatt;
        Male();
    }

    /// <summary>Schreibt die Meldung in die Fußzeile und zeigt das Raster.</summary>
    public void Melde(string meldung)
    {
        sitzung.Blatt = null;
        sitzung.Meldung = meldung;
        Male();
    }

    /// <summary>Nimmt Meldung und Blatt wieder weg, sofern es welche gibt.</summary>
    public void Raeume()
    {
        if (sitzung.Meldung is null && sitzung.Blatt is null)
        {
            return;
        }

        sitzung.Meldung = null;
        sitzung.Blatt = null;
        Male();
    }

    /// <summary>
    /// Nach einem unerwarteten Fehler: Feld weg, ohne vorzuzeichnen (das Zeichnen könnte der Fehler sein).
    /// </summary>
    public void Verwirf()
    {
        sitzung.Auswahl = null;
        sitzung.Blatt = null;
        sitzung.Meldung = null;
        _naechste = null;
        _bild = null;
        _faellig = false;
        anzeige.Verbirg();
    }

    // Vorgezeichnet wird erst danach: die Taste, die das Feld schließt, soll nicht darauf warten.
    public void Verbirg()
    {
        sitzung.Auswahl = null;
        sitzung.Blatt = null;
        sitzung.Meldung = null;
        anzeige.Verbirg();
        _faellig = true;
    }

    /// <summary>Zeigt den Stand der Sitzung: ein Blatt oder das Raster.</summary>
    public void Male()
    {
        if (sitzung.Auswahl is { } auswahl)
        {
            anzeige.Zeige(sitzung.Blatt is { } blatt
                ? zeichner.ZeichneBlatt(blatt, anzeige.Skalierung)
                : zeichner.Zeichne(auswahl, sitzung.Verlauf, anzeige.Skalierung, sitzung.Meldung, sitzung.Ungespeichert));
        }
    }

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
