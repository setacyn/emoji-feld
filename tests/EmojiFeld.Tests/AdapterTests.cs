using System.Diagnostics;
using System.Net.Sockets;
using System.Text;
using EmojiFeld.Anwendung;
using EmojiFeld.Daten;
using EmojiFeld.Dienst;
using EmojiFeld.Kern;
using EmojiFeld.Wayland;
using EmojiFeld.Zeichnen;
using SkiaSharp;

namespace EmojiFeld.Tests;

/// <summary>Daten, Konfiguration und Drahtformat ohne Compositor.</summary>
public sealed class AdapterTests : IDisposable
{
    private const int Empfangsfrist = 5000;
    private readonly string _ordner = Directory.CreateTempSubdirectory("emoji-feld-test-").FullName;

    public void Dispose() => Directory.Delete(_ordner, recursive: true);

    [Fact]
    public void Aus_der_Unicode_Liste_kommen_die_vollstaendigen_samt_einheitlicher_Hauttoene()
    {
        const string liste = """
            # group: Smileys & Emotion
            1F600                                                  ; fully-qualified     # 😀 E1.0 grinning face
            2639                                                   ; unqualified         # ☹ E0.7 frowning face
            # group: People & Body
            261D FE0F                                              ; fully-qualified     # ☝️ E0.6 index pointing up
            261D 1F3FD                                             ; fully-qualified     # ☝🏽 E1.0 index pointing up: medium
            1F9D1 1F3FB 200D 1F91D 200D 1F9D1 1F3FF                ; fully-qualified     # x E12.0 gemischte Töne
            # group: Component
            1F9B0                                                  ; fully-qualified     # 🦰 E11.0 red hair
            """;

        var zeilen = EmojiTest.Lies(new StringReader(liste)).ToList();

        Assert.Equal(["😀", "☝️", "☝🏽"], zeilen.Select(z => z.Zeichen));
        Assert.Equal([null, null, "☝"], zeilen.Select(z => z.Basis));
    }

    [Fact]
    public void Der_Katalog_traegt_Namen_Stichwoerter_Toene_Symbole_und_Kaomoji()
    {
        var pfad = Path.Combine(_ordner, "emoji-test.txt");
        File.WriteAllText(pfad, """
            # group: Smileys & Emotion
            1F600 ; fully-qualified # 😀 E1.0 grinning face
            263A FE0F ; fully-qualified # ☺️ E0.6 smiling face
            1F44B ; fully-qualified # 👋 E0.6 waving hand
            1F44B 1F3FB ; fully-qualified # 👋🏻 E1.0 waving hand: light skin tone
            """);

        var katalog = new Emojikatalog(pfad).Lade().Wert!;

        var smileys = Assert.Single(katalog.Emojis);
        Assert.Equal(["grinsendes Gesicht", "lächelndes Gesicht", "winkende Hand"], smileys.Emojis.Select(e => e.Name));
        Assert.Contains("lachen", smileys.Emojis[0].Woerter);
        Assert.Contains("grinning face", smileys.Emojis[0].Woerter);
        Assert.Equal(["👋", "👋🏻"], smileys.Emojis[2].Toene);
        Assert.Contains(katalog.Symbole, k => k.Emojis.Any(e => e.Zeichen == "€" && e.Schrift));
        Assert.Contains(katalog.Kaomoji, k => k.Emojis.Any(e => e.Name == "Schulterzucken"));
        Assert.True(smileys.Emojis[0].Rang < int.MaxValue);
    }

    [Fact]
    public void Eine_fehlende_Liste_ist_ein_Fehler_keine_Ausnahme()
    {
        Assert.False(new Emojikatalog(Path.Combine(_ordner, "fehlt")).Lade().Ok);
    }

