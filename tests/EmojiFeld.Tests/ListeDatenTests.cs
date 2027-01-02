using System.Text;
using System.Text.Json;
using EmojiFeld.Anwendung;
using EmojiFeld.Daten;
using EmojiFeld.Dienst;
using EmojiFeld.Kern;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Tests;

/// <summary>
/// Die Liste gegen den echten Datenordner: ohne Änderung bleibt die Datei Byte für Byte, mit einer ändern sich
/// genau diese Bytes. Dazu die neuen Angaben in „entwurf.json“ und in der Konfiguration.
/// </summary>
public sealed class ListeDatenTests : IDisposable
{
    private const int TasteE = 18;
    private const int TasteL = 38;
    private const int F2 = Tastencodes.F2;
    private const string Schluessel = "ablauf:a.ablauf#Lauf";

    // Kennung, CRLF, Notizen, Leerzeilen, Einrückung, eine unbekannte Zeile und ein zweiter Eintrag.
    private const string Datei = "Notiz vorweg\r\n=== Lauf\r\n# erste Notiz\r\n\r\n  takt 40\r\n\ttext \"abc\"   \r\n"
        + "klick 1 2\r\npause 500\r\n\r\n=== Zweiter\r\ntext \"bleibt\"\r\n";

    private static readonly byte[] Kennung = [0xEF, 0xBB, 0xBF];

    private static readonly Feldmass Mass = new(40, new Rastermass(10, 6)) { Knoepfe = true };

    private readonly string _wurzel = Directory.CreateTempSubdirectory("ef-l-").FullName;
    private readonly string _ordner;
    private readonly Attrappe _welt = new() { Mass = Mass };
    private readonly Uhr _uhr = new();
    private readonly List<string> _warnungen = [];

    public ListeDatenTests()
    {
        _ordner = Directory.CreateDirectory(Path.Combine(_wurzel, "daten")).FullName;
        Directory.CreateDirectory(Path.Combine(_ordner, "bausteine"));
        File.WriteAllBytes(Pfad, Bytes(Datei));

        foreach (var (code, zeichen) in new[] { (TasteE, "e"), (TasteL, "l"), (6, "5"), (8, "7"), (11, "0") })
        {
            _welt.Belegung[code] = zeichen;
            _welt.Beschriftung[code] = zeichen;
        }
    }

    public void Dispose() => Directory.Delete(_wurzel, recursive: true);

    private string Pfad => Path.Combine(_ordner, "bausteine", "a.ablauf");

    private static byte[] Bytes(string text) => [.. Kennung, .. Encoding.UTF8.GetBytes(text)];

    private Feldsteuerung Starte()
    {
        var verzeichnis = new Bausteinverzeichnis(_ordner, p => p, _warnungen.Add, mitAblaeufen: true);
        var ablage = new Bausteinablage(verzeichnis, _warnungen.Add);
        var namen = new Eintragsschreiber(ablage, verzeichnis, _warnungen.Add);
        var ausgaenge = _welt.Ausgaenge() with
        {
            Bausteine = verzeichnis,
            Inhalt = verzeichnis,
            Ablaufinhalt = verzeichnis,
            Ablage = ablage,
            Eintraege = namen,
            Texte = new Eintragstexte(ablage, verzeichnis, namen, _warnungen.Add),
        };
        var einstellungen = new Feldeinstellungen(
            Mass.Raster, 5, 3, TimeSpan.FromMilliseconds(400), TimeSpan.FromMilliseconds(40), Tastencodes.Punkt,
            Tippmodus.Suchen)
        {
            Kuerzel = Kuerzelmodus.Alle,
            Bausteine = true,
            Ablaeufe = true,
        };
        var feld = new Feldsteuerung(ausgaenge, einstellungen, Mass, _uhr);
        Assert.True(feld.Starte().Ok);
        feld.TextfeldAktiviert();
        Assert.Equal(Umschaltergebnis.Geoeffnet, feld.Umschalten());
        return feld;
    }

    private static void Tippe(Feldsteuerung feld, params int[] codes)
    {
        foreach (var code in codes)
        {
            feld.Taste(1, code, gedrueckt: true);
            feld.Taste(2, code, gedrueckt: false);
        }
    }

    private static void Strg(Feldsteuerung feld, params int[] codes)
    {
        feld.Taste(1, Tastencodes.StrgLinks, gedrueckt: true);
        Tippe(feld, codes);
        feld.Taste(2, Tastencodes.StrgLinks, gedrueckt: false);
    }

