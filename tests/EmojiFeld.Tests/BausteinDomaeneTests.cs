using System.Text;
using EmojiFeld.Kern;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Tests;

public sealed class BausteinDomaeneTests
{
    private static readonly Ziel Konsole = new(Zieltyp.Terminal, "org.kde.konsole");
    private static readonly Ziel Editor = new(Zieltyp.Anderes, "org.kde.kate");

    [Theory]
    [InlineData("g", "g", false)]
    [InlineData(" Umschalt+G ", "g", true)]
    [InlineData("Ö", "ö", false)]
    [InlineData("ruecktaste", "rücktaste", false)]
    [InlineData("links", "links", false)]
    public void Ein_Kuerzel_wird_aus_seiner_Schreibweise_gelesen(string text, string taste, bool umschalt)
    {
        Assert.Equal(new Kuerzel(taste, umschalt), Kuerzel.Aus(text));
    }

    [Theory]
    [InlineData("")]
    [InlineData("umschalt+")]
    public void Ohne_Taste_gibt_es_kein_Kuerzel(string text)
    {
        Assert.Null(Kuerzel.Aus(text));
    }

    [Fact]
    public void Sondertasten_haben_feste_Namen_und_Ziffernblock_und_Haltetasten_sind_nicht_belegbar()
    {
        Assert.Equal(("links", "pos1", "f1", "f10", "f12", "entf", null), (
            Tastennamen.Fest(Tastencodes.Links), Tastennamen.Fest(Tastencodes.Pos1), Tastennamen.Fest(Tastencodes.F1),
            Tastennamen.Fest(Tastencodes.F10), Tastennamen.Fest(Tastencodes.F12), Tastennamen.Fest(Tastencodes.Entf),
            Tastennamen.Fest(34)));
        Assert.All(
            new[] { 71, 79, 83, 55, 98, Tastencodes.ZiffernblockEnter, Tastencodes.UmschaltLinks, Tastencodes.AltGr },
            code => Assert.True(Tastennamen.NichtBelegbar(code), $"{code}"));
        Assert.False(Tastennamen.NichtBelegbar(34));
    }

    [Fact]
    public void Die_Tafel_uebernimmt_keine_reservierten_Tasten_und_folgt_dem_Modus()
    {
        var tafel = new Belegungstafel(new[] { "tab", "enter", ",", "umschalt+tab", "links", "g", "." }
            .Select(t => KeyValuePair.Create(Kuerzel.Aus(t)!.Value, t)));
        var links = new Kuerzel("links", false);
        var g = new Kuerzel("g", false);
        var punkt = new Kuerzel(".", false);

        Assert.Equal(3, tafel.Anzahl);
        Assert.Equal(("links", "g"), (tafel.Finde(links, Kuerzelmodus.Alle), tafel.Finde(g, Kuerzelmodus.Alle)));
        Assert.Equal((null, "g"), (tafel.Finde(links, Kuerzelmodus.OhnePfeile), tafel.Finde(g, Kuerzelmodus.OhnePfeile)));
        Assert.Equal((".", null), (tafel.Finde(punkt, Kuerzelmodus.OhnePfeile), tafel.Finde(punkt, Kuerzelmodus.Aus)));
        Assert.Null(tafel.Finde(g, Kuerzelmodus.Aus));
        Assert.Null(tafel.Finde(g with { Umschalt = true }, Kuerzelmodus.Alle));
        Assert.True(Kuerzelregeln.IstRiskant(new Kuerzel("c", true)));
        Assert.False(Kuerzelregeln.IstRiskant(g));
    }

    [Theory]
    [InlineData(Tastencodes.Links, false, false, Tastenbefehl.Baustein)]
    [InlineData(Tastencodes.Tab, false, false, Tastenbefehl.NaechsteAnsicht)]
    [InlineData(Tastencodes.Enter, false, false, Tastenbefehl.Anheften)]
    [InlineData(Tastencodes.Links, true, false, Tastenbefehl.Durchreichen)] // AltGr
    [InlineData(Tastencodes.Links, false, true, Tastenbefehl.Durchreichen)] // Alt
    public void Mit_Strg_gilt_die_Belegung_nur_ohne_Alt_und_AltGr(int code, bool altGr, bool alt, Tastenbefehl befehl)
    {
        var haltung = new Haltung(Umschalt: false, Strg: true, Alt: alt, Meta: false) { AltGr = altGr };
        var lage = new Tastenlage(haltung, Tippmodus.Suchen, true, Tastencodes.Punkt) { Belegt = "taste:x" };

        Assert.Equal(befehl, Tastendeutung.Deute(code, lage).Befehl);
    }

