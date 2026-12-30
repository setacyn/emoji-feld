# Emoji-Feld

Emoji-Auswahl für KDE Plasma 6 unter Wayland (Win+.): Das Feld erscheint sofort am
Textcursor, Pfeile wählen, Enter setzt ein, der Fokus bleibt im Programm. Tippen sucht. Bei offenem Feld
setzen eigene Strg-Tasten Zeichen und Textbausteine ein. Ohne Zwischenablage.

![Start-Ansicht mit Favoriten, Häufig und Zuletzt](docs/feld.png)
![Suche nach „herz“](docs/suche.png)
![Ansicht „Bausteine“ mit belegten Tasten](docs/bausteine.png)

Das Programm ist eine **eigene Eingabemethode**: KWin startet es als Dienst, der die Textfelder gemeldet
bekommt und Text einsetzen kann.

Das Feld hängt am Textcursor und läuft beim Schreiben mit, auch in die nächste Zeile. An der Kopfleiste lässt
es sich für dieses Mal wegziehen, an der Ecke unten rechts [größer ziehen](#größe). Solange es offen
ist, wird nichts umsortiert: Einträge und Auswahl bleiben, wo sie sind; die neue Ordnung gilt beim nächsten
Öffnen. Mit `"reihenfolge": "sofort"` ordnet sich die Start-Ansicht nach jedem Einsetzen neu.

## Ansichten

- **Start:** Favoriten (angeheftet), Häufig (ab zweimal benutzt, ab Werk eine Zeile), Zuletzt.
- **Emojis:** alle, nach Gruppen.
- **Symbole:** Satzzeichen, Währung, Mathematik, Pfeile, Zeichen, Technik, Griechisch.
- **Kaomoji:** Textgesichter.
- **Bausteine:** belegte Tasten, eigene Gruppen, „Prompts“, Vorlagen, „＋ Neu“ und „Ordner öffnen“; je Zeile ein ⚙.
- **Suche:** sobald getippt wird; deutsch und englisch, Name und Stichwörter, eigene Namen zuerst.
  Umlaute dürfen als `ae`, `oe`, `ue` getippt werden. Bausteine (Name, Stichwörter, Gruppe) stehen oben, wenn
  ein Wort damit beginnt, sonst hinten.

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
| Strg+← ↑ → ↓ | `←` `↑` `→` `↓` einsetzen, Feld bleibt; beim Halten mehrfach |
| Strg+belegte Taste | den Baustein darauf einsetzen ([Bausteine](#tasten-und-bausteine)) |
| Strg allein halten (0,3 s) | Tastenbild: was wo liegt; Loslassen blendet es aus |
| F2, ⚙ | Zahnrad des gewählten Eintrags |
| Einfg / Umschalt+Einfg (in „Bausteine“ und Suche) | neuer Baustein / Datenordner öffnen |
| Satzzeichen, unbelegte Strg-Kürzel, Alt-Kürzel, andere Tasten | Feld zu, die Taste geht ins Programm |
| Mausrad | rollen |
| Ziehen an der Kopfleiste (abschaltbar: `"verschieben": false`) | Feld verschieben; es bleibt dort bis zum Schließen |
| Ziehen an der Ecke unten rechts | mehr oder weniger Spalten und Zeilen ([Größe](#größe)) |
| Strg+Mausrad, Strg+Plus / Minus | alles größer oder kleiner |
| Doppelklick auf die Ecke, Strg+0 | Standardgröße |
| Fokuswechsel | Feld zu |
| Passwortfeld | Feld öffnet nicht, keine Taste wird gelesen |
| Programm ohne Textfeld (X11) | die Ersatz-Auswahl startet |

Mit `"tippen": "durchreichen"` gibt es keine Suche: Jedes Zeichen schließt das Feld und geht ins Programm.

## Größe

| du willst | Maus | Tasten |
|---|---|---|
| mehr Platz (Spalten und Zeilen) | Ecke unten rechts ziehen | |
| alles größer oder kleiner (70 bis 200 %) | Strg+Mausrad | Strg+Plus / Minus |
| Standard | Doppelklick auf die Ecke | Strg+0 |

Die Größe wird in `~/.local/state/emoji-feld/groesse.json` gemerkt. Standard sind die Maße aus der
Konfiguration; „Standard“ entfernt nur diese Datei. Kleiner, als Liste, Vorschau und Tastenbild lesbar
brauchen, wird das Feld nicht, und nicht größer als der Bildschirm. Liegt ein Baustein auf Strg+Plus, Strg+Minus
oder Strg+0, gewinnt der Baustein. Mit `"groesseAenderbar": false` gibt es keinen Griff, die Tasten gehen wie
jedes unbelegte Kürzel ins Programm, und es gelten die Maße aus der Konfiguration.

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

## Tasten und Bausteine

Alles geht sichtbar (Maus) und mit der Tastatur:

| Aufgabe | sichtbar | Taste |
|---|---|---|
| Schließen | ✕ im Suchfeld | Esc, Win+. |
| Ansicht, Abschnitt | Reiter | Strg+Tab, Tab |
| Einsetzen | Klick | Enter |
| Hautton | Klick auf das Dreieck in der Ecke | Umschalt+Enter |
| Favorit | ☆ | Strg+Enter, Rechtsklick |
| Zahnrad eines Eintrags | ⚙ in der Zeile oder unten | F2 |
| Auf eine Taste legen | ⚙ → „Auf eine Taste legen“ | F2, Enter, dann die Taste |
| Taste lösen | ⚙ → „Taste lösen“, oder Tastenbild → „Lösen“ | F2, Entf |
| Belegung sehen | ⌨ | Strg halten |
| Belegtes einsetzen | Klick im Tastenbild | Strg+Taste |
| Text bearbeiten | ⚙ → „Text bearbeiten“, Knopf in der Vorschau | F2, E |
| Neuer Baustein | „＋ Neu“ | Einfg |
| Datenordner öffnen | „Ordner öffnen“ | Umschalt+Einfg |

Das Zahnrad stellt je Baustein ein: Einfügeart, ohne Vorschau, „Danach“ (Feld zu, offen oder wie
eingestellt) und Favorit; auch Emojis und Zeichen lassen sich dort auf eine Taste legen. Beim Belegen zählt
die nächste Taste, mit oder ohne Strg; ist sie vergeben oder ein geläufiges Programmkürzel, fragt das Feld
nach. „Text bearbeiten“ öffnet die Datei mit `editor` (eine Vorlage wird dafür nach `bausteine/Eigene.md`
kopiert, ihre Tasten ziehen mit). „＋ Neu“ hängt einen Baustein an die gewählte Sammlung, sonst an
`Eigene.md`; der Name ist das Gesuchte.

Bei **offenem** Feld setzt Strg zusammen mit einer belegten Taste einen Text ein; die Taste erreicht das
Programm dann nicht. Bei geschlossenem Feld (nie geöffnet oder nach Esc) bleibt alles wie gewohnt, Strg+Pfeil
springt wortweise. Ab Werk liegen die vier Pfeilzeichen auf den Pfeiltasten und „…“ auf dem Punkt (Strg+.).

Alles Eigene liegt in `~/Emoji-Feld/`, beim ersten Start mit zwei Beispielen angelegt (Gelöschtes kommt nicht
wieder). **Alles ist Klartext: keine Kennwörter hineinlegen.**

```
~/Emoji-Feld/
  LIESMICH.txt                 was wo liegt
  bausteine.json               welcher Baustein auf welcher Taste liegt, verlinkte Dateien, Angaben
  bausteine/Grüße/Viele Grüße.txt     ein Baustein; Name = Dateiname, Gruppe = Ordner
  bausteine/Beispiele.md              mehrere Bausteine; Gruppe = Dateiname
```

Gelesen werden `.txt` und `.md`. Enthält eine Datei Zeilen `=== Name`, beginnt jede einen eigenen
Baustein; der Text reicht wörtlich bis zur nächsten Marke (die Leerzeile davor und der Umbruch am Dateiende
gehören nicht dazu). Was vor der ersten Marke steht, ist Notiz; `\=== ` am Zeilenanfang steht für ein
wörtliches `=== `. Ohne Marke ist die ganze Datei ein Baustein. Einzelne Dateien dürfen Links sein (gespeichert
wird dann ins Ziel), ebenso `bausteine/` selbst; verknüpfte Unterordner werden nicht durchsucht.

```jsonc
{
  "fassung": 1,
  "tasten": {
    "links":      { "text": "←" },                    // direkt an die Taste geschriebener Text
    "g":          { "baustein": "datei:Grüße/Viele Grüße.txt" },
    "k":          { "baustein": "datei:Beispiele.md#Erst ein Konzept" },
    "t":          { "baustein": "verweis:regeln" },
    "umschalt+h": { "baustein": "vorlage:datum" }
  },
  "verweise": [
    { "id": "regeln", "name": "Regeln", "kategorie": "Prompts", "datei": "~/pfad/zu/regeln.md" }
  ],
  "angaben": {
    "datei:Beispiele.md#xUnit-Test": { "einfuegen": "automatisch", "sofort": false, "danach": "standard" }
  }
}
```

- **Tasten** heißen wie ihre Beschriftung in der gewählten Tastaturbelegung (`g`, `ö`, `1`, `umschalt+g`;
  bei nicht lateinischen Belegungen zählt die erste). Sondertasten: `links`, `rechts`, `hoch`, `runter`,
  `pos1`, `ende`, `bildhoch`, `bildrunter`, `einfg`, `entf`, `rücktaste`, `leertaste`, `esc`, `f1`–`f12`.
  Tab, Enter und Komma gehören dem Feld, Ziffernblock und Haltetasten lassen sich nicht belegen.
  Programmkürzel wie Strg+C oder Strg+V kann man belegen (mit Warnung im Protokoll); bei offenem Feld
  bekommt das Programm sie dann nicht. Kurzbefehle, die KDE selbst abfängt, erreichen das Feld nicht.
- **Verlinkte Dateien** (`verweise`) werden bei jedem Einsetzen frisch gelesen und nie geschrieben; die
  ganze Datei ist ein Baustein, Marken darin werden nicht gedeutet.
- **Vorlagen** sind eingebaut (`vorlage:…`): `datum`, `datum-iso`, `uhrzeit`, `datum-zeit`,
  `viele-gruesse`, `mit-freundlichen-gruessen`, `danke`, `codeblock`, `kaestchen`, `zitat`, `anfuehrung`,
  `gedankenstrich`, `auslassung`, `mal`, `etwa`, `haken`, `kreuz`, `punkt` und zum Programmieren
  `hallo-welt`, `try-catch`, `try-catch-async`, `xunit-test`, `bash-kopf`. In der Gruppe „Prompts“ (zusammen
  mit eigenen Bausteinen einer Gruppe dieses Namens): `prompt-erst-konzept`, `prompt-zweiter-blick`,
  `prompt-review-auftrag`, `prompt-stand-fortschreiben`, `prompt-weiter`, `prompt-am-stueck`, `prompt-uebergabe`,
  `prompt-notizkopf`.
- **Platzhalter:** `{datum}`, `{datum-iso}`, `{uhrzeit}`, `{kw}` und `{cursor}` (dort steht danach der
  Cursor). Aktiv in Vorlagen und `text`, in Dateien und Verweisen nur mit `"platzhalter": true`; Unbekanntes
  in Klammern bleibt stehen.
- **Regeln für jeden Text:** UTF-8, höchstens 64 KiB, `\r\n` wird zu `\n`, keine Steuerzeichen außer Umbruch
  und Tabulator. Sonst wird nichts eingesetzt und die Fußzeile nennt den Grund.

**Angaben je Baustein** (unter `angaben`, Schlüssel wie oben; Texttasten heißen `taste:g`):

| Angabe | Werte | Bedeutung |
|---|---|---|
| `einfuegen` | `automatisch` (Vorgabe) | im erkannten Terminal mit Umbruch oder Tabulator „wie eingefügt“, sonst direkt |
| | `direkt` | der Text, wie er ist |
| | `wieEingefuegt` | mit den Einfüge-Klammern des Terminals, wie nach Strg+V: eine Shell mit Einfüge-Modus (bash, zsh, fish) führt nichts aus; ohne ihn (etwa `dash`) führt sie die Zeilen aus |
| | `eineZeile` | Umbrüche samt Einrückung werden zu einem Leerzeichen |
| `sofort` | `false` | langen Text ohne Vorschau einsetzen |
| `platzhalter` | — | an oder aus, sonst wie oben |
| `danach` | `standard` | `zu` oder `offen`: was mit dem Feld geschieht; `standard` folgt `nachLangemSchliessen` |
| `stichworte` | `[]` | für die Suche |

**Lange Texte** (mehr als eine Zeile oder mehr als 200 Zeichen) zeigt das Feld erst in einer Vorschau:
Umfang, Text (mit ↑ ↓ oder Mausrad rollen), Einfügeart (← → oder Klick, nur für dieses Mal). Die Taste
erneut oder Enter setzt ein, Esc kehrt zurück. Nach einem langen Text schließt das Feld, nach kurzen bleibt
es offen.

```
│ Review-Auftrag                    42 Zeilen · 2,1 kB │
│ ┌──────────────────────────────────────────────────┐ │
│ │ Bitte prüfe den Stand auf …                      │ │
│ └──────────────────────────────────────────────────┘ │
│ Art: ‹ automatisch: wie eingefügt ›  Terminal erkannt: konsole
│ [ Einsetzen ⏎ ]  [ Zurück Esc ]                      │
```

Was das Zahnrad ändert, steht in `bausteine.json` (atomar geschrieben, die Vorgängerfassung bleibt als
`.vorher`; unbekannte Felder bleiben, Kommentare nicht – eine kommentierte Fassung wird zusätzlich als
`.kommentiert-<Zeit>` aufgehoben). Ein Link bleibt ein Link, enger gesetzte Dateirechte bleiben. Änderungen an den Dateien gelten ab dem nächsten
Öffnen. Ist `bausteine.json` beschädigt, nicht lesbar (auch eine Verknüpfung ohne Ziel) oder stammt von
einer neueren Version, bleibt sie, wie sie ist (beschädigte zusätzlich als `.kaputt-<Zeit>`); es gilt der
letzte gute Stand, sonst die Tasten ab Werk. Fehlt die Datei oder die Angabe `tasten`, gelten die Tasten ab
Werk (Pfeile und Strg+.); wer sie nicht will, schreibt `"tasten": {}`. `"kuerzel": "ohnePfeile"` schaltet nur
die Pfeile ab, `"aus"` alle. Eine vorhandene Datei mit `tasten` bleibt, wie sie ist: Strg+. kommt dort mit
der Zeile `".": { "text": "…" }` oder über das Zahnrad dazu.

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
  "haeufigAnzahl": 20,                       // Einträge in „Häufig“ höchstens
  "haeufigZeilen": 1,                        // Zeilen von „Häufig“ in der aktuellen Breite; 0: unbegrenzt
  "trefferAnzahl": 100,
  "radZeilen": 2,                            // Zeilen je Raste des Mausrads
  "wiederholVerzoegerungMs": 400,
  "wiederholAbstandMs": 40,
  "schliesstaste": 52,                       // Tastencode, schließt zusammen mit Meta (52 = Punkt)
  "nachbild": "bildschirm",                  // oder "puffer", "aus"
  "verschieben": true,                       // an der Kopfleiste mit der Maus ziehen; false: bleibt am Cursor
  "groesseAenderbar": true,                  // Ecke ziehen, Strg+Mausrad, Strg+Plus/Minus/0

  // Tasten und Bausteine
  "datenordner": "~/Emoji-Feld",             // eigene Bausteine und ihre Tasten
  "kuerzel": "alle",                         // "ohnePfeile": Strg+Pfeil springt wie gewohnt; "aus": keine Baustein-Kürzel
  "nachLangemSchliessen": true,              // false: auch nach langem Text bleibt das Feld offen
  "bausteine": true,                         // false: ohne Ansicht und Knöpfe (auch der Griff ist unsichtbar, zieht aber)
  "tastenbildNachMs": 300,                   // so lange Strg halten zeigt das Tastenbild; 0: nie
  "editor": ["xdg-open"],                    // „Text bearbeiten“; der Pfad wird angehängt
  "ordnerBefehl": ["xdg-open"],              // „Ordner öffnen“
  "zielerkennung": true,                     // false: die Fensterliste (mit Titeln) wird nicht angefragt
  "terminals": ["org.kde.konsole", "org.kde.yakuake", "kitty", "Alacritty", "foot",
                "org.wezfurlong.wezterm", "com.mitchellh.ghostty", "org.gnome.Console", "org.gnome.Ptyxis"],
  "terminalsImFenster": ["org.kde.kate", "org.kde.dolphin"],  // dort gilt ein Feld ohne Hinweise als Terminal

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
| `EmojiFeld.Kern` | Katalog, Ansichten, Auswahl, Suche, Verlauf, Tastenart, Feldmaße; `Bausteine/`: Regeln für Tasten, Texte und Einfügen | nichts |
| `EmojiFeld.Anwendung` | Anwendungsfälle und alle Ports | Kern |
| `EmojiFeld.Wayland` | eigener schmaler Wayland-Client: Eingabemethode, Fläche, Maus | Anwendung, Kern |
| `EmojiFeld.Zeichnen` | Feldbild mit SkiaSharp und HarfBuzz | Anwendung, Kern |
| `EmojiFeld.Daten` | Katalog (Unicode + CLDR), Verlaufs- und Größendatei, eigene Namen, Bausteine und Vorlagen, Ersatzbefehl | Anwendung, Kern |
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
- Bausteine werden nur zum Einsetzen und für die Liste gelesen; Inhalte und die Namen aus Sammlungen stehen
  nie im Protokoll. Dateipfade und Tastennamen können dort vorkommen.
- Um Terminals zu erkennen, liest der Dienst die Fensterliste von KWin. Er merkt sich nur die
  Anwendungskennungen, Fenstertitel werden nicht ausgewertet; `"zielerkennung": false` fragt die Liste nicht an.
- Stürzt beim Zeichnen oder Lesen etwas Unerwartetes ab, schließt das Feld und der Dienst läuft weiter. Geht
  die Verbindung zum Compositor verloren, endet er per Signal, damit KWin ihn neu startet.

## Grenzen

- **Ungeprüft:** Firefox, Electron-Programme (z. B. VS Code), Umbenennen in Dolphin. Geprüft sind
  Qt-Dialoge, GTK (zenity), Kate und Konsole in einem verschachtelten KWin.
- **Terminals in anderen Programmen:** in Kate und Dolphin erkannt (Liste `terminalsImFenster`), in VS Code
  und anderen nicht. Die Vorschau zeigt die Einfügeart und warnt bei „direkt“, dass eine Shell jede Zeile
  ausführt; dort ← → auf „wie eingefügt“.
- **Tabulatoren in Kate:** Kate macht aus eingesetzten Tabulatoren Leerzeichen (Strg+V behält sie). Wer sie
  braucht, schaltet in Kate „Tabulatoren durch Leerzeichen ersetzen“ ab. Einrückung mit Leerzeichen, Klammern
  und Leerzeilen kommen auch mit Auto-Einzug unverändert an.
- „Wie eingefügt“ verlangt ein Programm mit diesem Modus. Eine Shell ohne ihn (etwa `dash`) zeigt `[200~` und
  **führt die Zeilen trotzdem aus**.
- KWin hat nur einen Platz für die Eingabemethode: Bildschirmtastatur oder fcitx laufen nicht gleichzeitig.
- X11-Programme melden kein Textfeld; für sie gibt es nur die Ersatz-Auswahl.
- Ein Klick in dasselbe Textfeld schließt das Feld nicht; das Protokoll meldet ihn nicht.
- Verschieben und die Grenze „nicht größer als der Bildschirm“ sind nur mit einem Bildschirm geprüft.

## Lizenz

MIT, siehe `LICENSE`. Die Emoji-Namen und Stichwörter unter `daten/cldr/` stammen aus Unicode CLDR
(release-49-1) und stehen unter der Unicode-Lizenz: `daten/cldr/LICENSE-UNICODE`.
