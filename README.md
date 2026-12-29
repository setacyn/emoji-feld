# Emoji-Feld

Emoji-Auswahl für KDE Plasma 6 unter Wayland (Win+.): Das Feld erscheint sofort am
Textcursor, Pfeile wählen, Enter setzt ein, der Fokus bleibt im Programm. Tippen sucht. Ohne
Zwischenablage.

![Start-Ansicht mit Favoriten, Häufig und Zuletzt](docs/feld.png)
![Suche nach „herz“](docs/suche.png)

Das Programm ist eine **eigene Eingabemethode**: KWin startet es als Dienst, der die Textfelder gemeldet
bekommt und Text einsetzen kann.

Das Feld hängt am Textcursor und läuft beim Schreiben mit, auch in die nächste Zeile. Solange es offen
ist, wird nichts umsortiert: Einträge und Auswahl bleiben, wo sie sind; die neue Ordnung gilt beim nächsten
Öffnen. Mit `"reihenfolge": "sofort"` ordnet sich die Start-Ansicht nach jedem Einsetzen neu.

## Ansichten

- **Start:** Favoriten (angeheftet), Häufig (ab zweimal benutzt), Zuletzt.
- **Emojis:** alle, nach Gruppen.
- **Symbole:** Satzzeichen, Währung, Mathematik, Pfeile, Zeichen, Technik, Griechisch.
- **Kaomoji:** Textgesichter.
- **Suche:** sobald getippt wird; deutsch und englisch, Name und Stichwörter, eigene Namen zuerst.
  Umlaute dürfen als `ae`, `oe`, `ue` getippt werden.

## Verhalten

| Taste / Ereignis | Wirkung |
|---|---|
| Win+. (`emoji-feld umschalten`) | Feld öffnen; erneut: schließen |
| ← → ↑ ↓ · Pos1 · Ende · Bild↑↓ | Auswahl bewegen, mit Tastenwiederholung |
| Tab / Umschalt+Tab | nächster / voriger Abschnitt, am Rand in die nächste Ansicht |
| Strg+Tab / Strg+Umschalt+Tab | nächste / vorige Ansicht |
| Enter, Ziffernblock-Enter, Mausklick | einsetzen, Feld bleibt |
| Umschalt+Enter, Umschalt+Klick | Hautton wählen (Dreieck in der Ecke); er bleibt je Emoji gemerkt |
| Strg+Enter, Rechtsklick | als Favorit anheften oder lösen (Punkt in der Ecke) |
| Buchstaben, Ziffern | suchen |
| Rücktaste | in der Suche löschen; bei leerer Suche: Feld zu, Taste ins Programm |
| Leertaste | Feld zu, das Leerzeichen geht ins Programm (mit `"leertasteVerschlucken": true` nur schließen) |
| Esc | schließen, die Taste erreicht das Programm nicht |
| Umschalt, Strg, Alt, Meta allein | nichts, Feld bleibt |
| Satzzeichen, Strg/Alt-Kürzel, andere Tasten | Feld zu, die Taste geht ins Programm |
| Mausrad | rollen |
| Ziehen an der Kopfleiste (nur mit `"verschieben": true`) | Feld verschieben; es bleibt dort bis zum Schließen |
| Fokuswechsel | Feld zu |
| Passwortfeld | Feld öffnet nicht, keine Taste wird gelesen |
| Programm ohne Textfeld (X11) | die Ersatz-Auswahl startet |

Mit `"tippen": "durchreichen"` gibt es keine Suche: Jedes Zeichen schließt das Feld und geht ins Programm.

## Eigene Namen und Stichwörter

`~/.config/emoji-feld/namen.txt`, beim ersten Start als Vorlage angelegt. Änderungen gelten ab dem
nächsten Öffnen.

```
🚀 = Abflug, deploy, release
👍 = , passt, erledigt
```

## Verlauf

Zuletzt, Häufig, Favoriten und Hauttöne stehen in `~/.local/state/emoji-feld/verlauf.json`. Die Datei
wird atomar geschrieben, die Vorgängerfassung bleibt als `verlauf.json.vorher`, eine beschädigte Datei
wird als `…kaputt-<Zeit>` aufbewahrt statt überschrieben. Solange es die Datei noch nicht gibt, werden
die `zuletzt.txt` der Fassung 0.1 (sie bleibt liegen) und die Zuletzt-Liste der KDE-Emoji-Auswahl übernommen.

## Nachbild nach dem Schließen

Manche Grafiktreiber zeichnen den Bereich des verschwundenen Feldes erst neu, wenn sich darunter etwas
ändert. Die Einstellung `nachbild` bestimmt das Gegenmittel:

