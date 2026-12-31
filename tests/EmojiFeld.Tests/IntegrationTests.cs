using System.Diagnostics;
using System.Security.Cryptography;
using EmojiFeld.Kern;
using Xunit.Abstractions;

namespace EmojiFeld.Tests;

/// <summary>Der echte Dienst im verschachtelten KWin, Tasten und Maus über KWins Test-Eingabe.</summary>
[Trait("Ebene", "Integration")]
public sealed class IntegrationTests(ITestOutputHelper ausgabe)
{
    private const int TasteA = 30;
    private const int TasteD = 32;
    private const int Komma = 51;
    private const string Familie = "👨‍👩‍👧";
    private static readonly string[] DreiEmojis = ["🚀", "🎯", Familie];
    private static readonly Feldmass Mass = new(44, new Rastermass(10, 6));

    [DesktopFact]
    public void Qt_Textfeld_bekommt_genau_die_gewaehlten_Emojis_und_das_Zeichen()
    {
        using var desktop = new Testdesktop(DreiEmojis);
        var dialog = desktop.MitTextfeld("kdialog", "--inputbox", "Probe");

        Assert.Equal("geoeffnet", desktop.Feld("umschalten"));
        Assert.Equal("Senke", desktop.Stand().GetProperty("ansicht").GetString());
        desktop.Tippe(Tastencodes.Enter, Tastencodes.Rechts, Tastencodes.Enter);
        Assert.True(desktop.Ist("offen"));
        desktop.Tippe(Komma);
        Assert.False(desktop.Ist("offen"));
        desktop.Tippe(Tastencodes.Enter);

        Assert.Equal("🚀🎯,", Testdesktop.Inhalt(dialog));
    }

    [DesktopFact]
    public void Suche_mit_deutscher_Belegung_und_eigenem_Namen()
    {
        using var desktop = new Testdesktop(DreiEmojis, belegung: "de");
        var dialog = desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        Oeffne(desktop);

        desktop.Tippe(37, 40, 31, 18); // k ä s e
        Assert.Equal("Suche", desktop.Stand().GetProperty("ansicht").GetString());
        Schirmfoto(desktop, "EMOJI_FELD_SCHIRMFOTO_SUCHE");
        desktop.Tippe(Tastencodes.Enter);
        desktop.Tippe(Tastencodes.Ruecktaste, Tastencodes.Ruecktaste, Tastencodes.Ruecktaste, Tastencodes.Ruecktaste);
        Assert.Equal("Senke", desktop.Stand().GetProperty("ansicht").GetString());
        desktop.Tippe(47, 24, 38, 38, 20, 19, 18, 33, 33, 18, 19, Tastencodes.Enter); // volltreffer
        desktop.Tippe(Tastencodes.Leertaste);
        Assert.False(desktop.Ist("offen"));
        desktop.Tippe(Tastencodes.Enter);

        Assert.Equal("🧀🎯", Testdesktop.Inhalt(dialog));
    }

    [DesktopFact]
    public void Hautton_waehlen_und_merken()
    {
        using var desktop = new Testdesktop(["👍"]);
        var dialog = desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        Oeffne(desktop);

        desktop.Druecke(Tastencodes.UmschaltLinks, true);
        desktop.Tippe(Tastencodes.Enter);
        desktop.Druecke(Tastencodes.UmschaltLinks, false);
        Assert.Equal("Toene", desktop.Stand().GetProperty("ansicht").GetString());
        desktop.Tippe(Tastencodes.Rechts, Tastencodes.Rechts, Tastencodes.Rechts, Tastencodes.Enter);
        Assert.Equal("Senke", desktop.Stand().GetProperty("ansicht").GetString());
        desktop.Tippe(Tastencodes.Enter, Tastencodes.Esc, Tastencodes.Enter);

        Assert.Equal("👍🏽👍🏽", Testdesktop.Inhalt(dialog));
    }

