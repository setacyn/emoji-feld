using EmojiFeld.Kern;

namespace EmojiFeld.Tests;

public sealed class DomaeneTests
{
    private static readonly Tastenlage Lage = new(default, Tippmodus.Suchen, true, Tastencodes.Punkt);

    [Fact]
    public void Die_Senke_zeigt_Favoriten_Haeufig_und_Zuletzt_in_dieser_Reihenfolge()
    {
        var verlauf = Beispiele.Benutzt("e2", "e2", "e3", "f0", "unbekannt").Hefte("f0");

        var senke = Beispiele.Offen(verlauf).Aktuell;

        Assert.Equal(["Favoriten", "Häufig", "Zuletzt"], senke.Abschnitte.Select(a => a.Titel));
        Assert.Equal(["f0"], Zeichen(senke, 0));
        Assert.Equal(["e2"], Zeichen(senke, 1)); // erst ab zweimal, ohne Favoriten
        Assert.Equal(["f0", "e3", "e2"], Zeichen(senke, 2));

        static IEnumerable<string> Zeichen(Ansicht ansicht, int abschnitt) =>
            ansicht.Abschnitte[abschnitt].Eintraege.Select(e => e.Schluessel);
    }

    [Fact]
    public void Ohne_Verlauf_oeffnet_sich_die_Emoji_Ansicht()
    {
        var auswahl = Beispiele.Offen();

        Assert.Equal((Ansichtsart.Emojis, "e0"), (auswahl.Aktuell.Art, auswahl.Gewaehlt!.Schluessel));
    }

    [Theory]
    [InlineData(1, Bewegung.Links, 0)]
    [InlineData(0, Bewegung.Links, 0)]
    [InlineData(9, Bewegung.Rechts, 9)]
    [InlineData(1, Bewegung.Hoch, 1)]
    [InlineData(4, Bewegung.Hoch, 1)]
    [InlineData(5, Bewegung.Runter, 7)] // kürzere Zeile: auf ihr letztes
    [InlineData(7, Bewegung.Runter, 9)] // über die Überschrift in den nächsten Abschnitt
    [InlineData(8, Bewegung.Hoch, 6)]
    [InlineData(4, Bewegung.Anfang, 0)]
    [InlineData(0, Bewegung.Ende, 7)]
    [InlineData(0, Bewegung.SeiteRunter, 3)]
    [InlineData(9, Bewegung.SeiteHoch, 7)]
    public void Bewegen_folgt_dem_Raster(int von, Bewegung bewegung, int nach)
    {
        Assert.Equal(nach, Beispiele.Offen().Waehle(von).Bewege(bewegung).Index);
    }

    [Fact]
    public void Die_Auswahl_bleibt_beim_Rollen_im_Bild()
    {
        var auswahl = Beispiele.Offen();
        var mass = new Feldmass(40, Beispiele.Klein);

        for (var i = 0; i < 10; i++)
        {
            auswahl = auswahl.Waehle(i);
            Assert.Contains(mass.Ordne(auswahl), p => p.Art == Zielart.Eintrag && p.Index == i);
        }

        Assert.Equal(0, auswahl.Waehle(0).ErsteZeile); // samt Überschrift
    }

    [Fact]
    public void Tab_laeuft_durch_die_Abschnitte_und_weiter_in_die_naechste_Ansicht()
    {
        var auswahl = Beispiele.Offen();
        var spur = new List<(Ansichtsart, int)>();

        for (var i = 0; i < 4; i++)
        {
            auswahl = auswahl.WechsleAbschnitt(1);
            spur.Add((auswahl.Aktuell.Art, auswahl.Abschnitt));
        }

        // Die leere Senke wird übersprungen.
        Assert.Equal(
            [(Ansichtsart.Emojis, 1), (Ansichtsart.Symbole, 0), (Ansichtsart.Kaomoji, 0), (Ansichtsart.Emojis, 0)], spur);
        Assert.Equal((Ansichtsart.Kaomoji, 0), (auswahl.WechsleAbschnitt(-1).Aktuell.Art, auswahl.WechsleAbschnitt(-1).Abschnitt));
    }

    [Fact]
    public void Eine_Sonderansicht_merkt_sich_die_Stelle_darunter()
    {
        var vorher = Beispiele.Offen().Waehle(5);
        var sonder = new Ansicht(Ansichtsart.Suche, []);

        var zurueck = vorher.MitSonder(sonder, "a").MitSonder(sonder, "ab").OhneSonder();

        Assert.Equal(vorher, zurueck);
    }

