using EmojiFeld.Kern.Ablaeufe;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Kern;

public readonly record struct Rechteck(int X, int Y, int Breite, int Hoehe)
{
    public bool Enthaelt(double x, double y) => x >= X && x < X + Breite && y >= Y && y < Y + Hoehe;
}

public enum Zielart
{
    Nichts,
    Ansicht,
    Abschnitt,
    Ueberschrift,
    Eintrag,

    // Knöpfe im Feld. Zahnrad: Index des Eintrags, -1 meint den gewählten.
    Schliessen,
    Favorit,
    Zahnrad,
    Tasten,

    // Auf den Blättern. Punkt: Index im Menü; Kappe: Tastencode.
    Art,
    Einsetzen,
    Zurueck,
    Bearbeiten,
    Punkt,
    Kappe,
    Loesen,

    // Auf dem Titelblatt und im Editor.
    Titelfeld,

    // Nur im Editor.
    Textfeld,
    Rueckgaengig,
    Wiederholen,
    Weiter,
    Spaeter,
    Extern,

    // Im Editor und auf dem Titelblatt: aus der Zwischenablage.
    Einfuegen,

    // Im Editor eines Ablaufs: „als Text“ oder „als Liste“.
    Ansichtswahl,

    // In der Liste eines Ablaufs, Index: der Eintrag. Die Zeile, ihr Wert und an der gewählten Art, ▲, ▼ und ✕.
    Listenzeile,
    Wertfeld,
    Zeilenart,
    ZeileHoch,
    ZeileRunter,
    ZeileLoeschen,

    // „＋ Schritt“ unter der Liste.
    SchrittNeu,

    // Die Prüfzeile unter der Liste, wenn eine Zeile nicht verstanden wird: dorthin.
    Pruefung,
}

// Index je Art: Ansicht, Abschnitt (Reiter und Überschrift) oder Eintrag der Ansicht.
public readonly record struct Platz(Zielart Art, int Index, Rechteck Feld);

/// <summary>Wo in einer Zeile der Liste eines Ablaufs was steht; ▲ ▼ ✕ nur an der gewählten.</summary>
public readonly record struct Zeilenteile(
    Rechteck Nummer, Rechteck Art, Rechteck Wert, Rechteck Einheit, Rechteck Hoch, Rechteck Runter,
    Rechteck Loeschen);

/// <summary>
/// Aufteilung des Feldes in logischen Bildpunkten: Ansichten, Suchfeld, Abschnitte, Raster, Fußzeile.
/// Zeichnen und Maustreffer lesen dieselbe Liste der Plätze.
/// </summary>
public sealed record Feldmass(int Zelle, Rastermass Raster)
{
    private const int Griffseite = 14;
    private const int Titelrand = 40;

    // Unter dem Text eines Ablaufs: die Prüfzeile und, wo Platz ist, die Hilfe; schmal braucht sie zwei Zeilen.
    private const int Pruefhoehe = 18;
    private const int Hilfezeile = 16;
    private const int HilfeAbBreite = 240;
    private const int HilfeEinzeiligAb = 340;
    private const int HilfeAbTexthoehe = 80; // so viel bleibt dem Text mindestens, wenn die Hilfe dasteht

    // Die Liste eines Ablaufs: Rand oben und unten, Platz für den Rollbalken und die schmale Fassung ab dieser Breite.
    private const int Listenrand = 1;
    private const int Listenbalken = 6;
    private const int SchmaleListeUnter = 280;

    /// <summary>Abstand eines Werts der Liste zum Rand seines Felds.</summary>
    public const int Wertrand = 4;

    public int Rand { get; init; } = 8;

    public int Ansichtsleiste { get; init; } = 30;

    public int Suchzeile { get; init; } = 30;

    public int Abschnittsleiste { get; init; } = 32;

    public int Fusszeile { get; init; } = 28;

