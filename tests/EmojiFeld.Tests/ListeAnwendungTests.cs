using EmojiFeld.Anwendung;
using EmojiFeld.Kern;
using EmojiFeld.Kern.Ablaeufe;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Tests;

/// <summary>
/// Ein Ablauf als Liste im Editor, an den Ports: nur mit Tasten und nur mit der Maus, kein Text geht verloren,
/// gehaltene Tasten und Doppelklicks, Entwurf. Gezählt wird mit zehn Punkten je Zeichen.
/// </summary>
public sealed class ListeAnwendungTests
{
    private const int TasteA = 30;
    private const int TasteE = 18;
    private const int TasteL = 38;
    private const int TasteS = 31;
    private const int TasteX = 45;
    private const int TasteY = 21;
    private const int TasteZ = 44;
    private const int TasteV = 47;
    private const int Taste2 = 3;
    private const int Taste0 = 11;
    private const int TasteRichtung = 46; // schreibt ein Zeichen, das die Schreibrichtung ändert
    private const int F2 = Tastencodes.F2;
    private const int F3 = Tastencodes.F3;
    private const int F8 = Tastencodes.F8;
    private const string Lauf = "ablauf:a.ablauf#Lauf";
    private const string Neu = "ablauf:neu";
    private const string Grund = "# Notiz\ntext \"abc\"\ntaste enter\npause 500";

    private static readonly Feldmass Mass = new(40, new Rastermass(10, 6)) { Knoepfe = true };

    private readonly Attrappe _welt = new() { Mass = Mass };
    private readonly Uhr _uhr = new();
    private Feldsteuerung _feld = null!;

    public ListeAnwendungTests()
    {
        foreach (var (code, zeichen) in new[]
                 {
                     (TasteA, "a"), (TasteE, "e"), (TasteL, "l"), (TasteS, "s"), (TasteX, "x"), (TasteY, "y"),
                     (TasteZ, "z"), (TasteV, "v"), (Tastencodes.Leertaste, " "), (Taste2, "2"), (Taste0, "0"),
                     (TasteRichtung, "\u202E"),
                 })
        {
            _welt.Belegung[code] = zeichen;
            _welt.Beschriftung[code] = zeichen;
        }

        var bausteine = new[] { new Baustein(Lauf, "Lauf", "a", Herkunft.Ablauf) { Zeilen = 1 } };
        _welt.Bestand = new Bausteinbestand(bausteine.ToDictionary(b => b.Schluessel), new Belegungstafel([]));
        _welt.Schritte[Lauf] = Ergebnis<Ablauf>.Gut(new Ablauf([new Textschritt("x", 0)], 1, Stoppart.Taste));
        _welt.Texte[Lauf] = Ergebnis<string>.Gut(Grund);
        _welt.NachDemSchreiben = bisher => _welt.Getan.Any(g => g.StartsWith("lege Ablauf an ", StringComparison.Ordinal))
            ? new Bausteinbestand(
                bisher.Bausteine.Values.Append(new Baustein(Neu, "Neu", "a", Herkunft.Ablauf) { Zeilen = 1 })
                    .DistinctBy(b => b.Schluessel).ToDictionary(b => b.Schluessel),
                bisher.Tasten)
            : bisher;
    }

    // ---- Bedienung der Prüfung ----

    private void Starte(Ablaufansicht ansicht = Ablaufansicht.Liste, Feldmass? mass = null)
    {
        var einstellungen = new Feldeinstellungen(
            Mass.Raster, 5, 3, TimeSpan.FromMilliseconds(400), TimeSpan.FromMilliseconds(40), Tastencodes.Punkt,
            Tippmodus.Suchen)
        {
            Kuerzel = Kuerzelmodus.Alle,
            Bausteine = true,
            Ablaeufe = true,
            AblaufAnsicht = ansicht,
        };
        _feld = new Feldsteuerung(_welt.Ausgaenge(), einstellungen, mass ?? Mass, _uhr);
        Assert.True(_feld.Starte().Ok);
        _feld.TextfeldAktiviert();
        Assert.Equal(Umschaltergebnis.Geoeffnet, _feld.Umschalten());
    }

    // Starten und den Ablauf „Lauf“ bearbeiten: Zahnrad, „E“.
    private void Bearbeite(string text = Grund)
    {
        _welt.Texte[Lauf] = Ergebnis<string>.Gut(text);
        Starte();
        Zur(Lauf);
        Tippe(F2, TasteE);
        Assert.True(_feld.Stand.Editor);
    }

