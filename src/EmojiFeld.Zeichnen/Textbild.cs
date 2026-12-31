using System.Globalization;
using EmojiFeld.Anwendung;

namespace EmojiFeld.Zeichnen;

/// <summary>
/// Der umbrochene Text des Editors. Stellen werden gemessen, wie sie gezeichnet werden: am Stück vom Anfang ihrer
/// sichtbaren Zeile.
/// </summary>
/// <param name="text">Der ganze Text.</param>
/// <param name="zeilen">Seine sichtbaren Zeilen.</param>
/// <param name="weite">Die gezeichnete Breite eines Stücks.</param>
/// <param name="sichtbar">So viele Zeilen passen ins Feld.</param>
/// <param name="zeilenhoehe">Ihre Höhe.</param>
internal sealed class Textbild(
    string text, IReadOnlyList<Sichtzeile> zeilen, Func<string, float> weite, int sichtbar, float zeilenhoehe)
    : ITextbild
{
    /// <summary>Abstand des Textes zum Rand des Feldes, links und oben.</summary>
    public const int Innen = 6;
    public const int Oben = 3;

    public int Zeilen => zeilen.Count;

    public int Sichtbar => sichtbar;

    public float Zeilenhoehe => zeilenhoehe;

    public Sichtzeile Zeile(int nummer) => zeilen[nummer];

    /// <summary>Was in dieser Zeile gezeichnet wird.</summary>
    public string Gezeigt(int zeile) => Editorumbruch.Anzeige(text[zeilen[zeile].Anfang..zeilen[zeile].Ende]);

    public int ZeileVon(int stelle)
    {
        var (von, bis) = (0, zeilen.Count - 1);

        // Die letzte Zeile, die nicht hinter der Stelle beginnt.
        while (von < bis)
        {
            var mitte = (von + bis + 1) / 2;
            (von, bis) = zeilen[mitte].Anfang <= stelle ? (mitte, bis) : (von, mitte - 1);
        }

        return von;
    }

    public int Anfang(int zeile) => zeilen[zeile].Anfang;

    // Am Ende einer umbrochenen Zeile stünde der Cursor schon in der nächsten: dann vor ihrem letzten Zeichen.
    public int Ende(int zeile)
    {
        var (anfang, ende, letzte) = zeilen[zeile];
        return letzte ? ende : anfang + StringInfo.ParseCombiningCharacters(text[anfang..ende])[^1];
    }

    public double X(int stelle) => Breite(Anfang(ZeileVon(stelle)), stelle);

    /// <summary>Wie weit die Stelle vom Anfang ihrer Zeile entfernt gezeichnet ist.</summary>
    public float Breite(int anfang, int stelle) => weite(Editorumbruch.Anzeige(text[anfang..stelle]));

    public int Stelle(int zeile, double x)
    {
        var anfang = Anfang(zeile);
        var ende = Ende(zeile);
        var beste = anfang;
        var abstand = Math.Abs(x);

        foreach (var grenze in StringInfo.ParseCombiningCharacters(text[anfang..ende]).Skip(1).Append(ende - anfang))
        {
            var hier = Math.Abs(Breite(anfang, anfang + grenze) - x);

            // Weiter rechts wird es nur noch schlechter.
            if (hier > abstand)
            {
                break;
            }

            (beste, abstand) = (anfang + grenze, hier);
        }

        return beste;
    }

    public int Treffer(double x, double y, int erste)
    {
        var zeile = Math.Clamp(erste + (int)Math.Floor((y - Oben) / zeilenhoehe), 0, Zeilen - 1);
        return Stelle(zeile, x - Innen);
    }
}
