using EmojiFeld.Anwendung;
using EmojiFeld.Kern;
using EmojiFeld.Kern.Ablaeufe;
using EmojiFeld.Kern.Bausteine;
using SkiaSharp;
using SkiaSharp.HarfBuzz;

namespace EmojiFeld.Zeichnen;

/// <summary>Zeichnet Ansichten, Suchfeld, Abschnitte, Raster und Namenszeile.</summary>
public sealed class Feldzeichner : IFeldzeichner, IDisposable
{

    private static readonly string[] Ansichtsnamen = ["Start", "Emojis", "Symbole", "Kaomoji", "Bausteine"];

    private readonly Aussehen _aussehen;
    private readonly Farbschema _farben;
    private readonly bool _mitSuche;
    private readonly SKTypeface _emoji;
    private readonly SKShaper _former;
    private readonly SKFont _emojiSchrift;
    private readonly SKFont _reiterSchrift;
    private readonly Schriftbild _schrift;
    private readonly Vorschauzeichner _vorschau;
    private readonly Blattzeichner _blaetter;
    private readonly Titelzeichner _titel;
    private readonly Editorzeichner _editor;
    private readonly Listenzeichner _liste;
    private readonly Ablauflistenzeichner _ablaufliste;

    private Feldzeichner(Feldmass mass, SKTypeface emoji, Aussehen aussehen, bool mitSuche)
    {
        Mass = mass;
        _emoji = emoji;
        _aussehen = aussehen;
        _farben = aussehen.Farben;
        _mitSuche = mitSuche;
        _former = new SKShaper(emoji);
        _emojiSchrift = new SKFont(emoji, mass.Zelle * aussehen.EmojiProzent / 100f);
        _reiterSchrift = new SKFont(emoji, mass.Zelle * 0.45f);
        _schrift = new Schriftbild(aussehen);
        _vorschau = new Vorschauzeichner(() => Mass, _schrift);
        _blaetter = new Blattzeichner(
            () => Mass, _schrift, (leinwand, pinsel, zeichen, feld) => MaleEmoji(leinwand, pinsel, zeichen, _reiterSchrift, feld));
        _liste = new Listenzeichner(() => Mass, _schrift);
        _titel = new Titelzeichner(() => Mass, _schrift);
        _ablaufliste = new Ablauflistenzeichner(() => Mass, _schrift);
        _editor = new Editorzeichner(() => Mass, _schrift, _titel, _ablaufliste);
    }

    // Die Zellengröße ist fest; Spalten, Zeilen und Zoom ändern sich zur Laufzeit.
    public Feldmass Mass { get; set; }

    private Textsatz Satz => _schrift.Satz;

    private float Textgrad => _aussehen.Schriftgrad;

    private float Kleingrad => _aussehen.Schriftgrad * 0.88f;

    public static Ergebnis<Feldzeichner> Aus(
        Feldmass mass, string emojiSchriftpfad, Aussehen? aussehen = null, bool mitSuche = true)
    {
        var schrift = File.Exists(emojiSchriftpfad) ? SKTypeface.FromFile(emojiSchriftpfad) : null;

        return schrift is null
            ? Ergebnis<Feldzeichner>.Schlecht($"Emoji-Schrift nicht lesbar: {emojiSchriftpfad}")
            : Ergebnis<Feldzeichner>.Gut(new Feldzeichner(mass, schrift, aussehen ?? new Aussehen(), mitSuche));
    }

    /// <summary>
    /// Die Schrift kennt das Emoji, wenn es ohne fehlendes Zeichen und in der Breite eines einzigen
    /// Emojis gesetzt wird; eine unbekannte Verbindung zerfiele in mehrere.
    /// </summary>
    public bool KannDarstellen(string zeichen)
    {
        var satz = _former.Shape(zeichen, _emojiSchrift);

        return satz.Codepoints.Length > 0
            && Array.TrueForAll(satz.Codepoints, c => c != 0)
            && satz.Width < _emojiSchrift.Size * 1.8f;
    }

    public int Vorschauzeilen => _vorschau.SichtbareZeilen;

    public IReadOnlyList<string> Umbreche(string text) => _vorschau.Umbreche(text);

    public IReadOnlyList<string> UmbrecheGenau(string text) => _vorschau.UmbrecheGenau(text);