    /// <summary>Höhe einer Zeile in der Liste eines Ablaufs.</summary>
    public int Listenzeilenhoehe { get; init; } = 20;

    /// <summary>Zeigt die Knöpfe zum Schließen, Anheften, für das Zahnrad und das Tastenbild.</summary>
    public bool Knoepfe { get; init; }

    /// <summary>Die Ecke unten rechts lässt sich ziehen; zu sehen ist der Griff nur mit <see cref="Knoepfe"/>.</summary>
    public bool Griff { get; init; }

    /// <summary>Vergrößerung in Prozent. Alle Maße hier gelten bei 100; das Bild wird als Ganzes skaliert.</summary>
    public int Zoom { get; init; } = 100;

    /// <summary>So groß liegt das Feld auf dem Bildschirm.</summary>
    public Abmessung Aussen => new(((Breite * Zoom) + 50) / 100, ((Hoehe * Zoom) + 50) / 100);

    public Rechteck Grifffeld => new(Breite - Griffseite, Hoehe - Griffseite, Griffseite, Griffseite);

    public int Breite => (2 * Rand) + (Raster.Spalten * Zelle);

    public int Hoehe => Rasterfeld.Y + Rasterfeld.Hoehe + Fusszeile + Rand;

    /// <summary>Höhe von Ansichten und Suchfeld: der Griff zum Verschieben.</summary>
    public int Kopfhoehe => Rand + Ansichtsleiste + Suchzeile;

    public Rechteck Suchfeld => new(Rand, Rand + Ansichtsleiste + 2, Raster.Spalten * Zelle, Suchzeile - 4);

    public Rechteck Rasterfeld => new(
        Rand, Rand + Ansichtsleiste + Suchzeile + Abschnittsleiste, Raster.Spalten * Zelle, Raster.Zeilen * Zelle);

    public Rechteck Fuss => new(Rand, Rasterfeld.Y + Rasterfeld.Hoehe, Raster.Spalten * Zelle, Fusszeile);

    /// <summary>Vorschau: Name und Umfang oben.</summary>
    public Rechteck Vorschaukopf => new(Rand, Rand, Raster.Spalten * Zelle, Ansichtsleiste);

    /// <summary>Vorschau: die Knöpfe unten.</summary>
    public Rechteck Knopfzeile => new(Rand, Hoehe - Rand - Fusszeile, Raster.Spalten * Zelle, Fusszeile);

    /// <summary>Vorschau: der Hinweis auf eine Shell, über den Knöpfen.</summary>
    public Rechteck Warnzeile => Knopfzeile with { Y = Knopfzeile.Y - Fusszeile };

    /// <summary>Vorschau: die Einfügeart.</summary>
    public Rechteck Artzeile => Warnzeile with { Y = Warnzeile.Y - Fusszeile };

    /// <summary>Vorschau: der Text selbst, zwischen Kopf und Einfügeart.</summary>
    public Rechteck Textfeld
    {
        get
        {
            var oben = Vorschaukopf.Y + Vorschaukopf.Hoehe + 2;
            return new(Rand, oben, Raster.Spalten * Zelle, Math.Max(0, Artzeile.Y - 4 - oben));
        }
    }

    /// <summary>Was auf einem Blatt anklickbar ist.</summary>
    public IEnumerable<Platz> Blattplaetze(Blatt blatt) => blatt switch
    {
        Vorschau => Vorschauplaetze(),
        Ablaufvorschau => Ablaufplaetze(),
        Menue menue => Menueplaetze(menue),
        Tastenbild bild => Tastenplaetze(bild),
        Titelblatt => Titelplaetze(),
        Editorblatt editor => Editorplaetze(editor),
        _ => [],
    };

    /// <summary>
    /// Titelblatt: das Feld für den Titel. Es liegt unter der Zieh-Zone des Kopfs, sonst zöge ein Zug darin das Feld.
    /// </summary>
    public Rechteck Titelfeld => new(Rand + Titelrand, Kopfhoehe + 2, (Raster.Spalten * Zelle) - Titelrand, Suchzeile);