    [Theory]
    [InlineData(Tastencodes.Enter, Tastenbefehl.Einsetzen)]
    [InlineData(Tastencodes.Esc, Tastenbefehl.BlattZurueck)]
    [InlineData(Tastencodes.Links, Tastenbefehl.BlattWert)]
    [InlineData(Tastencodes.Runter, Tastenbefehl.BlattBewegen)]
    [InlineData(Tastencodes.Leertaste, Tastenbefehl.Durchreichen)]
    public void In_der_Vorschau_haben_Enter_Esc_und_Pfeile_eigene_Bedeutung(int code, Tastenbefehl befehl)
    {
        var lage = new Tastenlage(default, Tippmodus.Suchen, true, Tastencodes.Punkt) { Blatt = Blattart.Vorschau };

        Assert.Equal(befehl, Tastendeutung.Deute(code, lage, " ").Befehl);
    }

    [Fact]
    public void Eine_Sammlung_beginnt_je_Marke_einen_Baustein_woertlich()
    {
        const string Datei = "Notiz oben\n\n=== Erster\n  eingerückt\n\n\\=== keine Marke\n\\\\=== auch nicht\n\n=== Zweiter \n{\n}\n\n";

        var teile = Sammlung.Lies(Datei);

        Assert.Equal(
            [("Erster", "  eingerückt\n\n=== keine Marke\n\\=== auch nicht"), ("Zweiter", "{\n}\n")],
            teile.Select(t => (t.Name!, t.Text)));
    }

    [Theory]
    [InlineData("nur Text\nzweite Zeile\n", "nur Text\nzweite Zeile")]
    [InlineData("Titel\n=======\n", "Titel\n=======")]
    [InlineData("=== \nkein Name\n", "=== \nkein Name")]
    [InlineData("\\=== wörtlich\n\n", "\\=== wörtlich\n")]
    [InlineData("", "")]
    public void Ohne_Marke_ist_die_Datei_ein_Baustein_ohne_den_Endumbruch(string datei, string text)
    {
        var teil = Assert.Single(Sammlung.Lies(datei));

        Assert.Equal((null, text), (teil.Name, teil.Text));
    }

    [Fact]
    public void Nur_Kennung_und_Zeilenenden_werden_angeglichen()
    {
        var roh = (char)0xFEFF + "a\r\n\tb  \r\n";

        Assert.Equal("a\n\tb  \n", Textpruefung.Normalisiert(roh));
    }

    [Theory]
    [InlineData(0x1B)] // ESC: bräche aus den Einfüge-Klammern aus
    [InlineData(0x07)]
    [InlineData(0x0D)]
    [InlineData(0x7F)]
    [InlineData(0x85)]
    [InlineData(0x9B)]
    public void Steuerzeichen_werden_abgelehnt(int zeichen)
    {
        Assert.False(Textpruefung.Pruefe("a" + (char)zeichen + "b").Ok);
    }

    [Fact]
    public void Umbruch_Tabulator_und_genau_64_KiB_sind_erlaubt_ein_Byte_mehr_nicht()
    {
        Assert.True(Textpruefung.Pruefe("a\n\tb ✓ 👨‍👩‍👧 {x}").Ok);
        Assert.True(Textpruefung.Pruefe(new string('ü', Textpruefung.HoechstensByte / 2)).Ok);
        Assert.False(Textpruefung.Pruefe(new string('ü', Textpruefung.HoechstensByte / 2) + "a").Ok);
        Assert.False(Textpruefung.Pruefe(string.Empty).Ok);
    }

    [Fact]
    public void Platzhalter_werden_ersetzt_Unbekanntes_bleibt()
    {
        var jetzt = new DateTimeOffset(2026, 12, 29, 23, 5, 0, TimeSpan.FromHours(1));

        var text = Platzhalter.Setze("{datum} {datum-iso} {uhrzeit} {kw} {xyz} {} a{cursor}b{cursor}c", jetzt);

        Assert.Equal("29.12.2026 2026-12-29 23:05 53 {xyz} {} a" + Platzhalter.Cursormarke + "bc", text);
    }

    [Theory]
    [InlineData(Einfuegeart.Automatisch, "a\nb", true, Einfuegeart.WieEingefuegt)]
    [InlineData(Einfuegeart.Automatisch, "a\tb", true, Einfuegeart.WieEingefuegt)]
    [InlineData(Einfuegeart.Automatisch, "a b", true, Einfuegeart.Direkt)]
    [InlineData(Einfuegeart.Automatisch, "a\nb", false, Einfuegeart.Direkt)]
    [InlineData(Einfuegeart.Direkt, "a\nb", true, Einfuegeart.Direkt)]
    [InlineData(Einfuegeart.WieEingefuegt, "a", false, Einfuegeart.WieEingefuegt)]
    public void Automatisch_heisst_im_Terminal_mit_Umbruch_wie_eingefuegt(
        Einfuegeart art, string text, bool terminal, Einfuegeart wirksam)
    {
        Assert.Equal(wirksam, Einfuegen.Wirksam(art, text, terminal ? Konsole : Editor));
        Assert.Equal(Einfuegeart.Direkt, Einfuegen.Wirksam(Einfuegeart.Automatisch, "a\nb", Ziel.Unbekannt));
    }