    public int Schreibstelle(Editierpuffer titel, double x) => _titel.Stelle(titel, x);

    public ITextbild Setze(string text, bool ablauf = false) => _editor.Setze(text, ablauf);

    public double Wertbreite(string wert, int stelle) => _ablaufliste.Wertbreite(wert, stelle);

    public int Wertstelle(string wert, double x) => _ablaufliste.Wertstelle(wert, x);

    // Ein Balken in der Breite des Feldes: links was läuft, rechts wie es stoppt; das Rechte bleibt immer ganz.
    public Feldbild ZeichneLauf(Laufanzeige anzeige, int skalierung)
    {
        var hoehe = Mass.Fusszeile + (2 * Mass.Rand);
        return Bild(skalierung, hoehe, (leinwand, pinsel) =>
        {
            var zeile = new Rechteck(Mass.Rand, Mass.Rand, Mass.Breite - (2 * Mass.Rand), Mass.Fusszeile);
            var breit = anzeige.Rechts.Length == 0 ? 0 : (int)Satz.Breite(anzeige.Rechts, Kleingrad) + 10;
            _schrift.Schreibe(leinwand, pinsel, anzeige.Rechts,
                zeile with { X = zeile.X + zeile.Breite - breit, Breite = breit + 8 }, Kleingrad, _farben.Gedaempft);
            _schrift.Schreibe(
                leinwand, pinsel, anzeige.Links, zeile with { Breite = zeile.Breite - breit }, Textgrad, _farben.Schrift);
        });
    }

    public Feldbild Zeichne(
        Auswahl auswahl, Verlauf verlauf, int skalierung, string? meldung = null, string? ungespeichert = null) =>
        Bild(skalierung, (leinwand, pinsel) => Male(leinwand, pinsel, auswahl, verlauf, meldung, ungespeichert));

    public Feldbild ZeichneBlatt(Blatt blatt, int skalierung) => Bild(skalierung, (leinwand, pinsel) =>
    {
        switch (blatt)
        {
            case Vorschau vorschau:
                _vorschau.Male(leinwand, pinsel, vorschau);
                break;
            case Menue menue:
                _blaetter.Male(leinwand, pinsel, menue);
                break;
            case Tastenbild bild:
                _blaetter.Male(leinwand, pinsel, bild);
                break;
            case Ablaufvorschau ablauf:
                _vorschau.Male(leinwand, pinsel, ablauf);
                break;
            case Titelblatt titel:
                _titel.Male(leinwand, pinsel, titel);
                break;
            case Editorblatt editor:
                _editor.Male(leinwand, pinsel, editor);
                break;
        }
    });

    private Feldbild Bild(int skalierung, Action<SKCanvas, SKPaint> inhalt) => Bild(skalierung, Mass.Hoehe, inhalt);

    // Grund mit runden Ecken, darauf der Inhalt; in der Breite des Feldes, mit dem Zoom.
    private Feldbild Bild(int skalierung, int hoehe, Action<SKCanvas, SKPaint> inhalt)
    {
        var aussen = new Abmessung(Mass.Aussen.Breite, ((hoehe * Mass.Zoom) + 50) / 100);
        var info = new SKImageInfo(
            aussen.Breite * skalierung, aussen.Hoehe * skalierung, SKColorType.Bgra8888, SKAlphaType.Premul);
        var pixel = new byte[info.BytesSize];

        using var bitmap = new SKBitmap(info);
        using (var leinwand = new SKCanvas(bitmap))
        {
            leinwand.Clear(SKColors.Transparent);
            // Bei 100 % genau die Skalierung; sonst füllt das Feld auch den gerundeten Rand.
            leinwand.Scale(info.Width / (float)Mass.Breite, info.Height / (float)hoehe);
            var deckung = (byte)(255 * _aussehen.Deckkraft / 100);
            using var pinsel = new SKPaint { IsAntialias = true, Color = _farben.Grund.WithAlpha(deckung) };
            leinwand.DrawRoundRect(0, 0, Mass.Breite, hoehe, _aussehen.Eckenradius, _aussehen.Eckenradius, pinsel);
            inhalt(leinwand, pinsel);
        }

        bitmap.GetPixelSpan().CopyTo(pixel);
        return new Feldbild(aussen.Breite, aussen.Hoehe, skalierung, pixel) { Zoom = Mass.Zoom };
    }