    /// <summary>Titelblatt: „Titel“ links neben dem Feld.</summary>
    public Rechteck Titelbezeichnung => Titelfeld with { X = Rand, Breite = Titelrand };

    /// <summary>Titelblatt: ✕ oben rechts, das Titelfeld und unten die zwei Knöpfe.</summary>
    public IEnumerable<Platz> Titelplaetze()
    {
        var kopf = Vorschaukopf;
        var zu = kopf with { X = kopf.X + kopf.Breite - kopf.Hoehe, Breite = kopf.Hoehe };
        yield return new(Zielart.Schliessen, 0, zu);
        yield return new(Zielart.Einfuegen, 0, zu with { X = zu.X - zu.Breite });
        yield return new(Zielart.Titelfeld, 0, Titelfeld);
        var knoepfe = Knopfzeile;
        var breite = Math.Min(170, (knoepfe.Breite - 8) / 2);
        yield return new(Zielart.Einsetzen, 0, knoepfe with { Breite = breite });
        yield return new(Zielart.Zurueck, 0, knoepfe with { X = knoepfe.X + breite + 8, Breite = breite });
    }

    /// <summary>Editor: der Text, zwischen Titelfeld und Knöpfen.</summary>
    public Rechteck Editorfeld
    {
        get
        {
            var oben = Titelfeld.Y + Titelfeld.Hoehe + 4;
            return new(Rand, oben, Raster.Spalten * Zelle, Math.Max(0, Knopfzeile.Y - 4 - oben));
        }
    }

    /// <summary>Editor: wo man ist, wie viel dasteht, Rückfragen und Hinweise.</summary>
    public Rechteck Standzeile => Vorschaukopf with { Y = Vorschaukopf.Y + Vorschaukopf.Hoehe, Hoehe = Suchzeile };

    /// <summary>Editor: das Häkchen „extern öffnen“, rechts in der Standzeile.</summary>
    public Rechteck Haekchenfeld
    {
        get
        {
            var zeile = Standzeile;
            var breite = Math.Clamp(zeile.Breite * 3 / 10, 40, 150);
            return zeile with { X = zeile.X + zeile.Breite - breite, Breite = breite };
        }
    }

    /// <summary>Editor eines Ablaufs: „als Text“ bzw. „als Liste“, links vom Häkchen.</summary>
    public Rechteck Ansichtsfeld
    {
        get
        {
            var haekchen = Haekchenfeld;
            var breite = Math.Clamp(Standzeile.Breite / 4, 36, 110);
            return new(haekchen.X - breite - 2, haekchen.Y + 2, breite, haekchen.Hoehe - 4);
        }
    }

    /// <summary>So viele Zeilen der Liste eines Ablaufs sind auf einmal zu sehen.</summary>
    public int Listenzeilen => Math.Max(1, (Textflaeche(ablauf: true).Hoehe - (2 * Listenrand)) / Listenzeilenhoehe);

    /// <summary>Die sichtbaren Einträge der Liste, je mit ihrem Rechteck; hinter der letzten Zeile „＋ Schritt“.</summary>
    public IEnumerable<(int Index, Rechteck Feld)> Listenreihen(Editorblatt blatt, Listenbild bild)
    {
        var feld = Textflaeche(ablauf: true);
        var erste = blatt.Erste(bild.Gewaehlt, Listenzeilen, bild.Eintraege);

        for (var i = erste; i < Math.Min(bild.Eintraege, erste + Listenzeilen); i++)
        {
            yield return (i, new(
                feld.X, feld.Y + Listenrand + ((i - erste) * Listenzeilenhoehe), feld.Breite - Listenbalken,
                Listenzeilenhoehe));
        }
    }

