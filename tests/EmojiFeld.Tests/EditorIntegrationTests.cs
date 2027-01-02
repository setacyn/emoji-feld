using System.Text;
using EmojiFeld.Dienst;
using EmojiFeld.Kern;
using EmojiFeld.Kern.Bausteine;
using EmojiFeld.Zeichnen;

namespace EmojiFeld.Tests;

/// <summary>Der Editor im echten Dienst: schreiben, speichern, Konflikt, Maus, gehaltene Tasten, kleines Feld.</summary>
[Trait("Ebene", "Integration")]
public sealed class EditorIntegrationTests
{
    private const int Taste7 = 8;
    private const int Taste8 = 9;
    private const int Taste9 = 10;
    private const int Taste0 = 11;
    private const int TasteQ = 16;
    private const int TasteE = 18;
    private const int TasteT = 20;
    private const int TasteUe = 26; // auf „de“: ü
    private const int TasteA = 30;
    private const int TasteL = 38;
    private const int TasteX = 45;
    private const int Akut = 13;
    private const int F2 = Tastencodes.F2;

    private static readonly Feldmass Mass = new Optionen().Mass();

    private static string Sammlung(Testdesktop desktop) => Path.Combine(desktop.Datenordner, "bausteine", "s.md");

    private static void Oeffne(Testdesktop desktop) => Assert.Equal("geoeffnet", desktop.Feld("umschalten"));

    private static void Mit(Testdesktop desktop, int zusatz, params int[] codes)
    {
        desktop.Druecke(zusatz, true);
        desktop.Tippe(codes);
        desktop.Druecke(zusatz, false);
    }

    private static void Speichere(Testdesktop desktop) => Mit(desktop, Tastencodes.StrgLinks, Tastencodes.Enter);

