using EmojiFeld.Anwendung;

namespace EmojiFeld.Dienst;

/// <summary>Was Befehlszeile und Dienst für „einsetzen“ miteinander sprechen.</summary>
internal static class Befehle
{
    public const string Einsetzen = "einsetzen ";

    public static string Antwort(Einsetzausgang ausgang) => ausgang switch
    {
        Einsetzausgang.Eingesetzt => "eingesetzt",
        Einsetzausgang.Laeuft => "laeuft",
        Einsetzausgang.Vorschau => "vorschau",
        Einsetzausgang.Gestoppt => "gestoppt",
        Einsetzausgang.Verworfen => "verworfen",
        Einsetzausgang.KeinTextfeld => "kein-textfeld",
        Einsetzausgang.Passwortfeld => "passwortfeld-gesperrt",
        Einsetzausgang.Unbekannt => "unbekannter-name",
        Einsetzausgang.Mehrdeutig => "name-mehrdeutig",
        Einsetzausgang.TitelOffen => "titel-offen",
        Einsetzausgang.EditorOffen => "editor-offen",
        _ => "nicht-lesbar",
    };

    /// <summary>Warum nichts geschah, wenn die Antwort ein Fehlschlag ist; sonst nichts.</summary>
    public static string? Grund(string antwort) => antwort switch
    {
        "kein-textfeld" => "Kein Textfeld: nichts eingesetzt.",
        "passwortfeld-gesperrt" => "Passwortfeld: nichts eingesetzt.",
        "unbekannter-name" => "Keinen Baustein und keinen Ablauf mit diesem Namen.",
        "name-mehrdeutig" => "Den Namen gibt es mehrfach: bitte den Schlüssel nennen (etwa datei:… oder ablauf:…).",
        "nicht-lesbar" => "Er lässt sich nicht lesen; das Feld nennt beim Eintrag den Grund.",
        "titel-offen" => "Im Feld wird gerade ein Titel geschrieben: nichts eingesetzt.",
        "editor-offen" => "Im Feld ist gerade der Editor offen: nichts eingesetzt.",
        _ => null,
    };
}