    /// <summary>Nummer, Art, Wert (bei Pause und Takt mit „ms“ dahinter) und rechts ▲ ▼ ✕.</summary>
    /// <param name="reihe">Das Rechteck der ganzen Zeile.</param>
    /// <param name="art">Ihre Art.</param>
    /// <param name="schritte">So viele Schritte zählt die Liste: die größte Nummer braucht ihren Platz.</param>
    public Zeilenteile Teile(Rechteck reihe, Zeilenart art, int schritte)
    {
        var schmal = reihe.Breite < SchmaleListeUnter;
        // Bei größerer Schrift (höhere Zeilen) wachsen Nummer, Knöpfe und „ms“ mit.
        var faktor = Math.Max(1.0, (Listenzeilenhoehe - 3) / 17.0);
        var stellen = schritte >= 100 ? 3 : schritte >= 10 ? 2 : 1;
        var nummernbreite = schmal ? 7 + (6 * stellen) : 24 + (stellen > 2 ? 4 : 0);
        var nummer = reihe with { Breite = (int)(nummernbreite * faktor) };
        var wort = reihe with { X = nummer.X + nummer.Breite, Breite = schmal ? 50 : 96 };
        var knopf = Math.Min((int)((schmal ? 15 : 24) * faktor), reihe.Breite / 8);
        var loeschen = reihe with { X = reihe.X + reihe.Breite - knopf, Breite = knopf };
        var runter = loeschen with { X = loeschen.X - knopf };
        var hoch = runter with { X = runter.X - knopf };
        var einheit = art is Zeilenart.Pause or Zeilenart.Takt ? (int)((schmal ? 18 : 22) * faktor) : 0;
        var platz = hoch.X - (wort.X + wort.Breite) - einheit - 2;
        var wert = reihe with { X = wort.X + wort.Breite, Breite = Math.Max(0, platz) };
        return new(nummer, wort, wert, wert with { X = wert.X + wert.Breite, Breite = einheit }, hoch, runter, loeschen);
    }

    /// <summary>Das Wertfeld einer Zeile dieser Art; in jeder Reihe steht es gleich breit an derselben Stelle.</summary>
    public Rechteck Wertfeld(Zeilenart art, int schritte)
    {
        var feld = Textflaeche(ablauf: true);
        return Teile(new(feld.X, feld.Y, feld.Breite - Listenbalken, Listenzeilenhoehe), art, schritte).Wert;
    }

    /// <summary>
    /// Wie weit ein Wert in seinem Feld nach links geschoben ist: so, dass der Cursor darin bleibt und rechts nichts
    /// leer steht, sonst wie bisher.
    /// </summary>
    /// <param name="bisher">So weit war er geschoben.</param>
    /// <param name="cursor">Wo im Wert der Cursor gezeichnet ist.</param>
    /// <param name="gesamt">Wie breit der Wert ist.</param>
    /// <param name="breite">So viel fasst das Feld.</param>
    public static double Wertversatz(double bisher, double cursor, double gesamt, int breite)
    {
        var mindestens = Math.Max(0, cursor - breite);
        var hoechstens = Math.Max(mindestens, Math.Min(cursor, gesamt - breite));
        return Math.Clamp(bisher, mindestens, hoechstens);
    }

    /// <summary>Editor: der Text eines Eintrags; unter dem eines Ablaufs stehen Hilfe und Prüfzeile.</summary>
    public Rechteck Textflaeche(bool ablauf)
    {
        var feld = Editorfeld;
        return ablauf ? feld with { Hoehe = Math.Max(0, (Hilfefeld?.Y ?? Pruefzeile.Y) - feld.Y) } : feld;
    }

    /// <summary>Editor, Ablauf: die Prüfzeile über den Knöpfen.</summary>
    public Rechteck Pruefzeile =>
        new(Rand, Knopfzeile.Y - 2 - Pruefhoehe, Raster.Spalten * Zelle, Pruefhoehe);

