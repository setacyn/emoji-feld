using EmojiFeld.Anwendung;
using EmojiFeld.Dienst;
using EmojiFeld.Kern;
using Xunit.Abstractions;

namespace EmojiFeld.Tests;

/// <summary>„Häufig“ zeigt höchstens so viele Zeilen wie eingestellt, gefüllt nach der aktuellen Breite.</summary>
public sealed class HaeufigZeilenTests
{
    // Vierzehn Einträge, alle zweimal benutzt: mehr als eine Zeile in jeder hier geprüften Breite bis 13.
    private static readonly string[] Viele = "e0 e1 e2 e3 e4 e5 e6 e7 f0 f1 k0 k1 k2 k3".Split(' ');

    private static Verlauf Oft(params string[] zeichen) => Beispiele.Benutzt([.. zeichen, .. zeichen]);

    private static Auswahl Offen(Verlauf verlauf, int zeilen, int spalten = 4, int anzahl = 20)
    {
        var raster = new Rastermass(spalten, 3);
        return Auswahl.Oeffne(
            Ansichtenbau.Baue(Beispiele.Katalog(), verlauf, raster, anzahl, 500, haeufigZeilen: zeilen), raster);
    }

    private static string[] Schluessel(Ansicht ansicht, string titel) =>
        ansicht.Abschnitte.Single(a => a.Titel == titel).Eintraege.Select(e => e.Schluessel).ToArray();

    private static (string Titel, string Schluessel) Wahl(Auswahl auswahl) =>
        (auswahl.Aktuell.Abschnitte[auswahl.Abschnitt].Titel, auswahl.Gewaehlt!.Schluessel);

    [Theory]
    [InlineData(14, 1, 20, 4)] // mehr als Spalten: genau eine volle Zeile
    [InlineData(4, 1, 20, 4)]
    [InlineData(3, 1, 20, 3)] // weniger: alle
    [InlineData(14, 2, 20, 8)]
    [InlineData(14, 0, 20, 14)] // 0: unbegrenzt
    [InlineData(14, 1, 3, 3)] // die Anzahl bleibt die Obergrenze
    [InlineData(14, 3, 10, 10)]
    public void Haeufig_zeigt_hoechstens_die_eingestellten_Zeilen(int benutzt, int zeilen, int anzahl, int gezeigt)
    {
        var verlauf = Oft(Viele[..benutzt]);
        var alle = Schluessel(Offen(verlauf, 0).Aktuell, "Häufig");

        var senke = Offen(verlauf, zeilen, anzahl: anzahl).Aktuell;

        Assert.Equal(alle.Take(gezeigt), Schluessel(senke, "Häufig"));
        var abschnitt = senke.Abschnitte.ToList().FindIndex(a => a.Titel == "Häufig");
        Assert.Equal((gezeigt + 3) / 4, senke.Zeilen.Count(z => !z.Kopf && z.Abschnitt == abschnitt));
    }

    [Fact]
    public void Nur_Haeufig_wird_gekuerzt_alles_andere_bleibt()
    {
        var verlauf = Oft(Viele).Hefte("e1").Hefte("e2").Hefte("e3").Hefte("e4").Hefte("e5");
        var angeheftet = new Abschnitt("Angeheftet", "📌", Beispiele.Katalog().Alle.Take(9).ToList<IEintrag>(), 4);
        var weitere = new Ansicht(Ansichtsart.Bausteine, [angeheftet]);
        IReadOnlyList<Ansicht> Baue(int zeilen) => Ansichtenbau.Baue(
            Beispiele.Katalog(), verlauf, new Rastermass(4, 3), 20, 500, zeilen, angeheftet, weitere);

        var (ganz, gekuerzt) = (Baue(0), Baue(1));

        Assert.Equal(4, Schluessel(gekuerzt[0], "Häufig").Length);
        Assert.Equal(9, Schluessel(ganz[0], "Häufig").Length);

        foreach (var titel in new[] { "Favoriten", "Angeheftet", "Zuletzt" })
        {
            Assert.Equal(Schluessel(ganz[0], titel), Schluessel(gekuerzt[0], titel));
        }

        Assert.Equal(ganz[0].Abschnitte.Select(a => a.Titel), gekuerzt[0].Abschnitte.Select(a => a.Titel));
        Assert.Equal(ganz.Skip(1).Select(a => a.Anzahl), gekuerzt.Skip(1).Select(a => a.Anzahl));
    }