    // Deutsche Belegung: Umschalt+1 = „!“, Umschalt+7 = „/“, AltGr+Q = „@“.
    [DesktopTheory]
    [InlineData("kdialog")]
    [InlineData("zenity")]
    [InlineData("konsole")]
    public void Was_das_Feld_schliesst_kommt_an_auch_mit_Umschalt_und_AltGr(string programm)
    {
        using var desktop = new Testdesktop(DreiEmojis, belegung: "de");
        var ziel = Path.Combine(desktop.Ordner, "konsole.txt");
        var fenster = programm switch
        {
            "kdialog" => desktop.MitTextfeld("kdialog", "--inputbox", "Probe"),
            "zenity" => desktop.MitTextfeld("zenity", "--entry", "--text=Probe"),
            _ => desktop.MitTextfeld("konsole", "--separate", "--nofork", "-e", "sh", "-c", $"cat > '{ziel}'"),
        };

        void Mit(int haltetaste, int code)
        {
            desktop.Druecke(haltetaste, true);
            desktop.Tippe(code);
            desktop.Druecke(haltetaste, false);
        }

        void Offen(Action tippe)
        {
            Assert.Equal("geoeffnet", desktop.Feld("umschalten"));
            tippe();
            Thread.Sleep(200);
        }

        desktop.Tippe(TasteA);
        Offen(() => desktop.Tippe(Tastencodes.Leertaste));
        Offen(() => Mit(Tastencodes.UmschaltLinks, 2));
        Offen(() => Mit(Tastencodes.AltGr, 16));
        Offen(() => desktop.Tippe(Tastencodes.Ruecktaste)); // nimmt das „@“ wieder weg
        Offen(() => desktop.Tippe(37, Tastencodes.Leertaste)); // aus der Suche
        Offen(() => { desktop.Tippe(37); Mit(Tastencodes.UmschaltLinks, 8); });
        Offen(() => desktop.Tippe(Tastencodes.Esc)); // bleibt verschluckt
        desktop.Tippe(21); // „z“: hängt keine Umschalt- oder AltGr-Taste, kommt es klein an

        desktop.Tippe(Tastencodes.Enter);

        if (programm == "konsole")
        {
            Mit(Tastencodes.StrgLinks, TasteD);
            Assert.True(fenster.WaitForExit(10_000), "Konsole hat Strg+D nicht bekommen");
            Assert.Equal("a ! /z", File.ReadAllText(ziel).Trim());
        }
        else
        {
            Assert.Equal("a ! /z", Testdesktop.Inhalt(fenster));
        }
    }

    [DesktopFact]
    public void Im_Durchreich_Modus_geht_ein_Buchstabe_ins_Programm()
    {
        using var desktop = new Testdesktop(DreiEmojis, konfiguration: "\"tippen\": \"durchreichen\"");
        var dialog = desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        Oeffne(desktop);

        desktop.Tippe(Tastencodes.Enter, TasteA);
        Assert.False(desktop.Ist("offen"));
        desktop.Tippe(Tastencodes.Enter);

        Assert.Equal("🚀a", Testdesktop.Inhalt(dialog));
    }

    [DesktopFact]
    public void Gtk_Feld_bekommt_drei_Emojis_in_Reihenfolge()
    {
        using var desktop = new Testdesktop(DreiEmojis);
        var dialog = desktop.MitTextfeld("zenity", "--entry", "--text=Probe");

        Assert.Equal("geoeffnet", desktop.Feld("umschalten"));
        desktop.Tippe(Tastencodes.Enter, Tastencodes.Rechts, Tastencodes.Enter, Tastencodes.Rechts, Tastencodes.Enter);
        Assert.True(desktop.Ist("offen"));
        desktop.Tippe(Tastencodes.Esc, Tastencodes.Enter);

        Assert.Equal("🚀🎯" + Familie, Testdesktop.Inhalt(dialog));
    }

    [DesktopFact]
    public void Im_Editor_Kate_kommt_das_Emoji_in_die_Datei()
    {
        using var desktop = new Testdesktop(DreiEmojis);
        var ziel = Path.Combine(desktop.Ordner, "notiz.txt");
        File.WriteAllText(ziel, string.Empty);
        var kate = desktop.MitTextfeld("kate", "--new", "--block", ziel);

        Assert.Equal("geoeffnet", desktop.Feld("umschalten"));
        desktop.Tippe(Tastencodes.Enter, Tastencodes.Esc);
        desktop.Druecke(Tastencodes.StrgLinks, true);
        desktop.Tippe(31); // S: speichern
        desktop.Tippe(16); // Q: beenden
        desktop.Druecke(Tastencodes.StrgLinks, false);

        Assert.True(kate.WaitForExit(15_000), "Kate hat Strg+Q nicht bekommen");
        Assert.Equal("🚀", File.ReadAllText(ziel).Trim());
    }