    /// <summary>Editor, Ablauf: die Hilfe über der Prüfzeile; an kleinen Größen gibt es sie nicht.</summary>
    public Rechteck? Hilfefeld
    {
        get
        {
            var breite = Raster.Spalten * Zelle;
            var hoehe = breite >= HilfeEinzeiligAb ? Hilfezeile : 2 * Hilfezeile;
            return breite >= HilfeAbBreite && Editorfeld.Hoehe - Pruefhoehe - hoehe >= HilfeAbTexthoehe
                ? new(Rand, Pruefzeile.Y - hoehe, breite, hoehe)
                : null;
        }
    }

    /// <summary>
    /// Raster: die anklickbare Marke für einen zurückgestellten Entwurf, links in der Fußzeile. Ihre Breite richtet
    /// sich allein nach dem Platz neben den Knöpfen, nicht nach dem gewählten Eintrag: sie bleibt beim Blättern stehen.
    /// Der Name des Gewählten geht vor, ein Wort steht nur, wo reichlich Platz ist. Sie ist nie breiter als die erste
    /// Stelle der Knöpfe im Editor: ein Doppelklick auf „Später“ trifft sie nicht.
    /// </summary>
    public Rechteck Entwurfsfeld
    {
        get
        {
            var frei = Knoepfe ? Fussknoepfe().Min(p => p.Feld.X) - Fuss.X : Fuss.Breite;
            var breite = frei switch { >= 420 => 140, >= 300 => 80, >= 100 => 40, _ => 22 };
            return new(Fuss.X, Fuss.Y + 2, breite, Fuss.Hoehe - 4);
        }
    }

    /// <summary>Was von der Fußzeile für den gewählten Eintrag bleibt: neben der Marke, falls eine dasteht.</summary>
    public Rechteck Namensfeld(bool nebenMarke)
    {
        var marke = nebenMarke ? Entwurfsfeld.Breite : 0;
        return Fuss with { X = Fuss.X + marke, Breite = Fuss.Breite - marke };
    }

    /// <summary>
    /// Editor: ↶ ↷ ✕ oben rechts, Titel- und Textfeld (ein fester Titel ist nicht anklickbar), das Häkchen und unten
    /// die Knöpfe, bei einer Rückfrage ihre Antworten.
    /// </summary>
    public IEnumerable<Platz> Editorplaetze(Editorblatt blatt)
    {
        var kopf = Vorschaukopf;
        var seite = Math.Min(kopf.Hoehe, kopf.Breite / 7);
        var zu = kopf with { X = kopf.X + kopf.Breite - seite, Breite = seite };
        yield return new(Zielart.Schliessen, 0, zu);
        yield return new(Zielart.Wiederholen, 0, zu with { X = zu.X - seite });
        yield return new(Zielart.Rueckgaengig, 0, zu with { X = zu.X - (2 * seite) });

        if (blatt.Frage == Editorfrage.Keine)
        {
            yield return new(Zielart.Einfuegen, 0, zu with { X = zu.X - (3 * seite) });
        }

        if (blatt.Entwurf.Inhalt is not { TitelFest: true })
        {
            yield return new(Zielart.Titelfeld, 0, Titelfeld);
        }

        if (blatt.Frage == Editorfrage.Keine)
        {
            yield return new(Zielart.Extern, 0, Haekchenfeld);
        }

        var ablauf = blatt.Entwurf.Inhalt is { Art: Herkunft.Ablauf };

        if (ablauf && blatt.Frage == Editorfrage.Keine)
        {
            yield return new(Zielart.Ansichtswahl, 0, Ansichtsfeld);
        }

        if (blatt.Entwurf.AlsListe)
        {
            foreach (var platz in Listenplaetze(blatt))
            {
                yield return platz;
            }
        }
        else
        {
            yield return new(Zielart.Textfeld, 0, Textflaeche(ablauf));
        }

        foreach (var platz in Editorknoepfe(blatt.Frage))
        {
            yield return platz;
        }
    }

