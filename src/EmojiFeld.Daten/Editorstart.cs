using EmojiFeld.Anwendung;

namespace EmojiFeld.Daten;

/// <summary>Öffnet Dateien und den Datenordner mit den eingestellten Programmen; der Pfad wird angehängt.</summary>
public sealed class Editorstart(
    IReadOnlyList<string> editor, IReadOnlyList<string> ordnerBefehl, Action<string> warne) : IEditor
{
    public bool Oeffne(string datei) => Programmstart.Starte(editor, datei, warne, "Editor");

    public bool OeffneOrdner(string ordner) => Programmstart.Starte(ordnerBefehl, ordner, warne, "Ordnerprogramm");
}
