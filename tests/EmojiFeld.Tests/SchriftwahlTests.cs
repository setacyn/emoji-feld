using EmojiFeld.Zeichnen;
using SkiaSharp;

namespace EmojiFeld.Tests;

/// <summary>Welche Festschrift gilt und wie Ersatzschriften gesucht und zusammengeführt werden.</summary>
public sealed class SchriftwahlTests
{
    // Das System liefert für eine fehlende Familie eine andere, hier „Anders“.
    [Theory]
    [InlineData("Noto Sans Mono", "Noto Sans Mono", "Consolas", "Courier New")]
    [InlineData("Consolas", "Courier New", "Consolas")]
    [InlineData("Courier New", "Courier New")]
    [InlineData("Noto Sans Mono")]
    public void Die_Festschrift_ist_die_erste_installierte_Familie(string erwartet, params string[] installiert)
    {
        Assert.Equal(erwartet, Schriftbild.Festschrift(name => installiert.Contains(name) ? name : "Anders"));
    }

    [Fact]
    public void Wie_das_System_den_Namen_schreibt_ist_gleich_und_ohne_Schrift_gilt_die_erste()
    {
        Assert.Equal("Consolas", Schriftbild.Festschrift(name => name == "Consolas" ? "CONSOLAS" : null));
        Assert.Equal("Noto Sans Mono", Schriftbild.Festschrift(_ => null));
    }

    [Fact]
    public void Die_Festschrift_dieses_Rechners_ist_dicktengleich()
    {
        using var bild = new Schriftbild(new Aussehen());

        var schmal = bild.Fest.Breite(new string('i', 40), 12);
        var breit = bild.Fest.Breite(new string('W', 40), 12);

        Assert.True(Math.Abs(schmal - breit) < 0.5, $"{Schriftbild.Festschrift()}: i {schmal}, W {breit}");
    }

    // Wie ein System, das je Suche ein neues Objekt derselben Schrift liefert.
    private static SKTypeface Frisch(int zeichen)
    {
        var vorlage = SKFontManager.Default.MatchCharacter(zeichen);
        Assert.NotNull(vorlage);
        var daten = vorlage.OpenStream(out var stelle);
        return SKTypeface.FromStream(daten, stelle);
    }

    [Fact]
    public void Neue_Objekte_derselben_Ersatzschrift_werden_zu_einem()
    {
        var geliefert = new List<SKTypeface>();
        using var satz = new Textsatz(suche: zeichen =>
        {
            geliefert.Add(Frisch(zeichen));
            return geliefert[^1];
        });
        var erstes = satz.Breite("\u16A0", 12); // Runen kennt die Grundschrift nicht

        var beide = satz.Breite("\u16A0\u16A2", 12);

        Assert.Equal(2, geliefert.Count);
        Assert.Equal(geliefert[0].FamilyName, SKFontManager.Default.MatchCharacter(0x16A2).FamilyName);
        Assert.NotEqual(IntPtr.Zero, geliefert[0].Handle);
        // Das zweite wird verworfen. Zu sehen ist der Aufruf nur an selbst erzeugten Objekten wie hier; an Schriften,
        // die das System verwaltet, ist er ohne Wirkung.
        Assert.Equal(IntPtr.Zero, geliefert[1].Handle);
        Assert.True(beide > erstes);
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 3)]
    public void Fuer_ostasiatische_Zeichen_wird_auf_Wunsch_erst_die_letzte_Ersatzschrift_gefragt(bool merken, int suchen)
    {
        var gesucht = new List<int>();
        using var satz = new Textsatz(merkeErsatz: merken, suche: zeichen =>
        {
            gesucht.Add(zeichen);
            return Frisch(zeichen);
        });

        satz.Breite("\u4E00\u4E01\u4E03", 12);

        Assert.Equal(suchen, gesucht.Count);
    }

    [Fact]
    public void Kennt_die_gemerkte_Schrift_ein_Zeichen_nicht_wird_gesucht()
    {
        var gesucht = new List<int>();
        using var satz = new Textsatz(merkeErsatz: true, suche: zeichen =>
        {
            gesucht.Add(zeichen);
            return Frisch(0x16A0); // eine Runenschrift: das nächste ostasiatische Zeichen kennt sie nicht
        });

        satz.Breite("\u4E00\u4E01", 12);

        Assert.Equal([0x4E00, 0x4E01], gesucht);
    }

    [Fact]
    public void Gemerkt_wird_nur_fuer_ostasiatische_Zeichen()
    {
        var gesucht = new List<int>();
        using var satz = new Textsatz(merkeErsatz: true, suche: zeichen =>
        {
            gesucht.Add(zeichen);
            return Frisch(zeichen);
        });

        satz.Breite("\u4E00\u16A0\u4E01", 12);

        Assert.Equal([0x4E00, 0x16A0], gesucht);
    }
}
