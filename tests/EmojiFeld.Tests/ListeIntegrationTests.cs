using System.Diagnostics;
using System.Text.Json;
using EmojiFeld.Daten;
using EmojiFeld.Dienst;
using EmojiFeld.Kern;
using EmojiFeld.Kern.Ablaeufe;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Tests;

/// <summary>
/// Der Ablauf als Liste im echten Dienst: nur mit Tasten und nur mit der Maus geschrieben, der Entwurf nach dem
/// Abschuss, gehaltene Taste und Doppelklick.
/// </summary>
[Trait("Ebene", "Integration")]
public sealed class ListeIntegrationTests
{
    private const int TasteA = 30;
    private const int TasteB = 48;
    private const int TasteE = 18;
    private const int TasteX = 45;
    private const int TasteZ = 44;
    private const int Taste1 = 2;
    private const int Taste0 = 11;
    private const int F2 = Tastencodes.F2;
    private const string Kopf = "# Keine Kennwörter hineinschreiben: alles ist Klartext.\n";

    private static readonly Feldmass Mass = new Optionen().Mass();

    private static string Ablaeufe(Testdesktop desktop) =>
        Path.Combine(desktop.Datenordner, "bausteine", "Abläufe.ablauf");

    private static string Probe(Testdesktop desktop) => Path.Combine(desktop.Datenordner, "bausteine", "a.ablauf");