    [DesktopFact]
    public void Feld_ist_schnell_da_Umschalt_haelt_es_offen_und_Esc_bleibt_im_Feld()
    {
        using var desktop = new Testdesktop(DreiEmojis);
        var dialog = desktop.MitTextfeld("kdialog", "--inputbox", "Probe");

        var erstes = Oeffne(desktop);
        Assert.Equal("geschlossen", desktop.Feld("umschalten"));
        var erneut = Oeffne(desktop);
        ausgabe.WriteLine($"umschalten bis Bild: erstes Mal {erstes} ms, erneut {erneut} ms");
        Assert.InRange(erstes, 0, 100);
        Assert.InRange(erneut, 0, 100);
        Schirmfoto(desktop, "EMOJI_FELD_SCHIRMFOTO");
        var speicher = File.ReadLines($"/proc/{desktop.Stand().GetProperty("pid").GetInt32()}/status")
            .First(z => z.StartsWith("VmRSS:", StringComparison.Ordinal));
        ausgabe.WriteLine($"Dienst bei offenem Feld: {speicher}");

        desktop.Tippe(Tastencodes.UmschaltLinks);
        Assert.True(desktop.Ist("offen"));
        desktop.Tippe(Tastencodes.Rechts, Tastencodes.Rechts, Tastencodes.Enter, Tastencodes.Esc);
        Assert.False(desktop.Ist("offen"));
        desktop.Tippe(TasteA, Tastencodes.Enter);

        // Esc hat den Dialog nicht abgebrochen, „a“ kommt klein an: keine Umschalttaste hängt.
        Assert.Equal(Familie + "a", Testdesktop.Inhalt(dialog));
    }

    [DesktopFact]
    public void Pfeile_wiederholen_und_die_Maus_setzt_ein_und_heftet_an()
    {
        using var desktop = new Testdesktop(DreiEmojis);
        var dialog = desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        Oeffne(desktop);

        desktop.Druecke(Tastencodes.StrgLinks, true);
        desktop.Tippe(Tastencodes.Tab); // Emojis
        desktop.Druecke(Tastencodes.StrgLinks, false);
        desktop.Druecke(Tastencodes.Rechts, true);
        Thread.Sleep(900);
        desktop.Druecke(Tastencodes.Rechts, false);
        var nach = desktop.Stand().GetProperty("index").GetInt32();
        ausgabe.WriteLine($"gehaltene Pfeiltaste 0,9 s: Index {nach}");
        Assert.InRange(nach, 5, 40);

        var panel = desktop.Panel();
        Assert.Equal((Mass.Breite, Mass.Hoehe), ((int)panel.Breite, (int)panel.Hoehe));
        desktop.Klicke(panel.X + Mass.Rand + 20, panel.Y + Mass.Rand + 10); // Reiter „Start“
        Assert.Equal("Senke", desktop.Stand().GetProperty("ansicht").GetString());

        // Erste Zeile unter der Überschrift „Zuletzt“. Nach dem Einsetzen setzt KWin das Feld neu an den
        // Textcursor, darum wird die Lage vor jedem Klick erfragt.
        KlickeEintrag(desktop, 1); // 🎯 einsetzen: es bleibt, wo es ist
        KlickeEintrag(desktop, 0, rechts: true);
        Assert.True(desktop.Ist("offen"), "Klick im Feld darf es nicht schließen");
        Assert.Equal("🚀", desktop.Verlauf().GetProperty("favoriten")[0].GetString());
        desktop.Tippe(Tastencodes.Esc, Tastencodes.Enter);

        Assert.Equal("🎯", Testdesktop.Inhalt(dialog));
    }

    [DesktopFact]
    public void In_der_Konsole_kommt_ein_zusammengesetztes_Emoji_an()
    {
        using var desktop = new Testdesktop([Familie]);
        var ziel = Path.Combine(desktop.Ordner, "konsole.txt");
        var konsole = desktop.MitTextfeld("konsole", "--separate", "--nofork", "-e", "sh", "-c", $"cat > '{ziel}'");

        Assert.Equal("geoeffnet", desktop.Feld("umschalten"));
        desktop.Tippe(Tastencodes.Enter, Tastencodes.Esc, Tastencodes.Enter);
        desktop.Druecke(Tastencodes.StrgLinks, true);
        desktop.Tippe(TasteD);
        desktop.Druecke(Tastencodes.StrgLinks, false);

        Assert.True(konsole.WaitForExit(10_000), "Konsole hat Strg+D nicht bekommen");
        Assert.Equal(Familie, File.ReadAllText(ziel).Trim());
    }

    [DesktopFact]
    public void Im_Passwortfeld_oeffnet_nichts_und_nichts_wird_gegriffen()
    {
        using var desktop = new Testdesktop(DreiEmojis);
        var dialog = desktop.MitTextfeld("kdialog", "--password", "Probe");

        Assert.Equal("passwortfeld", desktop.Feld("umschalten"));
        var stand = desktop.Stand();
        Assert.False(stand.GetProperty("offen").GetBoolean());
        Assert.False(stand.GetProperty("griff").GetBoolean());
        desktop.Tippe(TasteA, Tastencodes.Enter);

        Assert.Equal("a", Testdesktop.Inhalt(dialog));
        Assert.False(File.Exists(desktop.Marke), "Im Passwortfeld startet auch kein Ersatz");
    }

