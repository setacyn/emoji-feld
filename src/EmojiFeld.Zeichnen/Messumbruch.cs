using System.Globalization;

namespace EmojiFeld.Zeichnen;

/// <summary>
/// Bricht nach der gezeichneten Breite um: Jede Zeile wird so gemessen, wie sie gezeichnet wird, am Stück.
/// Die Breiten der einzelnen Zeichen schätzen nur, wo die Zeile endet, denn verbindende Schriften sind am Stück
/// breiter als deren Summe.
/// </summary>
internal sealed class Messumbruch(Func<string, float> weite, float platz)
{
    // Mehr steht in keiner Zeile: sonst mäße jede Zeile bei Zeichen ohne Breite den ganzen Rest neu.
    private const int HoechstensJeZeile = 256;

    // Ein längerer Text passt nie in eine Zeile: ihn erst ganz zu messen, wäre vergeblich.
    private const int GanzBisLaenge = 1024;

    private readonly Dictionary<string, float> _einzeln = new(StringComparer.Ordinal);

    /// <summary>Hängt an die Zeilen an; was nicht in eine passt, geht mit Einzug weiter.</summary>
    public void Teile(string text, string einzug, List<string> zeilen)
    {
        if (text.Length <= GanzBisLaenge && weite(text) <= platz)
        {
            zeilen.Add(text);
            return;
        }

        var stuecke = Stuecke(text, platz - Einzeln(einzug));

        for (var von = 0; von < stuecke.Count;)
        {
            var vorn = von == 0 ? string.Empty : einzug;
            var bis = Passend(stuecke, von, vorn);
            var zeile = vorn + Verbunden(stuecke, von, bis);

            // Ein einzelnes Zeichen, das neben dem Einzug nicht Platz hat, steht ohne ihn.
            zeilen.Add(bis == von + 1 && weite(zeile) > platz ? stuecke[von] : zeile);
            von = bis;
        }
    }

    // Ganze Zeichen; nur eines, das allein zu breit ist (eine lange verbundene Folge), an seinen Code-Punkten.
    private List<string> Stuecke(string text, float hoechstens)
    {
        var stuecke = new List<string>();
        var zeichen = StringInfo.GetTextElementEnumerator(text);

        while (zeichen.MoveNext())
        {
            var element = zeichen.GetTextElement();

            if (Einzeln(element) <= hoechstens)
            {
                stuecke.Add(element);
            }
            else
            {
                stuecke.AddRange(element.EnumerateRunes().Select(r => r.ToString()));
            }
        }

        return stuecke;
    }

    // Das Ende der Zeile, mindestens ein Stück weiter: geschätzt, am Stück gemessen, bei Bedarf halbiert.
    private int Passend(List<string> stuecke, int von, string vorn)
    {
        var bis = von + 1;
        var summe = Einzeln(vorn) + Einzeln(stuecke[von]);

        while (bis < stuecke.Count && bis - von < HoechstensJeZeile && summe + Einzeln(stuecke[bis]) <= platz)
        {
            summe += Einzeln(stuecke[bis]);
            bis++;
        }

        if (weite(vorn + Verbunden(stuecke, von, bis)) <= platz)
        {
            return bis;
        }

        var passt = von + 1;

        while (bis - passt > 1)
        {
            var mitte = passt + ((bis - passt) / 2);

            if (weite(vorn + Verbunden(stuecke, von, mitte)) <= platz)
            {
                passt = mitte;
            }
            else
            {
                bis = mitte;
            }
        }

        return passt;
    }

    private float Einzeln(string stueck) =>
        _einzeln.TryGetValue(stueck, out var weit) ? weit : _einzeln[stueck] = weite(stueck);

    private static string Verbunden(List<string> stuecke, int von, int bis) =>
        string.Concat(stuecke.GetRange(von, bis - von));
}