    public void Dispose()
    {
        _schrift.Dispose();
        _reiterSchrift.Dispose();
        _emojiSchrift.Dispose();
        _former.Dispose();
        _emoji.Dispose();
    }

    private void Male(
        SKCanvas leinwand, SKPaint pinsel, Auswahl auswahl, Verlauf verlauf, string? meldung, string? ungespeichert)
    {
        if (_mitSuche)
        {
            MaleSuchfeld(leinwand, pinsel, auswahl.Suche);
        }

        foreach (var platz in Mass.Ordne(auswahl))
        {
            MalePlatz(leinwand, pinsel, auswahl, verlauf, platz);
        }

        pinsel.Color = _farben.Linie;
        leinwand.DrawRect(Mass.Rand, Mass.Rasterfeld.Y - 1, Mass.Rasterfeld.Breite, 1, pinsel);
        if (meldung is not null)
        {
            MaleMeldung(leinwand, pinsel, meldung);
        }
        else
        {
            MaleFusszeile(leinwand, pinsel, auswahl, ungespeichert is not null);
        }

        MaleRollbalken(leinwand, pinsel, auswahl);
        MaleGriff(leinwand, pinsel);
    }

    // Drei schräge Striche in der Ecke unten rechts.
    private void MaleGriff(SKCanvas leinwand, SKPaint pinsel)
    {
        if (!Mass.Griff || !Mass.Knoepfe)
        {
            return;
        }

        pinsel.Color = _farben.Gedaempft;
        pinsel.StrokeWidth = 1.2f;
        var (rechts, unten) = (Mass.Breite - 3f, Mass.Hoehe - 3f);

        foreach (var laenge in (ReadOnlySpan<float>)[3f, 6.5f, 10f])
        {
            leinwand.DrawLine(rechts - laenge, unten, rechts, unten - laenge, pinsel);
        }
    }

    private void MalePlatz(SKCanvas leinwand, SKPaint pinsel, Auswahl auswahl, Verlauf verlauf, Platz platz)
    {
        var feld = platz.Feld;

        switch (platz.Art)
        {
            case Zielart.Ansicht:
                var aktiv = platz.Index == auswahl.AnsichtIndex && auswahl.Sonder is null;
                var name = Ansichtsnamen[platz.Index % Ansichtsnamen.Length];
                MaleMittig(leinwand, pinsel, name, feld, Passend(name, Textgrad, feld.Breite),
                    aktiv ? _farben.Schrift : _farben.Gedaempft);
                Unterstreiche(leinwand, pinsel, feld, aktiv);
                break;
            case Zielart.Abschnitt:
                MaleSinnbild(leinwand, pinsel, auswahl.Aktuell.Abschnitte[platz.Index].Sinnbild, feld);
                Unterstreiche(leinwand, pinsel, feld, platz.Index == auswahl.Abschnitt);
                break;
            case Zielart.Ueberschrift:
                pinsel.Color = _farben.Gedaempft;
                Satz.Zeichne(leinwand, auswahl.Aktuell.Abschnitte[platz.Index].Titel,
                    feld.X + 4, feld.Y + feld.Hoehe - 6, Kleingrad, pinsel);
                break;
            case Zielart.Eintrag:
                MaleEintrag(leinwand, pinsel, auswahl, verlauf, platz);
                break;
            default:
                _liste.MaleKnopf(leinwand, pinsel, auswahl, verlauf, platz);
                break;
        }
    }

    private void MaleEintrag(SKCanvas leinwand, SKPaint pinsel, Auswahl auswahl, Verlauf verlauf, Platz platz)
    {
        var feld = platz.Feld;

        if (platz.Index == auswahl.Index)
        {
            pinsel.Color = _farben.Markierung;
            leinwand.DrawRoundRect(feld.X + 1, feld.Y + 1, feld.Breite - 2, feld.Hoehe - 2, 6, 6, pinsel);
        }

        var gewaehlt = auswahl.Aktuell.Eintrag(platz.Index);

        if (gewaehlt is Baustein baustein)
        {
            _liste.MaleBaustein(leinwand, pinsel, baustein, verlauf.Favoriten.Contains(baustein.Schluessel), feld);
            return;
        }

        if (gewaehlt is not Emoji eintrag)
        {
            _schrift.Schreibe(leinwand, pinsel, gewaehlt!.Name, feld, Textgrad, _farben.Schrift);
            return;
        }

        if (eintrag.Schrift)
        {
            var grad = eintrag.Zeichen.Length > 2 ? Textgrad : Mass.Zelle * 0.5f;
            MaleMittig(leinwand, pinsel, eintrag.Zeichen, feld, Passend(eintrag.Zeichen, grad, feld.Breite), _farben.Schrift);
        }
        else
        {
            MaleEmoji(leinwand, pinsel, verlauf.Fassung(eintrag), _emojiSchrift, feld);
        }

        MaleMarken(leinwand, pinsel, auswahl, verlauf, eintrag, feld);
    }