    [DesktopFact]
    public void Ohne_Textfeld_startet_die_Ersatzauswahl()
    {
        using var desktop = new Testdesktop();
        desktop.Starte("kdialog", "xcb", "--inputbox", "X11");
        Thread.Sleep(2000);

        Assert.False(desktop.Ist("textfeld"));
        Assert.Equal("ersatz", desktop.Feld("umschalten"));
        desktop.Warte(() => File.Exists(desktop.Marke), "Ersatzbefehl lief nicht", 5000);
    }

    [DesktopFact]
    public void Nach_Abschuss_des_Dienstes_geht_das_Tippen_weiter()
    {
        using var desktop = new Testdesktop(DreiEmojis);
        var dialog = desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        Oeffne(desktop);

        // Die Nummer nennt der Dienst dieses Test-Desktops selbst.
        using (var dienst = Process.GetProcessById(desktop.Stand().GetProperty("pid").GetInt32()))
        {
            dienst.Kill();
        }

        Thread.Sleep(2000);
        desktop.Tippe(TasteA, Tastencodes.Enter);

        Assert.Equal("a", Testdesktop.Inhalt(dialog));
    }

    [DesktopFact]
    public void Bei_doppelter_Skalierung_bleibt_das_Feld_logisch_gleich_gross()
    {
        using var desktop = new Testdesktop(DreiEmojis, skalierung: 2);
        var dialog = desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        var erstes = Oeffne(desktop);
        ausgabe.WriteLine($"Skalierung 2: umschalten bis Bild {erstes} ms");

        var panel = desktop.Panel();
        Assert.Equal((Mass.Breite, Mass.Hoehe), ((int)panel.Breite, (int)panel.Hoehe));
        desktop.Tippe(Tastencodes.Enter, Tastencodes.Esc, Tastencodes.Enter);

        Assert.Equal("🚀", Testdesktop.Inhalt(dialog));
    }

    [DesktopFact]
    public void Nach_dem_Schliessen_liegt_nichts_mehr_auf_dem_Bildschirm()
    {
        using var desktop = new Testdesktop(DreiEmojis);
        var dialog = desktop.MitTextfeld("kdialog", "--inputbox", "Probe");

        foreach (var art in new[] { "bildschirm", "puffer", "aus" })
        {
            Assert.Equal("nachbild " + art, desktop.Feld("nachbild " + art));
            Oeffne(desktop);
            Assert.True(desktop.Ist("flaeche"));
            Assert.Equal("geschlossen", desktop.Feld("umschalten"));
            desktop.Warte(() => !desktop.Ist("flaeche"), $"Fläche bleibt ({art})", 3000);
        }

        // Zu und sofort wieder auf: das verspätete Verbergen darf das neue Feld nicht entfernen.
        Assert.Equal("nachbild bildschirm", desktop.Feld("nachbild bildschirm"));
        Oeffne(desktop);
        desktop.Feld("umschalten");
        Oeffne(desktop);
        Thread.Sleep(500);
        Assert.True(desktop.Ist("flaeche") && desktop.Ist("offen"));

        // Die Putzfläche nimmt weder Fokus noch Tasten: danach kommt alles im Feld an.
        desktop.Tippe(Tastencodes.Enter, Tastencodes.Esc, TasteA, Tastencodes.Enter);
        Assert.Equal("🚀a", Testdesktop.Inhalt(dialog));
    }

    [DesktopFact]
    public void Ziehen_an_der_Kopfleiste_verschiebt_das_Feld_und_es_bleibt_bedienbar()
    {
        using var desktop = new Testdesktop(DreiEmojis); // ab Werk an
        var dialog = desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        Oeffne(desktop);
        var vorher = desktop.Panel();

        // Gegriffen wird auf dem Reiter „Start“: ziehen darf dabei nicht als Klick gelten.
        desktop.Ziehe(vorher.X + 100, vorher.Y + 20, -250, -150);
        desktop.Warte(() => desktop.Ist("frei"), "Das Feld wurde nicht frei", 3000);
        var frei = FreiesFeld(desktop);
        ausgabe.WriteLine($"Panel {vorher.X}/{vorher.Y} → frei {frei.X}/{frei.Y}");
        Assert.InRange(frei.X - vorher.X, -252, -248);
        Assert.InRange(frei.Y - vorher.Y, -152, -148);

        desktop.Ziehe(frei.X + 100, frei.Y + 20, 60, 40);
        var weiter = FreiesFeld(desktop);
        ausgabe.WriteLine($"weitergezogen {weiter.X}/{weiter.Y}");
        Assert.InRange(weiter.X - frei.X, 45, 62);
        Assert.InRange(weiter.Y - frei.Y, 30, 42);

        // Im verschobenen Feld: Eintrag anklicken, dann den Reiter „Emojis“.
        desktop.Klicke(weiter.X + Mass.Rand + 22 + 44, weiter.Y + Mass.Rasterfeld.Y + 44);
        Assert.True(desktop.Ist("offen"), "Klick ins verschobene Feld darf es nicht schließen");
        desktop.Klicke(weiter.X + Mass.Rand + 110 + 40, weiter.Y + Mass.Rand + 12);
        Assert.Equal("Emojis", desktop.Stand().GetProperty("ansicht").GetString());

        desktop.Tippe(Tastencodes.Esc);
        desktop.Warte(() => !desktop.Ist("flaeche"), "Fläche bleibt", 3000);
        Oeffne(desktop);
        Assert.False(desktop.Ist("frei")); // wieder am Textcursor
        desktop.Tippe(Tastencodes.Esc, Tastencodes.Enter);

        Assert.Equal("🎯", Testdesktop.Inhalt(dialog));
    }