| Art | beim Schließen |
|---|---|
| `bildschirm` (Vorgabe) | durchsichtiges Bild am Feld, dann die ganze Ausgabe einmal neu zeichnen |
| `puffer` | nur das durchsichtige Bild am Feld |
| `aus` | Feld nur entfernen |

`emoji-feld nachbild puffer` schaltet zum Vergleichen um, bis der Dienst endet; `emoji-feld stand` nennt
die Art und unter `flaeche`, ob noch etwas abgebildet ist.

## Einbauen und zurücknehmen

Voraussetzungen: KDE Plasma 6 unter Wayland, `libxkbcommon`, die Farbschrift Noto Color Emoji
(`fonts-noto-color-emoji`), die Emoji-Liste aus `unicode-data`, dazu `python3` und `busctl`. Zum Bauen:
.NET-10-SDK, `gcc`, `zlib1g-dev`.

```bash
./einbau.sh einbauen              # baut, legt nach ~/.local/lib/emoji-feld, übernimmt Win+.
./einbau.sh einbauen <ordner>     # nimmt einen fertig veröffentlichten Ordner
./einbau.sh zurueck               # Eingabemethode und Win+. wie vorher
```

Ein erneutes `einbauen` aktualisiert und behält den ursprünglichen Vorzustand. Die KDE-Emoji-Auswahl
bleibt auf Meta+Strg+Alt+Umschalt+Leertaste erreichbar. Notfall ohne Tastatur: Systemeinstellungen →
Tastatur → Virtuelle Tastatur → „Keine“.

**Stand des Einbau-Skripts:** Geprüft ist es nur in einem verschachtelten Test-Desktop mit nachgestelltem
Werkszustand, noch auf keinem fremden System. Dieser Test läuft nur, wenn `EMOJI_FELD_BINARY` eine
veröffentlichte Datei nennt; sonst wird er übersprungen.

## Bauen und prüfen

Braucht das .NET-10-SDK, für die AOT-Datei zusätzlich `gcc` und `zlib1g-dev`; zur Laufzeit die
Farbschrift Noto Color Emoji und `/usr/share/unicode/emoji/emoji-test.txt`.

```bash
dotnet build EmojiFeld.slnx
dotnet test EmojiFeld.slnx                          # samt Integration im verschachtelten KWin
dotnet test EmojiFeld.slnx --filter "Ebene!=Integration"
dotnet publish src/EmojiFeld.Dienst -c Release -r linux-x64 -o <ziel>
EMOJI_FELD_BINARY=<ziel>/emoji-feld dotnet test EmojiFeld.slnx    # auch gegen die AOT-Datei samt Einbau
```

Zur veröffentlichten Datei gehören `libSkiaSharp.so` und `libHarfBuzzSharp.so` im selben Ordner.

Die Integrationstests starten je Fall ein eigenes, unsichtbares KWin mit eigenem D-Bus und eigenen
XDG-Verzeichnissen (auch `XDG_RUNTIME_DIR`); der laufende Desktop wird nicht berührt. Der Test-D-Bus
kennt absichtlich keine Dienste, sonst startet er Portal und Schlüsselbund des Systems, die ohne
richtigen Desktop abstürzen.

`EMOJI_FELD_BILD=<datei.png>` legt beim Zeichentest das Feld ab (dazu Suche, Symbole, Kaomoji), `EMOJI_FELD_SCHIRMFOTO=<datei.png>`
beim Integrationstest ein Bildschirmfoto des Test-Desktops.

## Befehle

```
emoji-feld umschalten   Feld öffnen oder schließen
emoji-feld stand        Zustand als JSON (nie Tasten oder Text)
emoji-feld ende         Dienst beenden (KWin startet ihn erst bei neuer Anmeldung wieder)
emoji-feld nachbild aus|puffer|bildschirm
```

Ohne Befehl läuft der Dienst (nur, wenn KWin ihn mit `WAYLAND_SOCKET` startet).

## Konfiguration

`~/.config/emoji-feld/emoji-feld.json`, alle Angaben freiwillig; Vorgaben:

