using EmojiFeld.Kern;
using EmojiFeld.Kern.Ablaeufe;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Tests;

/// <summary>Prüfzeile, gemerkte Stellen im Puffer und die Tasten F3 und Strg+E.</summary>
public sealed class EntwurfKernTests
{
    private const int TasteE = 18;
    private static readonly Haltung Ohne = new(false, false, false, false);
    private static readonly Haltung Umschalt = new(true, false, false, false);
    private static readonly Haltung Strg = new(false, true, false, false);
    private static readonly Haltung Alt = new(false, false, true, false);

    [Theory]
    [InlineData("text \"a\"\ntaste enter\npause 5", "✓ 3 Schritte")]
    [InlineData("# Notiz\n\ntext \"a\"\n", "✓ 1 Schritt")]
    [InlineData("wiederhole 3\nstopp esc\ntaste tab", "✓ 1 Schritt")]
    public void Ein_gueltiger_Ablauf_nennt_die_Zahl_seiner_Schritte(string text, string zeile)
    {
        Assert.Equal(new Ablaufpruefung(true, zeile), Ablaufpruefung.Von(text));
    }

    [Theory]
    [InlineData("text \"a\"\nSTRENGGEHEIM eins\n", "Zeile 2: unbekannte Anweisung")]
    [InlineData("taste STRENGGEHEIM", "Zeile 1: unbekannte Taste")]
    [InlineData("\n\ntext STRENGGEHEIM", "Zeile 3: der Text gehört in Anführungszeichen: text \"…\"")]
    [InlineData("", "Noch keine Schritte.")]
    [InlineData("# nur Notiz", "Noch keine Schritte.")]
    public void Ein_ungueltiger_Ablauf_nennt_die_Zeile_und_nie_ihren_Inhalt(string text, string zeile)
    {
        var pruefung = Ablaufpruefung.Von(text);

        Assert.Equal(new Ablaufpruefung(false, zeile), pruefung);
        Assert.DoesNotContain("STRENGGEHEIM", pruefung.Zeile, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("abc", 2, 1, 2, 1)]
    [InlineData("abc", -5, 99, 0, 3)]
    [InlineData("a👨‍👩‍👧b", 3, 3, 1, 1)] // mitten in einem Zeichen: an dessen Anfang
    [InlineData("", 4, 4, 0, 0)]
    public void Gemerkte_Stellen_ruecken_in_den_Text_und_an_Zeichengrenzen(
        string text, int cursor, int anker, int erwartetCursor, int erwartetAnker)
    {
        var puffer = Editierpuffer.Aus(text, cursor, anker);

        Assert.Equal((text, erwartetCursor, erwartetAnker), (puffer.Text, puffer.Cursor, puffer.Anker));
        Assert.False(puffer.KannZurueck);
    }

    private static Tastenbefehl Raster(Haltung haltung, bool entwurf, Blattart blatt = Blattart.Keines) =>
        Tastendeutung.Deute(
            Tastencodes.F3, new Tastenlage(haltung, Tippmodus.Suchen, true, Tastencodes.Punkt)
            {
                Entwurf = entwurf,
                Blatt = blatt,
                Funktionen = true,
            }).Befehl;

    [Fact]
    public void F3_gehoert_im_Raster_nur_mit_Entwurf_dem_Feld()
    {
        Assert.Equal(Tastenbefehl.Weiterschreiben, Raster(Ohne, entwurf: true));
        Assert.Equal(Tastenbefehl.Durchreichen, Raster(Ohne, entwurf: false));
        Assert.Equal(Tastenbefehl.Durchreichen, Raster(Umschalt, entwurf: true));
        Assert.Equal(Tastenbefehl.Durchreichen, Raster(Strg, entwurf: true));
        Assert.Equal(Tastenbefehl.Durchreichen, Raster(Alt, entwurf: true));
    }

    [Theory]
    [InlineData(Blattart.Menue)]
    [InlineData(Blattart.Vorschau)]
    [InlineData(Blattart.Tastenbild)]
    public void Auf_einem_Blatt_bleibt_F3_wie_bisher(Blattart blatt)
    {
        Assert.Equal(Tastenbefehl.Durchreichen, Raster(Ohne, entwurf: true, blatt));
    }

    private static Tastenbefehl Schreiben(
        int code, Haltung haltung, bool imEditor = true, bool rueckfrage = false, string? beschriftung = null) =>
        Schreibtasten.Deute(
            code, new Schreiblage(haltung, Tastencodes.Punkt)
            {
                ImEditor = imEditor,
                Rueckfrage = rueckfrage,
                Beschriftung = beschriftung,
            }, string.Empty).Befehl;

    [Fact]
    public void F3_stellt_nur_im_Editor_zurueck()
    {
        Assert.Equal(Tastenbefehl.Spaeter, Schreiben(Tastencodes.F3, Ohne));
        Assert.Equal(Tastenbefehl.Verschlucken, Schreiben(Tastencodes.F3, Umschalt));
        Assert.Equal(Tastenbefehl.Verschlucken, Schreiben(Tastencodes.F3, Ohne, imEditor: false));
        Assert.Equal(Tastenbefehl.Verschlucken, Schreiben(Tastencodes.F3, Ohne, rueckfrage: true));
    }

    [Fact]
    public void Strg_E_ist_nur_im_Editor_das_Haekchen()
    {
        Assert.Equal(Tastenbefehl.ExternOeffnen, Schreiben(TasteE, Strg, beschriftung: "e"));
        Assert.Equal(Tastenbefehl.Verschlucken, Schreiben(TasteE, Strg, imEditor: false, beschriftung: "e"));
        Assert.Equal(Tastenbefehl.Verschlucken, Schreiben(TasteE, Strg, rueckfrage: true, beschriftung: "e"));
        Assert.Equal(
            Tastenbefehl.Verschlucken, Schreiben(TasteE, Strg with { AltGr = true }, beschriftung: "e"));
    }

    [Theory]
    [InlineData(false, "Öffnen ‹ im Feld ›")]
    [InlineData(true, "Öffnen ‹ außen ›")]
    public void Das_Zahnrad_nennt_wo_geoeffnet_wird(bool aussen, string text)
    {
        var baustein = new Baustein("datei:a", "A", "", Herkunft.Datei);

        var menue = Menue.Fuer(baustein, belegt: false, favorit: false, aussenGewaehlt: aussen);

        Assert.Equal(text, Assert.Single(menue.Punkte, p => p.Wahl == Menuewahl.Oeffnen).Text);
        Assert.DoesNotContain(
            Menue.Fuer(baustein, belegt: false, favorit: false, aussen: Aussengrund.ZuGross, aussenGewaehlt: aussen)
                .Punkte, p => p.Wahl == Menuewahl.Oeffnen);
    }
}
