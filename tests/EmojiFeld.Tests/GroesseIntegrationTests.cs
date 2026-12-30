using System.Diagnostics;
using System.Text.Json;
using EmojiFeld.Kern;
using Xunit.Abstractions;

namespace EmojiFeld.Tests;

/// <summary>Größe ändern im echten Dienst: Griff, Tasten, Mausrad, Neustart und das Zusammenspiel mit dem Verschieben.</summary>
[Trait("Ebene", "Integration")]
public sealed class GroesseIntegrationTests(ITestOutputHelper ausgabe)
{
    private const int TasteNull = 11;
    private const int TasteMinus = 12;
    private const int TasteGleich = 13; // US: „=“ und „+“

    private static readonly Feldmass Standard = new(44, new Rastermass(10, 6)) { Knoepfe = true, Griff = true };

    // Zwanzig verschiedene Zeichen unter „Zuletzt“: auch die Spalten jenseits der zehnten sind belegt.
    private static readonly string[] Viele =
        "😀 😃 😄 😁 😆 😅 😂 🙂 🙃 😉 🚀 🎯 🎉 ✅ ☕ 🌍 💡 📌 ⭐ 🔥".Split(' ');

    private static Feldmass Mass(int spalten = 10, int zeilen = 6, int zoom = 100) =>
        Standard with { Raster = new(spalten, zeilen), Zoom = zoom };

    [DesktopFact]
    public void Am_Griff_gezogen_wachsen_und_schrumpfen_Spalten_und_Zeilen_und_die_Maus_trifft()
    {
        using var desktop = new Testdesktop(Viele);
        var dialog = Dialog(desktop);
        Oeffne(desktop);

        // Schon während des Ziehens wächst das Feld, nicht erst beim Loslassen.
        var p = desktop.Panel();
        desktop.ZieheWege(p.X + p.Breite - 6, p.Y + p.Hoehe - 6, 3 * 44, 2 * 44, () => Erwarte(desktop, Mass(13, 8)));
        Erwarte(desktop, Mass(13, 8));
        Assert.Equal((13, 8), (Gemerkt(desktop, "spalten"), Gemerkt(desktop, "zeilen")));
        Schirmfoto(desktop, "gross");

        // Der dreizehnte Eintrag steht jetzt in der ersten Zeile.
        KlickeEintrag(desktop, Mass(13, 8), 12);
        Assert.True(desktop.Ist("offen"));

        Ziehe(desktop, -5 * 44, -4 * 44);
        Erwarte(desktop, Mass(8, 4));
        Assert.Equal((8, 4), (Gemerkt(desktop, "spalten"), Gemerkt(desktop, "zeilen")));
        Schirmfoto(desktop, "klein");
        Assert.True(desktop.Ist("flaeche") && desktop.Ist("offen"));

        desktop.Tippe(Tastencodes.Esc, Tastencodes.Enter);
        Assert.Equal(Viele[12], Testdesktop.Inhalt(dialog));
        desktop.Warte(() => !desktop.Ist("flaeche"), "Fläche bleibt", 3000);
    }

    [DesktopFact]
    public void Die_Groesse_uebersteht_den_Neustart_und_der_Doppelklick_entfernt_sie()
    {
        using var desktop = new Testdesktop(Viele);
        var dialog = Dialog(desktop);
        Oeffne(desktop);
        Ziehe(desktop, 2 * 44, -1 * 44);
        Strg(desktop, TasteGleich);
        Erwarte(desktop, Mass(12, 5, 110));
        var verlauf = File.ReadAllText(Path.Combine(desktop.Ordner, "state/emoji-feld/verlauf.json"));

        var alt = desktop.Stand().GetProperty("pid").GetInt32();
        using (var dienst = Process.GetProcessById(alt))
        {
            dienst.Kill();
        }

        desktop.Warte(() => desktop.Feld("stand") is var s && s.StartsWith('{')
            && desktop.Stand().GetProperty("pid").GetInt32() != alt, "kein Neustart", 15_000);
        dialog.Kill();
        Dialog(desktop);
        Oeffne(desktop);
        Erwarte(desktop, Mass(12, 5, 110));

        var p = desktop.Panel();
        desktop.Doppelklicke(p.X + p.Breite - 6, p.Y + p.Hoehe - 6);
        Erwarte(desktop, Standard);
        Assert.False(File.Exists(Datei(desktop)), "Standard entfernt das Gemerkte");
        Assert.Equal(verlauf, File.ReadAllText(Path.Combine(desktop.Ordner, "state/emoji-feld/verlauf.json")));
    }