    // Stern oben rechts: Favorit. Dreieck unten rechts: es gibt Hauttöne.
    private void MaleMarken(SKCanvas leinwand, SKPaint pinsel, Auswahl auswahl, Verlauf verlauf, Emoji eintrag, Rechteck feld)
    {
        if (verlauf.Favoriten.Contains(eintrag.Schluessel) && auswahl.Aktuell.Art != Ansichtsart.Toene)
        {
            pinsel.Color = new SKColor(0xF5, 0xB9, 0x1E);
            leinwand.DrawCircle(feld.X + feld.Breite - 6, feld.Y + 6, 3, pinsel);
        }

        if (eintrag.Toene.Count > 0)
        {
            pinsel.Color = _farben.Gedaempft;
            using var bauer = new SKPathBuilder();
            bauer.MoveTo(feld.X + feld.Breite - 3, feld.Y + feld.Hoehe - 8);
            bauer.LineTo(feld.X + feld.Breite - 3, feld.Y + feld.Hoehe - 3);
            bauer.LineTo(feld.X + feld.Breite - 8, feld.Y + feld.Hoehe - 3);
            bauer.Close();
            using var dreieck = bauer.Detach();
            leinwand.DrawPath(dreieck, pinsel);
        }
    }

    private void MaleSuchfeld(SKCanvas leinwand, SKPaint pinsel, string suche)
    {
        var feld = Mass.Suchfeld;
        pinsel.Color = _farben.Mulde;
        leinwand.DrawRoundRect(feld.X, feld.Y, feld.Breite, feld.Hoehe, 6, 6, pinsel);
        MaleEmoji(leinwand, pinsel, "🔍", _reiterSchrift, new Rechteck(feld.X, feld.Y, 30, feld.Hoehe));

        var x = feld.X + 34;
        pinsel.Color = suche.Length == 0 ? _farben.Gedaempft : _farben.Schrift;
        var grundlinie = feld.Y + (feld.Hoehe / 2f) + (Textgrad * 0.36f);
        Satz.Zeichne(leinwand, suche.Length == 0 ? "Zum Suchen tippen" : suche, x, grundlinie, Textgrad, pinsel);

        if (suche.Length > 0)
        {
            pinsel.Color = _farben.Markierung;
            leinwand.DrawRect(x + Satz.Breite(suche, Textgrad) + 1, feld.Y + 5, 1.5f, feld.Hoehe - 10, pinsel);
        }
    }

    // Zum gewählten Eintrag; wartet ein Entwurf, steht links davor seine Marke.
    private void MaleFusszeile(SKCanvas leinwand, SKPaint pinsel, Auswahl auswahl, bool entwurf)
    {
        if (entwurf)
        {
            _liste.MaleEntwurf(leinwand, pinsel);
        }

        var fuss = Mass.Namensfeld(entwurf);

        if (Mass.Knoepfe)
        {
            _liste.MaleFuss(leinwand, pinsel, auswahl, fuss);
        }
        else
        {
            MaleFuss(leinwand, pinsel, auswahl, fuss);
        }
    }

