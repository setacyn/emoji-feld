using System.Globalization;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using EmojiFeld.Daten;
using EmojiFeld.Dienst;
using EmojiFeld.Kern.Bausteine;
using EmojiFeld.Wayland;

namespace EmojiFeld.Tests;

/// <summary>Datenordner, Sammlungen, „bausteine.json“, Stückeln und Absturzschutz mit echten Dateien.</summary>
public sealed class BausteinAdapterTests : IDisposable
{
    private readonly string _ordner = Directory.CreateTempSubdirectory("ef-b-").FullName;
    private readonly List<string> _warnungen = [];

    private string Daten => Path.Combine(_ordner, "Emoji-Feld");

    public void Dispose() => Directory.Delete(_ordner, recursive: true);

    // „~/“ zeigt hier in den Testordner.
    private Bausteinverzeichnis Verzeichnis() =>
        new(Daten, pfad => pfad.StartsWith("~/", StringComparison.Ordinal) ? Path.Combine(_ordner, pfad[2..]) : pfad,
            _warnungen.Add);

    private void Schreibe(string relativ, string inhalt) => Schreibe(relativ, Encoding.UTF8.GetBytes(inhalt));

    private void Schreibe(string relativ, byte[] inhalt)
    {
        var pfad = Path.Combine(Daten, relativ);
        Directory.CreateDirectory(Path.GetDirectoryName(pfad)!);
        File.WriteAllBytes(pfad, inhalt);
    }

    private static string Text(Bausteinverzeichnis verzeichnis, string schluessel)
    {
        var gelesen = verzeichnis.Lies(verzeichnis.Lies().Finde(schluessel)!);
        return gelesen.Ok ? gelesen.Wert : "Fehler: " + gelesen.Fehler;
    }

    private static string? Auf(Bausteinbestand bestand, string taste) =>
        bestand.Tasten.Finde(Kuerzel.Aus(taste)!.Value, Kuerzelmodus.Alle);

