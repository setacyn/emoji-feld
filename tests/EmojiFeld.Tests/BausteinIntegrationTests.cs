using System.Diagnostics;
using System.Text;
using EmojiFeld.Kern;
using Xunit.Abstractions;

namespace EmojiFeld.Tests;

/// <summary>
/// Strg-Tasten und Bausteine mit dem echten Dienst im verschachtelten KWin. Alles Eingesetzte wird aus dem
/// Zielprogramm byte-genau zurückgelesen.
/// </summary>
[Trait("Ebene", "Integration")]
public sealed class BausteinIntegrationTests(ITestOutputHelper ausgabe)
{
    private const int TasteG = 34;
    private const int TasteH = 35;
    private const int TasteJ = 36;
    private const int TasteK = 37;
    private const int TasteX = 45;
    private const string Pfeiltasten = "←↑→↓";

    private static readonly int[] Pfeile = [Tastencodes.Links, Tastencodes.Hoch, Tastencodes.Rechts, Tastencodes.Runter];
    private const string ZeichenAbWerk = Pfeiltasten + "…";

    private static readonly int[] TastenAbWerk = [.. Pfeile, Tastencodes.Punkt];

    private const string Code = """
        class A
        {
            void B()
            {
        	    if (x) { y("ä€🚀"); }

            }
        }
        """;

    // Mehrzeilige Qt- bzw. GTK-Felder, die ihren Inhalt laufend in eine Datei schreiben.
    private const string QtFeld = """
        import sys
        from PyQt6.QtWidgets import QApplication, QPlainTextEdit
        app = QApplication(sys.argv)
        feld = QPlainTextEdit()
        feld.textChanged.connect(lambda: open(sys.argv[1], 'w', encoding='utf-8', newline='').write(feld.toPlainText()))
        feld.resize(700, 500)
        feld.show()
        sys.exit(app.exec())
        """;

    private const string GtkFeld = """
        import sys, gi
        gi.require_version('Gtk', '3.0')
        from gi.repository import Gtk
        fenster = Gtk.Window()
        feld = Gtk.TextView()
        fenster.add(feld)
        fenster.resize(700, 500)
        def schreibe(p):
            open(sys.argv[1], 'w', encoding='utf-8', newline='').write(p.get_text(p.get_start_iter(), p.get_end_iter(), True))
        feld.get_buffer().connect('changed', schreibe)
        fenster.show_all()
        Gtk.main()
        """;

    [DesktopTheory]
    [InlineData("qt")]
    [InlineData("gtk")]
    [InlineData("konsole")]
    public void Strg_und_die_Tasten_ab_Werk_setzen_ihre_Zeichen_ein_und_das_Feld_bleibt(string programm)
    {
        using var desktop = new Testdesktop();
        var ziel = Zielprogramm(desktop, programm);
        Oeffne(desktop);

        Strg(desktop, TastenAbWerk);

        Assert.True(desktop.Ist("offen"));
        Erwarte(desktop, ziel, ZeichenAbWerk);
    }

    // Die Datei ist die vom ersten Start: „ohnePfeile“ lässt Strg+. stehen, „aus“ nicht.
    [DesktopTheory]
    [InlineData("ohnePfeile", true, "…x")]
    [InlineData("aus", false, "x")]
    public void Strg_Punkt_bleibt_ohne_Pfeile_und_faellt_mit_aus(string kuerzel, bool bleibtOffen, string erwartet)
    {
        using var desktop = new Testdesktop(konfiguration: $"\"kuerzel\": \"{kuerzel}\"");
        var ziel = Zielprogramm(desktop, "qt");
        Oeffne(desktop);

        Strg(desktop, Tastencodes.Punkt);
        var offen = desktop.Ist("offen");
        desktop.Tippe(Tastencodes.Esc);
        desktop.Tippe(TasteX);

        Assert.Equal(bleibtOffen, offen);
        Erwarte(desktop, ziel, erwartet);
    }

