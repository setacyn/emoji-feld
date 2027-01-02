using EmojiFeld.Anwendung;
using EmojiFeld.Kern;
using EmojiFeld.Kern.Ablaeufe;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Tests;

/// <summary>
/// Der Editor an den Ports: öffnen, schreiben, speichern, Konflikt, Entwurf, Tasten und Maus. Das nachgestellte
/// Textfeld fasst zehn Zeichen je Zeile und drei Zeilen, zehn Punkte je Zeichen, zwanzig je Zeile.
/// </summary>
public sealed class EditorAnwendungTests
{
    private const int TasteE = 18;
    private const int TasteS = 31;
    private const int TasteC = 46;
    private const int TasteV = 47;
    private const int TasteX = 45;
    private const int TasteY = 21;
    private const int TasteZ = 44;
    private const int Akzent = 13;
    private const int Zoomtaste = 27;
    private const int F2 = Tastencodes.F2;
    private const string Gruss = "datei:Eigene.md#Gruß";
    private const string Lauf = "ablauf:a.ablauf#Lauf";
    private const string Datum = "vorlage:datum";
    private const string Taste = "taste:g";
    private const string Lang = "datei:Eigene.md#Lang";

    private static readonly Feldmass Mass = new(40, Beispiele.Klein) { Knoepfe = true };

    private readonly Attrappe _welt = new();
    private readonly Uhr _uhr = new();
    private Feldsteuerung _feld;

    public EditorAnwendungTests()
    {
        foreach (var (code, zeichen) in new[]
                 {
                     (TasteE, "e"), (TasteS, "s"), (TasteC, "c"), (TasteV, "v"), (TasteX, "x"), (TasteY, "y"),
                     (TasteZ, "z"),
                 })
        {
            _welt.Belegung[code] = zeichen;
            _welt.Beschriftung[code] = zeichen;
        }

        _welt.Beschriftung[Zoomtaste] = "+";
        _welt.Akzenttasten.Add(Akzent);
        var bausteine = new[]
        {
            new Baustein(Gruss, "Gruß", "Eigene", Herkunft.Datei) { Zeilen = 1 },
            new Baustein(Lang, "Lang", "Eigene", Herkunft.Datei) { Zeilen = 9 },
            new Baustein(Lauf, "Lauf", "a", Herkunft.Ablauf) { Zeilen = 1 },
            new Baustein(Datum, "Datum", "Datum und Zeit", Herkunft.Vorlage) { Zeilen = 1 },
            new Baustein(Taste, "Strg+g", "Tasten", Herkunft.Text) { Zeilen = 1 },
        };
        _welt.Bestand = new Bausteinbestand(
            bausteine.ToDictionary(b => b.Schluessel),
            new Belegungstafel([KeyValuePair.Create(new Kuerzel("g", false), Taste)]));
        _welt.Texte[Gruss] = Ergebnis<string>.Gut("Gruß");
        _welt.Texte[Lang] = Ergebnis<string>.Gut("eins\nzwei drei vier fünf\nsechs\nsieben\nacht\nneun\nzehn\nelf\nzwölf");
        _welt.Texte[Datum] = Ergebnis<string>.Gut("{datum}");
        _welt.Texte[Taste] = Ergebnis<string>.Gut("T");
        _welt.Schritte[Lauf] = Ergebnis<Ablauf>.Gut(new Ablauf([new Textschritt("x", 0)], 1, Stoppart.Taste));
        _welt.Texte[Lauf] = Ergebnis<string>.Gut("text \"x\"");
        _feld = Baue(Ablaufansicht.Liste);
    }

    private Feldsteuerung Baue(Ablaufansicht ansicht)
    {
        var einstellungen = new Feldeinstellungen(
            Beispiele.Klein, 5, 3, TimeSpan.FromMilliseconds(400), TimeSpan.FromMilliseconds(40), Tastencodes.Punkt,
            Tippmodus.Suchen)
        {
            Kuerzel = Kuerzelmodus.Alle,
            Bausteine = true,
            Ablaeufe = true,
            GroesseAenderbar = true,
            AblaufAnsicht = ansicht,
        };
        var feld = new Feldsteuerung(_welt.Ausgaenge(), einstellungen, Mass, _uhr);
        Assert.True(feld.Starte().Ok);
        feld.TextfeldAktiviert();
        Assert.Equal(Umschaltergebnis.Geoeffnet, feld.Umschalten());
        return feld;
    }

    private Editorblatt Blatt => _welt.Editorbild ?? throw new Xunit.Sdk.XunitException("kein Editor offen");

    private Editierpuffer Puffer => Blatt.Entwurf.Inhalt!.Puffer;

    private string Text => Puffer.Text;

    private string Titel => Blatt.Entwurf.Titel.Text;

    // „|“ steht für den Cursor, „[…]“ für die Markierung.
    private string Gezeigt()
    {
        var (von, bis) = Puffer.Markierung;
        return von == bis ? Text.Insert(Puffer.Cursor, "|") : Text.Insert(bis, "]").Insert(von, "[");
    }

    private void Tippe(params int[] codes)
    {
        foreach (var code in codes)
        {
            _feld.Taste(1, code, gedrueckt: true);
            _feld.Taste(2, code, gedrueckt: false);
        }
    }

    private void Mit(int zusatz, params int[] codes)
    {
        _feld.Taste(1, zusatz, gedrueckt: true);
        Tippe(codes);
        _feld.Taste(2, zusatz, gedrueckt: false);
    }

    private void Strg(params int[] codes) => Mit(Tastencodes.StrgLinks, codes);

    private void Speichere() => Strg(Tastencodes.Enter);

    private void Zur(string schluessel)
    {
        if (_feld.Stand.Menue)
        {
            Tippe(Tastencodes.Esc);
        }

        for (var i = 0; _feld.Stand.Ansicht != "Bausteine"; i++)
        {
            Assert.True(i < 8, "die Ansicht „Bausteine“ fehlt");
            Strg(Tastencodes.Tab);
        }

        Tippe(Tastencodes.Pos1);

        for (var i = 0; _welt.Rasterbild!.Gewaehlt!.Schluessel != schluessel; i++)
        {
            Assert.True(i < 60, schluessel + " steht nicht in der Liste");
            Tippe(i < 30 ? Tastencodes.Runter : Tastencodes.Hoch);
        }
    }

    private void Bearbeite(string schluessel = Gruss)
    {
        Zur(schluessel);
        Tippe(F2, TasteE);
        Assert.True(_feld.Stand.Editor);
    }

    private Rechteck Platz(Zielart art) => Mass.Blattplaetze(_welt.Blattbild!).First(p => p.Art == art).Feld;

    private void Klicke(Zielart art)
    {
        var feld = Platz(art);
        _feld.Klick(feld.X + (feld.Breite / 2.0), feld.Y + (feld.Hoehe / 2.0));
    }