    [Fact]
    public void Der_erste_Start_legt_Ordner_Tasten_und_zwei_Beispiele_an_nur_fuer_den_Benutzer()
    {
        Datenordner.LegeAn(Daten, _warnungen.Add);
        var verzeichnis = Verzeichnis();
        var bestand = verzeichnis.Lies();

        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, File.GetUnixFileMode(Daten));
        Assert.Equal(["←", "↑", "→", "↓", "…"], new[] { "links", "hoch", "rechts", "runter", "." }
            .Select(t => Text(verzeichnis, Auf(bestand, t)!)));
        Assert.Equal("Viele Grüße", Text(verzeichnis, "datei:Grüße/Viele Grüße.txt"));
        Assert.Equal("[Fact]\npublic void Should_()\n{\n}", Text(verzeichnis, "datei:Beispiele.md#xUnit-Test"));
        Assert.Equal(("Viele Grüße", "Grüße"), (
            bestand.Finde("datei:Grüße/Viele Grüße.txt")!.Name, bestand.Finde("datei:Grüße/Viele Grüße.txt")!.Kategorie));
        Assert.Equal("Beispiele", bestand.Finde("datei:Beispiele.md#Erst ein Konzept")!.Kategorie);
        Assert.Contains("Keine Kennwörter hier", File.ReadAllText(Path.Combine(Daten, "LIESMICH.txt")));
        Assert.Empty(_warnungen);
    }

    [Fact]
    public void Geloeschtes_kommt_nicht_wieder_und_Vorhandenes_bleibt()
    {
        Datenordner.LegeAn(Daten, _warnungen.Add);
        Directory.Delete(Path.Combine(Daten, "bausteine"), recursive: true);
        File.WriteAllText(Path.Combine(Daten, "bausteine.json"), "{ \"tasten\": {} }");

        Datenordner.LegeAn(Daten, _warnungen.Add);

        Assert.False(Directory.Exists(Path.Combine(Daten, "bausteine")));
        Assert.Equal(0, Verzeichnis().Lies().Tasten.Anzahl);
    }

    [Fact]
    public void Vorlagen_sind_immer_da_und_jede_ist_ein_gueltiger_Text()
    {
        var verzeichnis = Verzeichnis();
        var vorlagen = verzeichnis.Lies().Bausteine.Values.Where(b => b.Herkunft == Herkunft.Vorlage).ToList();

        Assert.True(vorlagen.Count >= 31);
        Assert.All(vorlagen, v => Assert.True(verzeichnis.Lies(v).Ok, v.Schluessel));
        Assert.All(vorlagen, v => Assert.True(Regex.Count(Text(verzeichnis, v.Schluessel), "\\{cursor\\}") <= 1, v.Name));
        Assert.Equal("- [ ] ", Text(verzeichnis, "vorlage:kaestchen"));
        Assert.Equal("> ", Text(verzeichnis, "vorlage:zitat"));
        Assert.Equal("```\n{cursor}\n```", Text(verzeichnis, "vorlage:codeblock"));
        Assert.Equal("#!/usr/bin/env bash\nset -euo pipefail\n\n{cursor}", Text(verzeichnis, "vorlage:bash-kopf"));
        Assert.Equal(
            "try\n{\n    {cursor}\n}\ncatch (Exception ex)\n{\n    logger.LogError(ex, \"Operation failed\");\n    throw;\n}",
            Text(verzeichnis, "vorlage:try-catch"));
        Assert.Equal(["Code", "Datum und Zeit", "Grüße", "Markdown", "Prompts", "Zeichen"],
            vorlagen.Select(v => v.Kategorie).Distinct().Order(StringComparer.Ordinal));
        Assert.Equal(
            [
                "prompt-erst-konzept", "prompt-zweiter-blick", "prompt-review-auftrag", "prompt-stand-fortschreiben",
                "prompt-weiter", "prompt-am-stueck", "prompt-uebergabe", "prompt-notizkopf",
            ],
            vorlagen.Where(v => v.Kategorie == "Prompts").Select(v => v.Schluessel["vorlage:".Length..]));
        Assert.True(vorlagen.Single(v => v.Schluessel == "vorlage:prompt-notizkopf").MitPlatzhaltern);
        Assert.Equal("## {datum} {uhrzeit} · {cursor}", Text(verzeichnis, "vorlage:prompt-notizkopf"));
        var ansicht = Bausteinansicht.Baue(verzeichnis.Lies(), Kuerzelmodus.Alle);
        Assert.Equal(8, ansicht.Abschnitte.Single(a => a.Titel == "Prompts").Eintraege.Count);
    }

    [Fact]
    public void Ohne_bausteine_json_und_ohne_Angabe_tasten_gelten_die_Tasten_ab_Werk_mit_leerer_Angabe_keine()
    {
        Assert.Equal(("taste:links", "taste:."), LinksUndPunkt());

        Schreibe("bausteine.json", """{ "verweise": [] }""");
        Assert.Equal(("taste:links", "taste:."), LinksUndPunkt());

        // Eine vorhandene Angabe „tasten“ gilt, wie sie ist: nichts kommt hinzu.
        Schreibe("bausteine.json", """{ "tasten": { "links": { "text": "←" } } }""");
        Assert.Equal(("taste:links", null), LinksUndPunkt());

        Schreibe("bausteine.json", """{ "tasten": {} }""");
        Assert.Equal((null, null), LinksUndPunkt());
    }

    private (string?, string?) LinksUndPunkt()
    {
        var bestand = Verzeichnis().Lies();
        return (Auf(bestand, "links"), Auf(bestand, "."));
    }

    [Fact]
    public void Tasten_verweisen_auf_Text_Datei_Vorlage_und_reservierte_werden_uebergangen()
    {
        Schreibe("bausteine/a.txt", "A\n");
        Schreibe("bausteine.json", """
            {
              // Kommentare und das letzte Komma sind erlaubt
              "tasten": {
                "tab": { "text": "x" }, "enter": { "text": "x" }, ",": { "text": "x" },
                "G": { "baustein": "datei:a.txt" },
                "umschalt+ö": { "baustein": "vorlage:datum" },
                "c": { "text": "C" },
                "f5": { "baustein": "datei:fehlt.txt" },
                "h": { },
              },
            }
            """);

        var bestand = Verzeichnis().Lies();

        Assert.Equal(("datei:a.txt", "vorlage:datum", "taste:c", "datei:fehlt.txt"),
            (Auf(bestand, "g"), Auf(bestand, "umschalt+ö"), Auf(bestand, "c"), Auf(bestand, "f5")));
        Assert.Equal(4, bestand.Tasten.Anzahl);
        Assert.Null(bestand.Hinweis);
        Assert.Contains(_warnungen, w => w.Contains("„tab“", StringComparison.Ordinal));
        Assert.Contains(_warnungen, w => w.Contains("„,“", StringComparison.Ordinal));
        Assert.Contains(_warnungen, w => w.StartsWith("Strg+c", StringComparison.Ordinal));
    }

    [Fact]
    public void Angaben_gelten_je_Baustein_auch_fuer_Texttasten()
    {
        Schreibe("bausteine/a.md", "=== Eins\n1\n=== Zwei\n2\n");
        Schreibe("bausteine.json", """
            {
              "tasten": { "g": { "text": "←" } },
              "angaben": {
                "datei:a.md#Zwei": { "einfuegen": "wieEingefuegt", "sofort": true, "platzhalter": true, "danach": "zu",
                                     "stichworte": ["zwei"] },
                "taste:g": { "danach": "Offen" },
                "datei:a.md#Eins": { "einfuegen": "quatsch" }
              }
            }
            """);

        var bestand = Verzeichnis().Lies();
        var zwei = bestand.Finde("datei:a.md#Zwei")!;

        Assert.Equal((Einfuegeart.WieEingefuegt, true, true, Danach.Zu, "zwei"), (
            zwei.Angaben.Einfuegen, zwei.Angaben.Sofort, zwei.MitPlatzhaltern, zwei.Angaben.Danach,
            Assert.Single(zwei.Angaben.Stichworte)));
        Assert.Equal(Danach.Offen, bestand.Finde("taste:g")!.Angaben.Danach);
        Assert.Equal(Einfuegeart.Automatisch, bestand.Finde("datei:a.md#Eins")!.Angaben.Einfuegen);
        Assert.False(bestand.Finde("datei:a.md#Eins")!.MitPlatzhaltern);
        Assert.Contains(_warnungen, w => w.StartsWith("einfuegen", StringComparison.Ordinal));
    }

    [Fact]
    public void Aenderungen_an_Dateien_und_Tasten_gelten_beim_naechsten_Lesen()
    {
        Schreibe("bausteine/a.md", "=== Eins\nalt\n");
        var verzeichnis = Verzeichnis();
        var erster = verzeichnis.Lies();
        Assert.Same(erster, verzeichnis.Lies());

        Schreibe("bausteine/a.md", "=== Eins\nneu und länger\n=== Zwei\n2\n");

        var zweiter = verzeichnis.Lies();
        Assert.NotSame(erster, zweiter);
        Assert.Equal("neu und länger", Text(verzeichnis, "datei:a.md#Eins"));
        Assert.NotNull(zweiter.Finde("datei:a.md#Zwei"));

        File.Delete(Path.Combine(Daten, "bausteine/a.md"));
        Assert.Null(verzeichnis.Lies().Finde("datei:a.md#Eins"));
    }

    [Fact]
    public void Der_Text_wird_bei_jedem_Einsetzen_frisch_gelesen()
    {
        Schreibe("bausteine/a.txt", "erst");
        var verzeichnis = Verzeichnis();
        var baustein = verzeichnis.Lies().Finde("datei:a.txt")!;

        Schreibe("bausteine/a.txt", "dann");

        Assert.Equal("dann", verzeichnis.Lies(baustein).Wert);
    }

    [Fact]
    public void Ein_Verweis_ist_die_ganze_Datei_wird_frisch_gelesen_und_nie_geschrieben()
    {
        var fremd = Path.Combine(_ordner, "fremd.md");
        File.WriteAllText(fremd, "=== keine Marke\r\nzweite\r\n\r\n");
        File.CreateSymbolicLink(Path.Combine(_ordner, "link.md"), fremd);
        var zeit = File.GetLastWriteTimeUtc(fremd);
        Schreibe("bausteine.json", $$"""
            { "verweise": [
              { "id": "a", "datei": "{{Path.Combine(_ordner, "link.md")}}" },
              { "id": "b", "name": "Fehlt", "datei": "../gibt-es-nicht.md" },
              { "id": "heim", "datei": "~/fremd.md" },
              { "name": "ohne Kennung" }
            ] }
            """);
        var verzeichnis = Verzeichnis();

        Assert.Equal("=== keine Marke\nzweite\n", Text(verzeichnis, "verweis:a"));
        Assert.StartsWith("Fehler: Datei fehlt", Text(verzeichnis, "verweis:b"));
        Assert.Equal("=== keine Marke\nzweite\n", Text(verzeichnis, "verweis:heim"));
        Assert.Equal("link", verzeichnis.Lies().Finde("verweis:a")!.Name);
        Assert.Equal(zeit, File.GetLastWriteTimeUtc(fremd));
        Assert.Contains(_warnungen, w => w.Contains("Verweis ohne", StringComparison.Ordinal));

        File.WriteAllText(fremd, "geändert");
        Assert.Equal("geändert", Text(verzeichnis, "verweis:a"));
    }

    [Fact]
    public void Zu_gross_kein_UTF_8_Steuerzeichen_und_leer_ergeben_einen_Grund_statt_Text()
    {
        Schreibe("bausteine/gross.txt", new string('x', Textpruefung.HoechstensByte + 1));
        Schreibe("bausteine/bytes.txt", [0x61, 0xFF, 0x62]);
        Schreibe("bausteine/esc.txt", "a\e[201~b");
        Schreibe("bausteine/leer.txt", string.Empty);
        Schreibe("bausteine/riesig.md", new byte[5 * 1024 * 1024]);
        Schreibe("bausteine/genau.txt", new string('x', Textpruefung.HoechstensByte) + "\n");
        var verzeichnis = Verzeichnis();

        Assert.Contains("64 KiB", Text(verzeichnis, "datei:gross.txt"));
        Assert.Contains("UTF-8", Text(verzeichnis, "datei:bytes.txt"));
        Assert.Contains("Steuerzeichen", Text(verzeichnis, "datei:esc.txt"));
        Assert.Contains("leer", Text(verzeichnis, "datei:leer.txt"));
        Assert.Contains("zu groß", Text(verzeichnis, "datei:riesig.md"));
        Assert.Equal(Textpruefung.HoechstensByte, Text(verzeichnis, "datei:genau.txt").Length);
    }

    [Fact]
    public void Ein_Link_im_Kreis_nimmt_die_uebrigen_Bausteine_nicht_mit()
    {
        Schreibe("bausteine/gut.txt", "gut");
        var kreis = Path.Combine(Daten, "bausteine/kreis.txt");
        File.CreateSymbolicLink(kreis, Path.Combine(Daten, "bausteine/zurueck.txt"));
        File.CreateSymbolicLink(Path.Combine(Daten, "bausteine/zurueck.txt"), kreis);
        var verzeichnis = Verzeichnis();

        Assert.Equal("gut", Text(verzeichnis, "datei:gut.txt"));
        Assert.StartsWith("Fehler:", Text(verzeichnis, "datei:kreis.txt"));
    }

    [Fact]
    public void Versteckte_und_Sicherungsdateien_zaehlen_nicht_Unterordner_schon()
    {
        foreach (var name in new[] { ".versteckt.txt", "a.txt~", "a.md.bak", "#a.txt#", "bild.png", ".git/x.md" })
        {
            Schreibe("bausteine/" + name, "x");
        }

        Schreibe("bausteine/Prompts/Code/Kurz.MD", "k");

        var eigene = Verzeichnis().Lies().Bausteine.Values.Where(b => b.Herkunft == Herkunft.Datei).ToList();

        var einer = Assert.Single(eigene);
        Assert.Equal(("datei:Prompts/Code/Kurz.MD", "Kurz", "Prompts/Code"), (einer.Schluessel, einer.Name, einer.Kategorie));
    }

    [Fact]
    public void Bei_doppeltem_Namen_gilt_der_erste_und_der_Name_steht_nicht_im_Protokoll()
    {
        Schreibe("bausteine/a.md", "=== Geheimname\n1\n=== Geheimname\n2\n");
        var verzeichnis = Verzeichnis();

        Assert.Equal("1", Text(verzeichnis, "datei:a.md#Geheimname"));
        Assert.Contains("Geheimname", verzeichnis.Lies().Hinweis);
        Assert.DoesNotContain(_warnungen, w => w.Contains("Geheimname", StringComparison.Ordinal));
    }

    [Fact]
    public void Eine_kaputte_Datei_bleibt_eine_Kopie_entsteht_einmal_und_der_letzte_gute_Stand_gilt()
    {
        Schreibe("bausteine.json", """{ "tasten": { "g": { "text": "gut" } } }""");
        var verzeichnis = Verzeichnis();
        Assert.Equal("taste:g", Auf(verzeichnis.Lies(), "g"));
        const string Kaputt = """{ "tasten": { "g": { "text": "streng geheim" } }, }}}""";

        Schreibe("bausteine.json", Kaputt);
        var bestand = verzeichnis.Lies();

        Assert.Equal("gut", Text(verzeichnis, Auf(bestand, "g")!));
        Assert.Contains("beschädigt", bestand.Hinweis);
        Assert.Equal(Kaputt, File.ReadAllText(Path.Combine(Daten, "bausteine.json")));
        Assert.Equal(Kaputt, File.ReadAllText(Assert.Single(Directory.GetFiles(Daten, "bausteine.json.kaputt-*"))));
        Assert.DoesNotContain(_warnungen, w => w.Contains("geheim", StringComparison.Ordinal));

        // Ein neuer Dienst mit derselben kaputten Datei: die Pfeile, keine zweite Kopie.
        var neu = Verzeichnis().Lies();
        Assert.Equal("taste:links", Auf(neu, "links"));
        Assert.Single(Directory.GetFiles(Daten, "bausteine.json.kaputt-*"));
        Assert.False(File.Exists(Path.Combine(Daten, "bausteine.json.neu")));

        Schreibe("bausteine.json", """{ "tasten": { "h": { "text": "heil" } } }""");
        var heil = verzeichnis.Lies();
        Assert.Null(heil.Hinweis);
        Assert.Equal("taste:h", Auf(heil, "h"));
    }

    [Theory]
    [InlineData("""{ "fassung": 2, "tasten": { "g": { "text": "neu" } } }""", "neueren")]
    [InlineData("null", "beschädigt")]
    [InlineData("""{ "tasten": { "g": { "text": "\ud800" } } }""", "beschädigt")]
    public void Neueres_und_Unbrauchbares_bleibt_liegen_es_gelten_die_Pfeile(string inhalt, string hinweis)
    {
        Schreibe("bausteine.json", inhalt);

        var bestand = Verzeichnis().Lies();

        Assert.Contains(hinweis, bestand.Hinweis);
        Assert.Equal("taste:links", Auf(bestand, "links"));
        Assert.Equal(inhalt, File.ReadAllText(Path.Combine(Daten, "bausteine.json")));
    }

    [Theory]
    [InlineData(2999)]
    [InlineData(3000)]
    [InlineData(3001)]
    [InlineData(65536)]
    public void Kein_Stueck_ist_groesser_als_3000_Byte_und_zusammen_ergeben_sie_den_Text(int byteZahl)
    {
        // Ein bis vier Byte je Zeichen und eine Emoji-Verbindung, damit die Grenze mitten in eines fiele.
        var muster = "aü€🚀👨‍👩‍👧";
        var text = new StringBuilder();

        while (Encoding.UTF8.GetByteCount(text.ToString()) < byteZahl)
        {
            text.Append(muster);
        }

        var stuecke = Stueckelung.Teile(text.ToString()).ToList();

        Assert.Equal(text.ToString(), string.Concat(stuecke));
        Assert.All(stuecke, s => Assert.InRange(Encoding.UTF8.GetByteCount(s), 1, Stueckelung.HoechstensByte));
        // Jedes Stück beginnt an der Grenze eines sichtbaren Zeichens.
        var grenzen = StringInfo.ParseCombiningCharacters(text.ToString()).ToHashSet();
        var anfang = 0;
        Assert.All(stuecke, s =>
        {
            Assert.Contains(anfang, grenzen);
            anfang += s.Length;
        });
        Assert.Empty(Stueckelung.Teile(string.Empty));
        Assert.Equal(["ab", "cd", "e"], Stueckelung.Teile("abcde", 2));
        // Passt ein Zeichen allein in kein Stück, wird es doch geteilt, aber zwischen Codepunkten.
        Assert.Equal(["👨\u200d", "👩\u200d", "👧"], Stueckelung.Teile("👨‍👩‍👧", 7));
    }

    // Ein einziges sichtbares Zeichen mit 64 kB: die Zeit darf nicht mit dem Quadrat der Länge wachsen, sonst
    // schlägt der Wachhund zu, während das Einsetzen läuft.
    [Fact]
    public void Sehr_viele_Zusatzzeichen_an_einem_Zeichen_teilen_sich_in_einem_Durchlauf()
    {
        var text = "e" + new string('\u0301', 32_000);
        var uhr = System.Diagnostics.Stopwatch.StartNew();

        var stuecke = Stueckelung.Teile(text).ToList();

        Assert.InRange(uhr.ElapsedMilliseconds, 0, 500);
        Assert.Equal(text, string.Concat(stuecke));
        Assert.Equal(22, stuecke.Count);
        Assert.All(stuecke, s => Assert.InRange(Encoding.UTF8.GetByteCount(s), 1, Stueckelung.HoechstensByte));
    }

    [Fact]
    public void Jede_Nachricht_eines_langen_Textes_bleibt_unter_der_Grenze_von_Wayland()
    {
        var text = new string('ü', 40_000);

        Assert.All(Stueckelung.Teile(text), stueck =>
            Assert.InRange(new Schreiber().U(1).S(stueck).Nachricht(5, 1).Length, 1, Verbindung.HoechsteNachricht));
    }

    [Fact]
    public void Eine_zu_grosse_Nachricht_geht_gar_nicht_erst_hinaus()
    {
        using var draht = new Draht(_ordner);

        Assert.Throws<InvalidOperationException>(
            () => draht.Verbindung.Sende(3, 1, new Schreiber().S(new string('x', 4100))));
        draht.Verbindung.Sende(3, 1, new Schreiber().U(7));

        var puffer = new byte[8192];
        Assert.Equal(12, draht.Gegenseite.Receive(puffer)); // nur die zweite Nachricht
    }

    [Fact]
    public void Ein_Fehler_in_einem_Empfaenger_wird_gefangen_die_uebrigen_Nachrichten_kommen_an()
    {
        using var draht = new Draht(_ordner);
        var fehler = new List<Exception>();
        var angekommen = new List<uint>();
        draht.Verbindung.Fehlerfang = fehler.Add;
        draht.Verbindung.Lausche(10, (_, _) => throw new FormatException("x"));
        draht.Verbindung.Lausche(11, (_, leser) => angekommen.Add(leser.U()));

        draht.Gegenseite.Send([.. new Schreiber().U(1).Nachricht(10, 0), .. new Schreiber().U(2).Nachricht(11, 0)]);
        draht.Verbindung.Lies();

        Assert.IsType<FormatException>(Assert.Single(fehler));
        Assert.Equal([2u], angekommen);
    }

    [Fact]
    public void Verbindungsverlust_beendet_hart_anderes_schliesst_nur_das_Feld()
    {
        using var draht = new Draht(_ordner);
        var (meldungen, zu, hart) = (new List<string>(), 0, 0);
        var schutz = new Absturzschutz(meldungen.Add, () => zu++, () => hart++);

        schutz.Schuetze(() => throw new FormatException("Inhalt, der nicht ins Protokoll gehört"));
        Assert.Equal((1, 0), (zu, hart));
        Assert.DoesNotContain(meldungen, m => m.Contains("Inhalt", StringComparison.Ordinal));
        Assert.Contains("FormatException", meldungen[0]);

        draht.Gegenseite.Close();
        schutz.Schuetze(draht.Verbindung.Lies);
        Assert.Equal((1, 1), (zu, hart));

        schutz.Schuetze(() => throw new SocketException((int)SocketError.ConnectionReset));
        Assert.Equal(2, hart);

        var scheitert = new Absturzschutz(meldungen.Add, () => throw new FormatException(), () => hart++);
        scheitert.Schuetze(() => throw new FormatException());
        Assert.Equal(3, hart);
    }

    [Fact]
    public void Die_neuen_Einstellungen_haben_Vorgaben_und_unbrauchbare_Werte_werden_ersetzt()
    {
        var vorgabe = Optionen.Lade(Path.Combine(_ordner, "fehlt.json"), _warnungen.Add);

        Assert.Equal(("~/Emoji-Feld", "alle", true, true), (
            vorgabe.Datenordner, vorgabe.Kuerzel, vorgabe.NachLangemSchliessen, vorgabe.Zielerkennung));
        Assert.Contains("org.kde.konsole", vorgabe.Terminals);
        Assert.Equal((Kuerzelmodus.Alle, true), (
            vorgabe.Einstellungen().Kuerzel, vorgabe.Einstellungen().NachLangemSchliessen));

        var datei = Path.Combine(_ordner, "optionen.json");
        File.WriteAllText(datei, """
            { "kuerzel": "OhnePfeile", "nachLangemSchliessen": false, "zielerkennung": false, "datenordner": " " }
            """);
        var gelesen = Optionen.Lade(datei, _warnungen.Add);
        Assert.Equal((Kuerzelmodus.OhnePfeile, false, false, "~/Emoji-Feld"), (
            gelesen.KuerzelWert(), gelesen.Einstellungen().NachLangemSchliessen, gelesen.Zielerkennung, gelesen.Datenordner));
        Assert.Empty(_warnungen);

        File.WriteAllText(datei, """{ "kuerzel": "1", "terminals": null }""");
        var falsch = Optionen.Lade(datei, _warnungen.Add);
        Assert.Equal((Kuerzelmodus.Alle, "alle"), (falsch.KuerzelWert(), falsch.Kuerzel));
        Assert.NotEmpty(falsch.Terminals);
        Assert.Single(_warnungen);
    }

    [Fact]
    public void Leere_Pfade_und_null_in_einem_Befehl_weichen_der_Vorgabe_mit_Meldung()
    {
        var vorgabe = Optionen.Lade(Path.Combine(_ordner, "fehlt.json"), _warnungen.Add);
        var datei = Path.Combine(_ordner, "leer.json");
        File.WriteAllText(datei, """
            { "emojiTestPfad": "", "emojiSchriftPfad": " ", "verlaufPfad": "", "zuletztPfad": "",
              "eigeneNamenPfad": "", "startbestandPfad": "", "editor": [""], "ordnerBefehl": [null],
              "ersatzbefehl": ["programm", null] }
            """);

        var gelesen = Optionen.Lade(datei, _warnungen.Add);

        Assert.Equal((vorgabe.EmojiTestPfad, vorgabe.EmojiSchriftPfad), (gelesen.EmojiTestPfad, gelesen.EmojiSchriftPfad));
        Assert.All(
            new[] { gelesen.VerlaufPfad, gelesen.ZuletztPfad, gelesen.EigeneNamenPfad, gelesen.StartbestandPfad },
            Assert.Null);
        Assert.Equal(vorgabe.Editor, gelesen.Editor);
        Assert.Equal(vorgabe.OrdnerBefehl, gelesen.OrdnerBefehl);
        Assert.Equal(vorgabe.Ersatzbefehl, gelesen.Ersatzbefehl);
        Assert.Equal(9, _warnungen.Count);
    }

    // Abschalten und eigene Befehle bleiben, wie sie sind, auch mit einem leeren Argument.
    [Fact]
    public void Ein_leerer_Befehl_und_ein_leeres_Argument_bleiben_stehen()
    {
        var datei = Path.Combine(_ordner, "befehle.json");
        File.WriteAllText(datei, """{ "ersatzbefehl": [], "editor": ["kate", ""] }""");

        var gelesen = Optionen.Lade(datei, _warnungen.Add);

        Assert.Empty(gelesen.Ersatzbefehl);
        Assert.Equal(["kate", ""], gelesen.Editor);
        Assert.Empty(_warnungen);
    }

    // Ein nachgestellter Compositor: er bietet die Liste an und meldet ein Fenster.
    [Fact]
    public void Der_Fensterbeobachter_erkennt_das_aktive_Terminal_und_gibt_geschlossene_Fenster_frei()
    {
        using var draht = new Draht(_ordner);
        var schlicht = false;
        var beobachter = new Fensterbeobachter(
            draht.Verbindung, new Terminalliste(["org.kde.konsole"], ["org.kde.kate"]), () => schlicht);
        Assert.Equal(Ziel.Unbekannt, beobachter.Aktuell);

        // Registry (Objekt 2) und das Ende der Rundreise (Objekt 3) liegen schon bereit.
        draht.Melde(2, 0, new Schreiber().U(1).S("org_kde_plasma_window_management").U(20));
        draht.Melde(3, 0, new Schreiber().U(0));
        Assert.True(beobachter.Binde());
        draht.Gesendet();

        draht.Melde(4, 4, new Schreiber().U(1).S("abc")); // window_with_uuid
        draht.Verbindung.Lies();
        var (objekt, opcode) = Assert.Single(draht.Gesendet());
        Assert.Equal((4u, 2), (objekt, opcode)); // get_window_by_uuid

        draht.Melde(5, 1, new Schreiber().S("org.kde.konsole"));
        draht.Melde(5, 0, new Schreiber().S("Titel, den niemand liest"));
        draht.Melde(5, 2, new Schreiber().U(1));
        draht.Verbindung.Lies();
        Assert.Equal(new Ziel(Zieltyp.Terminal, "org.kde.konsole") { Fenster = "abc" }, beobachter.Aktuell);
        Assert.Contains("org.kde.konsole", Zeichenketten(beobachter)); // die Suche sieht, was gemerkt ist
        Assert.DoesNotContain(Zeichenketten(beobachter), s => s.Contains("niemand", StringComparison.Ordinal));

        draht.Melde(5, 1, new Schreiber().S("org.kde.kate"));
        draht.Verbindung.Lies();
        Assert.Equal(Zieltyp.Anderes, beobachter.Aktuell.Typ);
        schlicht = true; // das Terminal in Kate
        Assert.Equal(Zieltyp.Terminal, beobachter.Aktuell.Typ);

        draht.Melde(5, 5, new Schreiber()); // unmapped
        draht.Verbindung.Lies();
        Assert.Equal(Ziel.Unbekannt, beobachter.Aktuell);
        Assert.Equal((5u, 7), Assert.Single(draht.Gesendet())); // destroy
    }

    // Alle Zeichenketten, die vom Objekt aus erreichbar sind; die Verbindung samt Empfangspuffer zählt nicht.
    private static List<string> Zeichenketten(object wurzel)
    {
        var gefunden = new List<string>();
        var gesehen = new HashSet<object>(ReferenceEqualityComparer.Instance);
        var offen = new Stack<object>([wurzel]);

        while (offen.TryPop(out var objekt))
        {
            if (objekt is string text)
            {
                gefunden.Add(text);
            }
            else if (objekt is not (Verbindung or Delegate) && gesehen.Add(objekt))
            {
                var teile = objekt is System.Collections.IEnumerable liste
                    ? liste.Cast<object?>()
                    : objekt.GetType()
                        .GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
                        .Where(f => !f.FieldType.IsPrimitive)
                        .Select(f => f.GetValue(objekt));

                foreach (var teil in teile.OfType<object>())
                {
                    offen.Push(teil);
                }
            }
        }

        return gefunden;
    }

    // Eine Wayland-Verbindung mit selbst gehaltener Gegenseite.
    private sealed class Draht : IDisposable
    {
        public Draht(string ordner)
        {
            var pfad = Path.Combine(ordner, "w");
            using var lauscher = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            lauscher.Bind(new UnixDomainSocketEndPoint(pfad));
            lauscher.Listen(1);
            Verbindung = Verbindung.Zu(pfad);
            Gegenseite = lauscher.Accept();
            File.Delete(pfad);
        }

        public Verbindung Verbindung { get; }

        public Socket Gegenseite { get; }

        public void Melde(uint objekt, ushort opcode, Schreiber argumente) =>
            Gegenseite.Send(argumente.Nachricht(objekt, opcode));

        /// <summary>Objekt und Opcode jeder Nachricht, die die Verbindung bisher geschickt hat.</summary>
        public List<(uint Objekt, int Opcode)> Gesendet()
        {
            var nachrichten = new List<(uint, int)>();
            var puffer = new byte[8192];
            var laenge = Gegenseite.Available > 0 ? Gegenseite.Receive(puffer) : 0;

            for (var ab = 0; ab < laenge;)
            {
                var kopf = BitConverter.ToUInt32(puffer, ab + 4);
                nachrichten.Add((BitConverter.ToUInt32(puffer, ab), (int)(kopf & 0xFFFF)));
                ab += (int)(kopf >> 16);
            }

            return nachrichten;
        }

        public void Dispose()
        {
            Verbindung.Dispose();
            Gegenseite.Dispose();
        }
    }
}