    private static void Datei(Testdesktop desktop, byte[] inhalt)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Sammlung(desktop))!);
        File.WriteAllBytes(Sammlung(desktop), inhalt);
    }

    // Den Baustein „alt“ suchen, Zahnrad, „E“.
    private static void Bearbeite(Testdesktop desktop)
    {
        Oeffne(desktop);
        desktop.Tippe(TasteA, TasteL, TasteT, F2, TasteE);
        Assert.True(desktop.Ist("editor"), "der Editor ist nicht offen");
    }

    private static void WarteAuf(Testdesktop desktop, string inhalt) => desktop.Warte(
        () => File.ReadAllText(Sammlung(desktop)) == inhalt,
        $"nicht gespeichert, da steht: {File.ReadAllText(Sammlung(desktop))}", 3000);

    // Der Bildpunkt vor dem Zeichen „stelle“ im Textfeld, wie der Dienst es zeichnet.
    private static (double X, double Y) Punkt(Testdesktop desktop, string text, int stelle)
    {
        using var zeichner = Feldzeichner.Aus(Mass, new Optionen().EmojiSchriftPfad).Wert!;
        var bild = zeichner.Setze(text);
        var feld = Mass.Editorfeld;
        var panel = desktop.Panel();
        var zeile = bild.ZeileVon(stelle);
        var hoehe = MathF.Ceiling(13 * 0.88f * 1.45f);
        return (panel.X + feld.X + 6 + bild.X(stelle), panel.Y + feld.Y + 3 + (zeile * hoehe) + (hoehe / 2));
    }

    private static void Klicke(Testdesktop desktop, Zielart art, Editorfrage frage = Editorfrage.Keine)
    {
        var panel = desktop.Panel();
        var blatt = new Editorblatt(new Entwurf(Titelziel.Bearbeiten, "x", "x") { Inhalt = new(Herkunft.Datei, "") })
        {
            Frage = frage,
        };
        var feld = Mass.Editorplaetze(blatt).Single(p => p.Art == art).Feld;
        desktop.Klicke(panel.X + feld.X + (feld.Breite / 2), panel.Y + feld.Y + (feld.Hoehe / 2));
    }

    [DesktopFact]
    public void Auf_deutscher_Belegung_landet_mehrzeiliger_Text_bytegenau_und_nichts_im_Programm()
    {
        using var desktop = new Testdesktop(belegung: "de", sprache: "de_DE.UTF-8", waylandProtokoll: true);
        byte[] kopf = [0xEF, 0xBB, 0xBF, .. "Notiz\r\n=== alt\r\n"u8];
        byte[] rest = [.. "\r\n\r\n=== danach\r\nbleibt"u8];
        Datei(desktop, [.. kopf, .. "x"u8, .. rest]);
        var dialog = desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        Bearbeite(desktop);
        var tasten = Anfragen(desktop, "key");

        desktop.Tippe(Tastencodes.Enter, Tastencodes.Tab, TasteUe, Tastencodes.Leertaste);
        Mit(desktop, Tastencodes.AltGr, Taste7, Taste8, Taste9, Taste0, TasteQ);
        desktop.Tippe(Akut, TasteE, Tastencodes.Enter, Tastencodes.Leertaste, Tastencodes.Leertaste);
        Mit(desktop, Tastencodes.UmschaltLinks, Akut);
        desktop.Tippe(Tastencodes.Leertaste);
        Speichere(desktop);

        byte[] erwartet = [.. kopf, .. Encoding.UTF8.GetBytes("x\r\n\tü {[]}@é\r\n  `"), .. rest];
        desktop.Warte(() => File.ReadAllBytes(Sammlung(desktop)).SequenceEqual(erwartet),
            "nicht bytegenau: " + Convert.ToHexString(File.ReadAllBytes(Sammlung(desktop))), 3000);
        Assert.False(desktop.Ist("editor"));
        Assert.Equal(tasten, Anfragen(desktop, "key"));
        Assert.Equal(0, Anfragen(desktop, "commit_string"));
        desktop.Tippe(Tastencodes.Esc, Tastencodes.Enter);
        Assert.Equal(string.Empty, Testdesktop.Inhalt(dialog));
        // Gegenprobe: bei geschlossenem Feld durchgereichte Tasten stehen im Protokoll, der Vergleich greift also.
        Assert.True(Anfragen(desktop, "key") > tasten);
    }

    // So oft hat der Dienst als Eingabemethode diese Anfrage an KWin geschickt.
    private static int Anfragen(Testdesktop desktop, string name) => desktop.Protokoll.Split('\n')
        .Count(z => z.Contains("zwp_input_method_context_v1", StringComparison.Ordinal)
            && z.Contains($".{name}(", StringComparison.Ordinal));

    [DesktopFact]
    public void Ein_aussen_geaenderter_Stand_wird_nicht_ueberschrieben_und_der_Text_wird_ein_neuer_Eintrag()
    {
        using var desktop = new Testdesktop();
        Datei(desktop, "=== alt\nvorher\n"u8.ToArray());
        desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        Bearbeite(desktop);
        desktop.Tippe(TasteX);
        File.WriteAllText(Sammlung(desktop), "=== alt\naußen\n");

        Speichere(desktop);

        Assert.True(desktop.Ist("editor"));
        Assert.Equal("=== alt\naußen\n", File.ReadAllText(Sammlung(desktop)));
        desktop.Tippe(Tastencodes.Esc); // weiter
        Speichere(desktop);
        Assert.Equal("=== alt\naußen\n", File.ReadAllText(Sammlung(desktop)));
        Klicke(desktop, Zielart.Einsetzen, Editorfrage.Konflikt); // „Als neuen Eintrag anlegen“
        WarteAuf(desktop, "=== alt\naußen\n\n=== alt 2\nvorherx\n");
        Assert.False(desktop.Ist("editor"));
    }

    [DesktopFact]
    public void Gehaltene_Tasten_wiederholen_Cursor_Zeichen_und_Loeschen()
    {
        using var desktop = new Testdesktop();
        Datei(desktop, "=== alt\nabcdefghij\n"u8.ToArray());
        desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        Bearbeite(desktop);

        Halte(desktop, Tastencodes.Links, 1500); // bis an den Anfang
        desktop.Tippe(TasteX);
        Halte(desktop, Tastencodes.Ende, 100);
        Halte(desktop, Tastencodes.Ruecktaste, 1500);
        Halte(desktop, TasteA, 900);
        desktop.Tippe(Tastencodes.Enter);
        Halte(desktop, TasteE, 100);
        Speichere(desktop);

        desktop.Warte(() => !desktop.Ist("editor"), "nicht gespeichert", 3000);
        var text = File.ReadAllText(Sammlung(desktop));
        Assert.Matches("^=== alt\na{3,}\ne\n$", text);
    }

    private static void Halte(Testdesktop desktop, int code, int millisekunden)
    {
        desktop.Druecke(code, true);
        Thread.Sleep(millisekunden);
        desktop.Druecke(code, false);
    }

    [DesktopFact]
    public void Maus_Ziehen_Doppelklick_Umschalt_Klick_und_Rad_im_Text()
    {
        using var desktop = new Testdesktop();
        var zeilen = string.Join('\n', new[] { "eins zwei drei", "vier fuenf" }
            .Concat(Enumerable.Range(3, 28).Select(i => $"Zeile {i}")));
        Datei(desktop, Encoding.UTF8.GetBytes($"=== alt\n{zeilen}\n"));
        desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        Bearbeite(desktop);
        Mit(desktop, Tastencodes.StrgLinks, Tastencodes.Pos1);

        // Ziehen über „zwei“, dann ersetzen.
        var von = Punkt(desktop, zeilen, 5);
        var bis = Punkt(desktop, zeilen, 9);
        desktop.Ziehe(von.X, von.Y, bis.X - von.X, bis.Y - von.Y);
        desktop.Tippe(TasteX);
        var nach = zeilen.Replace("zwei", "x", StringComparison.Ordinal);

        // Doppelklick auf „vier“, dann ersetzen.
        var wort = Punkt(desktop, nach, nach.IndexOf("vier", StringComparison.Ordinal) + 2);
        desktop.Doppelklicke(wort.X, wort.Y);
        desktop.Tippe(TasteA);
        nach = nach.Replace("vier", "a", StringComparison.Ordinal);

        // Klick an den Anfang, Umschalt-Klick ans Ende der ersten Zeile: die Zeile ersetzen.
        var anfang = Punkt(desktop, nach, 0);
        Thread.Sleep(500);
        desktop.Klicke(anfang.X, anfang.Y);
        var ende = Punkt(desktop, nach, nach.IndexOf('\n', StringComparison.Ordinal));
        desktop.Druecke(Tastencodes.UmschaltLinks, true);
        desktop.Klicke(ende.X, ende.Y);
        desktop.Druecke(Tastencodes.UmschaltLinks, false);
        desktop.Tippe(TasteE);
        nach = "e" + nach[nach.IndexOf('\n', StringComparison.Ordinal)..];

        // Das Rad rollt, der Klick trifft die gezeigte Zeile.
        var mitte = Punkt(desktop, nach, 0);
        desktop.Rad(mitte.X, mitte.Y, 3);
        desktop.Klicke(mitte.X, mitte.Y);
        desktop.Tippe(TasteX);
        var zeile = nach.Split('\n').ToList();
        zeile[6] = "x" + zeile[6]; // drei Rasten zu je zwei Zeilen
        Speichere(desktop);

        WarteAuf(desktop, $"=== alt\n{string.Join('\n', zeile)}\n");
    }

    [DesktopFact]
    public void Markieren_im_Editor_zieht_das_Feld_nicht_und_ueber_den_Rand_hinaus_rollt_es()
    {
        using var desktop = new Testdesktop();
        var zeilen = string.Join('\n', Enumerable.Range(1, 40).Select(i => $"Zeile {i}"));
        Datei(desktop, Encoding.UTF8.GetBytes($"=== alt\n{zeilen}\n"));
        desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        Bearbeite(desktop);
        Mit(desktop, Tastencodes.StrgLinks, Tastencodes.Pos1);
        var vorher = desktop.Panel();

        // Vom Anfang des Texts bis weit unter das Feld: jede Bewegung darunter rollt eine Zeile weiter.
        var start = Punkt(desktop, zeilen, 0);
        desktop.Maus(start.X, start.Y);
        desktop.Maustaste(true);

        for (var i = 0; i < 40; i++)
        {
            desktop.Maus(start.X + (i % 2), vorher.Y + vorher.Hoehe + 40);
        }

        desktop.Maustaste(false);
        var nachher = desktop.Panel();
        Assert.Equal((vorher.X, vorher.Y), (nachher.X, nachher.Y));
        desktop.Tippe(TasteX);
        Speichere(desktop);

        desktop.Warte(() => !desktop.Ist("editor"), "nicht gespeichert", 3000);
        var text = File.ReadAllText(Sammlung(desktop));
        Assert.StartsWith("=== alt\nx", text, StringComparison.Ordinal);
        Assert.True(text.Length < "=== alt\n".Length + (zeilen.Length / 2), $"zu wenig markiert: {text}");
    }

    [DesktopFact]
    public void Tausende_Zugbewegungen_im_grossen_Text_halten_den_Dienst_nicht_auf()
    {
        using var desktop = new Testdesktop();
        const string Satz = "Ein Satz mit mehreren Worten, der umbrochen wird. ";
        var text = string.Concat(Enumerable.Repeat(Satz, 65_000 / Satz.Length));
        Datei(desktop, Encoding.UTF8.GetBytes($"=== alt\n{text}\n"));
        desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        Bearbeite(desktop);
        Mit(desktop, Tastencodes.StrgLinks, Tastencodes.Pos1);
        var pid = desktop.Stand().GetProperty("pid").GetInt32();
        var von = Punkt(desktop, text, 4);
        var stelle = (3 * Satz.Length) + 8;
        var bis = Punkt(desktop, text, stelle);
        desktop.Maus(von.X, von.Y);
        desktop.Maustaste(true);

        for (var i = 0; i < 4000; i++)
        {
            desktop.MausOhneWarten(von.X + (i % 150), von.Y + (i % 60));
        }

        desktop.MausOhneWarten(bis.X, bis.Y);
        var uhr = System.Diagnostics.Stopwatch.StartNew();
        var antwort = desktop.StandAmSocket();
        var gewartet = uhr.ElapsedMilliseconds;
        desktop.Maustaste(false);

        Assert.Contains($"\"pid\":{pid},", antwort, StringComparison.Ordinal);
        Assert.True(gewartet < 1000, $"„stand“ erst nach {gewartet} ms");
        desktop.Tippe(TasteX);
        Speichere(desktop);
        WarteAuf(desktop, $"=== alt\n{text[..4]}x{text[stelle..]}\n");
        Assert.Equal(pid, desktop.Stand().GetProperty("pid").GetInt32());
    }

    [DesktopFact]
    public void Ein_Doppelklick_auf_Speichern_legt_bei_einem_Konflikt_nichts_an()
    {
        using var desktop = new Testdesktop();
        Datei(desktop, "=== alt\nvorher\n"u8.ToArray());
        desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        Bearbeite(desktop);
        desktop.Tippe(TasteX);
        File.WriteAllText(Sammlung(desktop), "=== alt\naußen\n");
        var panel = desktop.Panel();
        var blatt = new Editorblatt(new Entwurf(Titelziel.Bearbeiten, "x", "x") { Inhalt = new(Herkunft.Datei, "") });
        var knopf = Mass.Editorplaetze(blatt).Single(p => p.Art == Zielart.Einsetzen).Feld;

        desktop.Doppelklicke(panel.X + knopf.X + (knopf.Breite / 2.0), panel.Y + knopf.Y + (knopf.Hoehe / 2.0));

        Assert.True(desktop.Ist("editor"), "die Rückfrage wurde mit beantwortet");
        Assert.Equal("=== alt\naußen\n", File.ReadAllText(Sammlung(desktop)));
        Klicke(desktop, Zielart.Einsetzen, Editorfrage.Konflikt);
        WarteAuf(desktop, "=== alt\naußen\n\n=== alt 2\nvorherx\n");
    }

    [DesktopFact]
    public void Im_kleinsten_Raster_und_vergroessert_sind_die_Knoepfe_mit_der_Maus_erreichbar()
    {
        using var desktop = new Testdesktop(konfiguration: """ "spalten": 4, "zeilen": 2 """);
        Datei(desktop, "=== alt\nx\n"u8.ToArray());
        desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        Bearbeite(desktop);
        desktop.Tippe(TasteE);
        var klein = Mass with { Raster = new Rastermass(4, 2) };
        var blatt = new Editorblatt(new Entwurf(Titelziel.Bearbeiten, "x", "x") { Inhalt = new(Herkunft.Datei, "") });
        Mit(desktop, Tastencodes.StrgLinks, 13); // größer (Strg+Plus)

        var zoom = 110;
        var panel = desktop.Panel();
        var frage = klein.Editorplaetze(blatt).Single(p => p.Art == Zielart.Zurueck).Feld;
        Druecke(frage);
        Assert.True(desktop.Ist("editor"), "„Verwerfen“ fragt nicht");
        var weiter = klein.Editorplaetze(blatt with { Frage = Editorfrage.Verwerfen })
            .Single(p => p.Art == Zielart.Weiter).Feld;
        Druecke(weiter);
        Druecke(klein.Editorplaetze(blatt).Single(p => p.Art == Zielart.Einsetzen).Feld);

        WarteAuf(desktop, "=== alt\nxe\n");

        void Druecke(Rechteck feld) => desktop.Klicke(
            panel.X + ((feld.X + (feld.Breite / 2.0)) * zoom / 100), panel.Y + ((feld.Y + (feld.Hoehe / 2.0)) * zoom / 100));
    }

    [DesktopFact]
    public void Ein_Ablauf_wird_im_Feld_geschrieben_und_braucht_danach_die_Freigabe()
    {
        // Hier wird die Zeile als Text geschrieben; die Liste prüfen eigene Tests.
        using var desktop = new Testdesktop(konfiguration: "\"ablaufAnsicht\": \"text\"");
        var ablauf = Path.Combine(desktop.Datenordner, "bausteine", "a.ablauf");
        Directory.CreateDirectory(Path.GetDirectoryName(ablauf)!);
        File.WriteAllText(ablauf, "text \"alt\"\n");
        var dialog = desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        Oeffne(desktop);
        desktop.Tippe(TasteA, F2); // der Ablauf heißt „a“
        desktop.Tippe(TasteE);
        Assert.True(desktop.Ist("editor"));
        desktop.Tippe(Tastencodes.Links, TasteX);

        Speichere(desktop);

        desktop.Warte(() => File.ReadAllText(ablauf) == "text \"altx\"\n", "nicht gespeichert", 3000);
        desktop.Tippe(Tastencodes.Enter);
        Assert.True(desktop.Ist("vorschau"), "ein geänderter Ablauf startet ohne Vorschau");
        desktop.Tippe(Tastencodes.Esc, Tastencodes.Esc, Tastencodes.Enter);
        Assert.Equal(string.Empty, Testdesktop.Inhalt(dialog));
    }
}