    [Fact]
    public void Von_Haeufig_fuehrt_ein_Schritt_nach_unten_zu_Zuletzt()
    {
        var auswahl = Offen(Oft(Viele), 1).Waehle(2);

        var unten = auswahl.Bewege(Bewegung.Runter);

        Assert.Equal(("Zuletzt", 6), (Wahl(unten).Titel, unten.Index));
    }

    [Theory]
    [InlineData(10)]
    [InlineData(13)]
    [InlineData(5)]
    public void Beim_Neuumbruch_bleibt_eine_volle_Zeile_und_die_Wahl_auf_ihrem_Eintrag(int spalten)
    {
        var verlauf = Oft(Viele);
        var alle = Schluessel(Offen(verlauf, 0).Aktuell, "Häufig");
        var zuletzt = Schluessel(Offen(verlauf, 0).Aktuell, "Zuletzt");
        var auswahl = Offen(verlauf, 1);
        auswahl = auswahl.Waehle(auswahl.Aktuell.Anfang(1) + 5); // sechster Eintrag unter „Zuletzt“

        var breit = auswahl.MitRaster(new Rastermass(spalten, 3));
        var zurueck = breit.MitRaster(new Rastermass(4, 3));

        Assert.Equal(alle.Take(spalten), Schluessel(breit.Aktuell, "Häufig"));
        Assert.Equal(zuletzt, Schluessel(breit.Aktuell, "Zuletzt"));
        Assert.Equal(Wahl(auswahl), Wahl(breit));
        Assert.InRange(breit.Aktuell.ZeileVon(breit.Index), breit.ErsteZeile, breit.ErsteZeile + 3);
        Assert.Equal(alle.Take(4), Schluessel(zurueck.Aktuell, "Häufig"));
        Assert.Equal(Wahl(auswahl), Wahl(zurueck));
    }

    [Fact]
    public void Faellt_die_Wahl_aus_der_Zeile_gilt_der_letzte_Eintrag_von_Haeufig()
    {
        var breit = Offen(Oft(Viele), 1, spalten: 10).Waehle(8);

        var schmal = breit.MitRaster(new Rastermass(4, 3));

        Assert.Equal(("Häufig", 3), (Wahl(schmal).Titel, schmal.Index));
        Assert.Equal(3, schmal.MitRaster(new Rastermass(10, 3)).Index); // breiter gezogen bleibt die Wahl dort
    }

    [Fact]
    public void Auch_unter_der_Suche_bleibt_die_Wahl_auf_ihrem_Eintrag()
    {
        var auswahl = Offen(Oft(Viele), 1);
        auswahl = auswahl.Waehle(auswahl.Aktuell.Anfang(1) + 2);
        var suche = new Ansicht(Ansichtsart.Suche, [new Abschnitt("Treffer", "🔍", [], 4)]);

        var zurueck = auswahl.MitSonder(suche, "x").MitRaster(new Rastermass(10, 3)).OhneSonder();

        Assert.Equal(Wahl(auswahl), Wahl(zurueck));
        Assert.Equal(10, Schluessel(zurueck.Aktuell, "Häufig").Length);
    }

    private static readonly int[] Breiten = [4, 5, 6, 7, 9, 10, 13, 16];

    private static bool ImBild(Auswahl auswahl) => new Feldmass(40, auswahl.Mass).Ordne(auswahl)
        .Any(p => p.Art == Zielart.Eintrag && p.Index == auswahl.Index);

    // Niedriges Raster: fast jede Wahl ist gerollt. Jeder Umbruch muss das Markierte im Bild lassen, auch wenn er
    // unter der Suche geschieht.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Beim_Neuumbruch_eines_niedrigen_Rasters_bleibt_das_Markierte_im_Bild(bool unterDerSuche)
    {
        var verlauf = Oft(Viele);
        var suche = new Ansicht(Ansichtsart.Suche, [new Abschnitt("Treffer", "🔍", [], 4)]);

        foreach (var von in Breiten)
        {
            var offen = Offen(verlauf, 1, spalten: von);
            var raster = Auswahl.Oeffne(offen.Ansichten, new Rastermass(von, 2));

            for (var index = 0; index < raster.Aktuell.Anzahl; index++)
            {
                foreach (var nach in Breiten)
                {
                    var vorher = raster.Waehle(index);
                    var umbrochen = unterDerSuche
                        ? vorher.MitSonder(suche, "x").MitRaster(new Rastermass(nach, 2)).OhneSonder()
                        : vorher.MitRaster(new Rastermass(nach, 2));

                    Assert.True(ImBild(umbrochen), $"{von} → {nach}, Eintrag {index}");
                }
            }
        }
    }