    // Die Teile einer Zeile liegen auf ihr und gehen ihr vor. Bei einer Rückfrage ist nur zu sehen, was dasteht.
    private IEnumerable<Platz> Listenplaetze(Editorblatt blatt)
    {
        var bild = blatt.Entwurf.Liste();
        var frei = blatt.Frage == Editorfrage.Keine;

        foreach (var (i, reihe) in Listenreihen(blatt, bild))
        {
            if (i == bild.Zeilen.Count)
            {
                yield return new(Zielart.SchrittNeu, i, reihe);
                continue;
            }

            var zeile = bild.Zeilen[i];
            var teile = Teile(reihe, zeile.Art, bild.Schritte);
            yield return new(Zielart.Listenzeile, i, reihe);
            yield return new(Zielart.Wertfeld, i, teile.Wert);

            if (i != bild.Gewaehlt || !frei || !zeile.Aenderbar)
            {
                continue;
            }

            if (zeile.Art != Zeilenart.Notiz)
            {
                yield return new(Zielart.Zeilenart, i, teile.Art);
            }

            yield return new(Zielart.ZeileHoch, i, teile.Hoch);
            yield return new(Zielart.ZeileRunter, i, teile.Runter);
            yield return new(Zielart.ZeileLoeschen, i, teile.Loeschen);
        }

        if (frei && bild.Fehlerzeile is not null)
        {
            yield return new(Zielart.Pruefung, 0, Pruefzeile);
        }
    }

    // Drei gleich breite Stellen; beim Konflikt braucht die erste Antwort die halbe Zeile.
    private IEnumerable<Platz> Editorknoepfe(Editorfrage frage)
    {
        var zeile = Knopfzeile;
        var breite = Math.Min(150, (zeile.Breite - 16) / 3);

        if (frage == Editorfrage.Konflikt)
        {
            var erste = (zeile.Breite - 16) / 2;
            var weitere = (zeile.Breite - 16 - erste) / 2;
            yield return new(Zielart.Einsetzen, 0, zeile with { Breite = erste });
            yield return new(Zielart.Weiter, 0, zeile with { X = zeile.X + erste + 8, Breite = weitere });
            yield return new(Zielart.Zurueck, 0, zeile with { X = zeile.X + erste + weitere + 16, Breite = weitere });
            yield break;
        }

        if (frage == Editorfrage.Oeffnen)
        {
            var erste = (zeile.Breite - 8) * 2 / 3;
            yield return new(Zielart.Einsetzen, 0, zeile with { Breite = erste });
            yield return new(Zielart.Weiter, 0, zeile with { X = zeile.X + erste + 8, Breite = zeile.Breite - erste - 8 });
            yield break;
        }

        // „Verwerfen“ liegt rechts: wo ein zweiter Klick auf seine Rückfrage träfe, steht „Weiter“.
        var zweite = zeile with { X = zeile.X + breite + 8, Breite = breite };
        var dritte = zweite with { X = zweite.X + breite + 8 };
        yield return new(Zielart.Einsetzen, 0, zeile with { Breite = breite });

        if (frage == Editorfrage.Verwerfen)
        {
            yield return new(Zielart.Zurueck, 0, zweite);
            yield return new(Zielart.Weiter, 0, dritte);
            yield break;
        }

        yield return new(Zielart.Spaeter, 0, zweite);
        yield return new(Zielart.Zurueck, 0, dritte);
    }

    public Platz Blatttreffer(double x, double y, Blatt blatt) =>
        Blattplaetze(blatt).LastOrDefault(p => p.Feld.Enthaelt(x, y));

    /// <summary>Menü: eine Zeile je Punkt unter dem Namen; bei kleinem Feld rücken sie zusammen.</summary>
    public IEnumerable<Platz> Menueplaetze(Menue menue)
    {
        var oben = Vorschaukopf.Y + Vorschaukopf.Hoehe + 4;
        var hoehe = Math.Min(Fusszeile + 6, (Hoehe - Rand - oben) / Math.Max(1, menue.Punkte.Count));

        return menue.Punkte.Select((_, i) =>
            new Platz(Zielart.Punkt, i, new(Rand, oben + (i * hoehe), Raster.Spalten * Zelle, hoehe)));
    }

