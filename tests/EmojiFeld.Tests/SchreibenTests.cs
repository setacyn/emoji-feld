using EmojiFeld.Dienst;
using EmojiFeld.Kern;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Tests;

/// <summary>Der Editierpuffer, die Tasten beim Schreiben im Feld und was dazu im Kern gerechnet wird.</summary>
public sealed class SchreibenTests
{
    private const int TasteA = 30;

    private static Schreiblage Lage(
        Haltung haltung = default, string? beschriftung = null, bool folge = false, Tastenbefehl? groesse = null) =>
        new(haltung, Tastencodes.Punkt) { Beschriftung = beschriftung, Folge = folge, Groessentaste = groesse };

    private static Editierpuffer Puffer(Editierpuffer puffer, params Pufferschritt[] schritte) =>
        schritte.Aggregate(puffer, (p, s) => p.Wende(s));

    private static Pufferschritt Schritt(Pufferbefehl befehl, bool wortweise = false, bool markierend = false) =>
        new(befehl) { Wortweise = wortweise, Markierend = markierend };

    private static Pufferschritt Einfuegen(string text) => new(Pufferbefehl.Einfuegen) { Text = text };

    // „|“ steht für den Cursor, „[…]“ für die Markierung samt Anker.
    private static string Gezeigt(Editierpuffer puffer)
    {
        var (von, bis) = puffer.Markierung;
        return von == bis
            ? puffer.Text.Insert(puffer.Cursor, "|")
            : puffer.Text.Insert(bis, "]").Insert(von, "[");
    }

    // ---- Jede Taste gehört dem Feld ----

    [Fact]
    public void Keine_Taste_wird_beim_Schreiben_je_durchgereicht_oder_nur_gehalten()
    {
        var geprueft = 0;

        for (var maske = 0; maske < 32; maske++)
        {
            var haltung = new Haltung((maske & 1) != 0, (maske & 2) != 0, (maske & 4) != 0, (maske & 8) != 0)
            {
                AltGr = (maske & 16) != 0,
            };

            for (var code = 0; code < 768; code++)
            {
                foreach (var (zeichen, folge) in new[] { ("", false), ("a", false), ("", true), ("\u0001", false) })
                {
                    foreach (var beschriftung in new[] { null, "a", "c", "b" })
                    {
                        var deutung = Schreibtasten.Deute(code, Lage(haltung, beschriftung, folge), zeichen);

                        Assert.True(
                            deutung.Befehl is not (Tastenbefehl.Durchreichen or Tastenbefehl.Haltetaste
                                or Tastenbefehl.Baustein or Tastenbefehl.Schreiben or Tastenbefehl.Bewegen),
                            $"Code {code}, {haltung}: {deutung.Befehl}");
                        geprueft++;
                    }
                }
            }
        }

        Assert.Equal(32 * 768 * 4 * 4, geprueft);
    }

    [Theory]
    [InlineData(Tastencodes.Esc, Tastenbefehl.BlattZurueck)]
    [InlineData(Tastencodes.Enter, Tastenbefehl.Einsetzen)]
    [InlineData(Tastencodes.ZiffernblockEnter, Tastenbefehl.Einsetzen)]
    [InlineData(Tastencodes.Tab, Tastenbefehl.Verschlucken)]
    [InlineData(Tastencodes.F2, Tastenbefehl.Verschlucken)]
    [InlineData(Tastencodes.Einfg, Tastenbefehl.Verschlucken)]
    [InlineData(Tastencodes.Hoch, Tastenbefehl.Verschlucken)]
    [InlineData(Tastencodes.UmschaltLinks, Tastenbefehl.Verschlucken)]
    [InlineData(Tastencodes.AltGr, Tastenbefehl.Verschlucken)]
    [InlineData(Tastencodes.MetaLinks, Tastenbefehl.Verschlucken)]
    public void Ohne_Zusatztasten_tut_jede_Taste_genau_das_ihre(int code, Tastenbefehl befehl)
    {
        Assert.Equal(befehl, Schreibtasten.Deute(code, Lage(), "").Befehl);
    }