    [Fact]
    public void Die_Wahl_in_der_Suche_bleibt_beim_Umbruch()
    {
        var treffer = new Abschnitt("Treffer", "🔍", Beispiele.Katalog().Alle.Take(9).ToList<IEintrag>(), 4);
        // Darunter nur drei Einträge: wer dort nachschlüge, spränge auf den dritten.
        var suche = Offen(Oft(Viele[..3]), 1).MitSonder(new Ansicht(Ansichtsart.Suche, [treffer]), "x", 7);

        var breit = suche.MitRaster(new Rastermass(10, 3));

        Assert.Equal((7, suche.Gewaehlt!.Schluessel), (breit.Index, breit.Gewaehlt!.Schluessel));
    }

    [Fact]
    public void Eine_Suche_ohne_Treffer_uebersteht_den_Umbruch()
    {
        var leer = Offen(Oft(Viele), 1).MitSonder(new Ansicht(Ansichtsart.Suche, []), "xyz");

        var breit = leer.MitRaster(new Rastermass(10, 3));

        Assert.Equal((0, 0, "xyz"), (breit.Index, breit.ErsteZeile, breit.Suche));
        Assert.Null(breit.Gewaehlt);
    }

    // Auch Textgesichter stehen in „Häufig“: jedes in einer Zelle des Rasters, nicht in drei breiten Spalten.
    [Fact]
    public void Breite_Eintraege_belegen_in_Haeufig_eine_Zelle_und_sprengen_die_Zeile_nicht()
    {
        var gesichter = new[] { "¯\\_(ツ)_/¯", "(╯°□°)╯︵ ┻━┻", "( ͡° ͜ʖ ͡°)", "(づ｡◕‿‿◕｡)づ", "ʕ•ᴥ•ʔ", "ಠ_ಠ" }
            .Select(z => new Emoji(z, z) { Schrift = true })
            .ToList();
        var katalog = new Katalog([], [], [new Kategorie("Gesichter", "g", gesichter)]);
        var mass = new Feldmass(40, new Rastermass(4, 3));
        var verlauf = Oft(gesichter.Select(g => g.Zeichen).ToArray());

        var auswahl = Auswahl.Oeffne(
            Ansichtenbau.Baue(katalog, verlauf, mass.Raster, 20, 500, haeufigZeilen: 1), mass.Raster);

        var haeufig = mass.Ordne(auswahl).Where(p => p.Art == Zielart.Eintrag && p.Index < 4).ToList();
        Assert.Equal(4, auswahl.Aktuell.Abschnitte[0].Eintraege.Count);
        Assert.Equal((4, 1), (haeufig.Count, haeufig.Select(p => p.Feld.Y).Distinct().Count()));
        Assert.All(haeufig, p => Assert.Equal(40, p.Feld.Breite));
        Assert.True(haeufig[^1].Feld.X + haeufig[^1].Feld.Breite <= mass.Rasterfeld.X + mass.Rasterfeld.Breite);
    }
}

public sealed class HaeufigEinstellungTests : IDisposable
{
    private readonly string _ordner = Directory.CreateTempSubdirectory("ef-haeufig-").FullName;

    public void Dispose() => Directory.Delete(_ordner, recursive: true);

    private Optionen Lade(string json, List<string> warnungen)
    {
        var pfad = Path.Combine(_ordner, "k.json");
        File.WriteAllText(pfad, json);
        return Optionen.Lade(pfad, warnungen.Add);
    }