    [Fact]
    public void Der_Verlauf_ueberlebt_die_Datei_und_behaelt_die_Vorgaengerfassung()
    {
        var pfad = Path.Combine(_ordner, "neu", "verlauf.json");
        var datei = new VerlaufDatei(pfad, null, Assert.Fail);
        Assert.Empty(datei.Lade().Zuletzt);

        var erster = Verlauf.Leer.Benutzt("👨‍👩‍👧").Hefte("🇩🇪").MitTon("👋", "👋🏻");
        datei.Speichere(erster);
        datei.Speichere(erster.Benutzt("€"));

        var gelesen = datei.Lade();
        Assert.Equal(["€", "👨‍👩‍👧"], gelesen.Zuletzt);
        Assert.Equal(["🇩🇪"], gelesen.Favoriten);
        Assert.Equal((1, "👋🏻"), (gelesen.Zaehler["€"], gelesen.Toene["👋"]));
        Assert.Equal(["👨‍👩‍👧"], new VerlaufDatei(pfad + ".vorher", null, Assert.Fail).Lade().Zuletzt);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{ abgebrochen")]
    [InlineData("null")]
    public void Eine_kaputte_Datei_wird_beiseitegelegt_und_die_Vorgaengerfassung_gilt(string inhalt)
    {
        var pfad = Path.Combine(_ordner, "verlauf.json");
        var warnungen = new List<string>();
        var datei = new VerlaufDatei(pfad, null, warnungen.Add);
        datei.Speichere(Verlauf.Leer.Benutzt("a"));
        datei.Speichere(Verlauf.Leer.Benutzt("b"));
        File.WriteAllText(pfad, inhalt);

        var gelesen = datei.Lade();

        Assert.Equal(["a"], gelesen.Zuletzt);
        var beiseite = Assert.Single(Directory.GetFiles(_ordner, "verlauf.json.kaputt-*"));
        Assert.Equal(inhalt, File.ReadAllText(beiseite));
        Assert.NotEmpty(warnungen);
    }

    [Fact]
    public void Eine_Datei_aus_neuerer_Version_wird_nicht_ueberschrieben()
    {
        var pfad = Path.Combine(_ordner, "verlauf.json");
        File.WriteAllText(pfad, """{ "fassung": 2, "neues": true }""");
        var datei = new VerlaufDatei(pfad, null, _ => { });

        Assert.Empty(datei.Lade().Zuletzt);
        datei.Speichere(Verlauf.Leer.Benutzt("a"));

        Assert.Contains("neues", File.ReadAllText(pfad));
    }

    [Fact]
    public void Beim_ersten_Start_kommt_der_Bestand_der_KDE_Auswahl()
    {
        var bestand = Path.Combine(_ordner, "staterc");
        File.WriteAllText(bestand, "[Anderes]\nrecent=x\n[Emojier]\nrecent=😘,👍\nrecentDescriptions=a,b\n");

        var verlauf = new VerlaufDatei(Path.Combine(_ordner, "verlauf.json"), bestand, Assert.Fail).Lade();

        Assert.Equal(["😘", "👍"], verlauf.Zuletzt);
        Assert.Empty(verlauf.Zaehler); // gezählt wird nur, was über das Feld kam
    }

    [Fact]
    public void Die_Liste_der_frueheren_Fassung_wird_uebernommen_und_bleibt_liegen()
    {
        var alt = Path.Combine(_ordner, "zuletzt.txt");
        var bestand = Path.Combine(_ordner, "staterc");
        var pfad = Path.Combine(_ordner, "verlauf.json");
        File.WriteAllLines(alt, ["🎯", "👨‍👩‍👧", "", "🚀"]);
        File.WriteAllText(bestand, "[Emojier]\nrecent=🚀,😘\n");
        var datei = new VerlaufDatei(pfad, bestand, Assert.Fail) { FruehereListe = alt };

        var verlauf = datei.Lade();
        Assert.Equal(["🎯", "👨‍👩‍👧", "🚀", "😘"], verlauf.Zuletzt); // Eigenes zuerst, ohne Doppel

        datei.Speichere(verlauf.Benutzt("✅"));
        File.WriteAllLines(alt, ["später"]);
        Assert.Equal(["✅", "🎯", "👨‍👩‍👧", "🚀", "😘"], datei.Lade().Zuletzt); // nur einmal übernommen
        Assert.True(File.Exists(alt));
    }

    [Fact]
    public void Ohne_Bestand_der_KDE_Auswahl_reicht_die_fruehere_Liste()
    {
        var alt = Path.Combine(_ordner, "zuletzt.txt");
        File.WriteAllText(alt, "🎯\n🚀\n");

        var datei = new VerlaufDatei(Path.Combine(_ordner, "verlauf.json"), null, Assert.Fail) { FruehereListe = alt };

        Assert.Equal(["🎯", "🚀"], datei.Lade().Zuletzt);
    }

    [Fact]
    public void Eigene_Namen_entstehen_als_Vorlage_und_werden_nach_Aenderung_neu_gelesen()
    {
        var pfad = Path.Combine(_ordner, "k", "namen.txt");
        var warnungen = new List<string>();
        var datei = new EigeneNamenDatei(pfad, warnungen.Add);

        var leer = datei.Lade();
        Assert.Empty(leer);
        Assert.True(File.Exists(pfad));
        Assert.Same(leer, datei.Lade());

        File.AppendAllText(pfad, "🚀 = Abflug, deploy, los\n👍 = , passt\nunsinn\n#️⃣ = Raute\n");
        var namen = datei.Lade();

        Assert.Equal(("Abflug", "deploy los"), (namen["🚀"].Name, string.Join(' ', namen["🚀"].Stichwoerter)));
        Assert.Null(namen["👍"].Name);
        Assert.Equal("Raute", namen["#⃣"].Name);
        Assert.Single(warnungen);
    }

    [Fact]
    public void Die_Farben_kommen_aus_dem_KDE_Schema_sonst_aus_der_Vorgabe()
    {
        var pfad = Path.Combine(_ordner, "kdeglobals");
        File.WriteAllText(pfad, "[Colors:View]\nBackgroundNormal=1,2,3\n[Colors:Selection]\nBackgroundNormal=kaputt\n");

        var farben = KdeFarben.Lade(pfad, Assert.Fail);

        Assert.Equal(new SKColor(1, 2, 3), farben.Grund);
        Assert.Equal(Farbschema.Dunkel.Markierung, farben.Markierung);
    }

    [Fact]
    public void Jeder_Konfigurationsschluessel_steht_im_README()
    {
        var readme = File.ReadAllText(Path.Combine(Wurzel(), "README.md"));

        Assert.All(typeof(Optionen).GetProperties(), eigenschaft => Assert.Contains(
            $"\"{char.ToLowerInvariant(eigenschaft.Name[0])}{eigenschaft.Name[1..]}\":", readme));
    }

    [Fact]
    public void Aussehen_und_Masse_folgen_der_Konfiguration()
    {
        var warnungen = new List<string>();
        var optionen = new Optionen { FarbeGrund = "1,2,3", FarbeSchrift = "bunt", Rand = 4, ZellePx = 40 };

        var aussehen = optionen.Aussehen(Farbschema.Dunkel, warnungen.Add);

        Assert.Equal((100, new SKColor(1, 2, 3), Farbschema.Dunkel.Schrift),
            (aussehen.Deckkraft, aussehen.Farben.Grund, aussehen.Farben.Schrift));
        Assert.Single(warnungen);
        Assert.Equal(2 * 4 + 10 * 40, optionen.Mass().Breite);
    }

    private static string Wurzel([System.Runtime.CompilerServices.CallerFilePath] string hier = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(hier)!, "..", ".."));

    [Fact]
    public void Unbrauchbare_Konfiguration_warnt_und_nimmt_die_Vorgaben()
    {
        var pfad = Path.Combine(_ordner, "k.json");
        var warnungen = new List<string>();
        File.WriteAllText(pfad, """{ "spalten": 8, "zeilen": 999, /* Kommentar */ "tippen": "durchreichen" }""");

        var optionen = Optionen.Lade(pfad, warnungen.Add);
        Assert.Equal((8, 6, Tippmodus.Durchreichen), (optionen.Spalten, optionen.Zeilen, optionen.Tippmodus()));
        Assert.Single(warnungen);
        Assert.Equal(Reihenfolge.BeimOeffnen, optionen.Einstellungen().Reihenfolge);
        Assert.Equal(Reihenfolge.Sofort, new Optionen { Reihenfolge = "Sofort" }.ReihenfolgeWert());

        File.WriteAllText(pfad, """{ "tippen": "raten" }""");
        Assert.Equal(Tippmodus.Suchen, Optionen.Lade(pfad, warnungen.Add).Tippmodus());
        Assert.Equal((Nachputzen.Puffer, (Nachputzen?)null), (Optionen.NachputzenVon("Puffer"), Optionen.NachputzenVon("x")));
        File.WriteAllText(pfad, "{ kaputt");
        Assert.Equal(10, Optionen.Lade(pfad, warnungen.Add).Spalten);
        Assert.Equal(3, warnungen.Count);
    }

    [Theory]
    [InlineData(0u, 8u, true)] // Zweck Passwort
    [InlineData(0xC0u, 0u, true)] // verdeckt und vertraulich
    [InlineData(0x40u, 0u, true)]
    [InlineData(0x80u, 0u, true)]
    [InlineData(0x7u, 0u, false)]
    [InlineData(0u, 12u, false)] // Terminal
    public void Passwortfelder_werden_erkannt(uint hinweise, uint zweck, bool passwort)
    {
        Assert.Equal(passwort, Eingabemethode.IstPasswort(hinweise, zweck));
    }

    [Fact]
    public void Nachricht_und_Leser_sprechen_dasselbe_Drahtformat()
    {
        var nachricht = new Schreiber().U(7).S("abcd").I(-2).Fix(1.5).Nachricht(3, 9);

        Assert.Equal(8 + 4 + 4 + 8 + 4 + 4, nachricht.Length);
        Assert.Equal([3, 0, 0, 0, 9, 0, 32, 0], nachricht[..8]);
        Assert.Equal("abcd", Encoding.ASCII.GetString(nachricht, 16, 4));
        var leser = new Leser(nachricht[8..]);
        Assert.Equal((7u, "abcd", -2, 1.5), (leser.U(), leser.S(), leser.I(), leser.Fix()));
    }

    [Fact]
    public void Der_Wachhund_bellt_nur_bei_Arbeit_mit_Griff()
    {
        var griff = false;
        var hund = new Wachhund(TimeSpan.FromMilliseconds(1), () => griff, () => { });

        hund.Arbeitet();
        Thread.Sleep(20);
        Assert.False(hund.Haengt());
        griff = true;
        Assert.True(hund.Haengt());
        hund.Ruht();
        Assert.False(hund.Haengt());
    }

    [Fact]
    public async Task Der_Steuersocket_antwortet_und_weist_den_zweiten_Dienst_ab()
    {
        var pfad = Path.Combine(_ordner, "s");
        using var socket = Steuersocket.Oeffne(pfad).Wert!;
        var bedient = Task.Run(() => socket.Bediene(befehl => "war " + befehl));

        Assert.Equal("war stand", Steuersocket.Sende(pfad, "stand").Wert);
        await bedient.WaitAsync(TimeSpan.FromSeconds(5));
        var zweiter = Task.Run(() => Steuersocket.Oeffne(pfad));
        socket.Bediene(_ => "belegt");
        Assert.False((await zweiter).Ok);

        // Unter Windows setzt das Programm am Socket nichts; er erbt die Rechte seines Ordners.
        if (!OperatingSystem.IsWindows())
        {
            Rechte.NurIch(pfad);
        }
    }

    [Fact]
    public async Task Eine_volle_Warteschlange_haelt_die_Befehlszeile_nicht_ohne_Ende_fest()
    {
        var pfad = Path.Combine(_ordner, "voll");
        var lauscher = Lauscher(pfad);
        var (wartende, gesehen) = FuelleWarteschlange(pfad);

        try
        {
            var gesendet = Anrufen(pfad, "umschalten");
            Assert.True(Beendet(gesendet), $"nach 10 s noch unterwegs; {gesehen}");
            var (antwort, dauer) = await gesendet;
            var bericht = $"{dauer}, Antwort: {(antwort.Ok ? antwort.Wert : antwort.Fehler)}; {gesehen}";

            Assert.False(antwort.Ok, bericht);
            Assert.True(dauer >= TimeSpan.FromSeconds(2.5) && dauer <= TimeSpan.FromSeconds(8), bericht);
        }
        finally
        {
            lauscher.Dispose(); // weckt auch einen Anrufer, der noch beim Verbinden wartet
            wartende.ForEach(s => s.Dispose());
        }
    }

    [Fact]
    public async Task Wird_in_der_Frist_wieder_angenommen_kommt_der_Befehl_an()
    {
        var pfad = Path.Combine(_ordner, "spaet");
        using var lauscher = Lauscher(pfad);
        var (wartende, gesehen) = FuelleWarteschlange(pfad);
        var uhr = Stopwatch.StartNew();
        var gesendet = Anrufen(pfad, "umschalten");
        Thread.Sleep(300);
        var vorzeitig = gesendet.IsCompleted;
        Assert.False(
            vorzeitig, vorzeitig ? $"{uhr.Elapsed}: {(await gesendet).Antwort.Fehler}; {gesehen}" : string.Empty);

        // Erst fragen, dann annehmen: wartet weniger als gedacht, bliebe „Accept“ sonst für immer stehen.
        for (var nummer = 1; nummer <= wartende.Count; nummer++)
        {
            Assert.True(
                lauscher.Poll(TimeSpan.FromSeconds(5), SelectMode.SelectRead), $"Annahme {nummer}: {gesehen}");
            lauscher.Accept().Dispose();
        }

        var da = lauscher.Poll(TimeSpan.FromSeconds(5), SelectMode.SelectRead);
        var gescheitert = gesendet.IsCompleted ? (await gesendet).Antwort.Fehler : "der Anrufer wartet noch";
        Assert.True(da, $"{uhr.Elapsed}: {gescheitert}; {gesehen}");
        using var kunde = lauscher.Accept();
        kunde.ReceiveTimeout = Empfangsfrist;
        // Nimmt das System nicht in Anrufreihenfolge an, ist hier ein stummer Wartender: dann sagt die Meldung das.
        Assert.True(
            kunde.Poll(TimeSpan.FromSeconds(5), SelectMode.SelectRead),
            $"{uhr.Elapsed}: der Angenommene schweigt, der eigene Anrufer ist fertig: {gesendet.IsCompleted}; {gesehen}");
        var puffer = new byte[64];
        var gelesen = kunde.Receive(puffer);
        kunde.Send(Encoding.UTF8.GetBytes("geoeffnet\n"));

        Assert.True(
            Encoding.UTF8.GetString(puffer, 0, gelesen) == "umschalten\n", $"{uhr.Elapsed}, {gelesen} Byte; {gesehen}");
        var (antwort, _) = await gesendet;
        Assert.True(antwort.Ok, $"{uhr.Elapsed}: {(antwort.Ok ? string.Empty : antwort.Fehler)}; {gesehen}");
        Assert.Equal("geoeffnet", antwort.Wert);
        wartende.ForEach(s => s.Dispose());
    }

    // Stellvertreter: abgewiesen wird hier von einem Socket, auf dem noch niemand hört. Die volle Warteschlange, bei der
    // Windows „NoBufferSpaceAvailable“ meldet (gemessen), stellen die beiden Fälle davor her.
    [Fact]
    public async Task Eine_abgewiesene_Verbindung_wird_wiederholt_bis_jemand_annimmt()
    {
        var pfad = Path.Combine(_ordner, "noch");
        using var lauscher = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        lauscher.Bind(new UnixDomainSocketEndPoint(pfad));
        var gesendet = Anrufen(pfad, "umschalten", wiederholenBei: SocketError.ConnectionRefused);
        Thread.Sleep(300);
        var vorzeitig = gesendet.IsCompleted;
        Assert.False(vorzeitig, vorzeitig ? (await gesendet).Antwort.Fehler : string.Empty);

        lauscher.Listen(1);
        Assert.True(lauscher.Poll(TimeSpan.FromSeconds(5), SelectMode.SelectRead), "niemand ruft mehr an");
        using var kunde = lauscher.Accept();
        kunde.ReceiveTimeout = Empfangsfrist;
        var puffer = new byte[64];
        var gelesen = kunde.Receive(puffer);
        kunde.Send(Encoding.UTF8.GetBytes("geoeffnet\n"));

        Assert.Equal("umschalten\n", Encoding.UTF8.GetString(puffer, 0, gelesen));
        Assert.Equal("geoeffnet", (await gesendet).Antwort.Wert);
    }

    [Fact]
    public async Task Wiederholt_wird_nur_bis_zur_Frist_und_solange_die_Datei_da_ist()
    {
        var pfad = Path.Combine(_ordner, "tot");
        using var niemand = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        niemand.Bind(new UnixDomainSocketEndPoint(pfad));

        var gesendet = Anrufen(pfad, "stand", wiederholenBei: SocketError.ConnectionRefused);
        Assert.True(Beendet(gesendet), "nach 10 s noch unterwegs");
        var (antwort, dauer) = await gesendet;
        Assert.False(antwort.Ok);
        Assert.True(dauer >= TimeSpan.FromSeconds(2.5) && dauer <= TimeSpan.FromSeconds(8), $"{dauer}: {antwort.Fehler}");

        var uhr = Stopwatch.StartNew();
        Assert.False(Steuersocket.Sende(
            Path.Combine(_ordner, "fehlt"), "stand", wiederholenBei: SocketError.ConnectionRefused).Ok);
        Assert.InRange(uhr.Elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(2));
    }

    // Nur der angegebene Fehler: eine liegengebliebene Datei, auf der niemand hört, hält so niemanden auf.
    [Fact]
    public async Task Ein_anderer_Fehler_als_der_angegebene_wird_nicht_wiederholt()
    {
        var pfad = Path.Combine(_ordner, "liegt");
        using var niemand = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        niemand.Bind(new UnixDomainSocketEndPoint(pfad));

        var gesendet = Anrufen(pfad, "stand", wiederholenBei: SocketError.NoBufferSpaceAvailable);
        Assert.True(Beendet(gesendet), "nach 10 s noch unterwegs");
        var (antwort, dauer) = await gesendet;

        Assert.False(antwort.Ok);
        Assert.True(dauer < TimeSpan.FromSeconds(2), $"{dauer}: {antwort.Fehler}");
    }

    // Der Anruf auf eigenem Faden, und bis zur Antwort kein „await“: beides hinge sonst an freien Pool-Threads, während
    // die Frist von 3 s läuft. Die Dauer misst der Faden selbst.
    private static Task<(Ergebnis<string> Antwort, TimeSpan Dauer)> Anrufen(
        string pfad, string befehl, SocketError? wiederholenBei = null) => Task.Factory.StartNew(
            () =>
            {
                var uhr = Stopwatch.StartNew();
                var antwort = Steuersocket.Sende(pfad, befehl, wiederholenBei);
                return (antwort, uhr.Elapsed);
            },
            CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);

    private static bool Beendet(Task anruf) => ((IAsyncResult)anruf).AsyncWaitHandle.WaitOne(TimeSpan.FromSeconds(10));

    private static Socket Lauscher(string pfad)
    {
        var lauscher = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        lauscher.Bind(new UnixDomainSocketEndPoint(pfad));
        lauscher.Listen(0);
        return lauscher;
    }

    // Verbindet, ohne dass jemand annimmt, bis kein weiterer Anrufer mehr Platz hat. Dazu, was dabei zu sehen war.
    private static (List<Socket> Wartende, string Gesehen) FuelleWarteschlange(string pfad)
    {
        var wartende = new List<Socket>();
        // Unter Windows warten bei der verlangten Länge 0 fünf Anrufer (gemessen).
        var hoechstens = OperatingSystem.IsWindows() ? 256 : 16;

        while (wartende.Count < hoechstens)
        {
            var anrufer = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified) { Blocking = false };

            if (Abweisung(anrufer, pfad) is { } grund)
            {
                anrufer.Dispose();
                return (wartende, $"{wartende.Count} wartend, dann {grund}");
            }

            wartende.Add(anrufer);
        }

        throw new InvalidOperationException($"Die Warteschlange wird nicht voll: {wartende.Count} wartend.");
    }

    // Null, wenn der Anrufer einen Platz hat. Unter Windows meldet auch ein laufender Versuch „WouldBlock“: dort
    // entscheidet erst, was danach kommt.
    private static string? Abweisung(Socket anrufer, string pfad)
    {
        try
        {
            anrufer.Connect(new UnixDomainSocketEndPoint(pfad));
            return null;
        }
        catch (SocketException e) when (OperatingSystem.IsWindows() && e.SocketErrorCode == SocketError.WouldBlock)
        {
            if (anrufer.Poll(TimeSpan.FromSeconds(1), SelectMode.SelectWrite))
            {
                return null;
            }

            var fehler = (int)anrufer.GetSocketOption(SocketOptionLevel.Socket, SocketOptionName.Error)!;
            return fehler == 0 ? "noch nach 1 s in Arbeit" : $"abgewiesen ({(SocketError)fehler})";
        }
        catch (SocketException e)
        {
            return $"abgewiesen ({e.SocketErrorCode})";
        }
    }
}