```jsonc
{
  // Verhalten
  "tippen": "suchen",                        // oder "durchreichen"
  "leertasteVerschlucken": false,            // true: Leertaste schließt nur
  "reihenfolge": "beimOeffnen",              // oder "sofort": Start-Ansicht ordnet sich laufend neu
  "zuletztAnzahl": 500,                      // Anzeige; gespeichert bleibt alles
  "haeufigAnzahl": 20,
  "trefferAnzahl": 100,
  "radZeilen": 2,                            // Zeilen je Raste des Mausrads
  "wiederholVerzoegerungMs": 400,
  "wiederholAbstandMs": 40,
  "schliesstaste": 52,                       // Tastencode, schließt zusammen mit Meta (52 = Punkt)
  "nachbild": "bildschirm",                  // oder "puffer", "aus"
  "verschieben": false,                      // true: an der Kopfleiste mit der Maus ziehen

  // Maße (logische Bildpunkte)
  "spalten": 10,
  "zeilen": 6,                               // Höhe des Rasters in Zellen
  "zellePx": 44,
  "rand": 8,
  "ansichtsleistePx": 30,
  "suchzeilePx": 30,
  "abschnittsleistePx": 32,
  "fusszeilePx": 28,

  // Aussehen
  "deckkraft": 100,                          // Prozent
  "schriftgroesse": 13,
  "emojiProzent": 66,                        // Emoji-Größe in Prozent der Zelle
  "eckenradius": 8,
  "farbeGrund": null,                        // "r,g,b"; sonst das KDE-Farbschema
  "farbeSchrift": null,
  "farbeMarkierung": null,

  // Dateien und Programme
  "emojiTestPfad": "/usr/share/unicode/emoji/emoji-test.txt",
  "emojiSchriftPfad": "/usr/share/fonts/truetype/noto/NotoColorEmoji.ttf",
  "verlaufPfad": null,
  "eigeneNamenPfad": null,
  "startbestandPfad": null,
  "zuletztPfad": null,                       // Liste der Fassung 0.1, nur zur Übernahme
  "ersatzbefehl": ["plasma-emojier"]           // für Programme ohne Textfeld
}
```

Unbrauchbare Werte werden gemeldet und durch die Vorgabe ersetzt. Änderungen an dieser Datei gelten ab
der nächsten Anmeldung.

## Aufbau (Ports und Adapter)

| Projekt | Inhalt | kennt |
|---|---|---|
| `EmojiFeld.Kern` | Katalog, Ansichten, Auswahl, Suche, Verlauf, Tastenart, Feldmaße | nichts |
| `EmojiFeld.Anwendung` | Anwendungsfälle und alle Ports | Kern |
| `EmojiFeld.Wayland` | eigener schmaler Wayland-Client: Eingabemethode, Fläche, Maus | Anwendung, Kern |
| `EmojiFeld.Zeichnen` | Feldbild mit SkiaSharp und HarfBuzz | Anwendung, Kern |
| `EmojiFeld.Daten` | Katalog (Unicode + CLDR), Verlaufsdatei, eigene Namen, Ersatzbefehl | Anwendung, Kern |
| `EmojiFeld.Dienst` | Zusammenbau, Optionen, Steuersocket, Befehlszeile | alle |

Die Richtung erzwingt `ArchitekturTests.cs`.

## Sicherheit

Das Programm kann Tasten sehen. Darum:

- Tasten und Getipptes werden nie protokolliert oder gespeichert, es gibt keinen Netzzugriff. Die Suche
  lebt nur im Speicher und verfällt mit dem Feld; die Tastaturbelegung wird nur bei offenem Feld befragt.
- Gespeichert wird allein, was über das Feld eingesetzt, angeheftet oder als Hautton gewählt wurde.
- Der Tastengriff kommt erst beim ersten Öffnen in einem Textfeld, nie in Passwortfeldern.
- Das Protokoll (Version 1) kennt kein Loslassen des Griffs: Nach dem Schließen reicht der Dienst bis
  zum Fokuswechsel alles durch.
- Hängt die Ereignisschleife länger als 2 s bei aktivem Griff, beendet sich der Dienst; KWin gibt die
  Tastatur frei.
- Es gibt keinen Zugriff auf die Zwischenablage. Ausnahme: der Ersatzbefehl ist ein fremdes Programm
  und tut, was er tut.

## Grenzen

- **Ungeprüft:** Firefox, Electron-Programme (z. B. VS Code), Umbenennen in Dolphin. Geprüft sind
  Qt-Dialoge, GTK (zenity), Kate und Konsole in einem verschachtelten KWin.
- KWin hat nur einen Platz für die Eingabemethode: Bildschirmtastatur oder fcitx laufen nicht gleichzeitig.
- X11-Programme melden kein Textfeld; für sie gibt es nur die Ersatz-Auswahl.
- Ein Klick in dasselbe Textfeld schließt das Feld nicht; das Protokoll meldet ihn nicht.
- Verschieben (`"verschieben": true`) ist nur mit einem Bildschirm geprüft.

## Lizenz

MIT, siehe `LICENSE`. Die Emoji-Namen und Stichwörter unter `daten/cldr/` stammen aus Unicode CLDR
(release-49-1) und stehen unter der Unicode-Lizenz: `daten/cldr/LICENSE-UNICODE`.