    private void Zur(string schluessel)
    {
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

    private Editorblatt Blatt => _welt.Editorbild ?? throw new Xunit.Sdk.XunitException("kein Editor offen");

    private Entwurf Entwurf => Blatt.Entwurf;

    private Editierpuffer Puffer => Entwurf.Inhalt!.Puffer;

    private string Text => Puffer.Text;

    private Listenbild Liste => Entwurf.Liste();

    // Die gewählte Zeile (bzw. „+“), im Wert mit „|“ für den Cursor und „[…]“ für die Markierung.
    private string Gewaehlt
    {
        get
        {
            var bild = Liste;

            if (bild.Zeile is not { } zeile)
            {
                return "+";
            }

            if (!bild.ImWert)
            {
                return Text[zeile.Anfang..zeile.Ende];
            }

            var wert = zeile.Wert(Text);
            var (von, bis) = Puffer.Markierung;
            var (ab, zu) = (von - zeile.WertAnfang, bis - zeile.WertAnfang);
            var mit = von == bis
                ? wert.Insert(Puffer.Cursor - zeile.WertAnfang, "|")
                : wert.Insert(zu, "]").Insert(ab, "[");
            return "Wert " + mit;
        }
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

    // Die Taste bleibt so lange unten und wiederholt dabei.
    private void Halte(int code, int millisekunden, Action? dabei = null)
    {
        _feld.Taste(1, code, gedrueckt: true);

        for (var i = 0; i < millisekunden / 20; i++)
        {
            Warte(20);

            if (i == millisekunden / 40)
            {
                dabei?.Invoke();
            }
        }

        _feld.Taste(2, code, gedrueckt: false);
    }

    private void Warte(int millisekunden)
    {
        _uhr.Vor(millisekunden);
        _feld.Takt();
    }

    // Nach dem Ereignis merkt sich der Dienst die Änderung, nach der Frist schreibt er den Entwurf.
    private void Sichere()
    {
        _feld.Takt();
        Warte(600);
    }

    private Rechteck Platz(Zielart art, int? index = null) => Mass.Blattplaetze(_welt.Blattbild!)
        .First(p => p.Art == art && (index is null || p.Index == index)).Feld;

    private static (double X, double Y) Mitte(Rechteck feld) => (feld.X + (feld.Breite / 2.0), feld.Y + (feld.Hoehe / 2.0));

    // Wie der Zeiger des Dienstes: auf dem Kopf zählt der Klick beim Loslassen, darunter zuerst „Schreibfeld?“.
    private void Druecke(double x, double y)
    {
        if (y < Mass.Kopfhoehe || !_feld.GreifeText(x, y))
        {
            _feld.Klick(x, y);
        }
    }

    // Ein einzelner Klick, mit Abstand zum vorigen.
    private void Klicke(Zielart art, int? index = null)
    {
        _uhr.Vor(1000);
        var (x, y) = Mitte(Platz(art, index));
        Druecke(x, y);
    }

    private void Doppelklicke(double x, double y)
    {
        _uhr.Vor(1000);
        Druecke(x, y);
        _uhr.Vor(100);
        Druecke(x, y);
    }

    // Die Stelle „spalte“ im Wert der Zeile „index“.
    private (double X, double Y) ImWert(int index, int spalte)
    {
        var feld = Platz(Zielart.Wertfeld, index);
        return (feld.X + Feldmass.Wertrand + (spalte * 10), feld.Y + (feld.Hoehe / 2.0));
    }

    private void Ablage(string text) => Assert.Single(_welt.Ablagelesen)(
        new Ablagelesung.Gelesen(System.Text.Encoding.UTF8.GetBytes(text), false));

    // ---- Öffnen und Ansicht ----

    [Fact]
    public void Ein_Ablauf_oeffnet_als_Liste_mit_dem_ersten_Schritt_und_unveraendert()
    {
        Bearbeite();

        Assert.True(Entwurf.AlsListe);
        Assert.Equal("text \"abc\"", Gewaehlt);
        Assert.Equal((false, false, Grund), (Liste.ImWert, Entwurf.Geaendert, Text));
        Assert.Equal(0, Blatt.Erste(Liste.Gewaehlt, Mass.Listenzeilen, Liste.Eintraege));
    }

    [Fact]
    public void Waehlen_Rollen_und_die_Ansicht_wechseln_aendert_nichts_und_speichert_nichts()
    {
        Bearbeite();

        Tippe(Tastencodes.Runter, Tastencodes.Runter, Tastencodes.Ende, Tastencodes.Pos1, Tastencodes.BildRunter);
        _feld.Rollen(3);
        Strg(TasteL);
        Assert.False(Entwurf.AlsListe);
        Strg(TasteL);
        Klicke(Zielart.Ansichtswahl);
        Klicke(Zielart.Ansichtswahl);
        Klicke(Zielart.Listenzeile, 2);
        Klicke(Zielart.Wertfeld, 2);
        Speichere();

        Assert.Empty(_welt.Getan);
        Assert.False(_feld.Stand.Editor);
        Assert.All(_welt.Entwurfsschreiben, e => Assert.Null(e));
    }

    [Fact]
    public void Der_Cursor_der_Liste_ist_der_des_Texts()
    {
        _welt.Textfeld = (40, 20); // keine Zeile bricht um
        Bearbeite();

        Tippe(Tastencodes.Runter);
        Strg(TasteL);
        Assert.Equal(Text.IndexOf("\npause", StringComparison.Ordinal), Puffer.Cursor); // am Ende der Taste

        Tippe(Tastencodes.Hoch);
        Strg(TasteL);

        Assert.Equal("text \"abc\"", Gewaehlt);
    }

    [Fact]
    public void In_der_Text_Ansicht_eingestellt_bleibt_alles_wie_bisher_bis_Strg_L()
    {
        Starte(Ablaufansicht.Text);
        Zur(Lauf);
        Tippe(F2, TasteE);

        Assert.Equal((false, Grund.Length), (Entwurf.AlsListe, Puffer.Cursor));
        Tippe(TasteX);
        Strg(TasteL);

        Assert.True(Entwurf.AlsListe);
        Assert.Equal((false, Grund + "x"), (Liste.ImWert, Text));
        Assert.Equal("pause 500x", Gewaehlt);
    }

    // ---- Nur mit Tasten ----

    [Fact]
    public void Nur_mit_Tasten_entsteht_ein_Ablauf_mit_drei_Schritten()
    {
        Starte();
        Zur("aktion:neuer-ablauf");
        Tippe(Tastencodes.Enter);
        Assert.Equal((true, "# Notiz\ntext \"Hallo\""), (Entwurf.ImTitel, Text));

        Tippe(TasteX, Tastencodes.Enter); // Titel „x“, weiter in die Liste
        Assert.Equal("text \"Hallo\"", Gewaehlt);
        Tippe(Tastencodes.Enter);
        Assert.Equal("Wert [Hallo]", Gewaehlt); // die Vorlage ist markiert: Tippen ersetzt sie
        Tippe(TasteA, TasteE, Tastencodes.Enter);
        Assert.Equal("text \"ae\"", Gewaehlt);

        Tippe(Tastencodes.Einfg, Tastencodes.Rechts); // neu, Taste: Enter
        Assert.Equal("taste enter", Gewaehlt);
        Tippe(Tastencodes.Einfg, Tastencodes.Rechts, Tastencodes.Rechts); // neu, Pause 500
        Assert.Equal("pause 500", Gewaehlt);
        Strg(Tastencodes.Hoch); // die Pause vor die Taste
        Assert.Equal("# Notiz\ntext \"ae\"\npause 500\ntaste enter", Text);
        Tippe(Tastencodes.Entf);
        Assert.Equal(("taste enter", "Strg+Z holt sie zurück"), (Gewaehlt, Blatt.Hinweis));
        Strg(TasteZ);
        Assert.Equal("pause 500", Gewaehlt);
        Speichere();

        Assert.Equal(["lege Ablauf an x bei -"], _welt.Getan);
        Assert.Equal(["# Notiz\ntext \"ae\"\npause 500\ntaste enter"], _welt.Angelegt);
        Assert.Empty(_welt.Eingesetzt);
        Assert.DoesNotContain(_welt.Weitergereicht, t => t.Code != Tastencodes.StrgLinks && t.Code != Tastencodes.Tab);
    }

    [Fact]
    public void Enter_auf_Plus_legt_einen_Schritt_an_und_die_Zeile_bleibt_gewaehlt()
    {
        Bearbeite();

        Tippe(Tastencodes.Ende);
        Assert.Equal("+", Gewaehlt);
        Tippe(Tastencodes.Enter);

        Assert.Equal((Grund + "\ntext \"\"", "text \"\"", false), (Text, Gewaehlt, Liste.ImWert));
    }

    [Fact]
    public void Einfg_legt_hinter_der_gewaehlten_Zeile_an_auf_Plus_am_Ende()
    {
        Bearbeite();

        Tippe(Tastencodes.Einfg);
        Assert.Equal("# Notiz\ntext \"abc\"\ntext \"\"\ntaste enter\npause 500", Text);
        Tippe(Tastencodes.Ende, Tastencodes.Einfg);

        Assert.EndsWith("pause 500\ntext \"\"", Text);
    }

    [Fact]
    public void Enter_und_Tab_gehen_in_den_Wert_und_wieder_heraus_Esc_verwirft_dabei_nichts()
    {
        Bearbeite();

        foreach (var (hinein, hinaus) in new[]
                 {
                     (Tastencodes.Enter, Tastencodes.Enter), (Tastencodes.Tab, Tastencodes.Tab),
                     (Tastencodes.ZiffernblockEnter, Tastencodes.Esc),
                 })
        {
            Tippe(hinein);
            Assert.Equal("Wert abc|", Gewaehlt); // Cursor am Ende, nichts markiert
            Tippe(TasteX, hinaus);
            Assert.Equal((false, true), (Liste.ImWert, Text.Contains('x')));
            Strg(TasteZ);
        }

        Tippe(Tastencodes.Enter, TasteY);
        Mit(Tastencodes.UmschaltLinks, Tastencodes.Tab);
        Assert.Equal((false, "text \"abcy\""), (Liste.ImWert, Gewaehlt));
    }

    [Fact]
    public void Pfeil_auf_und_ab_verlassen_den_Wert_und_waehlen()
    {
        Bearbeite();

        Tippe(Tastencodes.Enter, TasteX, Tastencodes.Runter);
        Assert.Equal((false, "taste enter"), (Liste.ImWert, Gewaehlt));
        Tippe(Tastencodes.Enter, Tastencodes.Pos1);
        Assert.Equal("Wert |enter", Gewaehlt);
        Tippe(Tastencodes.Ende, Tastencodes.Hoch);

        Assert.Equal((false, "text \"abcx\""), (Liste.ImWert, Gewaehlt));
    }

    [Fact]
    public void Esc_bei_gewaehlter_Zeile_fragt_nur_wenn_geaendert_wurde()
    {
        Bearbeite();
        Tippe(Tastencodes.Esc);
        Assert.False(_feld.Stand.Editor);

        Tippe(TasteE, Tastencodes.Einfg, Tastencodes.Esc); // zurück im Zahnrad, von dort wieder in den Editor

        Assert.Equal(Editorfrage.Verwerfen, Blatt.Frage);
    }

    [Fact]
    public void Im_Rueckfragen_wirken_nur_die_Antworten()
    {
        Bearbeite();
        Tippe(Tastencodes.Einfg, Tastencodes.Esc);
        var vorher = Text;

        Tippe(Tastencodes.Runter, Tastencodes.Entf, Tastencodes.Einfg, Tastencodes.Enter, TasteX);
        var zeile = Mass.Listenreihen(Blatt, Liste).First().Feld;
        _uhr.Vor(1000);
        Druecke(zeile.X + 40, zeile.Y + 5);

        Assert.Equal((Editorfrage.Verwerfen, vorher), (Blatt.Frage, Text));
        Assert.DoesNotContain(Mass.Blattplaetze(Blatt), p => p.Art is Zielart.ZeileLoeschen or Zielart.Ansichtswahl);
    }

    [Fact]
    public void Ein_getipptes_Zeichen_schreibt_nur_in_einen_leeren_Wert()
    {
        Bearbeite();

        Tippe(TasteX);
        Assert.Equal((Grund, "Enter: Wert ändern"), (Text, Blatt.Hinweis));
        Tippe(Tastencodes.Einfg, TasteX, TasteY);

        Assert.Equal(("Wert xy|", "text \"xy\""), (Gewaehlt, Text.Split('\n')[2]));
        Tippe(Tastencodes.Enter, Tastencodes.Ende);
        Tippe(TasteX);
        Assert.Equal("Enter legt einen Schritt an", Blatt.Hinweis);
    }

    [Fact]
    public void Entf_loescht_die_Zeile_die_Ruecktaste_keine()
    {
        Bearbeite();

        Tippe(Tastencodes.Ruecktaste);
        Assert.Equal((Grund, "Entf löscht die Zeile"), (Text, Blatt.Hinweis));
        Tippe(Tastencodes.Runter, Tastencodes.Entf);
        Assert.Equal(("# Notiz\ntext \"abc\"\npause 500", "pause 500"), (Text, Gewaehlt));
        Tippe(Tastencodes.Entf); // die letzte: die davor rückt in die Wahl
        Assert.Equal("text \"abc\"", Gewaehlt);
        Tippe(Tastencodes.Entf, Tastencodes.Entf);
        Assert.Equal(("", "+"), (Text, Gewaehlt));
        Tippe(Tastencodes.Entf); // auf „＋“ nichts
        Strg(TasteZ, TasteZ, TasteZ, TasteZ);

        Assert.Equal(Grund, Text);
        Strg(TasteY);
        Assert.Equal("# Notiz\ntext \"abc\"\npause 500", Text);
    }

    [Fact]
    public void Im_Wert_loeschen_Entf_und_Ruecktaste_nur_Zeichen()
    {
        Bearbeite();

        Tippe(Tastencodes.Enter, Tastencodes.Ruecktaste, Tastencodes.Pos1, Tastencodes.Entf, Tastencodes.Ruecktaste);
        Tippe(Tastencodes.Entf, Tastencodes.Entf);

        Assert.Equal(("Wert |", "# Notiz\ntext \"\"\ntaste enter\npause 500"), (Gewaehlt, Text));
    }

    // ---- Arten ----

    [Fact]
    public void Links_und_rechts_wechseln_die_Art_und_hin_und_zurueck_geht_nichts_verloren()
    {
        Bearbeite();

        Tippe(Tastencodes.Rechts);
        Assert.Equal("taste enter", Gewaehlt);
        Tippe(Tastencodes.Rechts);
        Assert.Equal("pause 500", Gewaehlt);
        Tippe(Tastencodes.Links, Tastencodes.Links);

        Assert.Equal((Grund, "text \"abc\""), (Text, Gewaehlt));
    }

    [Fact]
    public void Gemerkt_wird_bis_die_Wahl_die_Zeile_verlaesst_danach_holt_Strg_Z_den_Wert()
    {
        Bearbeite();

        Tippe(Tastencodes.Rechts, Tastencodes.Runter, Tastencodes.Hoch, Tastencodes.Links);
        Assert.Equal("text \"\"", Gewaehlt);
        Strg(TasteZ, TasteZ);

        Assert.Equal(Grund, Text);
    }

    [Fact]
    public void Wiederholen_und_Stopp_gibt_es_nur_vor_dem_ersten_Schritt()
    {
        Bearbeite("takt 40\npause 1");

        Tippe(Tastencodes.Links); // gewählt ist der erste Schritt, die Pause
        Assert.Equal("taste enter", Gewaehlt);
        Tippe(Tastencodes.Hoch);
        var arten = Enumerable.Range(0, 6).Select(_ =>
        {
            Tippe(Tastencodes.Rechts);
            return Liste.Zeile!.Art;
        }).ToList();

        Assert.Equal(
            [Zeilenart.Wiederholen, Zeilenart.Stopp, Zeilenart.Text, Zeilenart.Taste, Zeilenart.Pause, Zeilenart.Takt],
            arten);
    }

    [Fact]
    public void Aus_einer_Notiz_wird_nie_eine_Anweisung()
    {
        Bearbeite();
        Tippe(Tastencodes.Pos1);
        var art = Mass.Teile(Mass.Listenreihen(Blatt, Liste).First().Feld, Zeilenart.Notiz, Liste.Schritte).Art;

        Tippe(Tastencodes.Links, Tastencodes.Rechts);
        foreach (var x in new[] { art.X + 3, art.X + art.Breite - 3 })
        {
            _uhr.Vor(1000);
            Druecke(x, art.Y + 5);
        }

        Assert.Equal((Grund, "# Notiz", false), (Text, Gewaehlt, Entwurf.Geaendert));
    }

    [Fact]
    public void Die_Vorgabe_nach_dem_Artwechsel_ist_beim_Oeffnen_markiert_und_Tippen_ersetzt_sie()
    {
        Bearbeite();

        Tippe(Tastencodes.Einfg, Tastencodes.Rechts, Tastencodes.Rechts, Tastencodes.Enter);
        Assert.Equal("Wert [500]", Gewaehlt);
        Tippe(Taste2, Taste0, Taste0, Tastencodes.Enter);

        Assert.Equal("pause 200", Gewaehlt);
    }

    [Theory]
    [InlineData("→", "Wert [enter]")]
    [InlineData("→→←", "Wert [enter]")] // zurück zu einer Art, deren Vorgabe niemand angefasst hat
    [InlineData("→→→←", "Wert [500]")]
    [InlineData("→←", "Wert abc|")] // der eigene Wert ist nicht markiert
    public void Markiert_ist_nach_dem_Artwechsel_nur_was_niemand_geschrieben_hat(string pfeile, string dann)
    {
        Bearbeite();

        Tippe([.. pfeile.Select(p => p == '→' ? Tastencodes.Rechts : Tastencodes.Links)]);
        Tippe(Tastencodes.Enter);

        Assert.Equal(dann, Gewaehlt);
    }

    [Fact]
    public void Ein_eigener_Wert_ist_auch_dann_nicht_markiert_wenn_er_der_Vorgabe_gleicht()
    {
        Bearbeite();

        Tippe(Tastencodes.Runter, Tastencodes.Rechts, Tastencodes.Links, Tastencodes.Enter); // „taste enter“ der Datei
        Assert.Equal("Wert enter|", Gewaehlt);
        Tippe(Tastencodes.Enter, Tastencodes.Rechts, Tastencodes.Enter, Taste2, Tastencodes.Enter); // Pause „2“
        Tippe(Tastencodes.Rechts, Tastencodes.Links, Tastencodes.Enter);

        Assert.Equal("Wert 2|", Gewaehlt);
    }

    [Fact]
    public void Ein_neuer_Schritt_oeffnet_mit_leerem_Wert()
    {
        Bearbeite();

        Tippe(Tastencodes.Einfg, Tastencodes.Enter);
        Assert.Equal("Wert |", Gewaehlt);
        Tippe(TasteX, Tastencodes.Enter);

        Assert.Equal("text \"x\"", Gewaehlt);
    }

    [Fact]
    public void Die_markierte_Vorgabe_laesst_den_Leerraum_am_Zeilenende_stehen()
    {
        Bearbeite("pause 7   ");

        Tippe(Tastencodes.Rechts, Tastencodes.Enter); // Takt 40
        Tippe(Taste2);

        Assert.Equal("takt 2   ", Text);
    }

    [Theory]
    [InlineData("getippt")]
    [InlineData("eingefügt")]
    [InlineData("gelöscht und getippt")]
    public void Selbst_Geschriebenes_ist_keine_Vorgabe_auch_wenn_es_ihr_gleicht(string wie)
    {
        Bearbeite("takt 7");
        Tippe(Tastencodes.Rechts, Tastencodes.Enter);
        Assert.Equal("Wert [2]", Gewaehlt);

        switch (wie)
        {
            case "getippt":
                Tippe(Taste2);
                break;
            case "eingefügt":
                Strg(TasteV);
                Ablage("2");
                break;
            default:
                Tippe(Tastencodes.Ruecktaste, Taste2);
                break;
        }

        Tippe(Tastencodes.Enter, Tastencodes.Enter);
        Assert.Equal("Wert 2|", Gewaehlt);
        Tippe(Taste0);

        Assert.Equal("wiederhole 20", Text);
    }

    [Fact]
    public void Bewegen_und_eine_Ruecktaste_ins_Leere_lassen_die_Vorgabe_markiert()
    {
        Bearbeite("takt 7");

        Tippe(Tastencodes.Rechts, Tastencodes.Enter, Tastencodes.Pos1, Tastencodes.Ruecktaste, Tastencodes.Ende);
        Tippe(Tastencodes.Enter, Tastencodes.Enter);

        Assert.Equal("Wert [2]", Gewaehlt);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Nach_Rueckgaengig_und_Wiederholen_ist_nichts_mehr_markiert(bool wiederholt)
    {
        Bearbeite("takt 7");
        Tippe(Tastencodes.Rechts, Tastencodes.Enter, Taste2);

        Strg(TasteZ);
        if (wiederholt)
        {
            Strg(TasteY);
        }

        Tippe(Tastencodes.Enter, Tastencodes.Enter);

        Assert.Equal("Wert 2|", Gewaehlt);
    }

    [Theory]
    [InlineData("„als Text“ und zurück", "taste enter")] // das „x“ der Taste ist vergessen
    [InlineData("Rückgängig", "text \"\"")] // das „abc“ des Texts ist vergessen
    public void Der_gemerkte_Wert_ist_danach_vergessen(string dazwischen, string dann)
    {
        Bearbeite();
        Tippe(Tastencodes.Rechts, Tastencodes.Enter, TasteX, Tastencodes.Enter, Tastencodes.Rechts); // Taste „x“, Pause

        if (dazwischen == "Rückgängig")
        {
            Strg(TasteZ);
        }
        else
        {
            Strg(TasteL, TasteL);
        }

        Tippe(Tastencodes.Links);

        Assert.Equal(dann, Gewaehlt);
    }

    [Theory]
    [InlineData(false)] // im offenen Wert
    [InlineData(true)] // auf den leeren Wert der gewählten Zeile getippt
    public void Ein_getipptes_Zeichen_das_die_Zeile_unlesbar_machte_sagt_es(bool beiGewaehlterZeile)
    {
        Bearbeite();
        Tippe(beiGewaehlterZeile ? Tastencodes.Einfg : Tastencodes.Enter);
        var vorher = (Text, Gewaehlt);

        Tippe(TasteRichtung);

        Assert.Equal("Mit Zeichen, die ein Ablauf nicht kennt: nicht eingefügt", Blatt.Hinweis);
        Assert.Equal(vorher, (Text, Gewaehlt));
    }

    [Fact]
    public void Ueber_64_KiB_waechst_der_Text_in_der_Liste_nicht()
    {
        const string Kopf = "# ";
        const string Schritt = "\ntext \"\"";
        Bearbeite(Kopf + new string('n', Textpruefung.HoechstensByte - 1 - Kopf.Length - Schritt.Length) + Schritt);

        Tippe(Tastencodes.Enter, TasteX); // genau 64 KiB: das geht noch
        Assert.Equal((Textpruefung.HoechstensByte, null), (Text.Length, Blatt.Hinweis));
        var voll = Text;

        foreach (var wachsen in new Action[]
                 {
                     () => Tippe(TasteX),
                     () =>
                     {
                         Strg(TasteV);
                         Ablage("y");
                     },
                     () => Tippe(Tastencodes.Enter, Tastencodes.Rechts), // „taste enter“ ist länger als „text "x"“
                     () => Tippe(Tastencodes.Enter, Tastencodes.Einfg),
                 })
        {
            Tippe(Tastencodes.Hoch, Tastencodes.Runter, Tastencodes.Enter); // wieder in den Wert, ohne Hinweis
            wachsen();
            Assert.Equal((voll, "Länger als 64 KiB geht ein Text nicht."), (Text, Blatt.Hinweis));
        }
    }

    // ---- Schieben und Gesperrtes ----

    [Fact]
    public void Strg_auf_und_ab_schiebt_auch_aus_dem_Wert_und_Rueckgaengig_nimmt_es_zurueck()
    {
        Bearbeite();

        Tippe(Tastencodes.Enter, Tastencodes.Links);
        Strg(Tastencodes.Runter);
        Assert.Equal(("Wert ab|c", "# Notiz\ntaste enter\ntext \"abc\"\npause 500"), (Gewaehlt, Text));
        Strg(Tastencodes.Runter, Tastencodes.Runter); // unten ist Schluss
        Assert.Equal("# Notiz\ntaste enter\npause 500\ntext \"abc\"", Text);
        Strg(TasteZ);

        Assert.Equal(("Wert ab|c", "# Notiz\ntaste enter\ntext \"abc\"\npause 500"), (Gewaehlt, Text));
        Strg(TasteY); // wiederholt: die Wahl bleibt bei der geschobenen Zeile
        Assert.Equal(("Wert ab|c", "# Notiz\ntaste enter\npause 500\ntext \"abc\""), (Gewaehlt, Text));
    }

    [Fact]
    public void Eine_gesperrte_Zeile_laesst_sich_waehlen_aber_nicht_aendern_andere_ziehen_an_ihr_vorbei()
    {
        const string Text_ = "pause 1\nklick 1 2\npause 2";
        Bearbeite(Text_);
        Tippe(Tastencodes.Runter);

        foreach (var taste in new[]
                 {
                     Tastencodes.Links, Tastencodes.Rechts, Tastencodes.Entf, Tastencodes.Enter, Tastencodes.Tab, TasteX,
                 })
        {
            Tippe(Tastencodes.Runter, Tastencodes.Hoch); // löscht den alten Hinweis
            Tippe(taste);
            Assert.Equal((Text_, "Diese Zeile geht nur als Text (Strg+L)"), (Text, Blatt.Hinweis));
        }

        Strg(Tastencodes.Hoch);
        Assert.Equal((Text_, "Diese Zeile geht nur als Text (Strg+L)"), (Text, Blatt.Hinweis));

        Tippe(Tastencodes.Hoch);
        Strg(Tastencodes.Runter);

        Assert.Equal(("klick 1 2\npause 1\npause 2", "pause 1"), (Text, Gewaehlt));
    }

    [Fact]
    public void Die_Pruefzeile_und_F8_fuehren_zur_Zeile_mit_dem_Fehler()
    {
        Bearbeite("pause 1\npause 2\ntaste blub");
        Assert.Equal("Schritt 3: unbekannte Taste", Liste.Pruefung(Text).Zeile);

        Tippe(F8);
        Assert.Equal("taste blub", Gewaehlt);
        Tippe(Tastencodes.Pos1);
        Klicke(Zielart.Pruefung);

        Assert.Equal("taste blub", Gewaehlt);
    }

    // ---- Zwischenablage ----

    [Fact]
    public void Strg_V_und_das_Klemmbrett_verlangen_erst_den_Wert()
    {
        Bearbeite();

        Strg(TasteV);
        Assert.Equal("Erst in den Wert (Enter), dann einfügen", Blatt.Hinweis);
        Klicke(Zielart.Einfuegen);

        Assert.Empty(_welt.Ablagelesen);
        Assert.Equal(Grund, Text);
    }

    [Theory]
    [InlineData("x y", "text \"abcx y\"", null)]
    [InlineData("x\n", "text \"abcx\"", null)]
    [InlineData("x\r\n", "text \"abcx\"", null)]
    [InlineData("x\ny", "text \"abc\"", "Mehr als eine Zeile: nicht eingefügt")]
    [InlineData("x\n\n", "text \"abc\"", "Mehr als eine Zeile: nicht eingefügt")]
    [InlineData("x\ty", "text \"abc\"", "Mit Tabulator: nicht eingefügt")]
    [InlineData("x\u202Ey", "text \"abc\"", "Mit Zeichen, die ein Ablauf nicht kennt: nicht eingefügt")]
    [InlineData("\n", "text \"abc\"", null)]
    public void In_den_Wert_kommt_genau_eine_Zeile(string ablage, string zeile, string? hinweis)
    {
        Bearbeite();
        Tippe(Tastencodes.Enter);

        Strg(TasteV);
        Ablage(ablage);

        Assert.Equal((zeile, hinweis), (Text.Split('\n')[1], Blatt.Hinweis));
        Assert.True(Liste.ImWert);
    }

    [Fact]
    public void Wer_den_Wert_vor_der_Ablage_verlaesst_bekommt_nichts_mehr()
    {
        Bearbeite();
        Tippe(Tastencodes.Enter);
        Strg(TasteV);
        Tippe(Tastencodes.Runter, Tastencodes.Enter);

        Ablage("x");

        Assert.Equal(Grund, Text);
    }

    [Theory]
    [InlineData(Ablaufansicht.Liste)]
    [InlineData(Ablaufansicht.Text)]
    public void Was_noch_unterwegs_ist_kommt_in_der_anderen_Ansicht_nicht_an(Ablaufansicht von)
    {
        const string EineZeile = "text \"abc\""; // ihre Nummer ist die erste: dort traf es beide Ansichten
        _welt.Texte[Lauf] = Ergebnis<string>.Gut(EineZeile);
        Starte(von);
        Zur(Lauf);
        Tippe(F2, TasteE);

        if (von == Ablaufansicht.Liste)
        {
            Tippe(Tastencodes.Enter);
        }

        Strg(TasteV);
        Strg(TasteL);

        if (von == Ablaufansicht.Text)
        {
            Tippe(Tastencodes.Enter);
        }

        Ablage("x\ny");

        Assert.Equal((EineZeile, (string?)null), (Text, Blatt.Hinweis));
    }

    // Nach dem Zurückholen steht an der Nummer eine andere Zeile: in ihr wird nicht weitergeschrieben.
    [Fact]
    public void Rueckgaengig_nach_dem_Loeschen_bleibt_nicht_im_Wert_einer_anderen_Zeile()
    {
        Bearbeite();
        Tippe(Tastencodes.Runter, Tastencodes.Entf, Tastencodes.Enter);
        Assert.Equal("Wert 500|", Gewaehlt);

        Strg(TasteZ);

        Assert.Equal((false, "taste enter", Grund), (Liste.ImWert, Gewaehlt, Text));
    }

    [Fact]
    public void Rueckgaengig_nach_dem_Schieben_bleibt_nicht_im_Wert_der_Nachbarzeile()
    {
        Bearbeite("pause 1\npause 2");
        Strg(Tastencodes.Runter);
        Tippe(Tastencodes.Hoch, Tastencodes.Enter);
        Assert.Equal("Wert 2|", Gewaehlt);

        Strg(TasteZ);

        Assert.Equal((false, "pause 1\npause 2"), (Liste.ImWert, Text));
    }

    // Die Änderung liegt in der anderen Zeile: der Cursor geht dorthin, der Wert-Modus geht nicht mit.
    [Fact]
    public void Rueckgaengig_einer_Aenderung_in_der_anderen_Zeile_schliesst_den_Wert()
    {
        Bearbeite("pause 1\npause 2");
        Tippe(Tastencodes.Runter, Tastencodes.Enter, Taste0, Tastencodes.Enter, Tastencodes.Hoch, Tastencodes.Enter);
        Assert.Equal("Wert 1|", Gewaehlt);

        Strg(TasteZ);

        Assert.Equal((false, "pause 1\npause 2"), (Liste.ImWert, Text));
    }

    // ---- Was noch unterwegs ist: nur in genau der Zeile, in der es verlangt wurde ----

    private const string Unterwegs = "pause 1\ntext \"abc\"\npause 2";

    // Der Wert der zweiten Zeile ist offen, die Zwischenablage hat noch nicht geantwortet.
    private void Verlange()
    {
        Bearbeite(Unterwegs);
        Tippe(Tastencodes.Runter, Tastencodes.Enter);
        Strg(TasteV);
    }

    [Theory]
    [InlineData("gelöscht")]
    [InlineData("gelöscht und eine neue an ihrer Stelle angelegt")]
    [InlineData("gelöscht und zurückgeholt")]
    [InlineData("geschoben")]
    [InlineData("hin und zurück geschoben")]
    [InlineData("die Art gewechselt")]
    [InlineData("die Art gewechselt und zurück")]
    [InlineData("als Text geändert")]
    public void Unterwegs_verfaellt_wenn_inzwischen_eine_Zeile_geaendert_wurde(string dazwischen)
    {
        Verlange();
        Tippe(Tastencodes.Esc);

        switch (dazwischen)
        {
            case "gelöscht":
                Tippe(Tastencodes.Entf);
                break;
            case "gelöscht und eine neue an ihrer Stelle angelegt":
                Tippe(Tastencodes.Entf, Tastencodes.Hoch, Tastencodes.Einfg);
                break;
            case "gelöscht und zurückgeholt":
                Tippe(Tastencodes.Entf);
                Strg(TasteZ);
                break;
            case "geschoben":
                Strg(Tastencodes.Runter);
                Tippe(Tastencodes.Hoch);
                break;
            case "hin und zurück geschoben":
                Strg(Tastencodes.Runter, Tastencodes.Hoch);
                break;
            case "die Art gewechselt":
                Tippe(Tastencodes.Rechts);
                break;
            case "die Art gewechselt und zurück":
                Tippe(Tastencodes.Rechts, Tastencodes.Links);
                break;
            default:
                Strg(TasteL);
                Tippe(TasteX);
                Strg(TasteL);
                break;
        }

        Tippe(Tastencodes.Enter); // wieder ein offener Wert an derselben Nummer
        Assert.Equal((1, true), (Liste.Gewaehlt, Liste.ImWert));
        var vorher = Text;
        Ablage("X");

        Assert.Equal(vorher, Text);
    }

    // Der Text ist danach derselbe, die Zeile an der Nummer eine andere.
    [Fact]
    public void Unterwegs_verfaellt_auch_wenn_zwei_gleiche_Zeilen_getauscht_wurden()
    {
        const string Gleiche = "text \"abc\"\ntext \"abc\"";
        Bearbeite(Gleiche);
        Tippe(Tastencodes.Enter);
        Strg(TasteV);
        Tippe(Tastencodes.Esc);

        Strg(Tastencodes.Runter);
        Tippe(Tastencodes.Hoch, Tastencodes.Enter);
        Ablage("X");

        Assert.Equal(Gleiche, Text);
    }

    [Theory]
    [InlineData("getippt und gelöscht", "text \"abcyX\"")]
    [InlineData("geleert und bei gewählter Zeile getippt", "text \"yX\"")]
    [InlineData("den Wert verlassen und wieder geöffnet", "text \"abcX\"")]
    [InlineData("in einer anderen Zeile geschrieben", "text \"abcX\"")]
    [InlineData("als Text und zurück, ohne zu ändern", "text \"abcX\"")]
    public void Unterwegs_kommt_an_solange_nur_in_Werten_geschrieben_wurde(string dazwischen, string zeile)
    {
        Verlange();

        switch (dazwischen)
        {
            case "getippt und gelöscht":
                Tippe(TasteX, Tastencodes.Ruecktaste, TasteY);
                break;
            case "geleert und bei gewählter Zeile getippt":
                Tippe(Tastencodes.Pos1, Tastencodes.Entf, Tastencodes.Entf, Tastencodes.Entf, Tastencodes.Esc, TasteY);
                break;
            case "den Wert verlassen und wieder geöffnet":
                Tippe(Tastencodes.Esc, Tastencodes.Enter);
                break;
            case "in einer anderen Zeile geschrieben":
                Tippe(Tastencodes.Runter, Tastencodes.Enter, Taste0, Tastencodes.Enter, Tastencodes.Hoch, Tastencodes.Enter);
                break;
            default:
                Strg(TasteL, TasteL);
                Tippe(Tastencodes.Enter);
                break;
        }

        Ablage("X");

        Assert.Equal(zeile, Text.Split('\n')[1]);
    }

    // ---- Gehaltene Tasten ----

    [Fact]
    public void Gehaltene_Entf_loescht_hoechstens_eine_Zeile()
    {
        Bearbeite();

        Halte(Tastencodes.Entf, 2000);

        Assert.Equal("# Notiz\ntaste enter\npause 500", Text);
    }

    [Theory]
    [InlineData(Zielart.Listenzeile)]
    [InlineData(Zielart.Ansichtswahl)]
    [InlineData(Zielart.Titelfeld)]
    public void Eine_aus_dem_Wert_gehaltene_Entf_loescht_nach_dem_Wechsel_mit_der_Maus_nichts(Zielart wohin)
    {
        Bearbeite("text \"abcdefghijklmnopqrstuvwxyz\"\npause 1");
        Tippe(Tastencodes.Enter, Tastencodes.Pos1);
        var nachWechsel = string.Empty;

        Halte(Tastencodes.Entf, 1500, () =>
        {
            var index = wohin == Zielart.Listenzeile ? 1 : (int?)null;
            var (x, y) = Mitte(Platz(wohin, index));
            Druecke(wohin == Zielart.Listenzeile ? Platz(wohin, index).X + 5 : x, y);
            nachWechsel = Text;
        });

        Assert.Equal(nachWechsel, Text);
        Assert.Equal(2, Text.Split('\n').Length);
        Assert.True(Text.Length < "text \"abcdefghijklmnopqrstuvwxyz\"\npause 1".Length, "im Wert wiederholte Entf nicht");
    }

    [Fact]
    public void Eine_gehaltene_Taste_wiederholt_nicht_ueber_den_Wechsel_hinweg()
    {
        Bearbeite();

        Halte(Tastencodes.Enter, 1500); // hinein, nicht gleich wieder hinaus
        Assert.True(Liste.ImWert);
        Halte(Tastencodes.Runter, 1500); // heraus und eine Zeile weiter, nicht bis ans Ende
        Assert.Equal((false, "taste enter"), (Liste.ImWert, Gewaehlt));
    }

    [Fact]
    public void Gehaltenes_Rechts_wechselt_die_Art_nur_einmal_gehaltenes_Runter_laeuft_bis_Plus()
    {
        Bearbeite();

        Halte(Tastencodes.Rechts, 1500);
        Assert.Equal("taste enter", Gewaehlt);
        Halte(Tastencodes.Runter, 1500);

        Assert.Equal("+", Gewaehlt);
    }

    // Zurücknehmen darf beim Halten wiederholen, aber nicht mehr, sobald es aus dem Wert heraus führt: was davor
    // geändert wurde, bleibt.
    [Fact]
    public void Ein_laufendes_Wiederholen_endet_wenn_Rueckgaengig_den_Wert_verlaesst()
    {
        Bearbeite("pause 1\npause 2");
        Tippe(Tastencodes.Einfg, Tastencodes.Rechts); // zwei Änderungen an einer neuen Zeile
        Tippe(Tastencodes.Runter, Tastencodes.Enter, TasteX); // dann in „pause 2“ schreiben
        Assert.Equal("pause 1\ntaste enter\npause 2x", Text);
        _feld.Taste(1, Tastencodes.StrgLinks, gedrueckt: true);
        _feld.Taste(1, TasteZ, gedrueckt: true);
        Assert.Equal((true, "pause 1\ntaste enter\npause 2"), (Liste.ImWert, Text));

        for (var i = 0; i < 50; i++)
        {
            Warte(40);
        }

        Assert.Equal((false, "pause 1\ntext \"\"\npause 2"), (Liste.ImWert, Text));
        _feld.Taste(2, TasteZ, gedrueckt: false);
        _feld.Taste(2, Tastencodes.StrgLinks, gedrueckt: false);
        Strg(TasteZ); // erst ein neuer Druck nimmt weiter zurück
        Assert.Equal("pause 1\npause 2", Text);
    }

    [Fact]
    public void Ein_Klick_in_die_Liste_nimmt_den_Titel_ab()
    {
        Bearbeite();
        Mit(Tastencodes.UmschaltLinks, Tastencodes.Tab);
        Assert.True(Entwurf.ImTitel);
        var reihe = Platz(Zielart.Listenzeile, 2);
        // Die Nummer gehört der Zeile selbst; die Mitte der Zeile läge schon auf ihrem Wert.
        Assert.Equal(Zielart.Listenzeile, Mass.Blatttreffer(reihe.X + 5, reihe.Y + 5, Blatt).Art);

        _uhr.Vor(1000);
        Druecke(reihe.X + 5, reihe.Y + 5);
        Tippe(Tastencodes.Runter);

        Assert.Equal((false, "pause 500"), (Entwurf.ImTitel, Gewaehlt));
        Assert.Equal("Lauf", Entwurf.Titel.Text);
    }

    // Auch wo der Klick sonst nichts bewirkt, ist man danach in der Liste: getippt wird nicht mehr in den Titel.
    [Theory]
    [InlineData("der Wert einer gesperrten Zeile")]
    [InlineData("▲ an der obersten Zeile")]
    [InlineData("▼ an der untersten Zeile")]
    [InlineData("die Prüfzeile, ihre Zeile schon gewählt")]
    [InlineData("die leere Fläche unter der Liste")]
    public void Ein_Klick_in_die_Liste_ohne_Wirkung_nimmt_den_Titel_trotzdem_ab(string wohin)
    {
        const string Dreizeilig = "pause 1\nklick 2\npause 3";
        Bearbeite(Dreizeilig);
        Tippe(wohin switch
        {
            "▼ an der untersten Zeile" => [Tastencodes.Ende, Tastencodes.Hoch],
            "die Prüfzeile, ihre Zeile schon gewählt" => [Tastencodes.Runter],
            _ => [],
        });
        Mit(Tastencodes.UmschaltLinks, Tastencodes.Tab);
        var flaeche = Mass.Textflaeche(ablauf: true);
        var (x, y) = wohin switch
        {
            "der Wert einer gesperrten Zeile" => Mitte(Platz(Zielart.Wertfeld, 1)),
            "▲ an der obersten Zeile" => Mitte(Platz(Zielart.ZeileHoch)),
            "▼ an der untersten Zeile" => Mitte(Platz(Zielart.ZeileRunter)),
            "die Prüfzeile, ihre Zeile schon gewählt" => Mitte(Platz(Zielart.Pruefung)),
            _ => (flaeche.X + 20.0, flaeche.Y + flaeche.Hoehe - 3.0),
        };

        _uhr.Vor(1000);
        Druecke(x, y);
        Tippe(TasteX);

        Assert.Equal((false, "Lauf", Dreizeilig), (Entwurf.ImTitel, Entwurf.Titel.Text, Text));
    }

    [Theory]
    [InlineData("die Beschriftung „Titel“")]
    [InlineData("die Standzeile")]
    [InlineData("die Hilfe")]
    [InlineData("die Prüfzeile ohne Fehler")]
    public void Ein_Klick_ausserhalb_der_Liste_nimmt_den_Titel_nicht_ab(string wohin)
    {
        Bearbeite();
        Mit(Tastencodes.UmschaltLinks, Tastencodes.Tab);
        var (x, y) = wohin switch
        {
            "die Beschriftung „Titel“" => Mitte(Mass.Titelbezeichnung),
            "die Standzeile" => (Mass.Standzeile.X + 5.0, Mass.Standzeile.Y + 5.0),
            "die Hilfe" => Mitte(Mass.Hilfefeld!.Value),
            _ => Mitte(Mass.Pruefzeile),
        };
        Assert.Equal(Zielart.Nichts, Mass.Blatttreffer(x, y, Blatt).Art);

        _uhr.Vor(1000);
        Druecke(x, y);
        Tippe(TasteX);

        Assert.Equal((true, "Laufx"), (Entwurf.ImTitel, Entwurf.Titel.Text));
    }

    [Fact]
    public void Bei_offener_Rueckfrage_wirkt_der_Klick_unter_die_Liste_nicht()
    {
        Bearbeite();
        Mit(Tastencodes.UmschaltLinks, Tastencodes.Tab);
        Tippe(TasteX, Tastencodes.Esc);
        Assert.Equal((Editorfrage.Verwerfen, true), (Blatt.Frage, Entwurf.ImTitel));
        var flaeche = Mass.Textflaeche(ablauf: true);

        _uhr.Vor(1000);
        Druecke(flaeche.X + 20, flaeche.Y + flaeche.Hoehe - 3);

        Assert.Equal((Editorfrage.Verwerfen, true), (Blatt.Frage, Entwurf.ImTitel));
    }

    [Fact]
    public void Der_Klick_aus_dem_Titel_in_die_gerollte_Liste_verschiebt_sie_nicht()
    {
        Bearbeite(string.Join('\n', Enumerable.Range(1, 30).Select(i => $"pause {i}")));
        Mit(Tastencodes.UmschaltLinks, Tastencodes.Tab);
        _feld.Rollen(3);
        var erste = Blatt.ErsteZeile;
        var reihe = Mass.Listenreihen(Blatt, Liste).ElementAt(2);

        _uhr.Vor(1000);
        Druecke(reihe.Feld.X + 5, reihe.Feld.Y + 5);

        Assert.Equal((erste, reihe.Index, false), (Blatt.ErsteZeile, Liste.Gewaehlt, Entwurf.ImTitel));
    }

    [Fact]
    public void Gehaltenes_Strg_Runter_schiebt_weiter_und_ohne_Strg_nicht_mehr()
    {
        Bearbeite("text \"a\"\npause 1\npause 2\npause 3");
        _feld.Taste(1, Tastencodes.StrgLinks, gedrueckt: true);
        _feld.Taste(1, Tastencodes.Runter, gedrueckt: true);
        Warte(400);
        Warte(40);
        _feld.Taste(2, Tastencodes.StrgLinks, gedrueckt: false);
        var geschoben = Text;

        Warte(40);
        Warte(40);
        _feld.Taste(2, Tastencodes.Runter, gedrueckt: false);

        Assert.Equal("pause 1\npause 2\npause 3\ntext \"a\"", geschoben);
        Assert.Equal(geschoben, Text);
    }

    // ---- Maus ----

    [Fact]
    public void Nur_mit_der_Maus_entsteht_ein_Ablauf_mit_drei_Schritten()
    {
        Starte();
        Zur("aktion:neuer-ablauf");
        var eintrag = Mass.Ordne(_welt.Rasterbild!).First(p => p.Art == Zielart.Eintrag
            && _welt.Rasterbild!.Aktuell.Eintrag(p.Index)!.Schluessel == "aktion:neuer-ablauf").Feld;
        _feld.Klick(eintrag.X + 2, eintrag.Y + 2);
        _uhr.Vor(1000);

        var (x, y) = ImWert(1, 5);
        Doppelklicke(x - 20, y); // ein Doppelklick im Wert markiert das Wort
        Assert.Equal("Wert [Hallo]", Gewaehlt);
        Tippe(TasteA);
        Klicke(Zielart.SchrittNeu);
        Klicke(Zielart.Zeilenart, 2); // rechts der Mitte: Taste
        Klicke(Zielart.SchrittNeu);
        Klicke(Zielart.Zeilenart, 3);
        Klicke(Zielart.Zeilenart, 3);
        Assert.Equal("pause 500", Gewaehlt);
        Klicke(Zielart.ZeileHoch);
        Assert.Equal("# Notiz\ntext \"a\"\npause 500\ntaste enter", Text);
        Klicke(Zielart.ZeileRunter);
        Klicke(Zielart.ZeileLoeschen);
        Assert.Equal("# Notiz\ntext \"a\"\ntaste enter", Text);
        Klicke(Zielart.Rueckgaengig);
        Klicke(Zielart.Einsetzen);

        Assert.Equal(["# Notiz\ntext \"a\"\ntaste enter\npause 500"], _welt.Angelegt);
    }

    [Fact]
    public void Ein_Klick_auf_die_Art_geht_links_zurueck_und_rechts_vor()
    {
        Bearbeite();
        var art = Platz(Zielart.Zeilenart);

        _uhr.Vor(1000);
        Druecke(art.X + 3, art.Y + 5);
        Assert.Equal("stopp esc", Gewaehlt); // vor dem ersten Schritt auch rückwärts
        _uhr.Vor(1000);
        Druecke(art.X + art.Breite - 3, art.Y + 5);

        Assert.Equal("text \"abc\"", Gewaehlt);
    }

    [Fact]
    public void Ein_Klick_in_den_Wert_setzt_den_Cursor_Ziehen_und_Umschalt_markieren()
    {
        Bearbeite("text \"eins zwei\"\npause 1");

        var (x, y) = ImWert(0, 2);
        _uhr.Vor(1000);
        Druecke(x, y);
        Assert.Equal("Wert ei|ns zwei", Gewaehlt);
        _feld.ZieheText(ImWert(0, 6).X, y);
        _feld.Takt();
        Assert.Equal("Wert ei[ns z]wei", Gewaehlt);

        _uhr.Vor(1000);
        _feld.Taste(1, Tastencodes.UmschaltLinks, gedrueckt: true);
        Druecke(ImWert(0, 9).X, y);
        _feld.Taste(2, Tastencodes.UmschaltLinks, gedrueckt: false);
        Assert.Equal("Wert ei[ns zwei]", Gewaehlt);

        _feld.ZieheText(ImWert(0, 40).X, y);
        _feld.Takt();
        Assert.Equal("Wert ei[ns zwei]", Gewaehlt); // über das Ende hinaus bleibt im Wert
    }

    [Fact]
    public void Das_Rad_rollt_die_Liste_und_die_naechste_Taste_holt_die_Wahl_zurueck()
    {
        Bearbeite(string.Join('\n', Enumerable.Range(1, 30).Select(i => $"pause {i}")));

        _feld.Rollen(5);
        Assert.Equal((10, false), (Blatt.ErsteZeile, Blatt.FolgtCursor));
        Tippe(Tastencodes.Runter);
        Assert.Equal(1, Blatt.ErsteZeile);
        Tippe(Tastencodes.Ende);
        Assert.Equal(31 - Mass.Listenzeilen, Blatt.ErsteZeile);
        _feld.Rollen(-100);
        Assert.Equal(0, Blatt.ErsteZeile);
    }

    [Fact]
    public void Beim_Oeffnen_beginnt_eine_lange_Liste_bei_der_ersten_Anweisung()
    {
        var notizen = string.Join('\n', Enumerable.Range(1, 5).Select(i => $"# {i}"));

        Bearbeite(notizen + "\n" + string.Join('\n', Enumerable.Range(1, 20).Select(i => $"pause {i}")));

        Assert.Equal(5, Blatt.ErsteZeile);
        Assert.Equal("pause 1", Gewaehlt);
        Tippe(Tastencodes.Hoch);
        Assert.Equal((4, "# 5"), (Blatt.ErsteZeile, Gewaehlt));
    }

    [Theory]
    [InlineData("„＋ Schritt“ geklickt")]
    [InlineData("Enter auf „＋ Schritt“")]
    [InlineData("Einfg auf der letzten Zeile")]
    public void Am_Ende_angelegt_bleibt_Plus_im_Bild(string weg)
    {
        Bearbeite(string.Join('\n', Enumerable.Range(1, 20).Select(i => $"pause {i}")));
        // Bis „＋“ bzw. bis zur letzten Zeile, von oben her: dann ist „＋“ darunter noch nicht zu sehen.
        Tippe([.. Enumerable.Repeat(Tastencodes.Runter, weg == "Einfg auf der letzten Zeile" ? 19 : 20)]);

        for (var i = 1; i <= 2; i++)
        {
            switch (weg)
            {
                case "„＋ Schritt“ geklickt":
                    Klicke(Zielart.SchrittNeu);
                    break;
                case "Enter auf „＋ Schritt“":
                    Tippe(Tastencodes.Ende, Tastencodes.Enter);
                    break;
                default:
                    Tippe(Tastencodes.Einfg);
                    break;
            }

            Assert.Equal((20 + i, 19 + i), (Liste.Zeilen.Count, Liste.Gewaehlt));
            Assert.Contains(Mass.Blattplaetze(Blatt), p => p.Art == Zielart.SchrittNeu);
            Assert.Contains(Mass.Listenreihen(Blatt, Liste), r => r.Index == Liste.Gewaehlt);
        }
    }

    [Fact]
    public void Passt_nur_eine_Zeile_ins_Bild_ist_es_die_neue()
    {
        var eng = Mass with { Listenzeilenhoehe = 500 };
        _welt.Mass = eng;
        _welt.Texte[Lauf] = Ergebnis<string>.Gut("pause 1\npause 2");
        Starte(mass: eng);
        Zur(Lauf);
        Tippe(F2, TasteE);
        Assert.Equal(1, eng.Listenzeilen);

        Tippe(Tastencodes.Ende, Tastencodes.Enter);

        Assert.Equal([Liste.Gewaehlt], eng.Listenreihen(Blatt, Liste).Select(r => r.Index));
    }

    // ---- Doppelklick: was unter dem Zeiger neu erscheint, trifft der zweite Klick nicht ----

    [Fact]
    public void Ein_Doppelklick_auf_Loeschen_loescht_eine_Zeile()
    {
        Bearbeite();

        var (x, y) = Mitte(Platz(Zielart.ZeileLoeschen));
        Doppelklicke(x, y);

        Assert.Equal("# Notiz\ntaste enter\npause 500", Text);
    }

    [Fact]
    public void Ein_Doppelklick_rechts_auf_eine_noch_nicht_gewaehlte_Zeile_loescht_nichts()
    {
        Bearbeite();
        var reihe = Mass.Listenreihen(Blatt, Liste).Single(r => r.Index == 2).Feld;
        var loeschen = Mass.Teile(reihe, Zeilenart.Taste, Liste.Schritte).Loeschen;

        var (x, y) = Mitte(loeschen);
        Doppelklicke(x, y);

        Assert.Equal((Grund, "taste enter", false), (Text, Gewaehlt, Liste.ImWert));
    }

    [Fact]
    public void Ein_Doppelklick_auf_Plus_legt_einen_Schritt_an()
    {
        Bearbeite();

        var (x, y) = Mitte(Platz(Zielart.SchrittNeu));
        Doppelklicke(x, y);

        Assert.Equal(Grund + "\ntext \"\"", Text);
    }

    [Fact]
    public void Ein_Doppelklick_auf_Plus_unten_in_der_vollen_Liste_legt_einen_Schritt_an()
    {
        Bearbeite(string.Join('\n', Enumerable.Range(1, 20).Select(i => $"pause {i}")));
        Tippe(Tastencodes.Ende);

        var (x, y) = Mitte(Platz(Zielart.SchrittNeu));
        Doppelklicke(x, y);

        Assert.Equal(21, Liste.Zeilen.Count);
        Assert.Equal("text \"\"", Gewaehlt);
    }

    [Theory]
    [InlineData(Ablaufansicht.Liste)]
    [InlineData(Ablaufansicht.Text)]
    public void Ein_Doppelklick_auf_den_Knopf_der_Ansicht_wechselt_einmal(Ablaufansicht von)
    {
        Starte(von);
        Zur(Lauf);
        Tippe(F2, TasteE);

        var (x, y) = Mitte(Platz(Zielart.Ansichtswahl));
        Doppelklicke(x, y);

        Assert.Equal(von != Ablaufansicht.Liste, Entwurf.AlsListe);
    }

    [Fact]
    public void Ein_Doppelklick_auf_die_Art_einer_ungewaehlten_Zeile_waehlt_sie_nur()
    {
        Bearbeite();
        var reihe = Mass.Listenreihen(Blatt, Liste).Single(r => r.Index == 2).Feld;

        var (x, y) = Mitte(Mass.Teile(reihe, Zeilenart.Taste, Liste.Schritte).Art);
        Doppelklicke(x, y);

        Assert.Equal((Grund, "taste enter"), (Text, Gewaehlt));
    }

    [Fact]
    public void Ein_Doppelklick_in_den_Wert_einer_ungewaehlten_Zeile_markiert_das_Wort()
    {
        Bearbeite("pause 1\ntext \"eins zwei\"");
        Tippe(Tastencodes.Pos1);

        var (x, y) = ImWert(1, 7);
        Doppelklicke(x, y);

        Assert.Equal("Wert eins [zwei]", Gewaehlt);
    }

    [Fact]
    public void Nach_der_Frist_wirkt_der_naechste_Klick_wieder()
    {
        Bearbeite();
        var (x, y) = Mitte(Platz(Zielart.ZeileLoeschen));

        _uhr.Vor(1000);
        Druecke(x, y);
        _uhr.Vor(500);
        Druecke(x, y);

        Assert.Equal("# Notiz\npause 500", Text);
    }

    // ---- Titel und Entwurf ----

    [Fact]
    public void Umschalt_Tab_fuehrt_in_den_Titel_Enter_zurueck_in_die_Liste()
    {
        Bearbeite();

        Mit(Tastencodes.UmschaltLinks, Tastencodes.Tab);
        Assert.True(Entwurf.ImTitel);
        Tippe(Tastencodes.Runter, TasteY); // im Titel
        Assert.Equal("Laufy", Entwurf.Titel.Text);
        Tippe(Tastencodes.Enter);

        Assert.Equal((false, false, "text \"abc\""), (Entwurf.ImTitel, Liste.ImWert, Gewaehlt));
    }

    [Fact]
    public void Schliessen_Spaeter_und_Neustart_bringen_Ansicht_und_Wahl_wieder()
    {
        Bearbeite();
        Tippe(Tastencodes.Runter, Tastencodes.Einfg, Tastencodes.Enter, TasteX);
        Assert.Equal("Wert x|", Gewaehlt);

        Assert.Equal(Umschaltergebnis.Geschlossen, _feld.Umschalten());
        Assert.Equal(Umschaltergebnis.Geoeffnet, _feld.Umschalten());
        Assert.Equal("Wert x|", Gewaehlt);
        Tippe(F3);
        Assert.False(_feld.Stand.Editor);
        Tippe(F3);
        Assert.Equal("Wert x|", Gewaehlt);
        Sichere();

        Starte(); // Neustart: derselbe Speicher

        Assert.Equal((true, "Wert x|"), (Entwurf.AlsListe, Gewaehlt));
    }

    [Fact]
    public void Die_Wahl_auf_Plus_und_die_Text_Ansicht_ueberstehen_den_Neustart()
    {
        Bearbeite();
        Tippe(Tastencodes.Einfg, Tastencodes.Ende);
        Sichere();
        Starte();
        Assert.Equal("+", Gewaehlt);

        Strg(TasteL);
        Sichere();
        Starte();

        Assert.False(Entwurf.AlsListe);
    }

    [Fact]
    public void Ein_Entwurf_ohne_Ansicht_folgt_der_Einstellung()
    {
        _welt.GemerkterEntwurf = new Entwurf(Titelziel.Bearbeiten, Lauf, "Lauf")
        {
            Titel = Editierpuffer.Am("Lauf"),
            Inhalt = new Schreibtext(Herkunft.Ablauf, "pause 1") { Puffer = Editierpuffer.Am("pause 12"), Stand = "x" },
        };

        Starte(Ablaufansicht.Text);
        Assert.False(Entwurf.AlsListe);

        _welt.GemerkterEntwurf = _welt.GemerkterEntwurf with { Ansicht = null };
        Starte();
        Assert.Equal((true, "pause 12"), (Entwurf.AlsListe, Gewaehlt));
    }

    [Fact]
    public void Die_Vorlage_ist_nur_unveraendert_markiert()
    {
        Starte();
        Zur("aktion:neuer-ablauf");
        Tippe(Tastencodes.Enter, Tastencodes.Enter, Tastencodes.Enter);
        Assert.Equal("Wert [Hallo]", Gewaehlt);

        Tippe(Tastencodes.Enter, Tastencodes.Einfg, Tastencodes.Hoch, Tastencodes.Enter);

        Assert.Equal("Wert Hallo|", Gewaehlt);
    }

    [Fact]
    public void Verwerfen_entfernt_den_Entwurf()
    {
        Bearbeite();
        Tippe(Tastencodes.Einfg);
        Sichere();
        Assert.NotNull(_welt.GemerkterEntwurf);

        Tippe(Tastencodes.Esc);
        Strg(Tastencodes.Entf);
        Sichere();

        Assert.Null(_welt.GemerkterEntwurf);
        Assert.Empty(_welt.Getan);
    }
}