    // Das Panel am Textcursor kann nicht wandern: beim ersten Zug läuft darum sein Bild mit.
    [SchirmfotoFact]
    public void Schon_beim_ersten_Zug_ist_zu_sehen_wohin_das_Feld_wandert()
    {
        using var desktop = new Testdesktop(DreiEmojis);
        desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        Oeffne(desktop);
        var p = desktop.Panel();
        var datei = Path.Combine(desktop.Ordner, "schirm.png");

        SkiaSharp.SKColor Punkt(double x, double y)
        {
            File.Delete(datei);
            desktop.Ausgabe("spectacle", "--background", "--nonotify", "--fullscreen", "--output", datei);
            desktop.Warte(() => File.Exists(datei) && new FileInfo(datei).Length > 0, "kein Bildschirmfoto", 5000);
            using var bild = SkiaSharp.SKBitmap.Decode(datei);
            return bild.GetPixel((int)x, (int)y);
        }

        var grund = Punkt(p.X + 3, p.Y + 200); // der linke Rand des Feldes
        desktop.Maus(p.X + 100, p.Y + 20);
        desktop.Maustaste(true);

        foreach (var schritt in new[] { 1, 2 })
        {
            desktop.Maus(p.X + 100 - (schritt * 120), p.Y + 20 - (schritt * 80));
        }

        Thread.Sleep(300);
        Assert.Equal(grund, Punkt(p.X - 240 + 3, p.Y - 160 + 200)); // dorthin ist es schon gewandert
        Assert.NotEqual(grund, Punkt(p.X + p.Breite - 20, p.Y + p.Hoehe - 30)); // die alte Stelle ist frei
        desktop.Maustaste(false);

        desktop.Warte(() => desktop.Ist("frei"), "Das Feld wurde nicht frei", 3000);
        var frei = FreiesFeld(desktop);
        Assert.InRange(frei.X - p.X, -242, -238);
        Assert.InRange(frei.Y - p.Y, -162, -158);
    }

    [DesktopFact]
    public void Ohne_verschieben_haengt_das_Feld_am_Textcursor_laeuft_mit_und_laesst_sich_nicht_ziehen()
    {
        using var desktop = new Testdesktop(DreiEmojis, konfiguration: "\"verschieben\": false");
        var dialog = desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        Oeffne(desktop);
        var vorher = desktop.Panel();

        desktop.Ziehe(vorher.X + 40, vorher.Y + 20, -250, -150); // auf dem Reiter „Start“
        Assert.False(desktop.Ist("frei"));
        Assert.Equal(vorher, desktop.Panel());

        desktop.Tippe(Tastencodes.Enter, Tastencodes.Enter);
        var danach = desktop.Panel();
        ausgabe.WriteLine($"mitgelaufen: {vorher.X}/{vorher.Y} → {danach.X}/{danach.Y}");
        Assert.NotEqual((vorher.X, vorher.Y), (danach.X, danach.Y));
        desktop.Tippe(Tastencodes.Esc, Tastencodes.Enter);

        Assert.Equal("🚀🚀", Testdesktop.Inhalt(dialog));
    }

