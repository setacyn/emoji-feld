using EmojiFeld.Daten;

namespace EmojiFeld.Tests;

/// <summary>Ersetzen, Löschen und Übernehmen über den Anschluss, auch bei nur lesbaren Dateien.</summary>
public sealed class DateirechteTests : IDisposable
{
    private readonly string _ordner = Directory.CreateTempSubdirectory("ef-d-").FullName;

    public void Dispose()
    {
        Rechte.Beschreibbar(_ordner);
        Directory.Delete(_ordner, recursive: true);
    }

    private string Datei(string name, string inhalt)
    {
        var pfad = Path.Combine(_ordner, name);
        File.WriteAllText(pfad, inhalt);
        return pfad;
    }

    [Fact]
    public void Eine_nur_lesbare_Datei_laesst_sich_ersetzen_und_entfernen()
    {
        var ziel = Datei("ziel", "alt");
        var neu = Datei("neu", "neu");
        Rechte.NurLesen(ziel);

        Dateirechte.Hier.Ersetze(neu, ziel);

        Assert.Equal("neu", File.ReadAllText(ziel));
        Assert.False(File.Exists(neu));
        Rechte.NurLesen(ziel);

        Dateirechte.Hier.Entferne(ziel);
        Dateirechte.Hier.Entferne(ziel); // fehlt sie, geschieht nichts

        Assert.False(File.Exists(ziel));
    }

    [Fact]
    public void Scheitert_das_Ersetzen_bleibt_die_Datei_wie_sie_war()
    {
        var ziel = Datei("ziel", "alt");
        Rechte.NurLesen(ziel);

        Assert.ThrowsAny<IOException>(() => Dateirechte.Hier.Ersetze(Path.Combine(_ordner, "fehlt"), ziel));

        Rechte.PruefeNurLesen(ziel);
        Assert.Equal("alt", File.ReadAllText(ziel));
    }

    [Fact]
    public void Nur_fuer_mich_und_die_Rechte_des_Vorbilds_nehmen_den_Schreibschutz_auch_weg()
    {
        var vorbild = Datei("vorbild", "v");
        var datei = Datei("datei", "d");
        Rechte.Enger(vorbild);
        Rechte.NurLesen(datei);

        Dateirechte.Hier.Uebernimm(vorbild, datei);
        Rechte.PruefeSchreibbar(datei);

        Rechte.NurLesen(vorbild);
        Dateirechte.Hier.Uebernimm(vorbild, datei);
        Rechte.PruefeNurLesen(datei);

        Dateirechte.Hier.NurFuerMich(datei);
        Rechte.PruefeSchreibbar(datei);
        Rechte.NurIch(datei);
    }
}