    [Fact]
    public void Fehlt_unter_der_Suche_der_gemerkte_Eintrag_bleibt_die_Stelle_in_der_Ansicht()
    {
        static Ansicht MitEintraegen(int zahl) => new(
            Ansichtsart.Bausteine,
            [new Abschnitt("B", "b", Enumerable.Range(0, zahl).Select(i => (IEintrag)new Emoji("e" + i, "n" + i)).ToList(), 4)]);
        var suche = new Ansicht(Ansichtsart.Suche, []);
        var auswahl = Auswahl.Oeffne([MitEintraegen(9)], new Rastermass(4, 2)).Waehle(8).MitSonder(suche, "x");

        var zurueck = auswahl.MitAnsichten([MitEintraegen(8)]).OhneSonder();

        Assert.Equal(7, zurueck.Index);
        Assert.Equal(7, zurueck.Bewege(Bewegung.Runter).Index);
        Assert.Equal(3, zurueck.Bewege(Bewegung.Hoch).Index);
    }

    [Fact]
    public void Der_Verlauf_zaehlt_stellt_voran_und_heftet()
    {
        var verlauf = Beispiele.Benutzt("a", "b", "b", "c");

        Assert.Equal(["c", "b", "a"], verlauf.Zuletzt);
        Assert.Equal(["b", "c", "a"], verlauf.Haeufige);
        Assert.Equal(["a", "b"], verlauf.Hefte("a").Hefte("b").Favoriten);
        Assert.Empty(verlauf.Hefte("a").Hefte("a").Favoriten);
    }

    [Fact]
    public void Der_gemerkte_Hautton_gilt_nur_solange_es_ihn_gibt()
    {
        var emoji = new Emoji("h", "Hand") { Toene = ["h", "h-hell"] };

        Assert.Equal("h-hell", Verlauf.Leer.MitTon("h", "h-hell").Fassung(emoji));
        Assert.Equal("h", Verlauf.Leer.MitTon("h", "weg").Fassung(emoji));
    }

    [Theory]
    [InlineData("kaes", "🧀")]
    [InlineData("Käse", "🧀")]
    [InlineData("cheese", "🧀")]
    [InlineData("herz", "❤")]
    [InlineData("love", "❤")]
    [InlineData("deploy", "🚀")]
    [InlineData("aepf", "🍎")]
    public void Die_Suche_kennt_deutsche_englische_und_eigene_Woerter(string suche, string erstes)
    {
        var index = new Suchindex(Suchkatalog().MitEigenen(
            new Dictionary<string, Eigenname> { ["🚀"] = new("Abflug", ["deploy"]) }));

        Assert.Equal(erstes, index.Finde(suche, Verlauf.Leer, 10)[0].Zeichen);
    }

    [Fact]
    public void Eigene_Namen_gehen_vor_und_haeufig_Benutztes_steht_oben()
    {
        var katalog = Suchkatalog().MitEigenen(new Dictionary<string, Eigenname> { ["🍎"] = new("Herzobst", []) });

        Assert.Equal("Herzobst", katalog.Finde("🍎")!.Name);
        Assert.Equal(["🍎", "❤", "💜"], new Suchindex(katalog).Finde("herz", Verlauf.Leer, 10).Select(e => e.Zeichen));
        Assert.Equal(["❤", "💜"], new Suchindex(Suchkatalog()).Finde("herz", Verlauf.Leer, 10).Select(e => e.Zeichen));
        Assert.Equal(["💜", "❤"],
            new Suchindex(Suchkatalog()).Finde("herz", Beispiele.Benutzt("💜"), 10).Select(e => e.Zeichen));
        Assert.Empty(new Suchindex(Suchkatalog()).Finde("", Verlauf.Leer, 10));
    }

    private static Katalog Suchkatalog() => new(
    [
        new Kategorie("k", "k",
        [
            new Emoji("🧀", "Käsestück") { Woerter = ["Käse", "cheese wedge"] },
            new Emoji("❤", "rotes Herz") { Woerter = ["love"] },
            new Emoji("💜", "lila Herz"),
            new Emoji("🚀", "Rakete") { Woerter = ["rocket"] },
            new Emoji("🍎", "roter Apfel") { Woerter = ["Äpfel", "apple"] },
        ]),
    ]);

    [Theory]
    [InlineData(Tastencodes.Links, "", Tastenbefehl.Bewegen)]
    [InlineData(Tastencodes.Enter, "", Tastenbefehl.Einsetzen)]
    [InlineData(Tastencodes.ZiffernblockEnter, "", Tastenbefehl.Einsetzen)]
    [InlineData(Tastencodes.Esc, "", Tastenbefehl.Schliessen)]
    [InlineData(Tastencodes.Leertaste, " ", Tastenbefehl.Durchreichen)]
    [InlineData(Tastencodes.Tab, "", Tastenbefehl.NaechsterAbschnitt)]
    [InlineData(Tastencodes.UmschaltLinks, "", Tastenbefehl.Haltetaste)]
    [InlineData(30, "a", Tastenbefehl.Schreiben)]
    [InlineData(40, "ä", Tastenbefehl.Schreiben)]
    [InlineData(2, "1", Tastenbefehl.Schreiben)]
    [InlineData(51, ",", Tastenbefehl.Durchreichen)]
    [InlineData(Tastencodes.Ruecktaste, "", Tastenbefehl.Durchreichen)] // Suche leer
    [InlineData(59, "", Tastenbefehl.Durchreichen)] // F1
    public void Beim_Suchen_entscheidet_Code_oder_Zeichen(int code, string zeichen, Tastenbefehl erwartet)
    {
        Assert.Equal(erwartet, Tastendeutung.Deute(code, Lage, zeichen).Befehl);
    }