    private static void Datei(Testdesktop desktop, string inhalt)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Probe(desktop))!);
        File.WriteAllText(Probe(desktop), inhalt);
    }

    private static void Oeffne(Testdesktop desktop) => Assert.Equal("geoeffnet", desktop.Feld("umschalten"));

    private static void Mit(Testdesktop desktop, int zusatz, params int[] codes)
    {
        desktop.Druecke(zusatz, true);
        desktop.Tippe(codes);
        desktop.Druecke(zusatz, false);
    }

    private static void Strg(Testdesktop desktop, params int[] codes) => Mit(desktop, Tastencodes.StrgLinks, codes);

    private static void Warte(Testdesktop desktop, string datei, string inhalt) => desktop.Warte(
        () => File.Exists(datei) && File.ReadAllText(datei) == inhalt,
        $"nicht gespeichert, da steht: {(File.Exists(datei) ? File.ReadAllText(datei) : "(nichts)")}", 3000);

    // Der Ablauf heißt „a“: suchen, Zahnrad, „E“.
    private static void Bearbeite(Testdesktop desktop)
    {
        Oeffne(desktop);
        desktop.Tippe(TasteA, F2, TasteE);
        Assert.True(desktop.Ist("editor"), "der Editor ist nicht offen");
    }

    // So oft hat der Dienst als Eingabemethode diese Anfrage an KWin geschickt.
    private static int Anfragen(Testdesktop desktop, string name) => desktop.Protokoll.Split('\n')
        .Count(z => z.Contains("zwp_input_method_context_v1", StringComparison.Ordinal)
            && z.Contains($".{name}(", StringComparison.Ordinal));

    [DesktopFact]
    public void Nur_mit_Tasten_entsteht_ein_neuer_Ablauf_und_nichts_kommt_im_Programm_an()
    {
        using var desktop = new Testdesktop(waylandProtokoll: true);
        var dialog = desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        Oeffne(desktop);

        // Vom Anfang zurück in den letzten Abschnitt der „Bausteine“, dort ans Ende und eins zurück: „＋ Neuer Ablauf“.
        Mit(desktop, Tastencodes.UmschaltLinks, Tastencodes.Tab);
        Assert.Equal("Bausteine", desktop.Stand().GetProperty("ansicht").GetString());
        desktop.Tippe(Tastencodes.Ende, Tastencodes.Links, Tastencodes.Enter);
        Assert.True(desktop.Ist("editor"), "„Neuer Ablauf“ öffnet den Editor nicht");
        var tasten = Anfragen(desktop, "key");

        desktop.Tippe(TasteX, Tastencodes.Enter); // Titel „x“
        desktop.Tippe(Tastencodes.Enter, TasteA, TasteB, Tastencodes.Enter); // Text „ab“ statt der Vorlage
        desktop.Tippe(Tastencodes.Einfg, Tastencodes.Rechts); // Taste: Enter
        desktop.Tippe(Tastencodes.Einfg, Tastencodes.Rechts, Tastencodes.Rechts); // Pause
        Strg(desktop, Tastencodes.Hoch); // die Pause vor die Taste
        desktop.Tippe(Tastencodes.Entf);
        Strg(desktop, TasteZ);
        Strg(desktop, Tastencodes.Enter);

        Warte(desktop, Ablaeufe(desktop), $"=== x\n{Kopf}text \"ab\"\npause 500\ntaste enter\n");
        Assert.False(desktop.Ist("editor"));
        Assert.Equal(tasten, Anfragen(desktop, "key"));
        Assert.Equal(0, Anfragen(desktop, "commit_string"));
        desktop.Tippe(Tastencodes.Esc, Tastencodes.Enter);
        Assert.Equal(string.Empty, Testdesktop.Inhalt(dialog));
    }

    // Wie der Dienst die Liste gerade zeigt: derselbe Text, gewählt die Zeile „gewaehlt“.
    private static Editorblatt Blatt(string text, int gewaehlt)
    {
        var zeilen = Ablaufliste.Lies(text);
        var puffer = Editierpuffer.Am(text);
        var entwurf = new Entwurf(Titelziel.NeuerAblauf, null, string.Empty)
        {
            Inhalt = new(Herkunft.Ablauf, text) { Puffer = puffer.Setze(zeilen[gewaehlt].Ende) },
            Ansicht = Ablaufansicht.Liste,
        };
        return new Editorblatt(entwurf);
    }

    private static void Klicke(Testdesktop desktop, Rechteck feld, double anteil = 0.5, bool doppelt = false)
    {
        var panel = desktop.Panel();
        var (x, y) = (panel.X + feld.X + (feld.Breite * anteil), panel.Y + feld.Y + (feld.Hoehe / 2.0));

        if (doppelt)
        {
            desktop.Doppelklicke(x, y);
        }
        else
        {
            desktop.Klicke(x, y);
        }
    }

    // Ein Knopf der Liste, wenn dieser Text dasteht und diese Zeile gewählt ist.
    private static void Klicke(
        Testdesktop desktop, string text, int gewaehlt, Zielart art, int? index = null, double anteil = 0.5,
        bool doppelt = false) => Klicke(
            desktop,
            Mass.Editorplaetze(Blatt(text, gewaehlt))
                .First(p => p.Art == art && (index is null || p.Index == index)).Feld,
            anteil, doppelt);

    [DesktopFact]
    public void Nur_mit_der_Maus_entsteht_ein_neuer_Ablauf()
    {
        using var desktop = new Testdesktop();
        desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        Oeffne(desktop);

        // Reiter „Bausteine“, mit dem Rad ans Ende, „＋ Neuer Ablauf“.
        var breite = Mass.Raster.Spalten * Mass.Zelle / 5;
        Klicke(desktop, new Rechteck(Mass.Rand + (4 * breite), Mass.Rand, breite, Mass.Ansichtsleiste));
        var bestand = new Bausteinverzeichnis(desktop.Datenordner, p => p, _ => { }, mitAblaeufen: true).Lies();
        var liste = Auswahl.Oeffne(
            [Bausteinansicht.Baue(bestand, Kuerzelmodus.Alle, mitAblaeufen: true)], Mass.Raster);
        var rasten = 0;

        while (liste.Gewaehlt != (IEintrag)Aktion.Ordner)
        {
            Assert.True(rasten < 200, "das Ende der Liste ist nicht zu erreichen");
            liste = liste.Bewege(Bewegung.Runter).Bewege(Bewegung.Runter);
            rasten++;
        }

        var panel = desktop.Panel();
        desktop.Rad(panel.X + (panel.Breite / 2), panel.Y + (panel.Hoehe / 2), rasten);
        Klicke(desktop, Mass.Ordne(liste).First(p => p.Art == Zielart.Eintrag
            && liste.Aktuell.Eintrag(p.Index) == (IEintrag)Aktion.NeuerAblauf).Feld);
        Assert.True(desktop.Ist("editor"), "„Neuer Ablauf“ öffnet den Editor nicht");

        var eins = Kopf + "text \"Hallo\"";
        Klicke(desktop, eins, 1, Zielart.Wertfeld, 1, anteil: 0.08, doppelt: true); // das Wort markieren
        desktop.Tippe(TasteA, TasteB);
        var zwei = Kopf + "text \"ab\"";
        Klicke(desktop, zwei, 1, Zielart.SchrittNeu);
        var drei = zwei + "\ntext \"\"";
        Klicke(desktop, drei, 2, Zielart.Zeilenart, anteil: 0.8); // Taste
        var vier = zwei + "\ntaste enter";
        Klicke(desktop, vier, 2, Zielart.SchrittNeu);
        var fuenf = vier + "\ntext \"\"";
        Klicke(desktop, fuenf, 3, Zielart.Zeilenart, anteil: 0.8); // Taste
        Klicke(desktop, vier + "\ntaste enter", 3, Zielart.Zeilenart, anteil: 0.8); // Pause
        var sechs = vier + "\npause 500";
        Klicke(desktop, sechs, 3, Zielart.ZeileHoch);
        var getauscht = zwei + "\npause 500\ntaste enter";
        Klicke(desktop, getauscht, 2, Zielart.ZeileLoeschen, doppelt: true); // ein Doppelklick löscht eine Zeile
        var kopf = Mass.Editorplaetze(Blatt(vier, 2)).First(p => p.Art == Zielart.Rueckgaengig).Feld;
        Klicke(desktop, kopf);
        Klicke(desktop, getauscht, 2, Zielart.Ansichtswahl, doppelt: true); // ein Doppelklick wechselt einmal
        Klicke(desktop, getauscht, 2, Zielart.Ansichtswahl); // und zurück in die Liste
        Klicke(desktop, getauscht, 2, Zielart.Einsetzen);

        Warte(desktop, Ablaeufe(desktop), $"=== Neuer Ablauf\n{getauscht}\n");
        Assert.False(desktop.Ist("editor"));
    }

    [DesktopFact]
    public void Nach_dem_Abschuss_stehen_Ansicht_Zeile_und_Wert_wieder_da_und_Verwerfen_fragt()
    {
        using var desktop = new Testdesktop();
        Datei(desktop, "text \"alt\"\ntaste tab\npause 500\n");
        var dialog = desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        Bearbeite(desktop);
        desktop.Tippe(Tastencodes.Runter, Tastencodes.Runter, Tastencodes.Enter, Taste0); // Pause 5000
        Assert.Equal("geschlossen", desktop.Feld("umschalten"));
        var entwurf = Path.Combine(desktop.Ordner, "state", "emoji-feld", "entwurf.json");
        desktop.Warte(() => File.Exists(entwurf), "kein Entwurf", 3000);
        var gemerkt = JsonDocument.Parse(File.ReadAllText(entwurf)).RootElement;
        Assert.Equal(("Liste", true), (gemerkt.GetProperty("ansicht").GetString(), gemerkt.GetProperty("imWert").GetBoolean()));

        // Hart beenden; KWin startet neu, danach ein neues Textfeld.
        var alt = desktop.Stand().GetProperty("pid").GetInt32();

        using (var dienst = Process.GetProcessById(alt))
        {
            dienst.Kill();
        }

        desktop.Warte(
            () => desktop.Feld("stand") is var s && s.StartsWith('{')
                && JsonDocument.Parse(s).RootElement.GetProperty("pid").GetInt32() != alt,
            "kein Neustart", 15_000);
        dialog.Kill();
        desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        Oeffne(desktop);
        Assert.True(desktop.Ist("editor"), "der Entwurf kommt nicht wieder");

        desktop.Tippe(Taste1); // weiter im Wert derselben Zeile
        Assert.Equal("text \"alt\"\ntaste tab\npause 500\n", File.ReadAllText(Probe(desktop)));
        desktop.Tippe(Tastencodes.Esc, Tastencodes.Esc); // aus dem Wert, dann die Rückfrage
        Assert.True(desktop.Ist("editor"), "Esc verwirft ohne Rückfrage");
        desktop.Tippe(Tastencodes.Esc); // weiter
        Strg(desktop, Tastencodes.Enter);

        Warte(desktop, Probe(desktop), "text \"alt\"\ntaste tab\npause 50001\n");
    }

    [DesktopFact]
    public void Gehaltene_Entf_loescht_im_Dienst_nur_eine_Zeile()
    {
        using var desktop = new Testdesktop();
        Datei(desktop, "pause 1\npause 2\npause 3\npause 4\n");
        desktop.MitTextfeld("kdialog", "--inputbox", "Probe");
        Bearbeite(desktop);

        desktop.Druecke(Tastencodes.Entf, true);
        Thread.Sleep(1500);
        desktop.Druecke(Tastencodes.Entf, false);
        Strg(desktop, Tastencodes.Enter);

        Warte(desktop, Probe(desktop), "pause 2\npause 3\npause 4\n");
    }
}