    [DesktopFact]
    public void Strg_Plus_Minus_Null_und_Strg_Mausrad_zoomen_und_die_Maus_trifft_danach()
    {
        using var desktop = new Testdesktop(Viele);
        var dialog = Dialog(desktop);
        Oeffne(desktop);

        Strg(desktop, TasteGleich);
        Erwarte(desktop, Mass(zoom: 110));
        Strg(desktop, TasteMinus);
        Strg(desktop, TasteMinus);
        Erwarte(desktop, Mass(zoom: 90));
        Strg(desktop, Tastencodes.ZiffernblockPlus);
        Erwarte(desktop, Mass(zoom: 100));
        Assert.False(File.Exists(Datei(desktop)));

        // Mit gehaltenem Strg: fünf Rasten vom Körper weg.
        desktop.Druecke(Tastencodes.StrgLinks, true);
        var p = desktop.Panel();
        desktop.Rad(p.X + (p.Breite / 2), p.Y + (p.Hoehe / 2), -5);
        Thread.Sleep(600); // länger als die Frist des Tastenbilds, Strg noch gehalten
        Assert.False(desktop.Ist("tastenbild"), "beim Zoomen kein Tastenbild über dem Raster");
        desktop.Druecke(Tastencodes.StrgLinks, false);
        Erwarte(desktop, Mass(zoom: 150));
        Assert.Equal(150, Gemerkt(desktop, "zoom"));
        Schirmfoto(desktop, "zoom150");

        KlickeEintrag(desktop, Mass(zoom: 150), 3);
        Strg(desktop, TasteNull);
        Erwarte(desktop, Standard);
        Assert.False(File.Exists(Datei(desktop)));
        desktop.Tippe(Tastencodes.Esc, Tastencodes.Enter);

        Assert.Equal(Viele[3], Testdesktop.Inhalt(dialog));
    }

    [DesktopFact]
    public void Mit_deutscher_Belegung_gelten_Plus_und_Minus_nach_ihrer_Beschriftung()
    {
        using var desktop = new Testdesktop(Viele, belegung: "de");
        Dialog(desktop);
        Oeffne(desktop);

        Strg(desktop, 27); // +
        Erwarte(desktop, Mass(zoom: 110));
        Strg(desktop, 53); // -
        Erwarte(desktop, Standard);
    }

    [DesktopFact]
    public void Abgeschaltet_gibt_es_keinen_Griff_und_Strg_Minus_geht_ins_Programm()
    {
        using var desktop = new Testdesktop(Viele, konfiguration: "\"groesseAenderbar\": false, \"verschieben\": false");
        Dialog(desktop);
        Oeffne(desktop);

        Ziehe(desktop, 3 * 44, 2 * 44);
        Erwarte(desktop, Standard);
        desktop.Druecke(Tastencodes.StrgLinks, true);
        var p = desktop.Panel();
        desktop.Rad(p.X + (p.Breite / 2), p.Y + (p.Hoehe / 2), -3);
        desktop.Druecke(Tastencodes.StrgLinks, false);
        Erwarte(desktop, Standard);
        Strg(desktop, TasteMinus);

        Assert.False(desktop.Ist("offen"), "Strg+Minus gehört wieder dem Programm");
        Assert.False(File.Exists(Datei(desktop)));
    }

    // Die Grenze kommt aus der logischen Bildschirmgröße (xdg-output), die nur der echte Compositor nennt.
    [DesktopFact]
    public void Weit_ueber_den_Rand_gezogen_bleibt_das_Feld_auf_dem_Bildschirm()
    {
        using var desktop = new Testdesktop(Viele);
        Dialog(desktop);
        Oeffne(desktop);

        Ziehe(desktop, 3000, 3000);

        var panel = desktop.Panel();
        ausgabe.WriteLine($"Höchstmaß {panel}");
        Assert.InRange(panel.Breite, 1280 - 44, 1280);
        Assert.InRange(panel.Hoehe, 800 - 44, 800);
    }

    // Gegen ein Nachbild am frei gewordenen Rand: KWins Protokoll nennt die Putzfläche beim Namen.
    [DesktopFact]
    public void Nur_beim_Verkleinern_wird_der_Bildschirm_nachgeputzt()
    {
        using var desktop = new Testdesktop(Viele, waylandProtokoll: true);
        Dialog(desktop);
        Oeffne(desktop);
        int Putzflaechen() => desktop.Protokoll.Split('\n').Count(z => z.Contains("\"emoji-feld-nachbild\"", StringComparison.Ordinal));

        Strg(desktop, TasteGleich);
        Erwarte(desktop, Mass(zoom: 110));
        Thread.Sleep(300);
        Assert.Equal(0, Putzflaechen());

        Strg(desktop, TasteMinus);
        Erwarte(desktop, Standard);
        desktop.Warte(() => Putzflaechen() == 1, "nach dem Verkleinern wurde nicht geputzt", 3000);
        Assert.True(desktop.Ist("offen"));
    }