    [DesktopTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Bei_geschlossenem_Feld_springt_Strg_Pfeil_wortweise(bool nachEsc)
    {
        using var desktop = new Testdesktop();
        var dialog = desktop.MitTextfeld("kdialog", "--inputbox", "Probe", "eins zwei drei");

        if (nachEsc)
        {
            Oeffne(desktop);
            desktop.Tippe(Tastencodes.Esc);
        }

        desktop.Tippe(Tastencodes.Pos1);
        Strg(desktop, Tastencodes.Rechts);
        desktop.Tippe(51, Tastencodes.Enter);

        Assert.Equal("eins ,zwei drei", Testdesktop.Inhalt(dialog));
    }

    [DesktopFact]
    public void Strg_Umschalt_Pfeil_und_unbelegtes_Strg_schliessen_und_wirken_im_Programm()
    {
        using var desktop = new Testdesktop();
        var dialog = desktop.MitTextfeld("kdialog", "--inputbox", "Probe", "eins zwei");
        desktop.Tippe(Tastencodes.Pos1);
        Oeffne(desktop);

        desktop.Druecke(Tastencodes.UmschaltLinks, true);
        Strg(desktop, Tastencodes.Rechts); // markiert das erste Wort
        desktop.Druecke(Tastencodes.UmschaltLinks, false);
        Assert.False(desktop.Ist("offen"));
        desktop.Tippe(TasteX);
        Oeffne(desktop);
        Strg(desktop, 30); // Strg+A ist unbelegt: alles markieren
        Assert.False(desktop.Ist("offen"));
        desktop.Tippe(TasteG, Tastencodes.Enter);

        Assert.Equal("g", Testdesktop.Inhalt(dialog));
    }

    [DesktopTheory]
    [InlineData("de", new[] { 34, 39, 21 }, "GÖZ")]
    [InlineData("us", new[] { 34, 44 }, "GZ")]
    public void Eine_Taste_heisst_wie_ihre_Beschriftung(string belegung, int[] codes, string erwartet)
    {
        using var desktop = new Testdesktop(belegung: belegung);
        Bausteine(desktop, """{ "tasten": { "g": {"text":"G"}, "ö": {"text":"Ö"}, "z": {"text":"Z"} } }""");
        var ziel = Zielprogramm(desktop, "qt");
        Oeffne(desktop);

        Strg(desktop, codes);

        Erwarte(desktop, ziel, erwartet);
    }

    [DesktopTheory]
    [InlineData("kate")]
    [InlineData("konsole")]
    public void Eine_Datei_mit_65536_Byte_kommt_byte_gleich_an_und_der_Dienst_bleibt(string programm)
    {
        using var desktop = new Testdesktop();
        var zeile = "Größe zählt: ä € 🚀 👨‍👩‍👧 und weiter im Text ohne Klammern\n";
        var text = new StringBuilder();

        while (Encoding.UTF8.GetByteCount(text.ToString()) + Encoding.UTF8.GetByteCount(zeile) < 65536)
        {
            text.Append(zeile);
        }

        text.Append('x', 65536 - Encoding.UTF8.GetByteCount(text.ToString()));
        Assert.Equal(65536, Encoding.UTF8.GetByteCount(text.ToString()));
        Datei(desktop, "bausteine/gross.txt", text.ToString());
        Bausteine(desktop, """{ "tasten": { "g": {"baustein":"datei:gross.txt"} } }""");
        var ziel = Zielprogramm(desktop, programm);
        var pid = Pid(desktop);
        Oeffne(desktop);

        Strg(desktop, TasteG);
        Assert.True(desktop.Ist("vorschau"));
        var uhr = Stopwatch.StartNew();
        Strg(desktop, TasteG);

        var erwartet = programm == "konsole" ? Geklammert(text.ToString()) : text.ToString();
        Erwarte(desktop, ziel, erwartet);
        ausgabe.WriteLine($"{programm}: 65 536 Byte angekommen nach höchstens {uhr.ElapsedMilliseconds} ms");
        DerselbeDienst(desktop, pid);
    }

    [DesktopFact]
    public void Zu_gross_kein_UTF_8_und_Steuerzeichen_setzen_nichts_ein_und_der_Dienst_laeuft()
    {
        using var desktop = new Testdesktop();
        Datei(desktop, "bausteine/gross.txt", new string('x', 65537));
        File.WriteAllBytes(Path.Combine(desktop.Datenordner, "bausteine/bytes.txt"), [0x61, 0xFF, 0x62]);
        Datei(desktop, "bausteine/esc.txt", "a\e[201~b");
        Bausteine(desktop, """
            { "tasten": { "g": {"baustein":"datei:gross.txt"}, "h": {"baustein":"datei:bytes.txt"},
                          "j": {"baustein":"datei:esc.txt"}, "k": {"text":"ok"} } }
            """);
        var ziel = Zielprogramm(desktop, "qt");
        var pid = Pid(desktop);
        Oeffne(desktop);

        foreach (var taste in new[] { TasteG, TasteH, TasteJ })
        {
            Strg(desktop, taste);
            Assert.True(desktop.Ist("meldung") && desktop.Ist("offen"));
        }

        Strg(desktop, TasteK);

        Assert.False(desktop.Ist("meldung"));
        Erwarte(desktop, ziel, "ok");
        DerselbeDienst(desktop, pid);
    }

    [DesktopFact]
    public void Ein_langer_Text_braucht_den_zweiten_Druck_Esc_geht_zurueck_danach_ist_das_Feld_zu()
    {
        using var desktop = new Testdesktop();
        var lang = new string('a', 201);
        Datei(desktop, "bausteine/lang.txt", lang);
        Bausteine(desktop, """{ "tasten": { "g": {"baustein":"datei:lang.txt"} } }""");
        var dialog = desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        Oeffne(desktop);

        Strg(desktop, TasteG);
        Assert.True(desktop.Ist("vorschau"));
        Schirmfoto(desktop, "EMOJI_FELD_SCHIRMFOTO_VORSCHAU");
        desktop.Tippe(Tastencodes.Esc);
        Assert.False(desktop.Ist("vorschau"));
        Assert.True(desktop.Ist("offen"));
        Strg(desktop, TasteG);
        Strg(desktop, TasteG);

        Assert.False(desktop.Ist("offen"));
        desktop.Tippe(Tastencodes.Enter);
        Assert.Equal(lang, Testdesktop.Inhalt(dialog));
    }

    [DesktopTheory]
    [InlineData(1, 0)]
    [InlineData(120, 100)]
    public void In_der_Shell_wird_nichts_ausgefuehrt_bis_zum_eigenen_Enter(int zeilen, int auffuellen)
    {
        using var desktop = new Testdesktop();
        var ordner = Directory.CreateDirectory(Path.Combine(desktop.Ordner, "shell")).FullName;
        var text = string.Join('\n', Enumerable.Range(0, zeilen)
            .Select(i => $"touch f{i:000} # {new string('-', auffuellen)}"))
            + (zeilen == 1 ? "\ntouch g000" : string.Empty);
        Datei(desktop, "bausteine/touch.txt", text);
        Bausteine(desktop, """{ "tasten": { "g": {"baustein":"datei:touch.txt"} } }""");
        desktop.MitTextfeld("konsole", "--separate", "--nofork", "--workdir", ordner, "-e", "bash", "--norc", "--noprofile", "-i");
        Oeffne(desktop);

        Strg(desktop, TasteG);
        Strg(desktop, TasteG);
        Thread.Sleep(1500);
        Assert.Empty(Directory.GetFiles(ordner));

        desktop.Tippe(Tastencodes.Enter);

        var erwartet = zeilen == 1 ? 2 : zeilen;
        desktop.Warte(() => Directory.GetFiles(ordner).Length == erwartet,
            $"nach Enter liegen nicht alle {erwartet} Dateien da", 15_000);
        ausgabe.WriteLine($"{Encoding.UTF8.GetByteCount(text)} Byte: nichts vor Enter, {erwartet} Dateien danach");
    }

    // Kate läuft mit ihrem Auto-Einzug und den Auto-Klammern. Tabulatoren macht es selbst zu Leerzeichen,
    // außer „Tabulatoren durch Leerzeichen ersetzen“ ist abgeschaltet.
    [DesktopTheory]
    [InlineData("qt", "cs", false)]
    [InlineData("gtk", "cs", false)]
    [InlineData("kate", "cs", false)]
    [InlineData("kate", "py", false)]
    [InlineData("kate", "cs", true)]
    public void Mehrzeiliger_eingerueckter_Text_kommt_byte_gleich_an(string programm, string endung, bool mitTabulator)
    {
        using var desktop = new Testdesktop();
        var text = mitTabulator || programm != "kate" ? Code : Code.Replace("\t", "    ");

        if (programm == "kate" && mitTabulator)
        {
            File.WriteAllText(
                Path.Combine(desktop.Ordner, "config/katerc"), "[KTextEditor Document]\nReplaceTabsDyn=false\n");
        }

        Datei(desktop, "bausteine/code.txt", text + "\n");
        Bausteine(desktop, """{ "tasten": { "g": {"baustein":"datei:code.txt"} } }""");
        var ziel = Zielprogramm(desktop, programm, endung);
        Oeffne(desktop);

        Strg(desktop, TasteG);
        Strg(desktop, TasteG);

        Erwarte(desktop, ziel, text);
    }

    // Das Terminal in Kate und Dolphin: erkannt, darum läuft nichts vor dem eigenen Enter.
    [DesktopTheory]
    [InlineData("kate")]
    [InlineData("dolphin")]
    public void Auch_im_eingebetteten_Terminal_wird_nichts_vor_dem_Enter_ausgefuehrt(string programm)
    {
        using var desktop = new Testdesktop();
        var ordner = Directory.CreateDirectory(Path.Combine(desktop.Ordner, "shell")).FullName;
        // Volle Pfade: in welchem Ordner das eingebettete Terminal steht, ist seine Sache.
        Datei(desktop, "bausteine/touch.txt", $"touch {ordner}/f1\ntouch {ordner}/f2");
        Bausteine(desktop, """{ "tasten": { "g": {"baustein":"datei:touch.txt"} } }""");

        if (programm == "kate")
        {
            var datei = Path.Combine(ordner, "notiz");
            File.WriteAllText(datei, string.Empty);
            desktop.MitTextfeld("kate", "--new", "--block", datei);
        }
        else
        {
            desktop.Starte("dolphin", "wayland", "--new-window", ordner);
            Thread.Sleep(4000);
        }

        desktop.Tippe(Tastencodes.F1 + 3); // F4: Terminal ein
        Thread.Sleep(3000);
        desktop.Warte(() => desktop.Ist("textfeld"), "kein Textfeld im Terminal");
        Oeffne(desktop);
        var vorher = Directory.GetFiles(ordner).Length;

        Strg(desktop, TasteG);
        Strg(desktop, TasteG);
        Thread.Sleep(2000);
        Assert.Equal(vorher, Directory.GetFiles(ordner).Length);

        desktop.Tippe(Tastencodes.Enter);

        desktop.Warte(() => File.Exists(Path.Combine(ordner, "f1")) && File.Exists(Path.Combine(ordner, "f2")),
            "nach Enter liegen die Dateien nicht da", 15_000);
        ausgabe.WriteLine($"{programm}: nichts vor dem Enter, danach beide Dateien");
    }

    [DesktopFact]
    public void Die_Einfuegearten_liefern_im_Terminal_ihre_Folgen()
    {
        using var desktop = new Testdesktop(konfiguration: "\"nachLangemSchliessen\": false");
        const string Text = "eins\n  zwei";
        Datei(desktop, "bausteine/t.txt", Text);
        Bausteine(desktop, """{ "tasten": { "g": {"baustein":"datei:t.txt"} } }""");
        var ziel = Zielprogramm(desktop, "konsole");
        Oeffne(desktop);

        // automatisch, direkt, wie eingefügt, eine Zeile
        for (var schritte = 0; schritte < 4; schritte++)
        {
            Strg(desktop, TasteG);
            desktop.Tippe(Enumerable.Repeat(Tastencodes.Rechts, schritte).ToArray());
            desktop.Tippe(Tastencodes.Enter);
        }

        Erwarte(desktop, ziel, Geklammert(Text) + Text + Geklammert(Text) + "eins zwei");
    }

    [DesktopFact]
    public void Ohne_Zielerkennung_geht_automatisch_auch_im_Terminal_direkt()
    {
        using var desktop = new Testdesktop(konfiguration: "\"zielerkennung\": false");
        Datei(desktop, "bausteine/t.txt", "a\nb");
        Bausteine(desktop, """{ "tasten": { "g": {"baustein":"datei:t.txt"} } }""");
        var ziel = Zielprogramm(desktop, "konsole");
        Oeffne(desktop);

        Strg(desktop, TasteG);
        Strg(desktop, TasteG);

        Erwarte(desktop, ziel, "a\nb");
    }

    [DesktopTheory]
    [InlineData("kdialog")]
    [InlineData("zenity")]
    public void Platzhalter_werden_ersetzt_und_der_Cursor_steht_dazwischen(string programm)
    {
        using var desktop = new Testdesktop();
        Bausteine(desktop, """
            { "tasten": { "g": {"baustein":"vorlage:anfuehrung"}, "h": {"text":"[{datum-iso}{cursor}] {xyz}"} } }
            """);
        var dialog = programm == "kdialog"
            ? desktop.MitTextfeld("kdialog", "--inputbox", "Probe")
            : desktop.MitTextfeld("zenity", "--entry", "--text=Probe");
        var heute = DateTime.Now.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        Oeffne(desktop);

        Strg(desktop, TasteG);
        desktop.Tippe(Tastencodes.Esc, TasteX);
        desktop.Tippe(Tastencodes.Ende);
        Oeffne(desktop);
        Strg(desktop, TasteH);
        desktop.Tippe(Tastencodes.Esc, TasteX, Tastencodes.Enter);

        Assert.Equal($"„x“[{heute}x] {{xyz}}", Testdesktop.Inhalt(dialog));
    }

    [DesktopFact]
    public void Einsetzen_von_aussen_mit_Cursormarke_laesst_die_Feststelltaste_an()
    {
        const int Feststellen = 58;
        const int TasteA = 30;
        using var desktop = new Testdesktop();
        Bausteine(desktop, """{ "tasten": { "g": {"text":"x{cursor}y"} } }""");
        var dialog = desktop.MitTextfeld("kdialog", "--inputbox", "Probe");

        desktop.Tippe(Feststellen, TasteA);
        Assert.Equal("eingesetzt", desktop.Feld("einsetzen taste:g"));
        Thread.Sleep(300);
        desktop.Tippe(TasteA, Tastencodes.Enter);

        Assert.Equal("AxAy", Testdesktop.Inhalt(dialog));
    }

    [DesktopFact]
    public void Leere_Pfade_und_null_in_der_Konfiguration_halten_den_Dienst_nicht_auf()
    {
        // Der Konstruktor wartet, bis der Dienst antwortet.
        using var desktop = new Testdesktop(
            konfiguration: "\"eigeneNamenPfad\": \"\", \"emojiTestPfad\": \"\", \"verlaufPfad\": \"\", \"ordnerBefehl\": [null]");

        Assert.StartsWith("{", desktop.Feld("stand"));
    }

    [DesktopFact]
    public void Halten_wiederholt_ein_einzelnes_Zeichen_einen_langen_Baustein_nicht()
    {
        using var desktop = new Testdesktop();
        Datei(desktop, "bausteine/lang.txt", "zwei\nZeilen;");
        Bausteine(desktop, """
            { "tasten": { "rechts": {"text":"→"}, "g": {"baustein":"datei:lang.txt"} },
              "angaben": { "datei:lang.txt": { "sofort": true, "danach": "offen" } } }
            """);
        var ziel = Zielprogramm(desktop, "qt");
        Oeffne(desktop);

        desktop.Druecke(Tastencodes.StrgLinks, true);
        Halte(desktop, Tastencodes.Rechts, 1000);
        Halte(desktop, TasteG, 1000);
        desktop.Druecke(Tastencodes.StrgLinks, false);
        Thread.Sleep(500);

        var text = File.ReadAllText(ziel.Datei);
        var pfeile = text.Count(z => z == '→');
        ausgabe.WriteLine($"Strg+→ 1 s gehalten: {pfeile} Zeichen");
        Assert.InRange(pfeile, 5, 30);
        Assert.Equal(new string('→', pfeile) + "zwei\nZeilen;", text);
    }

    [DesktopFact]
    public void Reservierte_Belegungen_werden_uebergangen_Ansicht_und_Favorit_bleiben()
    {
        using var desktop = new Testdesktop(["🚀"]);
        Bausteine(desktop, """{ "tasten": { "tab": {"text":"T"}, "enter": {"text":"E"}, ",": {"text":"K"} } }""");
        var ziel = Zielprogramm(desktop, "qt");
        Oeffne(desktop);

        Strg(desktop, Tastencodes.Tab);
        Assert.Equal("Emojis", desktop.Stand().GetProperty("ansicht").GetString());
        desktop.Druecke(Tastencodes.UmschaltLinks, true);
        Strg(desktop, Tastencodes.Tab);
        desktop.Druecke(Tastencodes.UmschaltLinks, false);
        Assert.Equal("Senke", desktop.Stand().GetProperty("ansicht").GetString());
        Strg(desktop, Tastencodes.Enter);
        Assert.Equal("🚀", desktop.Verlauf().GetProperty("favoriten")[0].GetString());
        Strg(desktop, 51); // Strg+Komma: bis zu den Einstellungen wie jedes andere Kürzel
        Assert.False(desktop.Ist("offen"));
        desktop.Tippe(TasteX);

        Erwarte(desktop, ziel, "x");
        Assert.Contains("Taste „tab“ gehört dem Feld", desktop.Protokoll);
    }

    // Strg+← gehört bei beiden dem Programm: es springt an den Wortanfang, „x“ landet davor.
    [DesktopTheory]
    [InlineData("ohnePfeile", true, "xG")]
    [InlineData("aus", false, "x")]
    public void Kuerzel_lassen_sich_einschraenken_oder_abschalten(string kuerzel, bool mitG, string erwartet)
    {
        using var desktop = new Testdesktop(konfiguration: $"\"kuerzel\": \"{kuerzel}\"");
        Bausteine(desktop, """{ "tasten": { "links": {"text":"←"}, "g": {"text":"G"} } }""");
        var ziel = Zielprogramm(desktop, "qt");
        Oeffne(desktop);

        Strg(desktop, TasteG);
        var offen = desktop.Ist("offen");
        Strg(desktop, Tastencodes.Links);
        Assert.False(desktop.Ist("offen"));
        desktop.Tippe(TasteX);

        Assert.Equal(mitG, offen);
        Erwarte(desktop, ziel, erwartet);
    }

    [DesktopFact]
    public void Der_Bestand_bleibt_beim_ersten_Start_und_danach_byte_gleich()
    {
        using var desktop = new Testdesktop(["🚀"]);
        var dateien = new[] { "config/emoji-feld/emoji-feld.json", "config/emoji-feld/namen.txt", "state/emoji-feld/verlauf.json" }
            .Select(d => Path.Combine(desktop.Ordner, d))
            .ToList();
        var vorher = dateien.Select(File.ReadAllBytes).ToList();
        var ziel = Zielprogramm(desktop, "qt");
        Oeffne(desktop);

        Strg(desktop, Pfeile);
        desktop.Tippe(Tastencodes.Esc);

        Erwarte(desktop, ziel, Pfeiltasten);
        Assert.Equal(vorher, dateien.Select(File.ReadAllBytes).ToList());
        Assert.True(File.Exists(Path.Combine(desktop.Datenordner, "LIESMICH.txt")));
    }

    [DesktopFact]
    public void Kaputte_Datei_bleibt_Kopie_und_Meldung_die_Tasten_ab_Werk_wirken()
    {
        using var desktop = new Testdesktop();
        const string Kaputt = "{ \"tasten\": ";
        var datei = Path.Combine(desktop.Datenordner, "bausteine.json");
        var ziel = Zielprogramm(desktop, "qt");
        File.WriteAllText(datei, Kaputt);

        Oeffne(desktop);
        Assert.True(desktop.Ist("meldung"));
        Schirmfoto(desktop, "EMOJI_FELD_SCHIRMFOTO_MELDUNG");
        Strg(desktop, TastenAbWerk);

        Erwarte(desktop, ziel, ZeichenAbWerk);
        Assert.Equal(Kaputt, File.ReadAllText(datei));
        Assert.Single(Directory.GetFiles(desktop.Datenordner, "bausteine.json.kaputt-*"));
    }

    [DesktopFact]
    public void Geaenderte_und_verlinkte_Dateien_gelten_beim_naechsten_Oeffnen_fehlende_melden_sich()
    {
        using var desktop = new Testdesktop();
        var fremd = Path.Combine(desktop.Ordner, "fremd.txt");
        File.WriteAllText(fremd, "verlinkt-alt\n");
        Datei(desktop, "bausteine/a.txt", "eigen-alt\n");
        Bausteine(desktop, $$"""
            { "tasten": { "g": {"baustein":"datei:a.txt"}, "h": {"baustein":"verweis:v"}, "j": {"baustein":"verweis:weg"} },
              "verweise": [ {"id":"v","datei":"{{fremd}}"}, {"id":"weg","datei":"{{fremd}}.gibt-es-nicht"} ] }
            """);
        var ziel = Zielprogramm(desktop, "qt");
        var pid = Pid(desktop);

        foreach (var (eigen, verlinkt) in new[] { ("alt", "alt"), ("neu", "neu") })
        {
            File.WriteAllText(Path.Combine(desktop.Datenordner, "bausteine/a.txt"), $"eigen-{eigen}\n");
            File.WriteAllText(fremd, $"verlinkt-{verlinkt}\n");
            Oeffne(desktop);
            Strg(desktop, TasteG, TasteH);
            Strg(desktop, TasteJ);
            Assert.True(desktop.Ist("meldung"));
            desktop.Tippe(Tastencodes.Esc);
        }

        Erwarte(desktop, ziel, "eigen-altverlinkt-alteigen-neuverlinkt-neu");
        Assert.Equal("verlinkt-neu\n", File.ReadAllText(fremd));
        DerselbeDienst(desktop, pid);
    }

    [DesktopFact]
    public void Im_Protokoll_steht_weder_Eingesetztes_noch_Dateiinhalt_noch_Fenstertitel()
    {
        using var desktop = new Testdesktop();
        Datei(desktop, "bausteine/s.md", "=== Geheimname\nGeheimwort-Inhalt\n=== Geheimname\ndoppelt\n");
        Bausteine(desktop, """{ "tasten": { "g": {"baustein":"datei:s.md#Geheimname"}, "h": {"text":"Geheimwort-Taste"} } }""");
        var dialog = desktop.MitTextfeld("kdialog", "--title", "Geheimwort-Titel", "--inputbox", "Probe");
        Oeffne(desktop);

        Strg(desktop, TasteG, TasteH);
        desktop.Tippe(Tastencodes.Esc, Tastencodes.Enter);

        Assert.Equal("Geheimwort-InhaltGeheimwort-Taste", Testdesktop.Inhalt(dialog));
        Assert.Contains("Dienst bereit", desktop.Protokoll);
        Assert.DoesNotContain("Geheim", desktop.Protokoll);
    }

    // Fenster kommen und gehen: die Fensterliste darf die Verbindung dabei nicht kosten.
    [DesktopFact]
    public void Geoeffnete_und_geschlossene_Fenster_lassen_den_Dienst_in_Ruhe()
    {
        using var desktop = new Testdesktop();
        var pid = Pid(desktop);

        for (var i = 0; i < 3; i++)
        {
            var dialog = desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
            desktop.Tippe(Tastencodes.Enter);
            Assert.True(dialog.WaitForExit(10_000));
            Thread.Sleep(500);
        }

        DerselbeDienst(desktop, pid);
        Assert.DoesNotContain("Verbindung zum Compositor verloren", desktop.Protokoll);
    }

    [DesktopFact]
    public void Ohne_Ansicht_und_Kuerzel_entsteht_kein_Datenordner()
    {
        using var desktop = new Testdesktop(konfiguration: "\"bausteine\": false, \"kuerzel\": \"aus\"");
        var ziel = Zielprogramm(desktop, "qt");
        Oeffne(desktop);

        desktop.Tippe(Tastencodes.Enter, Tastencodes.Esc);

        Erwarte(desktop, ziel, "😀"); // das Feld arbeitet auch ohne Datenordner
        Assert.False(Directory.Exists(desktop.Datenordner));
    }

    // Belegt an KWins eigenem Protokoll, was der Dienst bindet; der erste Fall ist die Gegenprobe.
    [DesktopTheory]
    [InlineData("\"zielerkennung\": true", true)]
    [InlineData("\"zielerkennung\": false", false)]
    [InlineData("\"bausteine\": false, \"kuerzel\": \"aus\"", false)]
    public void Die_Fensterliste_wird_nur_angefragt_wenn_etwas_sie_braucht(string konfiguration, bool angefragt)
    {
        using var desktop = new Testdesktop(konfiguration: konfiguration, waylandProtokoll: true);
        desktop.Warte(() => desktop.Protokoll.Contains("Dienst bereit", StringComparison.Ordinal), "Dienst nicht bereit");

        var bindungen = desktop.Protokoll.Split('\n').Where(z => z.Contains(".bind(", StringComparison.Ordinal)).ToList();

        Assert.Contains(bindungen, z => z.Contains("\"zwp_input_method_v1\"", StringComparison.Ordinal));
        Assert.Equal(angefragt,
            bindungen.Exists(z => z.Contains("\"org_kde_plasma_window_management\"", StringComparison.Ordinal)));
    }

    [DesktopFact]
    public void Nach_einem_Ende_per_Signal_startet_KWin_den_Dienst_neu()
    {
        using var desktop = new Testdesktop();
        var alt = Pid(desktop);

        using (var dienst = Process.GetProcessById(alt))
        {
            dienst.Kill();
        }

        var uhr = Stopwatch.StartNew();
        desktop.Warte(() => desktop.Feld("stand") is var s && s.StartsWith('{') && Pid(desktop) != alt,
            "KWin startet den Dienst nicht neu", 15_000);
        ausgabe.WriteLine($"neu nach {uhr.ElapsedMilliseconds} ms");
    }

    private static int Pid(Testdesktop desktop) => desktop.Stand().GetProperty("pid").GetInt32();

    private static void DerselbeDienst(Testdesktop desktop, int pid) =>
        Assert.True(Pid(desktop) == pid, "Der Dienst wurde neu gestartet:\n" + desktop.Protokoll);

    private static void Oeffne(Testdesktop desktop) => Assert.Equal("geoeffnet", desktop.Feld("umschalten"));

    private static void Strg(Testdesktop desktop, params int[] codes)
    {
        desktop.Druecke(Tastencodes.StrgLinks, true);
        desktop.Tippe(codes);
        desktop.Druecke(Tastencodes.StrgLinks, false);
    }

    private static void Halte(Testdesktop desktop, int code, int millisekunden)
    {
        desktop.Druecke(code, true);
        Thread.Sleep(millisekunden);
        desktop.Druecke(code, false);
    }

    private static void Datei(Testdesktop desktop, string relativ, string inhalt)
    {
        var pfad = Path.Combine(desktop.Datenordner, relativ);
        Directory.CreateDirectory(Path.GetDirectoryName(pfad)!);
        File.WriteAllText(pfad, inhalt.ReplaceLineEndings("\n"));
    }

    // Der Dienst hat beim Start seine Vorgabe angelegt; sie wird ersetzt und gilt ab dem nächsten Öffnen.
    private static void Bausteine(Testdesktop desktop, string json) => Datei(desktop, "bausteine.json", json);

    private static string Geklammert(string text) => "\e[200~" + text + "\e[201~";

    private sealed record Empfaenger(string Datei, Process Programm, bool Speichern);

    private static Empfaenger Zielprogramm(Testdesktop desktop, string programm, string endung = "txt")
    {
        var datei = Path.Combine(desktop.Ordner, "ziel-" + programm + "." + endung);
        var skript = Path.Combine(desktop.Ordner, "feld.py");
        File.WriteAllText(datei, string.Empty);

        switch (programm)
        {
            case "qt":
                File.WriteAllText(skript, QtFeld);
                return new(datei, desktop.MitTextfeld("python3", "-I", skript, datei), false);
            case "gtk":
                File.WriteAllText(skript, GtkFeld);
                return new(datei, desktop.MitTextfeld("python3", "-I", skript, datei), false);
            case "kate":
                return new(datei, desktop.MitTextfeld("kate", "--new", "--block", datei), true);
            default:
                // Rohmodus: die Bytes landen, wie sie ankommen.
                var konsole = desktop.MitTextfeld(
                    "konsole", "--separate", "--nofork", "-e", "sh", "-c", $"stty raw -echo; exec cat > '{datei}'");
                return new(datei, konsole, false);
        }
    }

    private void Erwarte(Testdesktop desktop, Empfaenger ziel, string erwartet)
    {
        if (ziel.Speichern)
        {
            desktop.Tippe(Tastencodes.Esc);
            Thread.Sleep(1000);
            Strg(desktop, 31, 16); // speichern, beenden
            Assert.True(ziel.Programm.WaitForExit(20_000), "Kate hat Strg+Q nicht bekommen");
            var gelesen = File.ReadAllText(ziel.Datei);
            Assert.Equal(erwartet, gelesen.EndsWith('\n') && !erwartet.EndsWith('\n') ? gelesen[..^1] : gelesen);
            return;
        }

        var laenge = Encoding.UTF8.GetByteCount(erwartet);
        var uhr = Stopwatch.StartNew();

        while (new FileInfo(ziel.Datei).Length < laenge && uhr.Elapsed < TimeSpan.FromSeconds(10))
        {
            Thread.Sleep(50);
        }

        Thread.Sleep(500); // käme mehr an als erwartet, fiele es hier auf
        Assert.Equal(erwartet, File.ReadAllText(ziel.Datei));
    }

    private static void Schirmfoto(Testdesktop desktop, string variable)
    {
        if (Environment.GetEnvironmentVariable(variable) is { Length: > 0 } ziel && File.Exists("/usr/bin/spectacle"))
        {
            desktop.Ausgabe("spectacle", "--background", "--nonotify", "--fullscreen", "--output", ziel);
        }
    }
}
