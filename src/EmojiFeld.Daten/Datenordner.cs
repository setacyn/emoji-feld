using System.Text;

namespace EmojiFeld.Daten;

/// <summary>
/// Legt den Datenordner beim ersten Start an: die Tasten ab Werk und zwei neutrale Beispiele. Gibt es ihn
/// schon, geschieht nichts; Gelöschtes kommt nicht wieder.
/// </summary>
public static class Datenordner
{
    private const string Liesmich = """
        Emoji-Feld · eigene Bausteine

        bausteine/        jede .txt- und .md-Datei; der Dateiname ist der Name, der Ordner die Gruppe.
                          Mehrere in einer Datei: eine Zeile „=== Name“ beginnt jeweils einen.
        bausteine.json    welcher Baustein auf welcher Taste liegt (mit Strg, bei offenem Feld),
                          verlinkte Dateien und Angaben je Baustein.
        *.ablauf          (unter bausteine/) Abläufe: Text, Tasten und Pausen, die nacheinander
                          getippt werden. Vor dem ersten Start zeigt das Feld alle Schritte.

        Keine Kennwörter hier: alles ist Klartext, auch in Abläufen.

        Änderungen gelten ab dem nächsten Öffnen des Feldes. Die Formate beschreibt die README des Programms.

        """;

    private const string VieleGruesse = "Viele Grüße\n";

    private const string Beispiele = """
        Jede Zeile „=== Name“ beginnt einen Baustein. Dieser Text vor der ersten Marke ist eine Notiz.

        === Erst ein Konzept
        Bitte zuerst ein Konzept mit drei Wegen, dann bauen.

        === xUnit-Test
        [Fact]
        public void Should_()
        {
        }

        """;

    public static void LegeAn(string ordner, Action<string> warne)
    {
        if (Directory.Exists(ordner) || File.Exists(ordner))
        {
            return;
        }

        try
        {
            PrivaterOrdner.LegeAn(Path.Combine(ordner, "bausteine", "Grüße"));
            Schreibe(ordner, "LIESMICH.txt", Liesmich);
            Schreibe(ordner, "bausteine.json", BausteinDatei.Anfang);
            Schreibe(ordner, Path.Combine("bausteine", "Grüße", "Viele Grüße.txt"), VieleGruesse);
            Schreibe(ordner, Path.Combine("bausteine", "Beispiele.md"), Beispiele);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            warne($"Datenordner {ordner} lässt sich nicht anlegen: {e.GetType().Name}");
        }
    }

    private static void Schreibe(string ordner, string relativ, string inhalt) =>
        SichereDatei.Schreibe(
            Path.Combine(ordner, relativ),
            datei => datei.Write(Encoding.UTF8.GetBytes(inhalt.ReplaceLineEndings("\n"))));
}