    /// <summary>Breite einer Taste im Tastenbild.</summary>
    public double Tastenbreite => Raster.Spalten * Zelle / Tastenbild.Spalten;

    /// <summary>Höhe einer Tastenreihe.</summary>
    public int Tastenhoehe => (int)Math.Min(Tastenbreite * 1.35, (Hoehe - (2 * Rand) - Ansichtsleiste - (3 * Fusszeile)) / 4.0);

    /// <summary>Oberkante der Tasten.</summary>
    public int Tastenoben => Vorschaukopf.Y + Vorschaukopf.Hoehe + 4;

    public IEnumerable<Platz> Tastenplaetze(Tastenbild bild)
    {
        foreach (var kappe in bild.Kappen)
        {
            yield return new(Zielart.Kappe, kappe.Code, new(
                Rand + (int)(kappe.Spalte * Tastenbreite),
                Tastenoben + (kappe.Reihe * Tastenhoehe),
                (int)Tastenbreite,
                Tastenhoehe));
        }

        var kopf = Vorschaukopf;
        var zu = new Rechteck(kopf.X + kopf.Breite - kopf.Hoehe, kopf.Y, kopf.Hoehe, kopf.Hoehe);
        yield return new(Zielart.Zurueck, 0, zu);

        if (bild.Modus != Tastenbildmodus.Belegen)
        {
            var breite = Math.Min(80, kopf.Breite / 3);
            yield return new(Zielart.Loesen, 0, zu with { X = zu.X - breite - 6, Breite = breite, Y = zu.Y + 2, Hoehe = zu.Hoehe - 4 });
        }

        if (bild.Frage is not null)
        {
            var knoepfe = Knopfzeile;
            var breite = Math.Min(170, (knoepfe.Breite - 8) / 2);
            yield return new(Zielart.Einsetzen, 0, knoepfe with { Breite = breite });
            yield return new(Zielart.Zurueck, 1, knoepfe with { X = knoepfe.X + breite + 8, Breite = breite });
        }
    }

    /// <summary>Was in der Vorschau anklickbar ist.</summary>
    public IEnumerable<Platz> Vorschauplaetze()
    {
        var knoepfe = Knopfzeile;
        var anzahl = Knoepfe ? 3 : 2;
        var breite = Math.Min(170, (knoepfe.Breite - (8 * (anzahl - 1))) / anzahl);
        yield return new(Zielart.Art, 0, Artzeile);
        yield return new(Zielart.Einsetzen, 0, knoepfe with { Breite = breite });

        if (Knoepfe)
        {
            yield return new(Zielart.Bearbeiten, 0, knoepfe with { X = knoepfe.X + breite + 8, Breite = breite });
        }

        yield return new(Zielart.Zurueck, 0, knoepfe with { X = knoepfe.X + ((anzahl - 1) * (breite + 8)), Breite = breite });
    }

    /// <summary>Die Knöpfe unter der Vorschau eines Ablaufs; der erste ist breiter.</summary>
    public IEnumerable<Platz> Ablaufplaetze()
    {
        var knoepfe = Knopfzeile;
        var weitere = Knoepfe ? 2 : 1;
        var start = Math.Min(220, knoepfe.Breite / 2);
        var breite = Math.Min(120, (knoepfe.Breite - start - (8 * weitere)) / weitere);
        yield return new(Zielart.Einsetzen, 0, knoepfe with { Breite = start });
        var x = knoepfe.X + start + 8;

        if (Knoepfe)
        {
            yield return new(Zielart.Bearbeiten, 0, knoepfe with { X = x, Breite = breite });
            x += breite + 8;
        }

        yield return new(Zielart.Zurueck, 0, knoepfe with { X = x, Breite = breite });
    }