    [EinbauFact]
    public void Einbau_uebernimmt_Win_Punkt_und_der_Rueckweg_gibt_ihn_zurueck()
    {
        using var desktop = new Testdesktop(DreiEmojis, einbau: true);
        var skript = Path.Combine(Quelle(), "einbau.sh");
        var dateien = Path.GetDirectoryName(Testdesktop.Dienstdatei)!;
        const int Meta = 125;

        void WinPunkt()
        {
            desktop.Druecke(Meta, true);
            desktop.Tippe(Tastencodes.Punkt);
            desktop.Druecke(Meta, false);
            Thread.Sleep(800);
        }

        ausgabe.WriteLine(desktop.Skript(skript, "einbauen", dateien));
        Assert.StartsWith("org.kde.plasma.emojier.desktop", File.ReadAllLines(desktop.Merker)[1]);
        var dialog = desktop.MitTextfeld("kdialog", "--inputbox", "Probe");

        // Win+. öffnet über den Kurzbefehl, und schließt auch bei aktivem Tastengriff wieder.
        WinPunkt();
        Assert.True(desktop.Ist("offen"), "Win+. öffnet nicht");
        WinPunkt();
        Assert.False(desktop.Ist("offen"), "Win+. schließt nicht");
        WinPunkt();
        desktop.Tippe(Tastencodes.Enter, Tastencodes.Esc, Tastencodes.Enter);
        Assert.Equal("🚀", Testdesktop.Inhalt(dialog));

        // Erneut einbauen (Update) behält den ursprünglich gemerkten Stand; danach läuft ein neuer Dienst.
        var vorUpdate = Pid(desktop);
        desktop.Skript(skript, "einbauen", dateien);
        Assert.StartsWith("org.kde.plasma.emojier.desktop", File.ReadAllLines(desktop.Merker)[1]);
        Assert.NotEqual(vorUpdate, Pid(desktop));
        Assert.Equal(EingebauteDatei(desktop), Programm(Pid(desktop)));

        ausgabe.WriteLine(desktop.Skript(skript, "zurueck"));
        Assert.Contains("org.kde.plasma.emojier.desktop", desktop.Ausgabe(
            "qdbus6", "org.kde.kglobalaccel", "/kglobalaccel", "org.kde.KGlobalAccel.action", "268435502"));
        Assert.DoesNotContain("emoji-feld", desktop.Ausgabe("kreadconfig6", "--file", "kwinrc", "--group", "Wayland", "--key", "InputMethod"));
        desktop.Warte(() => !desktop.Feld("stand").StartsWith('{'), "Der Dienst läuft noch", 5000);
    }

    [EinbauFact]
    public void Ablaeufe_haben_nach_dem_Einbau_ihren_eigenen_Dateityp_und_nach_dem_Rueckweg_nicht_mehr()
    {
        const string Typ = "text/x-emoji-feld-ablauf";
        using var desktop = new Testdesktop(einbau: true);
        var skript = Path.Combine(Quelle(), "einbau.sh");
        var dateien = Path.GetDirectoryName(Testdesktop.Dienstdatei)!;
        var ablauf = Path.Combine(desktop.Heim, "formular.ablauf");
        File.WriteAllText(ablauf, "=== Formular\ntext \"x\"\n"); // die erste Zeile sieht wie ein Patch aus
        string Gio() => desktop.Ausgabe("gio", "info", "-a", "standard::content-type", ablauf)
            .Split('\n').Single(z => z.Contains("standard::content-type:", StringComparison.Ordinal)).Split(": ")[^1].Trim();
        Assert.NotEqual(Typ, Gio());

        // Ohne funktionierendes update-mime-database: ein Hinweis, kein Abbruch.
        var ohne = Path.Combine(desktop.Ordner, "ohne-mime.sh");
        File.WriteAllText(ohne, "update-mime-database() { return 1; }\nsource \"$1\" \"${@:2}\"\n");
        var (endwert, ausgabe, fehler) = desktop.Versuche(ohne, skript, "einbauen", dateien);
        Assert.True(endwert == 0, fehler);
        Assert.Contains("Hinweis: update-mime-database ist gescheitert", ausgabe);

        desktop.Skript(skript, "einbauen", dateien);

        Assert.Equal(Typ, Gio());
        Assert.Equal(Typ, desktop.Ausgabe("xdg-mime", "query", "filetype", ablauf));
        Assert.Contains($"{Typ} text/markdown", File.ReadAllLines(Path.Combine(desktop.Ordner, "data/mime/subclasses")));

        desktop.Skript(skript, "zurueck");

        Assert.NotEqual(Typ, Gio());
        Assert.NotEqual(Typ, desktop.Ausgabe("xdg-mime", "query", "filetype", ablauf));
        Assert.False(File.Exists(Path.Combine(desktop.Ordner, "data/mime/packages/emoji-feld-ablauf.xml")));
    }

    [EinbauFact]
    public void Ein_Update_gilt_erst_wenn_ein_neuer_Dienst_aus_der_neuen_Datei_antwortet()
    {
        using var desktop = new Testdesktop(einbau: true);
        var skript = Path.Combine(Quelle(), "einbau.sh");
        var dateien = Path.GetDirectoryName(Testdesktop.Dienstdatei)!;
        desktop.Skript(skript, "einbauen", dateien);
        var alt = Pid(desktop);

        // Alle drei Anläufe (je Abwählen und Wählen) verschluckt: der alte Dienst antwortet weiter.
        var (endwert, _, fehler) = desktop.Versuche(desktop.VerschluckteWahl(6), skript, "einbauen", dateien);

        Assert.Equal(1, endwert);
        Assert.Contains("Es läuft noch die alte Fassung", fehler);
        Assert.Contains("Nächster Schritt", fehler);
        Assert.Equal(alt, Pid(desktop));
        Assert.NotEqual(EingebauteDatei(desktop), Programm(alt));

        // Nur der erste Anlauf verschluckt: der zweite startet den neuen Dienst.
        var (zweiter, _, meldung) = desktop.Versuche(desktop.VerschluckteWahl(2), skript, "einbauen", dateien);

        Assert.True(zweiter == 0, meldung);
        Assert.NotEqual(alt, Pid(desktop));
        Assert.Equal(EingebauteDatei(desktop), Programm(Pid(desktop)));
    }

