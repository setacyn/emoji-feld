using System.Text;
using EmojiFeld.Anwendung;
using EmojiFeld.Kern;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Tests;

/// <summary>
/// Strg+V in Editor und Titelblatt an den Ports: was eingefügt wird, was nicht, und dass nichts woanders landet. Die
/// nachgestellte Zwischenablage liefert erst, wenn der Test es sagt.
/// </summary>
public sealed class ZwischenablageTests
{
    private const int TasteE = 18;
    private const int TasteC = 46;
    private const int TasteV = 47;
    private const int TasteX = 45;
    private const int TasteZ = 44;
    private const int F2 = Tastencodes.F2;
    private const string Gruss = "datei:Eigene.md#Gruß";
    private const string Datum = "vorlage:datum";

    private static readonly Feldmass Mass = new(40, Beispiele.Klein) { Knoepfe = true };

    private readonly Attrappe _welt = new();
    private readonly Uhr _uhr = new();
    private readonly Feldsteuerung _feld;

    public ZwischenablageTests()
    {
        foreach (var (code, zeichen) in new[]
                 {
                     (TasteE, "e"), (TasteC, "c"), (TasteV, "v"), (TasteX, "x"), (TasteZ, "z"),
                 })
        {
            _welt.Belegung[code] = zeichen;
            _welt.Beschriftung[code] = zeichen;
        }

        var bausteine = new[]
        {
            new Baustein(Gruss, "Gruß", "Eigene", Herkunft.Datei) { Zeilen = 1 },
            new Baustein(Datum, "Datum", "Datum und Zeit", Herkunft.Vorlage) { Zeilen = 1 },
        };
        _welt.Bestand = new Bausteinbestand(bausteine.ToDictionary(b => b.Schluessel), new Belegungstafel([]));
        _welt.Texte[Gruss] = Ergebnis<string>.Gut("Gruß");
        _welt.Texte[Datum] = Ergebnis<string>.Gut("{datum}");
        var einstellungen = new Feldeinstellungen(
            Beispiele.Klein, 5, 3, TimeSpan.FromMilliseconds(400), TimeSpan.FromMilliseconds(40), Tastencodes.Punkt,
            Tippmodus.Suchen)
        {
            Kuerzel = Kuerzelmodus.Alle,
            Bausteine = true,
        };
        _feld = new Feldsteuerung(_welt.Ausgaenge(), einstellungen, Mass, _uhr);
        Assert.True(_feld.Starte().Ok);
        _feld.TextfeldAktiviert();
        Assert.Equal(Umschaltergebnis.Geoeffnet, _feld.Umschalten());
    }

    private Editorblatt Blatt => _welt.Editorbild ?? throw new Xunit.Sdk.XunitException("kein Editor offen");

    private Editierpuffer Puffer => Blatt.Entwurf.Inhalt!.Puffer;

    private string Text => Puffer.Text;

    private string Titel => Blatt.Entwurf.Titel.Text;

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

    private void InDenTitel() => Mit(Tastencodes.UmschaltLinks, Tastencodes.Tab);

    private void Bearbeite(string schluessel = Gruss)
    {
        for (var i = 0; _feld.Stand.Ansicht != "Bausteine"; i++)
        {
            Assert.True(i < 8, "die Ansicht „Bausteine“ fehlt");
            Strg(Tastencodes.Tab);
        }

        Tippe(Tastencodes.Pos1);

        for (var i = 0; _welt.Rasterbild!.Gewaehlt!.Schluessel != schluessel; i++)
        {
            Assert.True(i < 30, schluessel + " steht nicht in der Liste");
            Tippe(Tastencodes.Runter);
        }

        Tippe(F2, TasteE);
        Assert.True(_feld.Stand.Editor);
    }

    private void Liefere(Ablagelesung lesung) => _welt.Ablagelesen[^1](lesung);

    private void Liefere(string text, bool kennwort = false) =>
        Liefere(new Ablagelesung.Gelesen(Encoding.UTF8.GetBytes(text), kennwort));