    [Fact]
    public void Jede_Art_liefert_ihre_Zeichenfolge()
    {
        const string Text = "if x:\n    y()\n\n\tz";

        Assert.Equal(Text, Einfuegen.Plane(Text, Einfuegeart.Direkt, Konsole).Text);
        Assert.Equal("\e[200~" + Text + "\e[201~", Einfuegen.Plane(Text, Einfuegeart.Automatisch, Konsole).Text);
        Assert.Equal("if x: y() z", Einfuegen.Plane(Text, Einfuegeart.EineZeile, Editor).Text);
        Assert.Equal("  vorn bleibt", Einfuegen.Plane("  vorn bleibt", Einfuegeart.EineZeile, Editor).Text);
    }

    [Theory]
    [InlineData(Einfuegeart.Direkt, "a(|)", "a()", 1)]
    [InlineData(Einfuegeart.WieEingefuegt, "a|👨‍👩‍👧b", "\e[200~a👨‍👩‍👧b\e[201~", 2)]
    [InlineData(Einfuegeart.EineZeile, "a|\n  bc", "a bc", 3)]
    [InlineData(Einfuegeart.Direkt, "ab|", "ab", 0)]
    public void Der_Cursor_geht_um_die_sichtbaren_Zeichen_dahinter_zurueck(
        Einfuegeart art, string mitStrich, string erwartet, int zurueck)
    {
        var plan = Einfuegen.Plane(mitStrich.Replace('|', Platzhalter.Cursormarke), art, Editor);

        Assert.Equal((erwartet, zurueck), (plan.Text, plan.CursorZurueck));
    }

    [Fact]
    public void Mehr_als_500_Schritte_geht_der_Cursor_nicht_zurueck()
    {
        var marke = Platzhalter.Cursormarke.ToString();

        Assert.Equal(500, Einfuegen.Plane(marke + new string('x', 500), Einfuegeart.Direkt, Editor).CursorZurueck);
        Assert.Equal(0, Einfuegen.Plane(marke + new string('x', 501), Einfuegeart.Direkt, Editor).CursorZurueck);
    }

    [Fact]
    public void Lang_ist_mehr_als_eine_Zeile_oder_mehr_als_200_Zeichen()
    {
        Assert.False(Einfuegen.IstLang(new string('x', 200) + Platzhalter.Cursormarke));
        Assert.True(Einfuegen.IstLang(new string('x', 201)));
        Assert.False(Einfuegen.IstLang(string.Concat(Enumerable.Repeat("🚀", 200))));
        Assert.True(Einfuegen.IstLang("a\nb"));
    }

    [Theory]
    [InlineData("←", true)]
    [InlineData("👨‍👩‍👧", true)]
    [InlineData("->", false)]
    [InlineData(" ", false)]
    [InlineData("\n", false)]
    [InlineData("", false)]
    public void Ein_Zeichen_ist_ein_sichtbares_Zeichen(string text, bool erwartet)
    {
        Assert.Equal(erwartet, Einfuegen.IstEinZeichen(text));
    }

    [Fact]
    public void Die_Vorschau_nennt_den_Umfang_wechselt_die_Art_und_rollt_nur_im_Text()
    {
        var text = string.Join('\n', Enumerable.Range(0, 42).Select(i => new string('x', 49)));
        var vorschau = new Vorschau(
            new Baustein("datei:a", "a", "", Herkunft.Datei), text, Einfuegeart.Automatisch, Editor,
            text.Split('\n'), 10);

        Assert.Equal("42 Zeilen · 2,1 kB", vorschau.Umfang);
        Assert.Equal("1 Zeile · 4 Byte", (vorschau with { Text = "🚀" }).Umfang);
        Assert.Equal(Einfuegeart.Direkt, vorschau.AndereArt(1).Art);
        Assert.Equal(Einfuegeart.EineZeile, vorschau.AndereArt(-1).Art);
        Assert.Equal((0, 5, 32), (vorschau.Rolle(-3).ErsteZeile, vorschau.Rolle(5).ErsteZeile, vorschau.Rolle(999).ErsteZeile));
        Assert.True(vorschau.WarntVorShell);
        Assert.False((vorschau with { Ziel = Konsole }).WarntVorShell);
        Assert.False(vorschau.AndereArt(-1).WarntVorShell);
        Assert.True(Encoding.UTF8.GetByteCount(text) > 2000);
    }
}