    [Theory]
    [InlineData(Tastencodes.Ruecktaste, Pufferbefehl.LoescheZurueck)]
    [InlineData(Tastencodes.Entf, Pufferbefehl.LoescheVor)]
    [InlineData(Tastencodes.Links, Pufferbefehl.Links)]
    [InlineData(Tastencodes.Rechts, Pufferbefehl.Rechts)]
    [InlineData(Tastencodes.Pos1, Pufferbefehl.Anfang)]
    [InlineData(Tastencodes.Ende, Pufferbefehl.Ende)]
    public void Bewegen_und_Loeschen_gehen_mit_Strg_wortweise_und_mit_Umschalt_markierend(int code, Pufferbefehl befehl)
    {
        var ohne = Schreibtasten.Deute(code, Lage(), "");
        var strg = Schreibtasten.Deute(code, Lage(new Haltung(false, true, false, false)), "");
        var umschalt = Schreibtasten.Deute(code, Lage(new Haltung(true, false, false, false)), "");

        Assert.Equal(new Pufferschritt(befehl), ohne.Schritt);
        Assert.Equal(new Pufferschritt(befehl) { Wortweise = true }, strg.Schritt);
        Assert.Equal(new Pufferschritt(befehl) { Markierend = true }, umschalt.Schritt);
        Assert.All(new[] { ohne, strg, umschalt }, d => Assert.Equal(Tastenbefehl.Puffer, d.Befehl));
    }

    [Theory]
    [InlineData("c")]
    [InlineData("x")]
    [InlineData("v")]
    public void Die_Kuerzel_der_Zwischenablage_sagen_nur_dass_es_sie_nicht_gibt(string beschriftung)
    {
        var strg = new Haltung(false, true, false, false);

        Assert.Equal(Tastenbefehl.Zwischenablage, Schreibtasten.Deute(TasteA, Lage(strg, beschriftung), "").Befehl);
        Assert.Equal(Tastenbefehl.Verschlucken,
            Schreibtasten.Deute(TasteA, Lage(strg with { AltGr = true }, beschriftung), "").Befehl);
    }

    [Fact]
    public void Strg_A_markiert_alles_Strg_Plus_zoomt_und_andere_Strg_Tasten_tun_nichts()
    {
        var strg = new Haltung(false, true, false, false);

        Assert.Equal(new Pufferschritt(Pufferbefehl.Alles), Schreibtasten.Deute(TasteA, Lage(strg, "a"), "a").Schritt);
        Assert.Equal(Tastenbefehl.Groesser,
            Schreibtasten.Deute(13, Lage(strg, "+", groesse: Tastenbefehl.Groesser), "+").Befehl);
        Assert.Equal(Tastenbefehl.Verschlucken, Schreibtasten.Deute(48, Lage(strg, "b"), "b").Befehl);
        Assert.Equal(Tastenbefehl.Verschlucken, Schreibtasten.Deute(Tastencodes.Enter, Lage(strg), "").Befehl);
    }

    [Theory]
    [InlineData("a")]
    [InlineData("7")]
    [InlineData(" ")]
    [InlineData("{")]
    [InlineData("@")]
    [InlineData("é")]
    public void Was_die_Taste_schreibt_wird_eingefuegt_auch_mit_AltGr_und_Umschalt(string zeichen)
    {
        var haltung = new Haltung(true, false, false, false) { AltGr = true };

        var deutung = Schreibtasten.Deute(TasteA, Lage(haltung), zeichen);

        Assert.Equal((Tastenbefehl.Puffer, new Pufferschritt(Pufferbefehl.Einfuegen) { Text = zeichen }, false),
            (deutung.Befehl, deutung.Schritt, deutung.Einmalig));
    }

    [Fact]
    public void In_einer_Folge_bricht_die_Ruecktaste_nur_ab_und_das_Zusammengesetzte_wiederholt_sich_nicht()
    {
        var zurueck = Schreibtasten.Deute(Tastencodes.Ruecktaste, Lage(folge: true), "");
        var zusammen = Schreibtasten.Deute(TasteA, Lage(folge: true), "á");

        Assert.Equal(Tastenbefehl.Verschlucken, zurueck.Befehl);
        Assert.True(zusammen.Einmalig);
    }

    [Fact]
    public void In_einer_Folge_bricht_auch_Esc_nur_ab_ohne_Folge_fuehrt_es_zurueck()
    {
        Assert.Equal(Tastenbefehl.Verschlucken, Schreibtasten.Deute(Tastencodes.Esc, Lage(folge: true), "").Befehl);
        Assert.Equal(Tastenbefehl.BlattZurueck, Schreibtasten.Deute(Tastencodes.Esc, Lage(), "").Befehl);
    }