    [EinbauFact]
    public void Scheitert_eine_Kopie_beim_Update_bleiben_alle_Programmdateien_die_alten()
    {
        string[] namen = ["libSkiaSharp.so", "libHarfBuzzSharp.so", "emoji-feld"];
        using var desktop = new Testdesktop(einbau: true);
        var skript = Path.Combine(Quelle(), "einbau.sh");
        var dateien = Path.GetDirectoryName(Testdesktop.Dienstdatei)!;
        desktop.Skript(skript, "einbauen", dateien);
        var ziel = Path.GetDirectoryName(EingebauteDatei(desktop))!;
        byte[][] Stand() => [.. namen.Select(n => SHA256.HashData(File.ReadAllBytes(Path.Combine(ziel, n))))];
        var alt = Stand();
        var pid = Pid(desktop);

        // Eine „neue Fassung“, deren Dateien sich von den eingebauten unterscheiden; die dritte Kopie bricht halb ab.
        var neu = Directory.CreateDirectory(Path.Combine(desktop.Ordner, "neue-fassung")).FullName;
        foreach (var name in namen)
        {
            File.WriteAllText(Path.Combine(neu, name), "neu");
        }

        var voll = Path.Combine(desktop.Ordner, "platte-voll.sh");
        File.WriteAllText(voll, """
            install() {
              case "${@: -1}" in
                */emoji-feld.neu) printf halb >"${@: -1}"; return 1 ;;
              esac
              command install "$@"
            }
            source "$1" "${@:2}"

            """.ReplaceLineEndings("\n"));

        var (endwert, _, fehler) = desktop.Versuche(voll, skript, "einbauen", neu);

        Assert.Equal(1, endwert);
        Assert.Equal(alt, Stand());
        Assert.Empty(Directory.GetFiles(ziel, "*.neu"));
        Assert.Contains("nichts geändert", fehler);
        Assert.DoesNotContain("Rückweg", fehler); // „zurueck“ nähme hier den heilen Einbau zurück
        Assert.Equal(pid, Pid(desktop));

        // Reste eines abgerissenen Laufs stören den nächsten nicht.
        foreach (var name in namen)
        {
            File.WriteAllText(Path.Combine(ziel, name + ".neu"), "halb");
        }

        desktop.Skript(skript, "einbauen", dateien);

        Assert.Equal(alt, Stand());
        Assert.Empty(Directory.GetFiles(ziel, "*.neu"));
    }

    [DesktopFact]
    public void Zurueck_ohne_Merkdatei_nimmt_nur_die_eigene_Eingabemethode_zurueck()
    {
        using var desktop = new Testdesktop(einbau: true);
        var skript = Path.Combine(Quelle(), "einbau.sh");
        string[] wahl = ["--file", "kwinrc", "--group", "Wayland", "--key", "InputMethod"];
        const string Fremde = "/usr/share/applications/fremde-eingabemethode.desktop";
        desktop.Ausgabe("kwriteconfig6", [.. wahl, Fremde]);

        desktop.Skript(skript, "zurueck");

        Assert.Equal(Fremde, desktop.Ausgabe("kreadconfig6", wahl));

        desktop.Ausgabe("kwriteconfig6", [.. wahl, Path.Combine(desktop.Ordner, "data/applications/emoji-feld.desktop")]);
        desktop.Skript(skript, "zurueck");

        Assert.Equal(string.Empty, desktop.Ausgabe("kreadconfig6", wahl));
    }