    private void FuegeEin(string text)
    {
        Strg(TasteV);
        Liefere(text);
    }

    private void Klicke(Zielart art)
    {
        var feld = Mass.Blattplaetze(_welt.Blattbild!).First(p => p.Art == art).Feld;
        _feld.Klick(feld.X + (feld.Breite / 2.0), feld.Y + (feld.Hoehe / 2.0));
    }

    [Fact]
    public void Ohne_Strg_V_wird_die_Zwischenablage_nie_gelesen()
    {
        Bearbeite();
        Tippe(TasteX, Tastencodes.Enter);
        Strg(TasteC, TasteX, TasteZ, Tastencodes.Enter);
        _feld.Umschalten();

        Assert.Empty(_welt.Ablagelesen);
    }

    [Fact]
    public void Strg_V_im_Raster_gehoert_dem_Programm()
    {
        Strg(TasteV);

        Assert.Empty(_welt.Ablagelesen);
        Assert.Contains((TasteV, true), _welt.Weitergereicht);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Taste_und_Knopf_fuegen_an_der_Markierung_ein_und_nichts_geht_ans_Programm(bool knopf)
    {
        Bearbeite();
        Mit(Tastencodes.UmschaltLinks, Tastencodes.Links, Tastencodes.Links);
        var vorher = _welt.Weitergereicht.Count;

        if (knopf)
        {
            Klicke(Zielart.Einfuegen);
        }
        else
        {
            Strg(TasteV);
        }

        Liefere("ün\r\n\t👨‍👩‍👧");

        Assert.Equal("Grün\n\t👨‍👩‍👧", Text);
        Assert.Null(Blatt.Hinweis);
        Assert.Empty(_welt.Eingesetzt);
        Assert.DoesNotContain(_welt.Weitergereicht.Skip(vorher), t => t.Code == TasteV);
    }

    [Theory]
    [InlineData("y")] // ein einzelnes Zeichen hinge sonst am getippten Wort
    [InlineData("zwei Worte")]
    public void Das_Eingefuegte_ist_genau_ein_Schritt_zum_Zuruecknehmen(string text)
    {
        Bearbeite();
        Tippe(TasteX);

        FuegeEin(text);
        Tippe(TasteE);

        Strg(TasteZ);
        Assert.Equal("Grußx" + text, Text);
        Strg(TasteZ);
        Assert.Equal("Grußx", Text);
        Strg(TasteZ);
        Assert.Equal("Gruß", Text);
    }

    [Theory]
    [InlineData(new byte[] { 0x61, 0x1B, 0x62 }, "Mit Steuerzeichen: nicht eingefügt")]
    [InlineData(new byte[] { 0x61, 0x0D, 0x62 }, "Mit Steuerzeichen: nicht eingefügt")] // „\r“ allein
    [InlineData(new byte[] { 0x61, 0x00 }, "Mit Steuerzeichen: nicht eingefügt")]
    [InlineData(new byte[] { 0x61, 0xC3, 0x28 }, "Kein UTF-8-Text: nicht eingefügt")]
    [InlineData(new byte[0], "Die Zwischenablage ist leer")]
    public void Was_kein_Text_fuer_das_Feld_ist_wird_nicht_eingefuegt(byte[] bytes, string hinweis)
    {
        Bearbeite();

        Strg(TasteV);
        Liefere(new Ablagelesung.Gelesen(bytes, Kennwort: false));

        Assert.Equal(("Gruß", hinweis), (Text, Blatt.Hinweis));
        Assert.False(Blatt.Entwurf.Geaendert);
    }

    [Theory]
    [InlineData(Ablagefehler.KeinZugang, "Einfügen geht hier nicht")]
    [InlineData(Ablagefehler.Leer, "Die Zwischenablage ist leer")]
    [InlineData(Ablagefehler.KeinText, "Kein Text in der Zwischenablage")]
    [InlineData(Ablagefehler.ZuGross, "Mehr als 64 KiB: nicht eingefügt")]
    [InlineData(Ablagefehler.Zeitgrenze, "Die Zwischenablage antwortet nicht")]
    [InlineData(Ablagefehler.Gescheitert, "Einfügen ging nicht")]
    public void Kommt_nichts_an_sagt_der_Editor_warum_und_geht_weiter(Ablagefehler fehler, string hinweis)
    {
        Bearbeite();

        Strg(TasteV);
        Liefere(new Ablagelesung.Gescheitert(fehler));

        Assert.Equal(("Gruß", hinweis), (Text, Blatt.Hinweis));
        Tippe(TasteX);
        Assert.Equal("Grußx", Text);
    }

    // „Gruß“ hat fünf Byte.
    [Theory]
    [InlineData(65531, true)]
    [InlineData(65532, false)]
    public void Ueber_64_KiB_wird_nichts_eingefuegt_und_nie_abgeschnitten(int laenge, bool passt)
    {
        Bearbeite();

        FuegeEin(new string('a', laenge));

        Assert.Equal(passt ? 4 + laenge : 4, Text.Length);
        Assert.Equal(passt ? null : "Länger als 64 KiB geht ein Text nicht.", Blatt.Hinweis);
    }

    [Fact]
    public void Ein_Text_ueber_64_KiB_aus_der_Zwischenablage_wird_abgelehnt()
    {
        Assert.False(Textpruefung.AusZwischenablage(new byte[Textpruefung.HoechstensByte + 1]).Ok);
        Assert.Equal("Mehr als 64 KiB: nicht eingefügt",
            Textpruefung.AusZwischenablage(Encoding.ASCII.GetBytes(new string('a', 65537))).Fehler);
        Assert.True(Textpruefung.AusZwischenablage(Encoding.ASCII.GetBytes(new string('a', 65536))).Ok);
    }

    [Fact]
    public void Ein_Kennwort_wird_eingefuegt_und_es_steht_eine_Warnung_da()
    {
        Bearbeite();

        Strg(TasteV);
        Liefere("geheim", kennwort: true);

        Assert.Equal("Grußgeheim", Text);
        Assert.Equal("Kennwort: liegt im Klartext auf Platte", Blatt.Hinweis);
    }

    [Fact]
    public void Im_Titel_wird_der_Text_einzeilig_und_ohne_Raender_eingefuegt()
    {
        Bearbeite();
        InDenTitel();

        FuegeEin("  a\r\nb\tc\n\n");

        Assert.Equal(("Grußa b c", "Gruß"), (Titel, Text));
    }

    [Theory]
    [InlineData(251, true)]
    [InlineData(252, false)]
    public void Ein_Titel_waechst_durch_Einfuegen_nicht_ueber_255_Zeichen(int laenge, bool passt)
    {
        Bearbeite();
        InDenTitel();

        FuegeEin(new string('a', laenge));

        Assert.Equal(passt ? 255 : 4, Titel.Length);
        Assert.Equal(passt ? null : "Länger als 255 Zeichen geht ein Titel nicht", Blatt.Hinweis);
    }

    [Fact]
    public void Ein_fester_Titel_nimmt_nichts_an()
    {
        Bearbeite(Datum);
        InDenTitel();

        FuegeEin("x");

        Assert.Equal(("Datum", "{datum}x"), (Titel, Text));
    }

    [Fact]
    public void Halten_liest_nur_einmal_und_ein_zweites_Strg_V_waehrenddessen_auch_nicht()
    {
        Bearbeite();
        _feld.Taste(1, Tastencodes.StrgLinks, gedrueckt: true);
        _feld.Taste(1, TasteV, gedrueckt: true);
        _uhr.Vor(1000);
        _feld.Takt();
        _feld.Taste(2, TasteV, gedrueckt: false);
        Tippe(TasteV);
        _feld.Taste(2, Tastencodes.StrgLinks, gedrueckt: false);

        Assert.Single(_welt.Ablagelesen);
        Liefere("x");
        Assert.Equal("Grußx", Text);
        FuegeEin("x");
        Assert.Equal("Grußxx", Text);
    }

    [Theory]
    [InlineData("zu")]
    [InlineData("zu und wieder auf")]
    [InlineData("verworfen und neu geoeffnet")]
    [InlineData("zurueckgestellt und weiter")]
    [InlineData("anderes Textfeld")]
    [InlineData("in den Titel")]
    [InlineData("Rueckfrage")]
    public void Ein_verspaeteter_Text_wird_verworfen(string dazwischen)
    {
        Bearbeite();
        Tippe(TasteX); // ein geänderter Entwurf überlebt das Schließen
        Strg(TasteV);

        switch (dazwischen)
        {
            case "zu":
                _feld.Umschalten();
                break;
            case "zu und wieder auf":
                _feld.Umschalten();
                _feld.Umschalten();
                break;
            case "verworfen und neu geoeffnet":
                Tippe(Tastencodes.Esc);
                Strg(Tastencodes.Entf);
                Tippe(TasteE);
                Assert.True(_feld.Stand.Editor);
                break;
            case "zurueckgestellt und weiter":
                Tippe(Tastencodes.F3, Tastencodes.F3);
                Assert.True(_feld.Stand.Editor);
                break;
            case "anderes Textfeld":
                _feld.TextfeldAktiviert();
                _feld.Umschalten();
                break;
            case "in den Titel":
                InDenTitel();
                break;
            case "Rueckfrage":
                Tippe(Tastencodes.Esc);
                break;
        }

        Liefere("SPAET");

        Assert.DoesNotContain("SPAET", _welt.Editorbild?.Entwurf.Inhalt!.Puffer.Text ?? string.Empty, StringComparison.Ordinal);
        Assert.DoesNotContain("SPAET", _welt.Editorbild?.Entwurf.Titel.Text ?? string.Empty, StringComparison.Ordinal);
        Assert.Empty(_welt.Eingesetzt);
        _feld.SichereEntwurf();
        Assert.DoesNotContain(
            _welt.Entwurfsschreiben, e => e?.Inhalt!.Puffer.Text.Contains("SPAET", StringComparison.Ordinal) == true);
    }

    [Fact]
    public void Nach_einem_verfallenen_Lesen_liest_ein_neues_Strg_V_wieder()
    {
        Bearbeite();
        Strg(TasteV);
        InDenTitel();

        Strg(TasteV);
        Liefere("x");

        Assert.Equal((2, "Grußx"), (_welt.Ablagelesen.Count, Titel));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Auf_dem_Titelblatt_wird_einzeilig_eingefuegt(bool knopf)
    {
        _welt.Wahl = Bearbeitungsart.Extern;
        var einstellungen = new Feldeinstellungen(
            Beispiele.Klein, 5, 3, TimeSpan.FromMilliseconds(400), TimeSpan.FromMilliseconds(40), Tastencodes.Punkt,
            Tippmodus.Suchen)
        {
            Bausteine = true,
        };
        var feld = new Feldsteuerung(_welt.Ausgaenge(), einstellungen, Mass, _uhr);
        Assert.True(feld.Starte().Ok);
        feld.TextfeldAktiviert();
        feld.Umschalten();

        void Druecke(int code, bool gedrueckt) => feld.Taste(1, code, gedrueckt);
        Druecke(TasteX, true); // Gesuchtes: es steht markiert im Titel
        Druecke(TasteX, false);
        Druecke(Tastencodes.Einfg, true);
        Druecke(Tastencodes.Einfg, false);
        Assert.True(feld.Stand.Titel);

        if (knopf)
        {
            var platz = Mass.Blattplaetze(_welt.Blattbild!).Single(p => p.Art == Zielart.Einfuegen).Feld;
            feld.Klick(platz.X + (platz.Breite / 2.0), platz.Y + (platz.Hoehe / 2.0));
        }
        else
        {
            Druecke(Tastencodes.StrgLinks, true);
            Druecke(TasteV, true);
            Druecke(TasteV, false);
            Druecke(Tastencodes.StrgLinks, false);
        }

        Liefere("eins\nzwei");

        var titel = Assert.IsType<Titelblatt>(_welt.Blattbild);
        Assert.Equal("eins zwei", titel.Entwurf.Titel.Text);
    }
}