    // Ab Werk ist das Verschieben an: Reiter, Kopfleiste und Griff dürfen sich nicht in die Quere kommen.
    [DesktopFact]
    public void Reiter_Verschieben_und_Griff_kommen_sich_nicht_in_die_Quere()
    {
        using var desktop = new Testdesktop(Viele);
        var dialog = Dialog(desktop);
        Oeffne(desktop);
        Strg(desktop, TasteGleich);
        Strg(desktop, TasteGleich);
        var zoom = Mass(zoom: 120);
        Erwarte(desktop, zoom);

        // Ein Klick auf den Reiter „Emojis“ wechselt die Ansicht und verschiebt nichts.
        var p = desktop.Panel();
        var reiter = zoom.Raster.Spalten * zoom.Zelle / 5;
        desktop.Klicke(p.X + ((zoom.Rand + reiter + (reiter / 2)) * 1.2), p.Y + ((zoom.Rand + 15) * 1.2));
        Assert.Equal("Emojis", desktop.Stand().GetProperty("ansicht").GetString());
        Assert.False(desktop.Ist("frei"));

        // Ziehen am Griff ändert die Größe und verschiebt nichts.
        Ziehe(desktop, 2 * 52.8, 0);
        Erwarte(desktop, Mass(12, 6, 120));
        Assert.False(desktop.Ist("frei"));

        // Ziehen an der Kopfleiste (auch in ihrem vergrößerten unteren Teil) verschiebt und ändert die Größe nicht.
        p = desktop.Panel();
        var groesse = Mass(12, 6, 120).Aussen;
        desktop.Ziehe(p.X + 100, p.Y + 75, -150, -120);
        desktop.Warte(() => desktop.Ist("frei"), "Das Feld wurde nicht frei", 3000);
        var frei = Frei(desktop, groesse);
        Assert.InRange(frei.X - p.X, -152, -148);
        Assert.InRange(frei.Y - p.Y, -122, -118);

        // Auch am verschobenen Feld: größer und kleiner am Griff, die linke obere Ecke bleibt.
        desktop.ZieheWege(frei.X + frei.Breite - 6, frei.Y + frei.Hoehe - 6, -2 * 52.8, -1 * 52.8);
        var kleiner = Mass(10, 5, 120).Aussen;
        var danach = Frei(desktop, kleiner);
        ausgabe.WriteLine($"frei {frei} → {danach}");
        Assert.Equal((frei.X, frei.Y), (danach.X, danach.Y));
        Assert.True(desktop.Ist("frei") && desktop.Ist("offen"));
        Assert.Equal(5, Gemerkt(desktop, "zeilen")); // die Spalten sind wieder die der Konfiguration

        desktop.Tippe(Tastencodes.Esc, Tastencodes.Enter);
        Assert.Equal(string.Empty, Testdesktop.Inhalt(dialog));
    }

    private static Process Dialog(Testdesktop desktop) => desktop.MitTextfeld("kdialog", "--inputbox", "Probe");

    private static void Oeffne(Testdesktop desktop) => Assert.Equal("geoeffnet", desktop.Feld("umschalten"));

    private static void Strg(Testdesktop desktop, int code)
    {
        desktop.Druecke(Tastencodes.StrgLinks, true);
        desktop.Tippe(code);
        desktop.Druecke(Tastencodes.StrgLinks, false);
    }

    private static void Ziehe(Testdesktop desktop, double wegX, double wegY)
    {
        var p = desktop.Panel();
        desktop.ZieheWege(p.X + p.Breite - 6, p.Y + p.Hoehe - 6, wegX, wegY);
    }

    private void Erwarte(Testdesktop desktop, Feldmass mass)
    {
        var panel = desktop.Panel();
        ausgabe.WriteLine($"{mass.Raster.Spalten}×{mass.Raster.Zeilen} bei {mass.Zoom} %: {panel}");
        Assert.Equal((mass.Aussen.Breite, mass.Aussen.Hoehe), ((int)panel.Breite, (int)panel.Hoehe));
    }

    // Erste Zeile unter der ersten Überschrift.
    private static void KlickeEintrag(Testdesktop desktop, Feldmass mass, int spalte)
    {
        var panel = desktop.Panel();
        var faktor = mass.Zoom / 100.0;
        desktop.Klicke(
            panel.X + ((mass.Rand + (spalte * mass.Zelle) + 22) * faktor),
            panel.Y + ((mass.Rasterfeld.Y + 44) * faktor));
    }

    private static (double X, double Y, double Breite, double Hoehe) Frei(Testdesktop desktop, Abmessung groesse) =>
        desktop.Fenster($"!w.inputMethod && w.frameGeometry.width == {groesse.Breite} && w.frameGeometry.height == {groesse.Hoehe}");

    private static string Datei(Testdesktop desktop) => Path.Combine(desktop.Ordner, "state/emoji-feld/groesse.json");

    private static int Gemerkt(Testdesktop desktop, string name) =>
        JsonDocument.Parse(File.ReadAllText(Datei(desktop))).RootElement.GetProperty(name).GetInt32();

    private static void Schirmfoto(Testdesktop desktop, string name)
    {
        if (Environment.GetEnvironmentVariable("EF_BILDER") is { Length: > 0 } ziel && File.Exists("/usr/bin/spectacle"))
        {
            desktop.Ausgabe("spectacle", "--background", "--nonotify", "--fullscreen", "--output", Path.Combine(ziel, name + ".png"));
        }
    }
}