    [Fact]
    public void Alt_und_Meta_tun_nichts_nur_der_Kurzbefehl_des_Felds_schliesst()
    {
        var meta = new Haltung(false, false, false, true);
        var alt = new Haltung(false, false, true, false);

        Assert.Equal(Tastenbefehl.Schliessen, Schreibtasten.Deute(Tastencodes.Punkt, Lage(meta), ".").Befehl);
        Assert.Equal(Tastenbefehl.Verschlucken, Schreibtasten.Deute(TasteA, Lage(meta), "a").Befehl);
        Assert.Equal(Tastenbefehl.Verschlucken, Schreibtasten.Deute(TasteA, Lage(alt), "a").Befehl);
        Assert.Equal(Tastenbefehl.Verschlucken, Schreibtasten.Deute(Tastencodes.Esc, Lage(alt), "").Befehl);
    }

    // ---- Der Puffer ----

    [Fact]
    public void Ein_vorgegebener_Text_ist_markiert_und_Tippen_ersetzt_ihn()
    {
        var puffer = Editierpuffer.Markiert("Gruß");

        Assert.Equal("[Gruß]", Gezeigt(puffer));
        Assert.Equal("x|", Gezeigt(Puffer(puffer, Einfuegen("x"))));
        Assert.Equal("Gruß|", Gezeigt(Puffer(puffer, Schritt(Pufferbefehl.Rechts))));
        Assert.Equal("|Gruß", Gezeigt(Puffer(puffer, Schritt(Pufferbefehl.Links))));
        Assert.Equal("|", Gezeigt(Puffer(puffer, Schritt(Pufferbefehl.LoescheVor))));
        Assert.Equal("|", Gezeigt(Puffer(Editierpuffer.Markiert(""), Schritt(Pufferbefehl.LoescheZurueck))));
    }

    [Theory]
    [InlineData("a👨‍👩‍👧", "a|")] // eine Familie ist ein Zeichen
    [InlineData("ae\u0301", "a|")] // e mit angehängtem Akzent
    [InlineData("a👍🏽", "a|")]
    [InlineData("ab", "a|")]
    public void Die_Ruecktaste_loescht_ein_sichtbares_Zeichen(string text, string danach)
    {
        var puffer = Puffer(Editierpuffer.Markiert(text), Schritt(Pufferbefehl.Ende));

        Assert.Equal(danach, Gezeigt(Puffer(puffer, Schritt(Pufferbefehl.LoescheZurueck))));
    }

    [Fact]
    public void Entf_loescht_vor_dem_Cursor_und_am_Rand_aendert_sich_nichts()
    {
        var anfang = Puffer(Editierpuffer.Markiert("👨‍👩‍👧b"), Schritt(Pufferbefehl.Anfang));

        Assert.Equal("|b", Gezeigt(Puffer(anfang, Schritt(Pufferbefehl.LoescheVor))));
        Assert.Same(anfang, anfang.Wende(Schritt(Pufferbefehl.LoescheZurueck)));
        Assert.Equal(anfang, anfang.Wende(Schritt(Pufferbefehl.Links)));
        var ende = Puffer(anfang, Schritt(Pufferbefehl.Ende));
        Assert.Same(ende, ende.Wende(Schritt(Pufferbefehl.LoescheVor)));
    }

    [Fact]
    public void Wortweise_geht_es_ueber_Woerter_Satzzeichen_und_Leerraum()
    {
        var puffer = Puffer(Editierpuffer.Markiert("foo_1 bar, qux"), Schritt(Pufferbefehl.Anfang));
        var rechts = Schritt(Pufferbefehl.Rechts, wortweise: true);
        var links = Schritt(Pufferbefehl.Links, wortweise: true);

        Assert.Equal("foo_1 |bar, qux", Gezeigt(puffer = puffer.Wende(rechts)));
        Assert.Equal("foo_1 bar|, qux", Gezeigt(puffer = puffer.Wende(rechts)));
        Assert.Equal("foo_1 bar, |qux", Gezeigt(puffer = puffer.Wende(rechts)));
        Assert.Equal("foo_1 bar, qux|", Gezeigt(puffer = puffer.Wende(rechts)));
        Assert.Equal("foo_1 bar, |qux", Gezeigt(puffer = puffer.Wende(links)));
        Assert.Equal("foo_1 bar|, qux", Gezeigt(puffer = puffer.Wende(links)));
        Assert.Equal("foo_1 |bar, qux", Gezeigt(puffer = puffer.Wende(links)));
        Assert.Equal("|bar, qux", Gezeigt(puffer.Wende(Schritt(Pufferbefehl.LoescheZurueck, wortweise: true))));
        Assert.Equal("foo_1 |, qux", Gezeigt(puffer.Wende(Schritt(Pufferbefehl.LoescheVor, wortweise: true))));
        Assert.Equal("  |", Gezeigt(Puffer(Editierpuffer.Markiert("  ab"), Schritt(Pufferbefehl.Ende),
            Schritt(Pufferbefehl.LoescheZurueck, wortweise: true))));
        Assert.Equal("|", Gezeigt(Puffer(Editierpuffer.Markiert("  "), Schritt(Pufferbefehl.Ende), links)
            .Wende(Schritt(Pufferbefehl.LoescheVor, wortweise: true))));
    }