    [Theory]
    [InlineData("{}", 1, 0)] // Vorgabe: eine Zeile
    [InlineData("""{ "haeufigZeilen": 0 }""", 0, 0)]
    [InlineData("""{ "haeufigZeilen": 3 }""", 3, 0)]
    [InlineData("""{ "haeufigZeilen": -1 }""", 1, 1)]
    [InlineData("""{ "haeufigZeilen": 501 }""", 1, 1)]
    public void Die_Zeilen_von_Haeufig_kommen_aus_der_Konfiguration(string json, int zeilen, int gemeldet)
    {
        var warnungen = new List<string>();

        var optionen = Lade(json, warnungen);

        Assert.Equal((zeilen, zeilen), (optionen.HaeufigZeilen, optionen.Einstellungen().HaeufigZeilen));
        Assert.Equal(gemeldet, warnungen.Count);
        Assert.All(warnungen, w => Assert.Contains("HaeufigZeilen", w));
    }
}

/// <summary>Der Weg durch das offene Feld: Einstellung, Größengriff, Zoom und die Reihenfolge.</summary>
public sealed class HaeufigAnwendungTests
{
    private const int TasteNull = 11;
    private const int TasteMinus = 12;
    private const int TasteGleich = 13;
    private static readonly string[] Viele = "e0 e1 e2 e3 e4 e5 e6 e7 f0 f1 k0 k1 k2 k3".Split(' ');
    private static readonly Feldmass Mass = new(44, new Rastermass(10, 6)) { Griff = true };
    private readonly Attrappe _welt = new() { Mass = Mass };

    public HaeufigAnwendungTests()
    {
        _welt.Beschriftung[TasteNull] = "0";
        _welt.Beschriftung[TasteMinus] = "-";
        _welt.Beschriftung[TasteGleich] = "=";
        _welt.Speichere(Beispiele.Benutzt([.. Viele, .. Viele]));
    }

    private Feldsteuerung Oeffne(int? zeilen = null, Reihenfolge reihenfolge = Reihenfolge.BeimOeffnen)
    {
        var einstellungen = new Feldeinstellungen(
            Mass.Raster, 500, 20, TimeSpan.FromMilliseconds(400), TimeSpan.FromMilliseconds(40), Tastencodes.Punkt,
            Tippmodus.Suchen)
        {
            GroesseAenderbar = true,
            Reihenfolge = reihenfolge,
        };

        if (zeilen is { } wert)
        {
            einstellungen = einstellungen with { HaeufigZeilen = wert };
        }

        var feld = new Feldsteuerung(_welt.Ausgaenge(), einstellungen, Mass, new Uhr());
        Assert.True(feld.Starte().Ok);
        feld.TextfeldAktiviert();
        feld.Umschalten();
        return feld;
    }

    private string[] Abschnitt(string titel) => _welt.Rasterbild!.Aktuell.Abschnitte
        .Single(a => a.Titel == titel).Eintraege.Select(e => e.Schluessel).ToArray();

    private static void Tippe(Feldsteuerung feld, int code)
    {
        feld.Taste(1, code, gedrueckt: true);
        feld.Taste(2, code, gedrueckt: false);
    }

    private static void Strg(Feldsteuerung feld, int code)
    {
        feld.Taste(1, Tastencodes.StrgLinks, gedrueckt: true);
        Tippe(feld, code);
        feld.Taste(2, Tastencodes.StrgLinks, gedrueckt: false);
    }

    private static void Ziehe(Feldsteuerung feld, Attrappe welt, int spalten)
    {
        var x = (welt.Mass.Breite - 4) * welt.Mass.Zoom / 100.0;
        var y = (welt.Mass.Hoehe - 4) * welt.Mass.Zoom / 100.0;
        Assert.True(feld.GreifeGroesse(x, y));
        feld.ZieheGroesse(spalten * 44, 0);
        feld.LasseGroesse();
    }

    [Theory]
    [InlineData(null, 10)]
    [InlineData(2, 14)]
    [InlineData(0, 14)]
    public void Das_offene_Feld_folgt_der_Einstellung(int? zeilen, int gezeigt)
    {
        Oeffne(zeilen);

        Assert.Equal(gezeigt, Abschnitt("Häufig").Length);
        Assert.Equal(14, Abschnitt("Zuletzt").Length);
    }