    // Die Mitte der Stelle „spalte“ in der sichtbaren Zeile „zeile“ des Textfelds.
    private static (double X, double Y) Punkt(int spalte, int zeile) =>
        (Mass.Editorfeld.X + (spalte * 10), Mass.Editorfeld.Y + (zeile * 20) + 5);

    private bool Greife(int spalte, int zeile)
    {
        var (x, y) = Punkt(spalte, zeile);
        return _feld.GreifeText(x, y);
    }

    private void Ziehe(int spalte, int zeile)
    {
        var (x, y) = Punkt(spalte, zeile);
        ZieheNach(x, y);
    }

    // Eine Zugbewegung wirkt beim nächsten Takt.
    private void ZieheNach(double x, double y)
    {
        _feld.ZieheText(x, y);
        _feld.Takt();
    }

    private void Warte(int millisekunden)
    {
        _uhr.Vor(millisekunden);
        _feld.Takt();
    }

    private void SchliesseUndOeffne()
    {
        Assert.Equal(Umschaltergebnis.Geschlossen, _feld.Umschalten());
        Assert.Equal(Umschaltergebnis.Geoeffnet, _feld.Umschalten());
    }

    // ---- Öffnen ----

    [Theory]
    [InlineData(Gruss, "Gruß", "Gruß", "Eigene")]
    [InlineData(Lauf, "Lauf", "text \"x\"", "a")]
    [InlineData(Datum, "Datum", "{datum}", "Eigene")] // gespeichert wird eine eigene Fassung
    [InlineData(Taste, "Strg+g", "T", "Tasten")]
    public void Text_bearbeiten_oeffnet_den_Editor_im_Feld_im_Text_mit_dem_Cursor_am_Ende(
        string schluessel, string titel, string text, string sammlung)
    {
        Bearbeite(schluessel);

        Assert.Equal((titel, text + "|", sammlung), (Titel, Gezeigt(), Blatt.Sammlung));
        Assert.False(Blatt.Entwurf.ImTitel);
        Assert.False(Blatt.Entwurf.Geaendert);
        Assert.Empty(_welt.Getan);
        Assert.False(_feld.Stand.Titel);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Text_bearbeiten_geht_auch_mit_Enter_und_Maus_im_Zahnrad(bool maus)
    {
        Zur(Gruss);
        Tippe(F2);
        var index = _welt.Menuebild!.Punkte.Select(p => p.Wahl).ToList().IndexOf(Menuewahl.Bearbeiten);

        if (maus)
        {
            var punkt = Mass.Menueplaetze(_welt.Menuebild).Single(p => p.Index == index).Feld;
            _feld.Klick(punkt.X + 5, punkt.Y + 2);
        }
        else
        {
            Tippe([.. Enumerable.Repeat(Tastencodes.Runter, index), Tastencodes.Enter]);
        }

        Assert.Equal("Gruß", Text);
    }

    [Theory]
    [InlineData(Lang)]
    [InlineData(Lauf)]
    public void Bearbeiten_in_der_Vorschau_oeffnet_den_Editor_und_Esc_fuehrt_dorthin_zurueck(string schluessel)
    {
        Zur(schluessel);
        Tippe(Tastencodes.Enter);
        Assert.True(_feld.Stand.Vorschau);

        Klicke(Zielart.Bearbeiten);

        Assert.True(_feld.Stand.Editor);
        Tippe(Tastencodes.Esc);
        Assert.True(_feld.Stand.Vorschau);
        Assert.Empty(_welt.Freigegeben);
        Assert.Empty(_welt.Getan);
    }

    [Theory]
    [InlineData(Aussengrund.ZuGross, "Der Text ist für das Feld zu groß")]
    [InlineData(Aussengrund.KeinUtf8, "kein UTF-8")]
    public void Was_der_Editor_nicht_kann_geht_nach_aussen_und_sagt_beim_naechsten_Oeffnen_warum(
        Aussengrund grund, string warum)
    {
        _welt.NurAussen[Gruss] = grund;
        Zur(Gruss);
        Tippe(F2);
        Assert.Contains(_welt.Menuebild!.Punkte, p => p.Text.Contains("↗ " + grund.Kurz(), StringComparison.Ordinal));

        Tippe(TasteE);

        Assert.Equal(["editor /daten/" + Gruss], _welt.Getan);
        Assert.False(_feld.Stand.Offen);
        _feld.Umschalten();
        Assert.StartsWith("Außen geöffnet: ", _welt.Meldung, StringComparison.Ordinal);
        Assert.Contains(warum, _welt.Meldung, StringComparison.Ordinal);
        _feld.Umschalten();
        _feld.Umschalten();
        Assert.Null(_welt.Meldung); // nur einmal
    }

    [Fact]
    public void Laesst_sich_ein_Text_nicht_lesen_steht_der_Grund_in_der_Fusszeile()
    {
        _welt.Texte[Gruss] = Ergebnis<string>.Schlecht("Datei nicht lesbar");

        Zur(Gruss);
        Tippe(F2, TasteE);

        Assert.Equal("Datei nicht lesbar", _welt.Meldung);
        Assert.False(_feld.Stand.Editor);
    }

    // ---- Schreiben, Felder, Tasten ----

    [Fact]
    public void Enter_bricht_um_Tab_rueckt_ein_und_Umschalt_Tab_fuehrt_in_den_Titel()
    {
        Bearbeite();

        Tippe(Tastencodes.Enter, Tastencodes.Tab, TasteX, Tastencodes.ZiffernblockEnter, TasteE);
        Assert.Equal("Gruß\n\tx\ne", Text);

        Mit(Tastencodes.UmschaltLinks, Tastencodes.Tab);
        Assert.True(Blatt.Entwurf.ImTitel);
        Tippe(TasteY);
        Assert.Equal("Grußy", Titel);
        Tippe(Tastencodes.Tab, TasteZ); // Tab führt zurück in den Text
        Assert.Equal("Gruß\n\tx\nez", Text);

        Mit(Tastencodes.UmschaltLinks, Tastencodes.Tab);
        Tippe(Tastencodes.Enter, TasteS); // Enter im Titel ebenso
        Assert.Equal("Gruß\n\tx\nezs", Text);
    }

    [Theory]
    [InlineData(Datum)]
    [InlineData(Taste)]
    public void Bei_Vorlage_und_Texttaste_steht_der_Titel_fest(string schluessel)
    {
        Bearbeite(schluessel);

        Mit(Tastencodes.UmschaltLinks, Tastencodes.Tab);
        Tippe(TasteX);

        Assert.False(Blatt.Entwurf.ImTitel);
        Assert.EndsWith("x", Text, StringComparison.Ordinal);
        Assert.DoesNotContain(Mass.Blattplaetze(Blatt), p => p.Art == Zielart.Titelfeld);
    }

    [Fact]
    public void Auf_und_Ab_gehen_nach_sichtbaren_Zeilen_und_merken_die_Spalte()
    {
        Bearbeite(Lang); // „eins“ · „zwei drei “ · „vier fünf“ · „sechs“ · „sieben“ …
        Strg(Tastencodes.Pos1);
        Tippe(Tastencodes.Runter, Tastencodes.Rechts, Tastencodes.Rechts, Tastencodes.Rechts, Tastencodes.Rechts,
            Tastencodes.Rechts, Tastencodes.Rechts, Tastencodes.Rechts);
        Assert.StartsWith("eins\nzwei dr|ei", Gezeigt(), StringComparison.Ordinal);

        Tippe(Tastencodes.Hoch); // die erste Zeile ist kürzer
        Assert.StartsWith("eins|\n", Gezeigt(), StringComparison.Ordinal);
        Tippe(Tastencodes.Runter); // zurück an die gemerkte Spalte
        Assert.StartsWith("eins\nzwei dr|ei", Gezeigt(), StringComparison.Ordinal);
        Tippe(Tastencodes.Runter); // die Fortsetzung der umbrochenen Zeile
        Assert.Contains("vier fü|nf", Gezeigt(), StringComparison.Ordinal);
        Tippe(Tastencodes.Links, Tastencodes.Runter); // eine neue Spalte
        Assert.Contains("sechs|\n", Gezeigt(), StringComparison.Ordinal);

        Tippe(Tastencodes.BildRunter); // eine Seite sind hier zwei Zeilen
        Assert.Contains("acht|\n", Gezeigt(), StringComparison.Ordinal);
        Tippe(Tastencodes.BildHoch, Tastencodes.BildHoch, Tastencodes.BildHoch, Tastencodes.BildHoch, Tastencodes.BildHoch);
        Assert.StartsWith("|eins", Gezeigt(), StringComparison.Ordinal);
        Tippe(Tastencodes.BildRunter, Tastencodes.BildRunter, Tastencodes.BildRunter, Tastencodes.BildRunter,
            Tastencodes.BildRunter, Tastencodes.BildRunter, Tastencodes.BildRunter);
        Assert.EndsWith("zwölf|", Gezeigt(), StringComparison.Ordinal);
    }

    [Fact]
    public void Pos1_und_Ende_gelten_der_sichtbaren_Zeile_mit_Strg_dem_Text()
    {
        Bearbeite(Lang);
        Strg(Tastencodes.Pos1);
        Tippe(Tastencodes.Runter, Tastencodes.Ende);
        Assert.StartsWith("eins\nzwei drei| vier", Gezeigt(), StringComparison.Ordinal);
        Tippe(Tastencodes.Pos1);
        Assert.StartsWith("eins\n|zwei", Gezeigt(), StringComparison.Ordinal);
        Tippe(Tastencodes.Runter, Tastencodes.Ende); // die Fortsetzung
        Assert.Contains("vier fünf|\n", Gezeigt(), StringComparison.Ordinal);
        Mit(Tastencodes.UmschaltLinks, Tastencodes.Pos1);
        Assert.Contains("zwei drei [vier fünf]", Gezeigt(), StringComparison.Ordinal);

        Strg(Tastencodes.Ende);
        Assert.EndsWith("zwölf|", Gezeigt(), StringComparison.Ordinal);
        Strg(Tastencodes.Pos1);
        Assert.StartsWith("|eins", Gezeigt(), StringComparison.Ordinal);
    }

    [Fact]
    public void Markieren_mit_Umschalt_und_Strg_A_Wortschritte_und_Loeschen()
    {
        Bearbeite(Lang);
        Strg(Tastencodes.Pos1);

        Mit(Tastencodes.UmschaltLinks, Tastencodes.Rechts, Tastencodes.Rechts, Tastencodes.Runter);
        Assert.StartsWith("[eins\nzw]ei", Gezeigt(), StringComparison.Ordinal);
        Tippe(Tastencodes.Entf);
        Assert.StartsWith("|ei drei", Gezeigt(), StringComparison.Ordinal);
        Strg(Tastencodes.Rechts);
        Assert.StartsWith("ei |drei", Gezeigt(), StringComparison.Ordinal);
        Strg(Tastencodes.Entf);
        Assert.StartsWith("ei |vier", Gezeigt(), StringComparison.Ordinal);
        Strg(Tastencodes.Ruecktaste);
        Assert.StartsWith("|vier", Gezeigt(), StringComparison.Ordinal);
        Strg(30); // ohne Beschriftung „a“: nichts
        _welt.Beschriftung[30] = "a";
        Strg(30);
        Assert.Equal((0, Text.Length), Puffer.Markierung);
        Tippe(TasteX);
        Assert.Equal("x", Text);
    }

    [Fact]
    public void Zuruecknehmen_und_Wiederholen_mit_Tasten_und_Knoepfen()
    {
        Bearbeite();
        Tippe(TasteX, TasteY);

        Strg(TasteZ);
        Assert.Equal("Gruß", Text);
        Strg(TasteY);
        Assert.Equal("Grußxy", Text);
        Klicke(Zielart.Rueckgaengig);
        Assert.Equal("Gruß", Text);
        Klicke(Zielart.Wiederholen);
        Assert.Equal("Grußxy", Text);
        Strg(TasteZ);
        _feld.Taste(1, Tastencodes.UmschaltLinks, gedrueckt: true);
        Strg(TasteZ); // Strg+Umschalt+Z
        _feld.Taste(2, Tastencodes.UmschaltLinks, gedrueckt: false);
        Assert.Equal("Grußxy", Text);
    }

    [Fact]
    public void Halten_wiederholt_Cursor_und_Loeschen_und_Zuruecknehmen_nur_mit_Strg()
    {
        Bearbeite();
        _feld.Taste(1, Tastencodes.Links, gedrueckt: true);
        Warte(400);
        Warte(40);
        _feld.Taste(2, Tastencodes.Links, gedrueckt: false);
        Assert.Equal("G|ruß", Gezeigt());
        _feld.Taste(1, Tastencodes.Enter, gedrueckt: true);
        Warte(400);
        _feld.Taste(2, Tastencodes.Enter, gedrueckt: false);
        Assert.Equal("G\n\nruß", Text); // auch der Umbruch wiederholt sich

        _feld.Taste(1, Tastencodes.StrgLinks, gedrueckt: true);
        _feld.Taste(1, TasteZ, gedrueckt: true);
        Assert.Equal("G\nruß", Text);
        _feld.Taste(2, Tastencodes.StrgLinks, gedrueckt: false);
        Warte(1000);
        Assert.Equal("G\nruß", Text); // ohne Strg hört es auf
        _feld.Taste(2, TasteZ, gedrueckt: false);
    }

    [Fact]
    public void Halten_markiert_nur_mit_Umschalt_weiter()
    {
        Bearbeite();
        _feld.Taste(1, Tastencodes.UmschaltLinks, gedrueckt: true);
        _feld.Taste(1, Tastencodes.Links, gedrueckt: true);
        _feld.Taste(2, Tastencodes.UmschaltLinks, gedrueckt: false);
        Warte(1000);
        _feld.Taste(2, Tastencodes.Links, gedrueckt: false);

        Assert.Equal("Gru[ß]", Gezeigt());
    }

    [Theory]
    [InlineData(TasteC)]
    [InlineData(TasteX)]
    public void Kopieren_geht_noch_nicht_und_sagt_das(int taste)
    {
        Bearbeite();

        Strg(taste);

        Assert.Equal("Kopieren geht im Editor noch nicht", Blatt.Hinweis);
        Assert.Equal("Gruß", Text);
        Tippe(TasteE);
        Assert.Null(Blatt.Hinweis);
    }

    [Fact]
    public void Ein_Text_waechst_nicht_ueber_64_KiB()
    {
        _welt.Texte[Gruss] = Ergebnis<string>.Gut(new string('a', 65535));
        Bearbeite();

        Tippe(TasteE);
        Assert.Equal(65536, Text.Length);
        Tippe(TasteX);
        Assert.Equal(65536, Text.Length);
        Assert.Contains("64 KiB", Blatt.Hinweis, StringComparison.Ordinal);
        _welt.Belegung[TasteX] = "ü";
        Tippe(Tastencodes.Ruecktaste, TasteX); // ein Zeichen, zwei Byte: zu viel
        Assert.Equal(65535, Text.Length);
        Tippe(TasteE);
        Assert.Equal(65536, Text.Length);
    }

    // ---- Speichern ----

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Speichern_schreibt_und_waehlt_den_Eintrag_im_Raster(bool maus)
    {
        Bearbeite();
        Tippe(TasteX);

        if (maus)
        {
            Klicke(Zielart.Einsetzen);
        }
        else
        {
            Strg(TasteS);
        }

        Assert.Equal(["speichere " + Gruss + " - Grußx"], _welt.Getan);
        Assert.Null(_welt.Blattbild);
        Assert.Equal(Gruss, _welt.Rasterbild!.Gewaehlt!.Schluessel);
        SchliesseUndOeffne();
        Assert.False(_feld.Stand.Editor);
    }

    [Fact]
    public void Ohne_Aenderung_wird_nicht_geschrieben()
    {
        Bearbeite();
        Tippe(TasteX, Tastencodes.Ruecktaste);
        Mit(Tastencodes.UmschaltLinks, Tastencodes.Tab);
        _welt.Belegung[Tastencodes.Leertaste] = " ";
        Tippe(Tastencodes.Leertaste); // Leerraum am Titel zählt nicht

        Speichere();

        Assert.Empty(_welt.Getan);
        Assert.Equal(Gruss, _welt.Rasterbild!.Gewaehlt!.Schluessel);
        Assert.Null(_welt.Blattbild);
    }

    [Fact]
    public void Titel_und_Text_zusammen_ziehen_Favorit_und_Freigabe_mit()
    {
        var neu = new Baustein("datei:x", "x", "a", Herkunft.Ablauf);
        _welt.NachDemSchreiben = b => b with
        {
            Bausteine = b.Bausteine.Values.Where(a => a.Schluessel != Lauf).Append(neu).ToDictionary(a => a.Schluessel),
        };
        _welt.Freigegeben.Add((Lauf, "abdruck", "kate"));
        Zur(Lauf);
        Strg(Tastencodes.Enter); // Favorit
        Bearbeite(Lauf);
        Mit(Tastencodes.UmschaltLinks, Tastencodes.Tab);
        Strg(Tastencodes.Ruecktaste);
        Tippe(TasteX);

        Speichere();

        Assert.Equal(["speichere " + Lauf + " x text \"x\""], _welt.Getan);
        Assert.Equal(["datei:x"], _welt.Verlauf.Favoriten);
        Assert.Equal(("datei:x", "abdruck", "kate"), Assert.Single(_welt.Freigegeben));
        Assert.Equal("datei:x", _welt.Rasterbild!.Gewaehlt!.Schluessel);
    }

    [Fact]
    public void Ein_leerer_Titel_bei_einem_vorhandenen_Eintrag_wird_abgelehnt()
    {
        Bearbeite();
        Mit(Tastencodes.UmschaltLinks, Tastencodes.Tab);
        Strg(Tastencodes.Ruecktaste);

        Speichere();

        Assert.Equal("Der Name darf nicht leer sein.", Blatt.Hinweis);
        Assert.Empty(_welt.Getan);
    }

    [Fact]
    public void Scheitert_das_Speichern_bleibt_der_Editor_mit_dem_Grund_und_der_Entwurf()
    {
        _welt.Speichern = (_, _, _) => new Speicherung.Gescheitert("Die Datei lässt sich nicht ändern.");
        Bearbeite();
        Tippe(TasteX);

        Speichere();

        Assert.Equal("Die Datei lässt sich nicht ändern.", Blatt.Hinweis);
        SchliesseUndOeffne();
        Assert.Equal("Grußx", Text);
    }

    [Fact]
    public void Ein_Warnhinweis_nach_dem_Speichern_steht_in_der_Fusszeile()
    {
        _welt.Speichern = (e, _, _) => new Speicherung.Gespeichert(e.Schluessel, "Tasten zeigen noch alt.");
        Bearbeite();
        Tippe(TasteX);

        Speichere();

        Assert.Equal("Gespeichert, aber: Tasten zeigen noch alt.", _welt.Meldung);
        Assert.False(_feld.Stand.Editor);
    }

    [Theory]
    [InlineData("aktion:neu", "lege an Neuer Baustein bei -", "")]
    [InlineData("aktion:neuer-ablauf", "lege Ablauf an Neuer Ablauf bei -", "# Vorlage\ntext \"Hallo\"")]
    public void Neu_schreibt_erst_beim_Speichern_und_leer_ist_erlaubt(string aktion, string getan, string text)
    {
        _feld = Baue(Ablaufansicht.Text); // die ausführliche Vorlage gibt es in der Text-Ansicht
        Zur(aktion);
        Tippe(Tastencodes.Enter);
        Assert.Equal((true, text), (Blatt.Entwurf.ImTitel, Text));
        Assert.Empty(_welt.Getan);

        Speichere();

        Assert.Equal([getan], _welt.Getan);
        Assert.Equal([text], _welt.Angelegt);
    }

    // ---- Konflikt ----

    private void Konflikt(string schluessel = Gruss)
    {
        _welt.Speichern = (_, _, _) => new Speicherung.Konflikt("Die Datei wurde außen geändert.");
        Bearbeite(schluessel);
        Tippe(TasteX);
        Speichere();
        Assert.Equal((Editorfrage.Konflikt, "Die Datei wurde außen geändert."), (Blatt.Frage, Blatt.Hinweis));
        Assert.Empty(_welt.Getan);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Konflikt_als_neuen_Eintrag_anlegen(bool maus)
    {
        Konflikt();

        if (maus)
        {
            Klicke(Zielart.Einsetzen);
        }
        else
        {
            Speichere();
        }

        Assert.Equal(["lege an Gruß bei " + Gruss], _welt.Getan);
        Assert.Equal(["Grußx"], _welt.Angelegt);
        Assert.False(_feld.Stand.Editor);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Konflikt_weiter_schreiben(bool maus)
    {
        Konflikt();
        Tippe(TasteX); // bei der Frage zählt das Tippen nicht
        Assert.Equal("Grußx", Text);

        if (maus)
        {
            Klicke(Zielart.Weiter);
        }
        else
        {
            Tippe(Tastencodes.Esc);
        }

        Assert.Equal(Editorfrage.Keine, Blatt.Frage);
        Tippe(TasteX);
        Assert.Equal("Grußxx", Text);
        Assert.Empty(_welt.Getan);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Konflikt_verwerfen(bool maus)
    {
        Konflikt();

        if (maus)
        {
            Klicke(Zielart.Zurueck);
        }
        else
        {
            Strg(Tastencodes.Entf);
        }

        Assert.False(_feld.Stand.Editor);
        Assert.Empty(_welt.Getan);
        SchliesseUndOeffne();
        Assert.False(_feld.Stand.Editor);
    }

    [Theory]
    [InlineData(Datum, "Datum")]
    [InlineData(Taste, "Text von Strg+g")]
    public void Konflikt_bei_Vorlage_und_Texttaste_legt_einen_Baustein_an(string schluessel, string name)
    {
        Konflikt(schluessel);

        Speichere();

        Assert.StartsWith($"lege an {name} bei ", Assert.Single(_welt.Getan), StringComparison.Ordinal);
    }

    [Fact]
    public void Gibt_es_den_Eintrag_nicht_mehr_bleibt_der_Text_und_wird_als_neuer_angelegt()
    {
        Bearbeite();
        Tippe(TasteX);
        _welt.Bestand = _welt.Bestand with
        {
            Bausteine = _welt.Bestand.Bausteine.Values.Where(b => b.Schluessel != Gruss).ToDictionary(b => b.Schluessel),
        };
        SchliesseUndOeffne();
        Assert.Equal("Grußx", Text);

        Speichere();
        Assert.Equal((Editorfrage.Konflikt, "Diesen Eintrag gibt es nicht mehr."), (Blatt.Frage, Blatt.Hinweis));
        Speichere();

        Assert.Equal(["lege an Gruß bei -"], _welt.Getan);
        Assert.Equal(["Grußx"], _welt.Angelegt);
    }

    // ---- Verwerfen ----

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Esc_und_Verwerfen_gehen_unveraendert_gleich_zurueck_ins_Zahnrad(bool maus)
    {
        Bearbeite();

        if (maus)
        {
            Klicke(Zielart.Zurueck);
        }
        else
        {
            Tippe(Tastencodes.Esc);
        }

        Assert.Equal((Gruss, Menuewahl.Bearbeiten),
            (_welt.Menuebild!.Eintrag.Schluessel, _welt.Menuebild.Gewaehlt.Wahl));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Geaendert_fragen_Esc_und_Verwerfen_erst_und_jede_Antwort_geht_mit_Taste_und_Maus(bool maus)
    {
        Bearbeite();
        Tippe(TasteX);

        Frage(maus);
        Assert.Equal(Editorfrage.Verwerfen, Blatt.Frage);
        Tippe(TasteE, Tastencodes.Enter); // zählt nicht
        Antworte(maus, Zielart.Weiter, () => Tippe(Tastencodes.Esc));
        Assert.Equal((Editorfrage.Keine, "Grußx"), (Blatt.Frage, Text));

        Frage(maus);
        Antworte(maus, Zielart.Zurueck, () => Strg(Tastencodes.Entf));
        Assert.False(_feld.Stand.Editor);
        Assert.Empty(_welt.Getan);

        Bearbeite();
        Tippe(TasteX);
        Frage(maus);
        Antworte(maus, Zielart.Einsetzen, Speichere);
        Assert.Equal(["speichere " + Gruss + " - Grußx"], _welt.Getan);
    }

    private void Frage(bool maus)
    {
        if (maus)
        {
            Klicke(Zielart.Zurueck);
        }
        else
        {
            Tippe(Tastencodes.Esc);
        }
    }

    private void Antworte(bool maus, Zielart knopf, Action tasten)
    {
        if (maus)
        {
            Klicke(knopf);
        }
        else
        {
            tasten();
        }
    }

    [Fact]
    public void Nach_einem_Klick_auf_Verwerfen_tippt_eine_gehaltene_Taste_nicht_in_die_Rueckfrage()
    {
        Bearbeite();
        _feld.Taste(1, TasteX, gedrueckt: true);

        Klicke(Zielart.Zurueck);
        Warte(1000);

        Assert.Equal((Editorfrage.Verwerfen, "Grußx"), (Blatt.Frage, Text));
        Warte(500); // der Entwurf ist geschrieben
        Assert.Null(_feld.Wartezeit);
    }

    [Fact]
    public void Halten_von_Strg_Enter_und_Esc_speichert_und_fragt_nur_einmal()
    {
        Bearbeite();
        Tippe(TasteX);
        _feld.Taste(1, Tastencodes.Esc, gedrueckt: true);
        Warte(1000);
        _feld.Taste(2, Tastencodes.Esc, gedrueckt: false);
        Assert.Equal(Editorfrage.Verwerfen, Blatt.Frage);

        _feld.Taste(1, Tastencodes.StrgLinks, gedrueckt: true);
        _feld.Taste(1, Tastencodes.Enter, gedrueckt: true);
        Warte(1000);

        Assert.Single(_welt.Getan);
        Assert.Null(_feld.Wartezeit);
    }

    // ---- Nichts geht verloren ----

    [Theory]
    [InlineData("kreuz")]
    [InlineData("win")]
    [InlineData("fenster")]
    [InlineData("kennwort")]
    [InlineData("umschalten")]
    [InlineData("fehler")]
    public void Der_Entwurf_uebersteht_jedes_Schliessen(string weg)
    {
        Bearbeite();
        Tippe(TasteX, Tastencodes.Links);

        switch (weg)
        {
            case "kreuz":
                Klicke(Zielart.Schliessen);
                break;
            case "win":
                Mit(Tastencodes.MetaLinks, Tastencodes.Punkt);
                break;
            case "fenster":
                _feld.TextfeldDeaktiviert();
                _feld.TextfeldAktiviert();
                break;
            case "kennwort":
                _feld.Inhaltstyp(passwort: true);
                Assert.Equal(Umschaltergebnis.Passwortfeld, _feld.Umschalten());
                _feld.Inhaltstyp(passwort: false);
                break;
            case "umschalten":
                _feld.Umschalten();
                break;
            default:
                _feld.Abbrechen(); // nach einem unerwarteten Fehler
                break;
        }

        Assert.False(_feld.Stand.Offen);
        Assert.Equal(Umschaltergebnis.Geoeffnet, _feld.Umschalten());
        Assert.Equal("Gruß|x", Gezeigt());
        Assert.Empty(_welt.Getan);
    }

    [Fact]
    public void Ein_anderes_Raster_und_Zoom_lassen_den_Editor_stehen()
    {
        var welt = new Attrappe { Gemerkt = new Groesse(20, 8) };
        welt.Belegung[TasteX] = "x";
        welt.Beschriftung[Zoomtaste] = "-";
        var breit = new Feldmass(40, new Rastermass(12, 8)) { Knoepfe = true };
        var einstellungen = new Feldeinstellungen(
            breit.Raster, 5, 3, TimeSpan.FromMilliseconds(400), TimeSpan.FromMilliseconds(40), Tastencodes.Punkt,
            Tippmodus.Suchen)
        {
            Bausteine = true,
            GroesseAenderbar = true,
        };
        var feld = new Feldsteuerung(welt.Ausgaenge(), einstellungen, breit, _uhr);
        Assert.True(feld.Starte().Ok);
        feld.TextfeldAktiviert();
        feld.Umschalten();

        foreach (var code in new[] { TasteX, Tastencodes.Einfg, Tastencodes.Enter, TasteX })
        {
            feld.Taste(1, code, gedrueckt: true);
            feld.Taste(2, code, gedrueckt: false);
        }

        var spalten = welt.Mass.Raster.Spalten;
        welt.Bildschirm = new Abmessung(500, 900); // das Feld muss schmaler werden
        feld.Taste(1, Tastencodes.StrgLinks, gedrueckt: true);
        feld.Taste(1, Zoomtaste, gedrueckt: true);

        Assert.True(welt.Mass.Raster.Spalten < spalten);
        Assert.Equal(90, welt.Mass.Zoom);
        Assert.True(feld.Stand.Editor);
        Assert.Equal("x", welt.Editorbild!.Entwurf.Inhalt!.Puffer.Text);
        welt.Bildschirm = null;
        feld.Rollen(-1); // Strg+Rad zoomt auch hier
        Assert.Equal(100, welt.Mass.Zoom);
        Assert.True(feld.Stand.Editor);
    }

    [Fact]
    public void Ein_unveraenderter_Editor_wird_nicht_aufgehoben()
    {
        Bearbeite();
        SchliesseUndOeffne();

        Assert.False(_feld.Stand.Editor);
    }

    // ---- Nichts ans Programm ----

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Solange_der_Editor_offen_ist_kommt_keine_Taste_im_Programm_an(bool rueckfrage)
    {
        Bearbeite();
        Tippe(TasteX);

        if (rueckfrage)
        {
            Tippe(Tastencodes.Esc);
        }

        var vorher = _welt.Weitergereicht.Count;
        // F3 stellt im Editor zurück („Später“) und hat eigene Tests; in der Rückfrage ist sie eine Taste wie jede.
        var codes = Enumerable.Range(2, 250)
            .Where(c => c is not (Tastencodes.Esc or Tastencodes.Enter or Tastencodes.ZiffernblockEnter)
                && (rueckfrage || c != Tastencodes.F3))
            .ToArray();

        foreach (var zusatz in new int?[]
                 {
                     null, Tastencodes.UmschaltLinks, Tastencodes.AltLinks, Tastencodes.MetaLinks, Tastencodes.AltGr,
                 })
        {
            if (zusatz is { } code)
            {
                _feld.Taste(1, code, gedrueckt: true);
            }

            // Win+. schlösse; eine schon gehaltene Taste lässt sich nicht noch einmal drücken.
            foreach (var taste in codes.Where(c =>
                         c != zusatz && (zusatz != Tastencodes.MetaLinks || c != Tastencodes.Punkt)))
            {
                Tippe(taste);
            }

            if (zusatz is { } los)
            {
                _feld.Taste(2, los, gedrueckt: false);
            }
        }

        Assert.Equal(vorher, _welt.Weitergereicht.Count);
        Assert.Empty(_welt.Eingesetzt);
        Assert.Empty(_welt.Getan);
        Assert.True(_feld.Stand.Editor);
    }

    [Fact]
    public void Das_Programm_erfaehrt_Alt_und_Meta_nicht_und_einsetzen_wird_abgelehnt()
    {
        Bearbeite();

        _feld.Modifikatoren(new Modifikatoren(1 | 4 | 8 | 64, 8 | 1, 2, 1));

        Assert.Equal(new Modifikatoren(1 | 4, 1, 2, 1), _welt.Modifikator);
        Assert.Equal(Einsetzausgang.EditorOffen, _feld.Einsetzen("Gruß"));
        Assert.Empty(_welt.Eingesetzt);
    }

    // ---- Maus ----

    [Fact]
    public void Klick_setzt_Umschalt_Klick_markiert_und_Ziehen_markiert_weiter()
    {
        Bearbeite(Lang);
        Strg(Tastencodes.Pos1);

        Assert.True(Greife(2, 1));
        Assert.StartsWith("eins\nzw|ei", Gezeigt(), StringComparison.Ordinal);
        Ziehe(3, 2);
        Assert.Contains("zw[ei drei vie]r", Gezeigt(), StringComparison.Ordinal);
        Ziehe(0, 0);
        Assert.StartsWith("[eins\nzw]ei", Gezeigt(), StringComparison.Ordinal);

        Warte(1000);
        _feld.Taste(1, Tastencodes.UmschaltLinks, gedrueckt: true);
        Greife(4, 1);
        _feld.Taste(2, Tastencodes.UmschaltLinks, gedrueckt: false);
        Assert.StartsWith("eins\nzw[ei] drei", Gezeigt(), StringComparison.Ordinal);
    }

    [Fact]
    public void Ziehen_ueber_den_Rand_rollt_mit()
    {
        Bearbeite(Lang);
        Strg(Tastencodes.Pos1);
        Greife(0, 0);

        for (var i = 0; i < 4; i++)
        {
            Ziehe(2, 3); // unter der letzten sichtbaren Zeile
        }

        Assert.True(Blatt.ErsteZeile >= 3, $"gerollt bis {Blatt.ErsteZeile}");
        Assert.Equal(0, Puffer.Anker);
        Assert.True(Puffer.Cursor > 20);
        var erste = Blatt.ErsteZeile;
        Ziehe(0, -1);
        Assert.Equal(erste - 1, Blatt.ErsteZeile);
    }

    [Fact]
    public void Doppelklick_markiert_das_Wort_im_Text_und_im_Titel()
    {
        Bearbeite(Lang);
        Strg(Tastencodes.Pos1);

        Greife(7, 1);
        Warte(100);
        Greife(7, 1);
        Assert.Contains("zwei [drei] vier", Gezeigt(), StringComparison.Ordinal);
        Warte(100);
        Greife(7, 1); // der dritte beginnt von vorn
        Assert.Contains("zwei dr|ei", Gezeigt(), StringComparison.Ordinal);
        Warte(500);
        Greife(7, 1); // zu spät für einen Doppelklick
        Assert.Contains("zwei dr|ei", Gezeigt(), StringComparison.Ordinal);

        var titel = Mass.Titelfeld;
        _feld.Klick(titel.X + 20, titel.Y + 5);
        _feld.Klick(titel.X + 20, titel.Y + 5);
        Assert.Equal((true, (0, 4)), (Blatt.Entwurf.ImTitel, Blatt.Entwurf.Titel.Markierung));
    }

    [Fact]
    public void Im_Titel_markiert_das_Ziehen_im_Titel_auch_unter_dem_Textfeld()
    {
        Bearbeite();
        var titel = Mass.Titelfeld;

        Assert.True(_feld.GreifeText(titel.X + 10, titel.Y + 5));
        ZieheNach(titel.X + 40, titel.Y + 200);

        Assert.Equal((1, 4), Blatt.Entwurf.Titel.Markierung);
        Assert.Equal("Gruß|", Gezeigt()); // der Text bleibt
    }

    [Fact]
    public void Auf_Knoepfen_und_waehrend_einer_Frage_greift_die_Maus_keinen_Text()
    {
        Bearbeite();
        var knopf = Platz(Zielart.Einsetzen);
        Assert.False(_feld.GreifeText(knopf.X + 2, knopf.Y + 2));
        Tippe(TasteX, Tastencodes.Esc);

        Assert.False(Greife(0, 0));
        _feld.Klick(Punkt(0, 0).X, Punkt(0, 0).Y);
        Assert.Equal("Grußx|", Gezeigt());
        ZieheNach(Punkt(0, 0).X, Punkt(0, 0).Y);
        Assert.Equal("Grußx|", Gezeigt());
    }

    // ---- Viele Zugbewegungen ----

    [Fact]
    public void Zugbewegungen_zwischen_zwei_Takten_werden_einmal_an_der_letzten_Stelle_angewandt()
    {
        Bearbeite(Lang);
        Strg(Tastencodes.Pos1);
        Greife(0, 0);
        var vorher = _welt.Zeichnungen;

        for (var i = 0; i < 100; i++)
        {
            var (x, y) = Punkt(i % 9, i % 3);
            _feld.ZieheText(x, y);
        }

        var (zx, zy) = Punkt(2, 1);
        _feld.ZieheText(zx, zy);
        Assert.Equal((vorher, TimeSpan.Zero), (_welt.Zeichnungen, _feld.Wartezeit));

        _feld.Takt();

        Assert.Equal(vorher + 1, _welt.Zeichnungen);
        Assert.Equal((0, 7), Puffer.Markierung);
        Assert.NotEqual(TimeSpan.Zero, _feld.Wartezeit);
    }

    [Fact]
    public void Zugbewegungen_auf_demselben_Zeichen_zeichnen_nicht_neu()
    {
        Bearbeite(Lang);
        Strg(Tastencodes.Pos1);
        Greife(0, 0);
        Ziehe(3, 0);
        var vorher = _welt.Zeichnungen;

        Ziehe(3, 0);
        var (x, y) = Punkt(3, 0);
        ZieheNach(x + 2, y + 2);

        Assert.Equal(vorher, _welt.Zeichnungen);
        Assert.Equal((0, 3), Puffer.Markierung);
    }

    [Fact]
    public void Ein_Tastendruck_wirkt_erst_nach_der_zuletzt_gezogenen_Stelle()
    {
        Bearbeite(Lang);
        Strg(Tastencodes.Pos1);
        Greife(0, 0);
        var (x, y) = Punkt(3, 0);
        _feld.ZieheText(x, y);

        Tippe(TasteX);

        Assert.StartsWith("x|s\nzwei", Gezeigt(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("klick")]
    [InlineData("neuer druck")]
    [InlineData("rad")]
    [InlineData("fokus")]
    [InlineData("umschalten")]
    [InlineData("sichern")]
    public void Ein_gemerkter_Zug_wird_vor_jedem_anderen_Eingang_angewandt(string eingang)
    {
        Bearbeite(Lang);
        Tippe(TasteX); // nur ein geänderter Entwurf wird aufgehoben
        Strg(Tastencodes.Pos1);
        Greife(0, 0);
        var (x, y) = Punkt(3, 0);
        _feld.ZieheText(x, y); // noch kein Takt

        switch (eingang)
        {
            case "klick":
                Klicke(Zielart.Spaeter);
                _feld.Takt();
                Tippe(Tastencodes.F3);
                Assert.Equal((0, 3), Puffer.Markierung);
                break;
            case "neuer druck":
                Greife(1, 1);
                _feld.Takt();
                Assert.Equal((6, 6), Puffer.Markierung);
                break;
            case "rad":
                _feld.Rollen(1);
                _feld.Takt();
                Assert.Equal(((0, 3), 2, false), (Puffer.Markierung, Blatt.ErsteZeile, Blatt.FolgtCursor));
                break;
            case "fokus":
                _feld.TextfeldDeaktiviert();
                _feld.Takt();
                _feld.TextfeldAktiviert();
                Assert.Equal(Umschaltergebnis.Geoeffnet, _feld.Umschalten());
                Assert.Equal((0, 3), Puffer.Markierung);
                break;
            case "umschalten":
                SchliesseUndOeffne();
                Assert.Equal((0, 3), Puffer.Markierung);
                break;
            default:
                _feld.SichereEntwurf();
                Assert.Equal((0, 3), _welt.GemerkterEntwurf!.Inhalt!.Puffer.Markierung);
                break;
        }
    }

    // ---- Gehaltene Taste und Klick ins Titelfeld ----

    [Theory]
    [InlineData(Tastencodes.Enter)]
    [InlineData(Tastencodes.Tab)]
    [InlineData(TasteX)]
    public void Eine_gehaltene_Taste_schreibt_nach_dem_Klick_ins_Titelfeld_nicht_weiter(int code)
    {
        Bearbeite();
        _feld.Taste(1, code, gedrueckt: true);
        Warte(500);
        var text = Text;
        var titel = Mass.Titelfeld;

        Assert.True(_feld.GreifeText(titel.X + 20, titel.Y + 5));
        Warte(500);
        Warte(500);
        _feld.Taste(2, code, gedrueckt: false);

        Assert.Equal(("Gruß", text), (Titel, Text));
    }

    // ---- Doppelklick und Rückfrage ----

    private (double X, double Y) Mitte(Zielart art)
    {
        var feld = Platz(art);
        return (feld.X + (feld.Breite / 2.0), feld.Y + (feld.Hoehe / 2.0));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Schnelle_Klicks_auf_Speichern_beantworten_die_Konfliktfrage_nicht(bool ueberOeffnen)
    {
        _welt.Speichern = (_, _, _) => new Speicherung.Konflikt("Die Datei wurde außen geändert.");
        Bearbeite();
        Tippe(TasteX);

        if (ueberOeffnen)
        {
            Klicke(Zielart.Extern); // „Speichern und öffnen?“
            Warte(500);
        }

        var (x, y) = Mitte(Zielart.Einsetzen);
        _feld.Klick(x, y);
        Assert.Equal(Editorfrage.Konflikt, Blatt.Frage);

        foreach (var abstand in new[] { 100, 300, 300 })
        {
            Warte(abstand);
            _feld.Klick(x + 2, y);
        }

        Assert.Equal(Editorfrage.Konflikt, Blatt.Frage);
        Assert.Empty(_welt.Getan);

        Warte(500);
        _feld.Klick(x, y); // jetzt ist es eine Antwort

        Assert.False(_feld.Stand.Editor);
        Assert.NotEmpty(_welt.Getan);
    }

    [Fact]
    public void Eine_Antwort_an_anderer_Stelle_und_die_Tastatur_gelten_sofort()
    {
        Konflikt();
        Klicke(Zielart.Weiter);
        Assert.Equal(Editorfrage.Keine, Blatt.Frage);

        Klicke(Zielart.Einsetzen); // die Frage steht wieder
        Klicke(Zielart.Weiter);
        Assert.Equal(Editorfrage.Keine, Blatt.Frage);

        Klicke(Zielart.Einsetzen);
        Speichere();

        Assert.False(_feld.Stand.Editor);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Der_zweite_Klick_eines_Doppelklicks_auf_Verwerfen_schaltet_nichts_um(bool ausVorschau, bool geaendert)
    {
        if (ausVorschau)
        {
            Zur(Lang);
            Tippe(Tastencodes.Enter);
            Klicke(Zielart.Bearbeiten);
        }
        else
        {
            Bearbeite();
        }

        if (geaendert)
        {
            Tippe(TasteX, Tastencodes.Esc); // „Verwerfen“ liegt in der Rückfrage an anderer Stelle
            Warte(500);
        }

        var (x, y) = Mitte(Zielart.Zurueck);
        _feld.Klick(x, y);
        Assert.False(_feld.Stand.Editor);
        var (bisher, favoriten) = (_welt.Zeichnungen, _welt.Verlauf.Favoriten.Count);

        foreach (var abstand in new[] { 120, 300, 300 })
        {
            Warte(abstand);
            _feld.Klick(x + 2, y);
        }

        Assert.Equal((bisher, favoriten), (_welt.Zeichnungen, _welt.Verlauf.Favoriten.Count));
        Assert.Equal((!ausVorschau, ausVorschau), (_feld.Stand.Menue, _feld.Stand.Vorschau));

        Warte(500);
        _feld.Klick(x, y); // dieselbe Stelle, jetzt ein eigener Klick
        Assert.NotEqual(bisher, _welt.Zeichnungen);
    }

    // Die Meldung nach dem Speichern verschwände mit dem nächsten Klick ins Raster.
    [Fact]
    public void Der_zweite_Klick_eines_Doppelklicks_auf_Speichern_nimmt_die_Meldung_nicht_weg()
    {
        _welt.Speichern = (eintrag, _, _) => new Speicherung.Gespeichert(eintrag.Schluessel, "Die Sicherung fehlt.");
        Bearbeite();
        Tippe(TasteX);
        var (x, y) = Mitte(Zielart.Einsetzen);
        _feld.Klick(x, y);
        Assert.Equal((false, true), (_feld.Stand.Editor, _feld.Stand.Meldung));
        var bisher = _welt.Zeichnungen;

        Warte(120);
        _feld.Klick(x + 2, y);

        Assert.Equal((true, bisher), (_feld.Stand.Meldung, _welt.Zeichnungen));
        Warte(500);
        _feld.Klick(x, y);
        Assert.False(_feld.Stand.Meldung);
    }

    [Fact]
    public void Gleich_nach_Verwerfen_gilt_ein_Klick_an_anderer_Stelle()
    {
        Zur(Lang);
        Tippe(Tastencodes.Enter);
        Klicke(Zielart.Bearbeiten);
        Klicke(Zielart.Zurueck);
        Assert.True(_feld.Stand.Vorschau);

        Klicke(Zielart.Bearbeiten);

        Assert.True(_feld.Stand.Editor);
    }

    [Fact]
    public void Das_Rad_rollt_ohne_den_Cursor_zu_bewegen_und_die_naechste_Taste_holt_ihn_ins_Bild()
    {
        Bearbeite(Lang); // zehn Zeilen, drei im Feld, der Cursor am Ende
        var cursor = Puffer.Cursor;

        _feld.Rollen(-1);
        _feld.Rollen(-10);

        Assert.Equal((0, false, cursor), (Blatt.ErsteZeile, Blatt.FolgtCursor, Puffer.Cursor));
        _feld.Rollen(1);
        Assert.Equal(2, Blatt.ErsteZeile);
        _feld.Rollen(100);
        Assert.Equal(7, Blatt.ErsteZeile); // zehn Zeilen, drei sichtbar
        _feld.Rollen(-100);
        Tippe(TasteX);
        Assert.Equal((7, true), (Blatt.ErsteZeile, Blatt.FolgtCursor));
    }

    [Fact]
    public void Ein_Klick_nach_dem_Rollen_trifft_die_gezeigte_Zeile()
    {
        Bearbeite(Lang);
        _feld.Rollen(-100);
        _feld.Rollen(1);

        Greife(1, 0); // die dritte Zeile: „vier fünf“

        Assert.Contains("v|ier fünf", Gezeigt(), StringComparison.Ordinal);
    }

    [Fact]
    public void Das_Schliessen_Kreuz_und_jeder_Knopf_liegen_auf_eigenen_Flaechen()
    {
        Bearbeite();
        var arten = new[] { Zielart.Schliessen, Zielart.Wiederholen, Zielart.Rueckgaengig, Zielart.Einfuegen, Zielart.Titelfeld,
            Zielart.Extern, Zielart.Textfeld, Zielart.Einsetzen, Zielart.Spaeter, Zielart.Zurueck };

        Assert.Equal(arten, Mass.Blattplaetze(Blatt).Select(p => p.Art));
        Assert.All(Mass.Blattplaetze(Blatt), p => Assert.Equal(
            p, Mass.Blatttreffer(p.Feld.X + (p.Feld.Breite / 2.0), p.Feld.Y + (p.Feld.Hoehe / 2.0), Blatt)));
    }
}