    [Fact]
    public void Umschalt_markiert_Tippen_ersetzt_die_Markierung_und_Strg_A_nimmt_alles()
    {
        var puffer = Puffer(Editierpuffer.Markiert("abcd"), Schritt(Pufferbefehl.Anfang), Schritt(Pufferbefehl.Rechts),
            Schritt(Pufferbefehl.Rechts, markierend: true), Schritt(Pufferbefehl.Rechts, markierend: true));

        Assert.Equal("a[bc]d", Gezeigt(puffer));
        Assert.Equal("aX|d", Gezeigt(Puffer(puffer, Einfuegen("X"))));
        Assert.Equal("a|d", Gezeigt(Puffer(puffer, Schritt(Pufferbefehl.LoescheZurueck))));
        Assert.Equal("a|bcd", Gezeigt(Puffer(puffer, Schritt(Pufferbefehl.Links))));
        Assert.Equal("abc|d", Gezeigt(Puffer(puffer, Schritt(Pufferbefehl.Rechts))));
        Assert.Equal("[abcd]", Gezeigt(Puffer(puffer, Schritt(Pufferbefehl.Alles))));
        Assert.Equal("a[bcd]", Gezeigt(Puffer(puffer, Schritt(Pufferbefehl.Ende, markierend: true))));
    }

    [Theory]
    [InlineData(0, "|a👨‍👩‍👧b")]
    [InlineData(1, "a|👨‍👩‍👧b")]
    [InlineData(4, "a|👨‍👩‍👧b")] // mitten in der Familie: an ihren Anfang
    [InlineData(9, "a👨‍👩‍👧|b")]
    [InlineData(99, "a👨‍👩‍👧b|")]
    public void Ein_Klick_setzt_den_Cursor_zwischen_zwei_sichtbare_Zeichen(int stelle, string gezeigt)
    {
        Assert.Equal(gezeigt, Gezeigt(Editierpuffer.Markiert("a👨‍👩‍👧b").Setze(stelle)));
    }

    // ---- Entwurf, Menü, Schlüssel, Marken ----

    [Fact]
    public void Ein_Entwurf_gilt_erst_geaendert_als_behaltenswert_und_leer_nimmt_die_Vorgabe()
    {
        var neu = new Entwurf(Titelziel.NeuerAblauf, null, "xy");

        Assert.False(neu.Geaendert);
        Assert.Equal("xy", neu.Name);
        var leer = neu with { Titel = neu.Titel.Wende(Schritt(Pufferbefehl.LoescheZurueck)) };
        Assert.True(leer.Geaendert);
        Assert.Equal("Neuer Ablauf", leer.Name);
        Assert.Equal("Neuer Baustein", new Entwurf(Titelziel.NeuerBaustein, null, "   ").Name);
        Assert.Equal("", new Entwurf(Titelziel.Umbenennen, null, "  ").Name);
    }

    [Theory]
    [InlineData(Herkunft.Datei, true)]
    [InlineData(Herkunft.Verweis, true)]
    [InlineData(Herkunft.Ablauf, true)]
    [InlineData(Herkunft.Vorlage, false)]
    [InlineData(Herkunft.Text, false)]
    public void Umbenennen_steht_nur_bei_eigenen_Eintraegen_nach_Text_bearbeiten(Herkunft herkunft, bool erwartet)
    {
        var baustein = new Baustein("x", "X", "", herkunft);
        var ablauf = herkunft == Herkunft.Ablauf ? new Ablaufpunkte(Stoppart.Taste, false) : null;

        var punkte = Menue.Fuer(baustein, belegt: true, favorit: false, ablauf).Punkte.Select(p => p.Wahl).ToList();

        Assert.Equal(erwartet, punkte.Contains(Menuewahl.Umbenennen));
        Assert.Equal(erwartet, Menue.Umbenennbar(baustein));

        if (erwartet)
        {
            Assert.Equal(punkte.IndexOf(Menuewahl.Bearbeiten) + 1, punkte.IndexOf(Menuewahl.Umbenennen));
        }
    }

    [Fact]
    public void Ein_Zeichen_hat_kein_Umbenennen()
    {
        var menue = Menue.Fuer(new Emoji("😀", "Gesicht"), belegt: false, favorit: false);

        Assert.DoesNotContain(menue.Punkte, p => p.Wahl == Menuewahl.Umbenennen);
    }