    [Fact]
    public void Am_Griff_gezogen_bleibt_es_eine_volle_Zeile_breiter_wie_schmaler()
    {
        var feld = Oeffne();
        var alle = Abschnitt("Zuletzt");
        var zeile = Abschnitt("Häufig");

        Ziehe(feld, _welt, 3);
        Assert.Equal((13, 13), (_welt.Mass.Raster.Spalten, Abschnitt("Häufig").Length));
        Ziehe(feld, _welt, -5);
        Assert.Equal((8, 8), (_welt.Mass.Raster.Spalten, Abschnitt("Häufig").Length));
        Assert.Equal(zeile.Take(8), Abschnitt("Häufig"));
        Assert.Equal(alle, Abschnitt("Zuletzt"));
    }

    [Theory]
    [InlineData(3, 12)] // breiter: ein Eintrag, den es vorher nicht in der Zeile gab
    [InlineData(-5, 4)]
    public void Ein_Mausklick_nach_der_Groessenaenderung_trifft_den_gezeigten_Eintrag(int spalten, int stelle)
    {
        var feld = Oeffne();
        Ziehe(feld, _welt, spalten);
        var erwartet = Abschnitt("Häufig")[stelle];
        var platz = _welt.Mass.Ordne(_welt.Rasterbild!).Single(p => p.Art == Zielart.Eintrag && p.Index == stelle).Feld;

        feld.Klick(platz.X + (platz.Breite / 2), platz.Y + (platz.Hoehe / 2));

        Assert.Equal([erwartet], _welt.Eingesetzt);
    }

    [Theory]
    [InlineData(Reihenfolge.BeimOeffnen)]
    [InlineData(Reihenfolge.Sofort)]
    public void Ein_Favorit_aus_der_gekuerzten_Zeile_gibt_dem_naechsten_Platz(Reihenfolge reihenfolge)
    {
        var feld = Oeffne(reihenfolge: reihenfolge);
        var alle = _welt.Verlauf.Haeufige.ToArray();
        for (var i = 0; i < 9; i++)
        {
            Tippe(feld, Tastencodes.Rechts); // der letzte der Zeile
        }

        Strg(feld, Tastencodes.Enter);
        feld.Umschalten();
        feld.Umschalten();

        Assert.Equal([alle[9]], _welt.Verlauf.Favoriten);
        Assert.Equal([.. alle[..9], alle[10]], Abschnitt("Häufig"));
    }

    [Fact]
    public void Zoomen_laesst_die_Spalten_und_damit_die_volle_Zeile()
    {
        var feld = Oeffne();

        Strg(feld, TasteGleich);
        Assert.Equal((110, 10, 10), (_welt.Mass.Zoom, _welt.Mass.Raster.Spalten, Abschnitt("Häufig").Length));
        Strg(feld, TasteMinus);
        Strg(feld, TasteMinus);
        Assert.Equal((90, 10, 10), (_welt.Mass.Zoom, _welt.Mass.Raster.Spalten, Abschnitt("Häufig").Length));
    }

    // Kürzt der Bildschirm ein breiter gemerktes Raster, gibt Verkleinern Spalten zurück: die Zeile folgt.
    [Fact]
    public void Gibt_das_Verkleinern_Spalten_frei_folgt_die_Zeile()
    {
        _welt.Gemerkt = new Groesse(Spalten: 20);
        _welt.Bildschirm = new Abmessung(560, 2000);
        var feld = Oeffne();
        Assert.Equal((12, 12), (_welt.Mass.Raster.Spalten, Abschnitt("Häufig").Length));

        Strg(feld, TasteMinus);
        Assert.Equal((13, 13), (_welt.Mass.Raster.Spalten, Abschnitt("Häufig").Length));
        feld.Taste(1, Tastencodes.StrgLinks, gedrueckt: true);
        feld.Rollen(1); // Rad zum Körper hin: noch kleiner
        feld.Taste(2, Tastencodes.StrgLinks, gedrueckt: false);
        Assert.Equal((15, 14), (_welt.Mass.Raster.Spalten, Abschnitt("Häufig").Length)); // mehr gibt es nicht
        Strg(feld, TasteNull);

        Assert.Equal((10, 10), (_welt.Mass.Raster.Spalten, Abschnitt("Häufig").Length));
    }

