using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace EmojiFeld.Tests;

/// <summary>Die Abhängigkeitsrichtung, maschinell geprüft: an den Projektdateien und den Assemblies.</summary>
public sealed class ArchitekturTests
{
    private static readonly string[] Adapter = ["Wayland", "Zeichnen", "Daten"];

    [Theory]
    [InlineData("Kern")]
    [InlineData("Anwendung", "Kern")]
    [InlineData("Wayland", "Anwendung", "Kern")]
    [InlineData("Zeichnen", "Anwendung", "Kern")]
    [InlineData("Daten", "Anwendung", "Kern")]
    public void Projekte_verweisen_nur_nach_innen(string projekt, params string[] erlaubt)
    {
        var verweise = XDocument.Load(Quelle($"EmojiFeld.{projekt}/EmojiFeld.{projekt}.csproj"))
            .Descendants("ProjectReference")
            .Select(v => Path.GetFileNameWithoutExtension(v.Attribute("Include")!.Value)["EmojiFeld.".Length..]);

        Assert.Subset(erlaubt.ToHashSet(), verweise.ToHashSet());
    }

    [Fact]
    public void Der_Kern_kennt_nur_die_Laufzeit()
    {
        Assert.All(Verweise("Kern"), name => Assert.True(IstLaufzeit(name), name));
    }

    [Fact]
    public void Die_Anwendung_kennt_nur_den_Kern()
    {
        Assert.All(Verweise("Anwendung"), name => Assert.True(IstLaufzeit(name) || name == "EmojiFeld.Kern", name));
    }

    [Fact]
    public void Kein_Adapter_kennt_einen_anderen()
    {
        foreach (var adapter in Adapter)
        {
            var fremde = Adapter.Where(a => a != adapter).Select(a => "EmojiFeld." + a);
            Assert.Empty(Verweise(adapter).Intersect(fremde));
        }
    }

    // Bausteine und Emojis sind zwei Domänen: gemeinsam ist ihnen nur, was das Raster braucht (IEintrag).
    [Fact]
    public void Bausteine_und_Emojis_kennen_einander_nicht()
    {
        var bausteine = Directory.GetFiles(Quelle("EmojiFeld.Kern/Bausteine"), "*.cs");
        Assert.NotEmpty(bausteine);
        Assert.All(bausteine, datei => Assert.DoesNotMatch("\\b(Emoji|Katalog|Verlauf|Suchindex|Eigenname)\\b", Code(datei)));

        Assert.All(new[] { "Katalog", "Suchindex", "Verlauf" }, name => Assert.DoesNotMatch(
            "Baustein", Code(Quelle($"EmojiFeld.Kern/{name}.cs"))));
    }

    // Abläufe sind plattformfrei: Tasten beim Namen, keine Codes, Masken oder Adaptertypen. Ihre Tests laufen an
    // den Ports mit Attrappen (AblaufTests, AblaufAnwendungTests).
    [Theory]
    [InlineData("EmojiFeld.Kern/Ablauf")]
    [InlineData("EmojiFeld.Anwendung/Ablauf")]
    public void Die_Ablaeufe_kennen_keine_Codes_Masken_oder_Adapter(string ordner)
    {
        var dateien = Directory.GetFiles(Quelle(ordner), "*.cs");
        var adaptertypen = Adapter.SelectMany(a => Assembly.Load("EmojiFeld." + a).GetTypes())
            .Where(t => !t.IsNested && !t.Name.Contains('<', StringComparison.Ordinal))
            .Select(t => t.Name.Split('`')[0])
            .Distinct()
            .ToList();
        var verboten = $"\\b(Tastencodes|Tastenspur|Modifikatoren|ITastenziel|ITextziel|ITastengriff|EmojiFeld\\.(Wayland|Zeichnen|Daten|Dienst)|{string.Join('|', adaptertypen)})\\b";

        Assert.NotEmpty(dateien);
        Assert.Contains("Eingabemethode", adaptertypen);
        Assert.All(dateien, datei => Assert.DoesNotMatch(verboten, Code(datei)));
    }

    // Ohne Kommentare und Zeichenketten: es zählt, was der Code benutzt.
    private static string Code(string datei) => Regex.Replace(File.ReadAllText(datei), "//.*|\"[^\"\n]*\"", string.Empty);

    // Die Zwischenablage hängt an wl_data_device bzw. an Ablage-Werkzeugen; nichts davon kommt vor.
    [Fact]
    public void Kein_Quelltext_greift_auf_die_Zwischenablage_zu()
    {
        Assert.All(Quelltexte(), datei => Assert.DoesNotMatch(
            "(?i)wl_data_|data_control|primary_selection|wl-copy|wl-paste|klipper|clipboard", File.ReadAllText(datei)));
    }

    // Ausgaben gibt es nur im Dienst; Adapter und Kern schreiben nirgends hin.
    [Fact]
    public void Nur_der_Dienst_schreibt_auf_die_Konsole()
    {
        var innen = Quelltexte().Where(d => !d.Contains("EmojiFeld.Dienst", StringComparison.Ordinal));

        Assert.All(innen, datei => Assert.DoesNotMatch("Console\\.|ILogger|Debug\\.Write|Trace\\.Write", File.ReadAllText(datei)));
    }

    private static bool IstLaufzeit(string name) =>
        name.StartsWith("System.", StringComparison.Ordinal) || name is "netstandard" or "Microsoft.Win32.Primitives";

    private static List<string> Verweise(string projekt) =>
        Assembly.Load("EmojiFeld." + projekt).GetReferencedAssemblies().Select(a => a.Name!).ToList();

    private static IEnumerable<string> Quelltexte() =>
        Directory.GetFiles(Quelle(string.Empty), "*.cs", SearchOption.AllDirectories)
            .Where(d => !d.Contains("/obj/", StringComparison.Ordinal) && !d.Contains("/bin/", StringComparison.Ordinal));

    private static string Quelle(string relativ, [CallerFilePath] string hier = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(hier)!, "..", "..", "src", relativ));
}