    [Theory]
    [InlineData("u")]
    [InlineData("U")]
    public void U_benennt_nur_im_Zahnrad_eines_umbenennbaren_Eintrags_um_und_sucht_sonst(string zeichen)
    {
        var lage = new Tastenlage(default, Tippmodus.Suchen, SucheLeer: true, Tastencodes.Punkt)
        {
            Blatt = Blattart.Menue,
            Umbenennbar = true,
        };

        Assert.Equal(Tastenbefehl.Umbenennen, Tastendeutung.Deute(22, lage, zeichen).Befehl);
        Assert.Equal(Tastenbefehl.Schreiben, Tastendeutung.Deute(22, lage with { Umbenennbar = false }, zeichen).Befehl);
        Assert.Equal(Tastenbefehl.Schreiben, Tastendeutung.Deute(22, lage with { Blatt = Blattart.Keines }, zeichen).Befehl);
    }

    [Fact]
    public void Nach_dem_Umbenennen_folgen_Favorit_Zuletzt_und_Zaehlstand_an_derselben_Stelle()
    {
        var verlauf = new Verlauf
        {
            Favoriten = ["a", "alt", "b"],
            Zuletzt = ["neu", "alt"], // „neu“ ist ein Rest von früher
            Zaehler = new Dictionary<string, int> { ["alt"] = 3, ["neu"] = 9, ["b"] = 1 },
        };

        var danach = verlauf.Umbenannt("alt", "neu");

        Assert.Equal(["a", "neu", "b"], danach.Favoriten);
        Assert.Equal(["neu"], danach.Zuletzt);
        Assert.Equal(new Dictionary<string, int> { ["neu"] = 3, ["b"] = 1 }, danach.Zaehler);
        Assert.Same(verlauf, verlauf.Umbenannt("fehlt", "neu"));
        Assert.Same(verlauf, verlauf.Umbenannt("alt", "alt"));
    }

    [Theory]
    [InlineData("\uFEFF=== Alt\r\nx\r\n\r\n=== B\r\ny", "\uFEFF=== Neu\r\nx\r\n\r\n=== B\r\ny")]
    [InlineData("Notiz\n=== Alt  \n\\=== Alt\n=== Alt\n", "Notiz\n=== Neu\n\\=== Alt\n=== Alt\n")]
    [InlineData("===  Alt\r\nx", "=== Neu\r\nx")]
    [InlineData("=== Alte\n=== Alt", "=== Alte\n=== Neu")]
    [InlineData("\uFEFFNotiz\n\n=== Alt\n", "\uFEFFNotiz\n\n=== Neu\n")]
    public void In_einer_Sammlung_aendert_sich_allein_die_Markenzeile(string vorher, string danach)
    {
        Assert.Equal(danach, Sammlung.Benenne(vorher, "Alt", "Neu"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("nur Text")]
    [InlineData("\\=== Alt\n")]
    [InlineData("=== Anders\n")]
    public void Ohne_die_Marke_gibt_es_nichts_zu_benennen(string inhalt)
    {
        Assert.Null(Sammlung.Benenne(inhalt, "Alt", "Neu"));
    }

    [Theory]
    [InlineData(0u, 0u)]
    [InlineData(1u | 4u | 8u | 64u | 128u, 1u | 4u | 128u)]
    [InlineData(2u | 16u, 2u | 16u)]
    public void Beim_Schreiben_fehlen_Alt_und_Meta_in_der_Maske(uint maske, uint danach)
    {
        Assert.Equal(danach, Tastenspur.OhneAltUndMeta(maske));
    }

    [Theory]
    [InlineData("de_DE.UTF-8", "fr_FR.UTF-8", "en_GB.UTF-8", "de_DE.UTF-8")]
    [InlineData(null, "fr_FR.UTF-8", "en_GB.UTF-8", "fr_FR.UTF-8")]
    [InlineData("", "", "en_GB.UTF-8", "en_GB.UTF-8")]
    [InlineData(null, null, null, "en_US.UTF-8")]
    public void Der_Sprachraum_der_Zeichen_kommt_wie_bei_libc_aus_der_Umgebung(
        string? alle, string? zeichen, string? sprache, string erwartet)
    {
        var umgebung = new Dictionary<string, string?> { ["LC_ALL"] = alle, ["LC_CTYPE"] = zeichen, ["LANG"] = sprache };

        Assert.Equal(erwartet, Zusammenbau.Sprachraum(name => umgebung.GetValueOrDefault(name)));
    }
}