    // „Lauf“ in der Liste der Bausteine suchen, Zahnrad, „E“.
    private Feldsteuerung Bearbeite()
    {
        var feld = Starte();

        for (var i = 0; feld.Stand.Ansicht != "Bausteine"; i++)
        {
            Assert.True(i < 8);
            Strg(feld, Tastencodes.Tab);
        }

        Tippe(feld, Tastencodes.Pos1);

        for (var i = 0; _welt.Rasterbild!.Gewaehlt!.Schluessel != Schluessel; i++)
        {
            Assert.True(i < 60, Schluessel + " steht nicht in der Liste");
            Tippe(feld, Tastencodes.Runter);
        }

        Tippe(feld, F2, TasteE);
        Assert.True(feld.Stand.Editor);
        Assert.True(_welt.Editorbild!.Entwurf.AlsListe);
        return feld;
    }

    [Fact]
    public void Oeffnen_Liste_Text_Liste_und_Speichern_ohne_Aenderung_lassen_die_Datei_bytegleich()
    {
        var feld = Bearbeite();
        var stand = File.GetLastWriteTimeUtc(Pfad);

        Tippe(feld, Tastencodes.Runter, Tastencodes.Ende, Tastencodes.Pos1);
        Strg(feld, TasteL);
        Strg(feld, TasteL);
        feld.Rollen(2);
        Tippe(feld, Tastencodes.Runter, Tastencodes.Enter, Tastencodes.Enter);
        Strg(feld, Tastencodes.Enter);

        Assert.False(feld.Stand.Editor);
        Assert.Equal(Bytes(Datei), File.ReadAllBytes(Pfad));
        Assert.Equal(stand, File.GetLastWriteTimeUtc(Pfad));
        Assert.Empty(_warnungen);
    }

    public static TheoryData<int[], string, string> Aenderungen() => new()
    {
        // Ein Pausenwert: Pos1 wählt die Notiz, darunter Takt, Text, „klick“ und die Pause.
        { [Tastencodes.Ende, Tastencodes.Hoch, Tastencodes.Enter, Tastencodes.Ruecktaste, Tastencodes.Ruecktaste,
            Tastencodes.Ruecktaste, 8, 6, 11, Tastencodes.Enter], "pause 500", "pause 750" },
        // Der Text wird eine Pause: Einrückung und Leerraum dahinter bleiben.
        { [Tastencodes.Rechts, Tastencodes.Rechts], "\ttext \"abc\"   ", "\tpause 500   " },
        // Die Zeile löschen nimmt sie samt ihrem Umbruch.
        { [Tastencodes.Entf], "\ttext \"abc\"   \r\n", "" },
        // Ein neuer Schritt steht darunter, mit dem Umbruch der Datei.
        { [Tastencodes.Einfg], "\ttext \"abc\"   \r\n", "\ttext \"abc\"   \r\ntext \"\"\r\n" },
    };

    [Theory]
    [MemberData(nameof(Aenderungen))]
    public void Eine_Aenderung_in_der_Liste_aendert_genau_diese_Bytes(int[] tasten, string alt, string neu)
    {
        var feld = Bearbeite();

        Tippe(feld, tasten);
        Strg(feld, Tastencodes.Enter);

        Assert.False(feld.Stand.Editor);
        Assert.Equal(Bytes(Datei.Replace(alt, neu, StringComparison.Ordinal)), File.ReadAllBytes(Pfad));
        Assert.Empty(_warnungen);
    }

    [Fact]
    public void Schieben_an_der_gesperrten_Zeile_vorbei_tauscht_nur_die_beiden_Zeilen()
    {
        var feld = Bearbeite();

        Strg(feld, Tastencodes.Runter); // der Text am „klick“ vorbei
        Strg(feld, Tastencodes.Enter);

        Assert.Equal(
            Bytes(Datei.Replace("\ttext \"abc\"   \r\nklick 1 2", "klick 1 2\r\n\ttext \"abc\"   ", StringComparison.Ordinal)),
            File.ReadAllBytes(Pfad));
    }

    // ---- Der neue Ablauf ----

    [Fact]
    public void Die_Vorlage_der_Liste_ist_eine_Notiz_und_ein_Schritt_die_der_Text_Ansicht_bleibt_ausfuehrlich()
    {
        var verzeichnis = new Bausteinverzeichnis(_ordner, p => p, _warnungen.Add, mitAblaeufen: true);
        var ablage = new Bausteinablage(verzeichnis, _warnungen.Add);

        Assert.Equal("# Keine Kennwörter hineinschreiben: alles ist Klartext.\ntext \"Hallo\"", ablage.Listenvorlage);
        Assert.EndsWith("\n" + ablage.Listenvorlage, ablage.Ablaufvorlage);
        Assert.Contains("# wiederhole 3", ablage.Ablaufvorlage);
    }

    // ---- entwurf.json ----