    private void MaleFuss(SKCanvas leinwand, SKPaint pinsel, Auswahl auswahl, Rechteck fuss)
    {
        var (name, hinweis) = auswahl.Gewaehlt is { } eintrag
            ? (eintrag.Name, eintrag is Emoji { Toene.Count: > 0 } ? "⇧⏎ Hautton · Strg+⏎ Favorit" : "Strg+⏎ Favorit")
            : (auswahl.Suche.Length > 0 ? "Nichts gefunden" : "Noch nichts benutzt", "Tab: weiter");

        var rechts = Satz.Breite(hinweis, Kleingrad);

        // In einem schmalen Feld geht der Name vor.
        if (rechts > fuss.Breite * 0.6f)
        {
            rechts = 0;
        }
        else
        {
            pinsel.Color = _farben.Gedaempft;
            Satz.Zeichne(leinwand, hinweis, fuss.X + fuss.Breite - rechts - 4, Fusslinie(fuss), Kleingrad, pinsel);
        }

        pinsel.Color = _farben.Schrift;
        Satz.Zeichne(leinwand, Satz.Gekuerzt(name, Textgrad, fuss.Breite - rechts - 20),
            fuss.X + 4, Fusslinie(fuss), Textgrad, pinsel);
    }

    private void MaleMeldung(SKCanvas leinwand, SKPaint pinsel, string meldung)
    {
        var fuss = Mass.Fuss;
        pinsel.Color = new SKColor(0xF5, 0xB9, 0x1E);
        Satz.Zeichne(leinwand, Satz.Gekuerzt(meldung, Kleingrad, fuss.Breite - 8),
            fuss.X + 4, Fusslinie(fuss), Kleingrad, pinsel);
    }

    private void MaleRollbalken(SKCanvas leinwand, SKPaint pinsel, Auswahl auswahl)
    {
        var zeilen = auswahl.Aktuell.Zeilen;
        var gesamt = zeilen.Sum(z => z.Hoehe) * Mass.Zelle / 2f;
        var raster = Mass.Rasterfeld;

        if (gesamt <= raster.Hoehe)
        {
            return;
        }

        var davor = zeilen.Take(auswahl.ErsteZeile).Sum(z => z.Hoehe) * Mass.Zelle / 2f;
        var laenge = Math.Max(12, raster.Hoehe * raster.Hoehe / gesamt);
        var oben = raster.Y + ((raster.Hoehe - laenge) * Math.Min(1, davor / (gesamt - raster.Hoehe)));
        pinsel.Color = _farben.Linie;
        leinwand.DrawRoundRect(Mass.Breite - 5, oben, 3, laenge, 1.5f, 1.5f, pinsel);
    }

    private void Unterstreiche(SKCanvas leinwand, SKPaint pinsel, Rechteck feld, bool aktiv)
    {
        if (aktiv)
        {
            pinsel.Color = _farben.Markierung;
            leinwand.DrawRect(feld.X + 4, feld.Y + feld.Hoehe - 3, feld.Breite - 8, 3, pinsel);
        }
    }

    // Reiter eines Abschnitts: Farb-Emoji, sonst (€, →, Ω) in Schrift.
    private void MaleSinnbild(SKCanvas leinwand, SKPaint pinsel, string sinnbild, Rechteck feld)
    {
        if (KannDarstellen(sinnbild))
        {
            MaleEmoji(leinwand, pinsel, sinnbild, _reiterSchrift, feld);
        }
        else
        {
            MaleMittig(leinwand, pinsel, sinnbild, feld, Mass.Zelle * 0.4f, _farben.Schrift);
        }
    }

    private float Fusslinie(Rechteck fuss) => fuss.Y + (fuss.Hoehe / 2f) + (Textgrad * 0.36f);

    // Verkleinert die Schrift, bis der Text ins Feld passt.
    private float Passend(string text, float grad, int breite) =>
        grad * Math.Min(1, (breite - 6) / Math.Max(1, Satz.Breite(text, grad)));

    private void MaleMittig(SKCanvas leinwand, SKPaint pinsel, string text, Rechteck feld, float grad, SKColor farbe)
    {
        pinsel.Color = farbe;
        var x = feld.X + ((feld.Breite - Satz.Breite(text, grad)) / 2);
        Satz.Zeichne(leinwand, text, x, feld.Y + (feld.Hoehe / 2f) + (grad * 0.36f), grad, pinsel);
    }

    private void MaleEmoji(SKCanvas leinwand, SKPaint pinsel, string zeichen, SKFont schrift, Rechteck feld)
    {
        var grundlinie = feld.Y + (feld.Hoehe / 2f) + (schrift.Size * 0.36f);
        pinsel.Color = SKColors.White;
        leinwand.DrawShapedText(_former, zeichen, feld.X + (feld.Breite / 2f), grundlinie, SKTextAlign.Center, schrift, pinsel);
    }
}