    [Theory]
    [InlineData(30, "a")]
    [InlineData(Tastencodes.Leertaste, " ")]
    [InlineData(Tastencodes.Ruecktaste, "")]
    public void Ohne_Suche_geht_jedes_Zeichen_ins_Programm(int code, string zeichen)
    {
        var lage = Lage with { Modus = Tippmodus.Durchreichen, SucheLeer = false };

        Assert.Equal(Tastenbefehl.Durchreichen, Tastendeutung.Deute(code, lage, zeichen).Befehl);
    }

    [Fact]
    public void Die_Leertaste_schliesst_nur_auf_Wunsch_ohne_anzukommen()
    {
        var lage = Lage with { LeertasteVerschlucken = true };

        Assert.Equal(Tastenbefehl.Schliessen, Tastendeutung.Deute(Tastencodes.Leertaste, lage, " ").Befehl);
        Assert.Equal(Tastenbefehl.Durchreichen,
            Tastendeutung.Deute(Tastencodes.Leertaste, lage with { Modus = Tippmodus.Durchreichen }, " ").Befehl);
    }

    [Fact]
    public void Zusatztasten_aendern_die_Bedeutung()
    {
        Haltung umschalt = new(true, false, false, false), strg = new(false, true, false, false),
            meta = new(false, false, false, true);

        Assert.Equal(Tastenbefehl.VorigerAbschnitt, Deute(Tastencodes.Tab, umschalt));
        Assert.Equal(Tastenbefehl.Hautton, Deute(Tastencodes.Enter, umschalt));
        Assert.Equal(Tastenbefehl.Anheften, Deute(Tastencodes.Enter, strg));
        Assert.Equal(Tastenbefehl.NaechsteAnsicht, Deute(Tastencodes.Tab, strg));
        Assert.Equal(Tastenbefehl.Durchreichen, Deute(47, strg)); // Strg+V
        Assert.Equal(Tastenbefehl.Schliessen, Deute(Tastencodes.Punkt, meta));
        Assert.Equal(Tastenbefehl.Durchreichen, Deute(Tastencodes.Enter, meta));
        Assert.Equal(Tastenbefehl.Loeschen,
            Tastendeutung.Deute(Tastencodes.Ruecktaste, Lage with { SucheLeer = false }).Befehl);

        static Tastenbefehl Deute(int code, Haltung haltung) =>
            Tastendeutung.Deute(code, Lage with { Haltung = haltung }, "v").Befehl;
    }

    [Fact]
    public void Die_Spur_verbraucht_das_Loslassen_nur_nach_verbrauchtem_Druck()
    {
        var spur = new Tastenspur();
        spur.Gedrueckt(Tastencodes.Enter, verbraucht: true);
        spur.Gedrueckt(30, verbraucht: false);

        Assert.True(spur.Losgelassen(Tastencodes.Enter));
        Assert.False(spur.Losgelassen(Tastencodes.Enter));
        Assert.False(spur.Losgelassen(30));
        Assert.False(spur.Losgelassen(31)); // schon vor dem Griff gedrückt
    }

    [Fact]
    public void Die_Haltung_kommt_aus_Tasten_und_Maske()
    {
        var spur = new Tastenspur();
        spur.Maske(64);
        spur.Gedrueckt(Tastencodes.UmschaltRechts, verbraucht: false);
        spur.Gedrueckt(Tastencodes.AltGr, verbraucht: false);

        Assert.Equal(new Haltung(Umschalt: true, Strg: false, Alt: false, Meta: true) { AltGr = true }, spur.Haltung);

        spur.Leeren();
        Assert.Equal(default, spur.Haltung);
    }

    [Fact]
    public void Maustreffer_findet_Ansicht_Abschnitt_Eintrag_oder_nichts()
    {
        var mass = new Feldmass(40, Beispiele.Klein);
        var auswahl = Beispiele.Offen();

        foreach (var platz in mass.Ordne(auswahl))
        {
            Assert.Equal(platz, mass.Treffer(platz.Feld.X + 1, platz.Feld.Y + 1, auswahl));
        }

        Assert.Equal(Zielart.Nichts, mass.Treffer(1, 1, auswahl).Art);
        Assert.Equal(4, mass.Ordne(auswahl).Count(p => p.Art == Zielart.Ansicht));
        Assert.True(mass.Ordne(auswahl).All(p => p.Feld.Y + p.Feld.Hoehe <= mass.Fuss.Y));
    }
}