    private static Entwurf Entwurf(Ablaufansicht? ansicht, bool imWert = false, bool aufPlus = false) =>
        new(Titelziel.Bearbeiten, Schluessel, "Lauf")
        {
            Titel = Editierpuffer.Am("Lauf"),
            Inhalt = new(Herkunft.Ablauf, "pause 1") { Puffer = Editierpuffer.Aus("pause 12", 7, 7), Stand = "s" },
            Ansicht = ansicht,
            ImWert = imWert,
            AufPlus = aufPlus,
        };

    private string Entwurfsdatei => Path.Combine(_wurzel, "entwurf.json");

    private EntwurfDatei Speicher() => new(Entwurfsdatei, _warnungen.Add);

    [Theory]
    [InlineData(Ablaufansicht.Liste, true, false)]
    [InlineData(Ablaufansicht.Liste, false, true)]
    [InlineData(Ablaufansicht.Text, false, false)]
    [InlineData(null, false, false)]
    public void Ansicht_Wert_und_Plus_stehen_im_Entwurf_und_kommen_zurueck(
        Ablaufansicht? ansicht, bool imWert, bool aufPlus)
    {
        Assert.True(Speicher().Speichere(Entwurf(ansicht, imWert, aufPlus)));

        var geladen = Speicher().Lade().Entwurf!;

        Assert.Equal((ansicht, imWert, aufPlus, 7), (geladen.Ansicht, geladen.ImWert, geladen.AufPlus,
            geladen.Inhalt!.Puffer.Cursor));
        Assert.Empty(_warnungen);
    }

    // Eine Datei ohne die Felder bleibt lesbar; ohne sie entsteht auch keines, eine ältere Fassung liest wie bisher.
    [Fact]
    public void Die_Felder_sind_freiwillig_und_die_Fassung_bleibt()
    {
        Speicher().Speichere(Entwurf(null));
        var json = File.ReadAllText(Entwurfsdatei);
        var felder = JsonDocument.Parse(json).RootElement.EnumerateObject().Select(p => p.Name).ToList();

        Assert.DoesNotContain(felder, f => f is "ansicht" or "imWert" or "aufPlus");
        Assert.Equal(1, JsonDocument.Parse(json).RootElement.GetProperty("fassung").GetInt32());

        Speicher().Speichere(Entwurf(Ablaufansicht.Liste, imWert: true));
        var neu = JsonDocument.Parse(File.ReadAllText(Entwurfsdatei)).RootElement;
        Assert.Equal(("Liste", true), (neu.GetProperty("ansicht").GetString(), neu.GetProperty("imWert").GetBoolean()));
    }

    [Fact]
    public void Eine_unbekannte_Ansicht_macht_die_Datei_nicht_zum_falschen_Entwurf()
    {
        Speicher().Speichere(Entwurf(Ablaufansicht.Liste));
        File.WriteAllText(Entwurfsdatei, File.ReadAllText(Entwurfsdatei).Replace("\"Liste\"", "7", StringComparison.Ordinal));

        var geladen = Speicher().Lade();

        Assert.Null(geladen.Entwurf);
        Assert.NotNull(geladen.Hinweis);
    }

    // ---- Konfiguration ----

    [Theory]
    [InlineData(null, Ablaufansicht.Liste, false)]
    [InlineData("\"liste\"", Ablaufansicht.Liste, false)]
    [InlineData("\"TEXT\"", Ablaufansicht.Text, false)]
    [InlineData("\"tabelle\"", Ablaufansicht.Liste, true)]
    [InlineData("null", Ablaufansicht.Liste, true)]
    [InlineData("\"\"", Ablaufansicht.Liste, true)]
    public void AblaufAnsicht_ist_liste_oder_text_sonst_gilt_mit_Warnung_die_Vorgabe(
        string? wert, Ablaufansicht dann, bool warnt)
    {
        var pfad = Path.Combine(_wurzel, "emoji-feld.json");
        File.WriteAllText(pfad, wert is null ? "{}" : $$"""{ "ablaufAnsicht": {{wert}} }""");

        var optionen = Optionen.Lade(pfad, _warnungen.Add);

        Assert.Equal(dann, optionen.Einstellungen().AblaufAnsicht);
        Assert.Equal(warnt, _warnungen.Any(w => w.StartsWith("AblaufAnsicht", StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData(13, 20)]
    [InlineData(8, 14)]
    [InlineData(32, 44)]
    public void Die_Zeile_der_Liste_richtet_sich_nach_der_Schriftgroesse(int schrift, int hoehe)
    {
        Assert.Equal(hoehe, new Optionen { Schriftgroesse = schrift }.Mass().Listenzeilenhoehe);
    }
}