    /// <summary>Alles, was im Feld anklickbar ist oder überschrieben wird, an seinem Ort.</summary>
    public IEnumerable<Platz> Ordne(Auswahl auswahl)
    {
        var breite = Raster.Spalten * Zelle / auswahl.Ansichten.Count;

        for (var i = 0; i < auswahl.Ansichten.Count; i++)
        {
            yield return new(Zielart.Ansicht, i, new(Rand + (i * breite), Rand, breite, Ansichtsleiste));
        }

        var abschnitte = auswahl.Aktuell.Abschnitte.Count;
        var reiter = Math.Min(Zelle, Raster.Spalten * Zelle / Math.Max(1, abschnitte));
        var oben = Rand + Ansichtsleiste + Suchzeile;

        for (var i = 0; i < abschnitte; i++)
        {
            yield return new(Zielart.Abschnitt, i, new(Rand + (i * reiter), oben, reiter, Abschnittsleiste));
        }

        foreach (var platz in Zeilenplaetze(auswahl))
        {
            yield return platz;
        }

        if (!Knoepfe)
        {
            yield break;
        }

        var suche = Suchfeld;
        yield return new(Zielart.Schliessen, 0, new(suche.X + suche.Breite - suche.Hoehe, suche.Y, suche.Hoehe, suche.Hoehe));

        foreach (var platz in Fussknoepfe())
        {
            yield return platz;
        }
    }

    // Die Knöpfe liegen über den Einträgen und gehen ihnen vor.
    public Platz Treffer(double x, double y, Auswahl auswahl) =>
        Ordne(auswahl).LastOrDefault(p => p.Feld.Enthaelt(x, y));

    /// <summary>Rechts in der Fußzeile: Favorit, Zahnrad, Tastenbild.</summary>
    public IEnumerable<Platz> Fussknoepfe()
    {
        var fuss = Fuss;
        var (schmal, breit) = (Math.Min(30, fuss.Breite / 6), Math.Min(52, fuss.Breite / 4));
        var x = fuss.X + fuss.Breite - schmal;
        var tasten = new Rechteck(x, fuss.Y + 2, schmal, fuss.Hoehe - 4);
        var zahnrad = tasten with { X = x - breit - 2, Breite = breit };

        return
        [
            new(Zielart.Favorit, 0, tasten with { X = zahnrad.X - schmal - 2 }),
            new(Zielart.Zahnrad, -1, zahnrad),
            new(Zielart.Tasten, 0, tasten),
        ];
    }

    private IEnumerable<Platz> Zeilenplaetze(Auswahl auswahl)
    {
        var raster = Rasterfeld;
        var y = raster.Y;

        foreach (var zeile in auswahl.Aktuell.Zeilen.Skip(auswahl.ErsteZeile))
        {
            var hoehe = zeile.Hoehe * Zelle / 2;

            if (y + hoehe > raster.Y + raster.Hoehe)
            {
                yield break;
            }

            if (zeile.Kopf)
            {
                yield return new(Zielart.Ueberschrift, zeile.Abschnitt, new(raster.X, y, raster.Breite, hoehe));
            }
            else
            {
                var breite = raster.Breite / auswahl.Aktuell.Abschnitte[zeile.Abschnitt].Spalten;

                for (var i = 0; i < zeile.Anzahl; i++)
                {
                    var feld = new Rechteck(raster.X + (i * breite), y, breite, hoehe);
                    yield return new(Zielart.Eintrag, zeile.Start + i, feld);

                    if (Knoepfe && auswahl.Aktuell.Eintrag(zeile.Start + i) is Baustein)
                    {
                        var zahnrad = Math.Min(hoehe, breite / 4);
                        yield return new(Zielart.Zahnrad, zeile.Start + i, feld with { X = feld.X + feld.Breite - zahnrad, Breite = zahnrad });
                    }
                }
            }

            y += hoehe;
        }
    }
}