    [Fact]
    public void Beim_Oeffnen_sortiert_auch_der_Groessenwechsel_nichts_um()
    {
        var feld = Oeffne();
        var zuletzt = Abschnitt("Zuletzt");
        var haeufig = Abschnitt("Häufig");
        var letzter = zuletzt[^1];
        feld.Rollen(10);
        Tippe(feld, Tastencodes.Ende);
        Tippe(feld, Tastencodes.Enter); // der älteste Eintrag wird der häufigste

        Ziehe(feld, _welt, 3);

        Assert.Equal(letzter, _welt.Verlauf.Haeufige.First());
        Assert.Equal(zuletzt, Abschnitt("Zuletzt"));
        Assert.Equal(haeufig, Abschnitt("Häufig").Take(10));
        Assert.Equal(13, Abschnitt("Häufig").Length);
    }

    [Fact]
    public void Mit_Reihenfolge_sofort_bleibt_es_eine_Zeile()
    {
        var feld = Oeffne(reihenfolge: Reihenfolge.Sofort);
        feld.Rollen(10);
        Tippe(feld, Tastencodes.Ende);
        var gewaehlt = _welt.Rasterbild!.Gewaehlt!.Schluessel;

        Tippe(feld, Tastencodes.Enter);

        Assert.Equal((10, gewaehlt), (Abschnitt("Häufig").Length, Abschnitt("Häufig")[0]));
        Assert.Equal(gewaehlt, _welt.Rasterbild!.Gewaehlt!.Schluessel);
    }
}

/// <summary>Dasselbe im echten Dienst, mit Tasten und dem Griff bei offenem Feld.</summary>
[Trait("Ebene", "Integration")]
public sealed class HaeufigIntegrationTests(ITestOutputHelper ausgabe)
{
    private const string Gesicht = "¯\\_(ツ)_/¯";

    private static readonly string[] Viele =
        "😀 😃 😄 😁 😆 😅 😂 🙂 🙃 😉 🚀 🎯 🎉 ✅ ☕ 🌍 💡 📌 ⭐ 🔥".Split(' ');

    [DesktopFact]
    public void Haeufig_ist_eine_Zeile_und_folgt_dem_Griff_bei_offenem_Feld()
    {
        // „Häufig“ läuft dem „Zuletzt“ entgegen, davor ein breites Textgesicht.
        var haeufigkeit = Viele.Select((z, i) => (z, i)).ToDictionary(p => p.z, p => 2 + p.i);
        haeufigkeit[Gesicht] = 100;
        using var desktop = new Testdesktop(Viele, haeufigkeit: haeufigkeit);
        var dialog = desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        Assert.Equal("geoeffnet", desktop.Feld("umschalten"));

        Assert.Equal(9, Zeilenende(desktop));
        Schirmfoto(desktop, "haeufig");

        Ziehe(desktop, 3 * 44);
        Assert.Equal(12, Zeilenende(desktop));
        Schirmfoto(desktop, "haeufig-breit");

        Ziehe(desktop, -5 * 44);
        Assert.Equal(7, desktop.Stand().GetProperty("index").GetInt32()); // die Wahl rückt ans neue Zeilenende
        Assert.Equal(7, Zeilenende(desktop));
        Schirmfoto(desktop, "haeufig-schmal");

        // Ein Schritt nach rechts führt aus der einen Zeile zum ersten Eintrag unter „Zuletzt“.
        desktop.Tippe(Tastencodes.Rechts, Tastencodes.Enter, Tastencodes.Esc, Tastencodes.Enter);
        Assert.Equal(Viele[0], Testdesktop.Inhalt(dialog));
    }

    private int Zeilenende(Testdesktop desktop)
    {
        desktop.Tippe(Tastencodes.Ende);
        var index = desktop.Stand().GetProperty("index").GetInt32();
        ausgabe.WriteLine($"Ende von „Häufig“: {index}, Panel {desktop.Panel()}");
        return index;
    }

    private static void Ziehe(Testdesktop desktop, double wegX)
    {
        var p = desktop.Panel();
        desktop.ZieheWege(p.X + p.Breite - 6, p.Y + p.Hoehe - 6, wegX, 0);
        Thread.Sleep(300);
    }

    private static void Schirmfoto(Testdesktop desktop, string name)
    {
        if (Environment.GetEnvironmentVariable("EF_BILDER") is { Length: > 0 } ziel && File.Exists("/usr/bin/spectacle"))
        {
            desktop.Ausgabe("spectacle", "--background", "--nonotify", "--fullscreen", "--output", Path.Combine(ziel, name + ".png"));
        }
    }
}