    [DesktopTheory]
    [InlineData("Taste")]
    [InlineData("Schliessen")]
    public void Ein_abgeschalteter_Bildschirm_unter_dem_verschobenen_Feld_beendet_den_Dienst_nicht(string danach)
    {
        using var desktop = new Testdesktop(DreiEmojis, ausgaenge: 2);
        var dialog = desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        var ausgang = desktop.Fenster("String(w.resourceClass).indexOf('kdialog') >= 0").X < 1280 ? 0 : 1;
        Oeffne(desktop);
        Verschiebe(desktop);
        var pid = Pid(desktop);

        desktop.Ausgang(ausgang, an: false);

        desktop.Warte(() => !desktop.Ist("frei"), "Die freie Fläche bleibt", 3000);
        Assert.Equal(pid, Pid(desktop));
        Assert.True(desktop.Ist("offen") && desktop.Ist("flaeche"));
        desktop.Panel(); // das Feld liegt wieder am Textcursor
        Schirmfoto(desktop, "EMOJI_FELD_SCHIRMFOTO_AUSGANG");

        if (danach == "Schliessen")
        {
            Assert.Equal("geschlossen", desktop.Feld("umschalten"));
            Oeffne(desktop);
        }

        desktop.Tippe(Tastencodes.Rechts, Tastencodes.Enter, Tastencodes.Esc);

        // Wieder angeschaltet: derselbe Dienst, und das Verschieben geht.
        desktop.Ausgang(ausgang, an: true);
        Oeffne(desktop);
        Verschiebe(desktop);
        desktop.Tippe(Tastencodes.Esc, Tastencodes.Enter);

        Assert.Equal(pid, Pid(desktop));
        Assert.Equal("🎯", Testdesktop.Inhalt(dialog));
    }

    [DesktopFact]
    public void Nach_Aus_und_An_jedes_Bildschirms_laesst_sich_das_Feld_weiter_verschieben()
    {
        using var desktop = new Testdesktop(DreiEmojis, ausgaenge: 2);
        var pid = Pid(desktop);

        // Danach besteht keiner der beim Start gebundenen Ausgänge mehr.
        foreach (var ausgang in new[] { 0, 1 })
        {
            desktop.Ausgang(ausgang, an: false);
            desktop.Ausgang(ausgang, an: true);
        }

        var dialog = desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        Oeffne(desktop);
        var panel = desktop.Panel();
        Verschiebe(desktop);
        var frei = FreiesFeld(desktop);
        Assert.InRange(frei.X - panel.X, -82, -78);
        Assert.InRange(frei.Y - panel.Y, -62, -58);
        desktop.Tippe(Tastencodes.Enter, Tastencodes.Esc, Tastencodes.Enter);

        Assert.Equal(pid, Pid(desktop));
        Assert.Equal("🚀", Testdesktop.Inhalt(dialog));
    }

    // Zieht das Feld an der Kopfleiste ein Stück nach oben links (nach unten begrenzt es der Rand) und wartet, bis es
    // frei steht.
    private static void Verschiebe(Testdesktop desktop)
    {
        var panel = desktop.Panel();
        desktop.Ziehe(panel.X + 100, panel.Y + 20, -80, -60);
        desktop.Warte(() => desktop.Ist("frei"), "Das Feld wurde nicht frei", 3000);
    }

    private static int Pid(Testdesktop desktop) => desktop.Stand().GetProperty("pid").GetInt32();

    private static string EingebauteDatei(Testdesktop desktop) =>
        Path.Combine(desktop.Heim, ".local/lib/emoji-feld/emoji-feld");

    // Die Datei, aus der der Prozess läuft; nach einem Ersetzen endet sie auf „(deleted)“.
    private static string? Programm(int pid) => new FileInfo($"/proc/{pid}/exe").LinkTarget;

    private static string Quelle([System.Runtime.CompilerServices.CallerFilePath] string hier = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(hier)!, "..", ".."));

    private static (double X, double Y, double Breite, double Hoehe) FreiesFeld(Testdesktop desktop) =>
        desktop.Fenster($"!w.inputMethod && w.frameGeometry.width == {Mass.Breite} && w.frameGeometry.height == {Mass.Hoehe}");

    private static void KlickeEintrag(Testdesktop desktop, int spalte, bool rechts = false)
    {
        var panel = desktop.Panel();
        desktop.Klicke(panel.X + Mass.Rand + 22 + (spalte * 44), panel.Y + Mass.Rasterfeld.Y + 44, rechts);
    }

    private static double Oeffne(Testdesktop desktop)
    {
        Assert.Equal("geoeffnet", desktop.Feld("umschalten"));
        double? zeit = null;
        desktop.Warte(() =>
        {
            var wert = desktop.Stand().GetProperty("oeffnungMs");
            zeit = wert.ValueKind == System.Text.Json.JsonValueKind.Number ? wert.GetDouble() : null;
            return zeit is not null;
        }, "Kein Bild dargestellt", 5000);
        return zeit!.Value;
    }

    private static void Schirmfoto(Testdesktop desktop, string variable)
    {
        if (Environment.GetEnvironmentVariable(variable) is { Length: > 0 } ziel && File.Exists("/usr/bin/spectacle"))
        {
            desktop.Ausgabe("spectacle", "--background", "--nonotify", "--fullscreen", "--output", ziel);
        }
    }
}
