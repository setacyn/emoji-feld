# Emoji-Feld

Emoji-Auswahl für KDE Plasma 6 unter Wayland (Win+.): Das Feld erscheint sofort am
Textcursor, Pfeile wählen, Enter setzt ein, der Fokus bleibt im Programm. Tippen sucht. Bei offenem Feld
setzen eigene Strg-Tasten Zeichen und Textbausteine ein. [Abläufe](#abläufe) tippen Text, Tasten und Pausen
nacheinander. Eingesetzt wird ohne die Zwischenablage; gelesen wird sie nur, wenn du
im Editor oder Titel [einfügst](#editor-im-feld).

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
- **Bausteine:** belegte Tasten, eigene Gruppen (auch [Abläufe](#abläufe), mit ▶), Vorlagen, „＋ Neu“,
  „＋ Neuer Ablauf“ und „Ordner öffnen“; je Zeile ein ⚙.
- **Suche:** sobald getippt wird; deutsch und englisch, Name und Stichwörter, eigene Namen zuerst.
  Umlaute dürfen als `ae`, `oe`, `ue` getippt werden. Bausteine (Name, Stichwörter, Gruppe) stehen oben, wenn
  ein Wort damit beginnt, sonst hinten.

## Verhalten

| Taste / Ereignis | Wirkung |
|---|---|
| Win+. (`emoji-feld umschalten`) | Feld öffnen; erneut: schließen. Läuft ein Ablauf: anhalten. Ungespeichertes aus dem Editor bleibt |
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
| F3, Klick auf die Marke „✎ F3“ | am zurückgestellten [Entwurf](#editor-im-feld) weiterschreiben; ohne Entwurf geht F3 ins Programm |
| Einfg / Umschalt+Einfg (in „Bausteine“ und Suche) | neuer Baustein im [Editor](#editor-im-feld) / Datenordner öffnen |
| Satzzeichen, unbelegte Strg-Kürzel, Alt-Kürzel, andere Tasten | Feld zu, die Taste geht ins Programm |
| Mausrad | rollen |
| Ziehen an der Kopfleiste (abschaltbar: `"verschieben": false`) | Feld verschieben; es bleibt dort bis zum Schließen |
| Ziehen an der Ecke unten rechts | mehr oder weniger Spalten und Zeilen ([Größe](#größe)) |
| Strg+Mausrad, Strg+Plus / Minus | alles größer oder kleiner |
| Doppelklick auf die Ecke, Strg+0 | Standardgröße |
| Fokuswechsel | Feld zu; Ungespeichertes aus Editor und Titel bleibt |
| Passwortfeld | Feld öffnet nicht, keine Taste wird gelesen; ein Ablauf endet |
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
| Extern bearbeiten | Häkchen „extern öffnen“ im Editor | Strg+E |
| Zurück zum Editor im Feld | ⚙ → „Öffnen ‹ außen ›“ | F2, auf „Öffnen“ ← → |
| Umbenennen | ⚙ → „Umbenennen“ | F2, U |
| Neuer Baustein | „＋ Neu“ | Einfg |
| Neuer Ablauf | „＋ Neuer Ablauf“ | |
| Datenordner öffnen | „Ordner öffnen“ | Umschalt+Einfg |

Das Zahnrad stellt je Baustein ein: Einfügeart, ohne Vorschau, „Danach“ (Feld zu, offen oder wie
eingestellt) und Favorit; auch Emojis und Zeichen lassen sich dort auf eine Taste legen. Beim Belegen zählt
die nächste Taste, mit oder ohne Strg; ist sie vergeben oder ein geläufiges Programmkürzel, fragt das Feld
nach. „Text bearbeiten“ öffnet den Text im [Editor des Felds](#editor-im-feld). „＋ Neu“ öffnet ihn für einen
neuen Baustein; beim Speichern wird er an die gewählte Sammlung gehängt, sonst an `Eigene.md`.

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

Gelesen werden `.txt` und `.md` (und `.ablauf` als [Ablauf](#abläufe)). Enthält eine Datei Zeilen `=== Name`, beginnt jede einen eigenen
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
  `hallo-welt`, `try-catch`, `try-catch-async`, `xunit-test`, `bash-kopf`.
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

## Editor im Feld

„Text bearbeiten“ (⚙, Taste E, Knopf unter der Vorschau), „＋ Neu“, Einfg und „＋ Neuer Ablauf“ schreiben in der
Fläche des Felds: Titel, mehrzeiliger Text mit Wortumbruch und Rollbalken, darunter Speichern, „Später“ und
Verwerfen. Bei einem Ablauf steht ab Werk statt des Texts die [Liste seiner Schritte](#schritte-als-liste).
Vorgegeben und markiert ist bei einem neuen Eintrag das Gesuchte, ein neuer Ablauf beginnt mit einer Vorlage.
Geschrieben wird erst mit „Speichern“; dann steht der Eintrag im Raster gewählt, Enter setzt ihn ein.

| im Editor | Taste | Maus |
|---|---|---|
| speichern | Strg+Enter, Strg+S | „Speichern“ |
| „Später“: zurück ins Raster, Entwurf bleibt | F3 | „Später“ |
| verwerfen (geändert: erst Rückfrage) | Esc | „Verwerfen“ |
| Feld zu, Entwurf bleibt | Win+. | ✕ |
| extern öffnen und Wahl merken | Strg+E | Häkchen „extern öffnen“ |
| Titel → Text | Enter oder Tab im Titel | Klick ins Feld |
| Umbruch, Tabulator / in den Titel | Enter, Tab / Umschalt+Tab | |
| Cursor | ← → ↑ ↓, Pos1, Ende, Bild↑↓; mit Strg wortweise bzw. an Anfang oder Ende des Texts | Klick |
| markieren | Umschalt + Cursor-Taste, Strg+A | Ziehen, Doppelklick (Wort), Umschalt+Klick |
| löschen | Rücktaste, Entf; mit Strg wortweise | |
| einfügen aus der Zwischenablage | Strg+V | Klemmbrett oben rechts |
| rückgängig / wiederholen | Strg+Z / Strg+Y, Strg+Umschalt+Z | ↶ ↷ |
| rollen, zoomen | Strg+Plus / Minus / 0 | Rad, Strg+Rad |
| Akzent | tote Taste, dann Buchstabe; `^` und Backtick mit Leertaste, `´` zweimal | |

Bei einem Ablauf in der Liste bedeuten Enter, Tab, Esc, Pfeile und Entf anderes, siehe
[Schritte als Liste](#schritte-als-liste).

Halten wiederholt Zeichen, Cursor und Löschen. Im Editor gehört jede Taste dem Feld: Es gelten keine
Strg-Kürzel der Bausteine, und Alt und Meta erreichen das Programm nicht. **Kopieren und Ausschneiden gibt es
nicht** (Strg+C und Strg+X sagen es).

**Einfügen.** Strg+V oder das Klemmbrett ersetzt die Markierung durch den Text der Zwischenablage; ein
Zurücknehmen nimmt ihn wieder weg. In den Titel kommt er einzeilig: Umbrüche und Tabulatoren werden Leerzeichen,
die Ränder fallen weg; ein fester Titel nimmt nichts an. Eingefügt wird ganz oder gar nicht, mit Hinweis: nur
UTF-8, aus `\r\n` wird `\n`, andere Steuerzeichen als Umbruch und Tabulator nicht, nichts über 64 KiB (Text) bzw.
255 Zeichen (Titel), und nach einer Sekunde ohne Antwort des anderen Programms nichts mehr. Schließt du vorher den
Editor oder wechselst das Feld, verfällt der Text; ins Programm geht er nie. Hat die Quelle ihn als Kennwort
markiert (`x-kde-passwordManagerHint`), wird er eingefügt und das Feld warnt: Er steht dann im Klartext im
[Entwurf](#editor-im-feld) und nach dem Speichern in deiner Datei.

**Bytegleich und ohne Überschreiben.** Ersetzt wird nur der Text des Eintrags (beim Umbenennen auch seine
Markenzeile); Kennung am Dateianfang, Umbruchart, Leerzeilen und die übrigen Einträge bleiben. Hat sich die Datei
seit dem Öffnen geändert oder gibt es den Eintrag nicht mehr, wird nichts geschrieben, und das Feld fragt: „Als
neuen Eintrag anlegen“ (Strg+Enter), „Weiter“ (Esc) oder „Verwerfen“ (Strg+Entf). Eine geänderte Vorlage wird erst
beim Speichern als eigene Fassung nach `bausteine/Eigene.md` geschrieben (ihre Tasten ziehen mit).

**Was das Feld nicht bearbeitet,** öffnet es mit dem Programm aus `editor`: Verweise (die verlinkte Datei
schreibt das Feld nie), Texte über 64 KiB, Dateien, die kein UTF-8 sind, und Texte mit Steuerzeichen. Warum,
steht im ⚙ und beim nächsten Öffnen in der Fußzeile.

**Entwurf.** Ungespeichertes steht nach Fensterwechsel, ✕, Win+. oder einem Passwortfeld beim nächsten Öffnen
wieder da, auch nach einem Neustart des Dienstes; nach „Später“ als Marke „✎ F3“ (wo Platz ist mit Wort) links in
der Fußzeile des Rasters, der Name des gewählten Eintrags bleibt daneben stehen. Er liegt in
`~/.local/state/emoji-feld/entwurf.json` (nur für dich lesbar, 0600): spätestens etwa eine halbe Sekunde nach einer
Änderung, sofort beim Schließen des Felds und beim Ende des Dienstes (`ende`, Signal wie SIGTERM). Wird der Dienst
hart beendet (`kill -9`), fehlt höchstens, was in etwa der letzten halben Sekunde getippt wurde. Nach Speichern oder
Verwerfen ist die Datei weg. Ist sie beschädigt oder von einer neueren Version, wird sie als
`entwurf.json.kaputt-…` bzw. `….neuer-…` aufbewahrt. Es gibt **einen** Entwurf:
„Neu“, „Bearbeiten“ und „Umbenennen“ zeigen zuerst ihn.

**Extern öffnen.** Das Häkchen gilt für alle Einträge. Angehakt geht der Eintrag sofort im Programm aus `editor`
auf; bei ungespeicherten Änderungen fragt das Feld vorher „Speichern und öffnen“, bei einem neuen Eintrag immer
„Anlegen und öffnen“, denn vorher ist nichts geschrieben. Gemerkt wird die Wahl nur, wenn das Programm startet
(`~/.local/state/emoji-feld/bearbeiten.json`; gleicht sie der Einstellung `bearbeiten`, entfällt die Datei).
Solange „außen“ gewählt ist, gehen „Text bearbeiten“ und „Bearbeiten“ unter der Vorschau direkt nach außen, und
„＋ Neu“ fragt im Feld zuerst den [Titel](#titel-und-umbenennen); eine Vorlage wird dabei schon beim Öffnen nach
`bausteine/Eigene.md` kopiert. Zurück führt ⚙ → „Öffnen ‹ außen ›“.

## Titel und Umbenennen

Wird extern bearbeitet, zeigen „＋ Neu“, „＋ Neuer Ablauf“ und Einfg im Feld ein Titelblatt. Vorgegeben und
markiert ist das Gesuchte: Tippen ersetzt es. Erst Enter oder „Anlegen“ schreibt (leer: „Neuer Baustein“ bzw.
„Neuer Ablauf“) und öffnet das Programm; Esc oder „Abbrechen“ schreibt nichts.

„Umbenennen“ im ⚙ (Taste U) gibt es für eigene Bausteine, Abläufe und Verweise, nicht für Vorlagen, Texttasten und
Zeichen. In einer Sammlung ändert sich nur die Zeile `=== Name`, eine Datei ohne Marke heißt um (die Endung
bleibt), beim Verweis ändert sich nur `name` in `bausteine.json`; die verlinkte Datei bleibt. Tasten, Angaben,
Favorit und Freigaben ziehen auf den neuen Namen mit. Abgelehnt wird, ohne etwas zu ändern: ein leerer oder in der
Gruppe vergebener Name, ein Dateiname mit „/“ oder führendem Punkt, eine vorhandene Datei, eine Datei, auf die ein
Verweis zeigt, und eine `bausteine.json`, die sich nicht lesen lässt oder neuer ist.

| im Titel | Taste | Maus |
|---|---|---|
| Anlegen bzw. umbenennen | Enter | Knopf |
| Abbrechen, Entwurf verwerfen | Esc | „Abbrechen“ |
| Feld zu, Entwurf behalten | Win+. | ✕ |
| Cursor | ← → Pos1 Ende, mit Strg wortweise | Klick ins Feld |
| Markieren | Umschalt + Cursor-Taste, Strg+A | |
| Löschen | Rücktaste, Entf, mit Strg wortweise | |
| Akzent | tote Taste, dann Buchstabe; `^` und Backtick mit Leertaste, `´` zweimal | |
| Akzent-Folge abbrechen | Esc oder Rücktaste; erst das nächste Esc verwirft den Titel | |

Solange das Titelblatt offen ist, gehört jede Taste dem Feld: Nichts geht ins Programm, es gelten keine
Strg-Kürzel der Bausteine, und Alt und Meta erreichen das Programm nicht. Strg+Plus, Minus, 0 und Strg+Mausrad
zoomen wie sonst. Strg+V und das Klemmbrett [fügen ein](#editor-im-feld), Strg+C und Strg+X zeigen einen Hinweis.
Ein geänderter, noch nicht bestätigter Titel wird wie ein [Entwurf](#editor-im-feld) aufbewahrt. `einsetzen` wird währenddessen
abgelehnt.

## Abläufe

Ein Ablauf tippt Text, drückt Tasten und wartet, der Reihe nach, auf Wunsch wiederholt. Er liegt als Datei mit
der Endung `.ablauf` unter `bausteine/`; nur die Endung macht einen Ablauf, aus einem Textbaustein wird nie
einer. Mehrere in einer Datei beginnen wie bei Bausteinen mit `=== Name`.

```
=== Formular ausfüllen
# Zeilen mit # am Anfang sind Notizen
takt 40
text "Erika Mustermann"
taste tab
text "Musterweg 1"
pause 500
taste enter

=== Nach unten, bis ich stoppe
wiederhole endlos
taste runter
pause 1000
```

| Zeile | Bedeutung |
|---|---|
| `text "…"` | wörtlich vom ersten bis zum letzten `"` der Zeile; kein Umbruch, kein Tabulator, keine Platzhalter |
| `takt N` | Millisekunden zwischen den Zeichen, ab hier; 0 = am Stück (Vorgabe), höchstens 5000 |
| `pause N` | warten, in Millisekunden, höchstens 600000 |
| `taste NAME [N]` | N-mal (höchstens 1000); Namen wie unter [Tasten](#tasten-und-bausteine) (`g`, `ö`, `enter`, `tab`, `links`, `f5`), davor `strg+`, `umschalt+`, `alt+` |
| `wiederhole N` / `wiederhole endlos` | der ganze Ablauf; nur vor dem ersten Schritt |
| `stopp taste` / `stopp esc` | jede Taste stoppt (Vorgabe) oder nur Esc; nur vor dem ersten Schritt |

Enter und Tabulator gibt es nur als sichtbare Schritte. Eine Zeile, die nicht verstanden wird, macht den ganzen
Ablauf ungültig: Er steht grau in der Liste, die Fußzeile nennt die Zeile, und nichts davon läuft. Grenzen:
500 Schritte, 64 KiB, keine Steuerzeichen und keine Zeichen, die die Schreibrichtung ändern. Die
Windows-Taste (`meta+`) und Mausklicks gibt es nicht.

| Aufgabe | sichtbar | Taste |
|---|---|---|
| Starten | Eintrag mit ▶ anklicken | Strg+belegte Taste, Enter, `emoji-feld einsetzen <Name>` |
| Stoppen | Klick auf die Laufanzeige | jede Taste (oder Esc), Win+., `emoji-feld stopp` |
| Alle Schritte ansehen | ⚙ → „Ansehen“ | F2 |
| Ändern | ⚙ → „Text bearbeiten“ ([Editor](#editor-im-feld)) | F2, E |
| Neu | „＋ Neuer Ablauf“ (Editor mit Vorlage) | |
| Stoppart | ⚙ → „Stopp ‹ jede Taste / nur Esc ›“ | F2 |
| Freigabe zurücknehmen | ⚙ → „Freigabe zurücknehmen“ | F2 |

### Schritte als Liste

Im Editor stehen die Zeilen eines Ablaufs als Liste: je Zeile Art und Wert, die Schritte (Text, Taste, Pause)
nummeriert. Die Anweisungswörter der Datei muss man dafür nicht kennen.

```
┌ Ablauf ─────────────────────── ✕ ┐
│ Titel   [ Gruß                  ] │
│  1  Text    Viele Grüße           │
│  2  Taste   enter                 │
│  3  Pause   200 ms                │
│  ＋ Schritt                       │
└───────────────────────────────────┘
```

Die Liste ist eine Ansicht auf denselben Text: Was du darin änderst, ändert nur die betroffenen Zeilen. Notizen,
Leerzeilen, Einrückung und die übrigen Einträge der Datei bleiben; ohne Änderung wird nichts geschrieben. „als
Text“ zeigt die Zeilen selbst, „als Liste“ führt zurück; welche Ansicht gilt, bleibt beim Entwurf. Womit der Editor
beginnt, sagt `ablaufAnsicht` in der [Konfiguration](#konfiguration).

Eine Zeile ist entweder **gewählt** oder ihr **Wert offen** (mit Schreibmarke):

| Aufgabe | gewählte Zeile | im Wert | Maus |
|---|---|---|---|
| andere Zeile wählen | ↑ ↓, Bild↑↓, Pos1, Ende | ↑ ↓, Bild↑↓ (schließt den Wert) | Klick auf die Zeile; Rad rollt |
| in den Wert, wieder heraus | Enter, Tab | Enter, Tab, Umschalt+Tab, Esc | Klick auf den Wert |
| Art wechseln | ← → | | Klick auf die Art (links zurück, rechts weiter) |
| neuer Schritt | Einfg (dahinter), Enter auf „＋ Schritt“ | | „＋ Schritt“ (am Ende) |
| Zeile löschen | Entf | (Entf und Rücktaste löschen Zeichen) | ✕ |
| Zeile schieben | Strg+↑ ↓ | Strg+↑ ↓ | ▲ ▼ |
| im Wert bewegen, markieren | | ← → Pos1 Ende, mit Strg wortweise, Umschalt, Strg+A | Klick, Ziehen, Doppelklick |
| zur Zeile, die nicht verstanden wird | F8 | F8 | Klick auf die Prüfzeile |
| Liste ⇄ Text | Strg+L | Strg+L | „als Text“, „als Liste“ |
| in den Titel | Umschalt+Tab | | Klick ins Titelfeld |

Speichern, „Später“, Rückgängig und Wiederholen, extern öffnen und Zoomen gehen wie im Text; Esc bei gewählter
Zeile verwirft wie dort (geändert: erst Rückfrage).

- Die Art wechselt im Ring Text, Taste, Pause, Takt, Wiederholen, Stopp. Wiederholen und Stopp bietet die Liste nur
  vor dem ersten Schritt an und nur, wenn es die Zeile noch nicht gibt. Jede Art bringt eine Vorgabe mit (Text leer,
  `enter`, 500, 40, 2, `esc`). Öffnest du nach einem Artwechsel den Wert mit Enter oder Tab und steht dort noch die
  Vorgabe, ohne dass du daran geschrieben hast, ist sie markiert: Tippen ersetzt sie. Wechselst du zu einer Art
  zurück, steht ihr früherer Wert wieder da. Gemerkt ist das nur, solange die Zeile gewählt bleibt; „als Text“
  (Strg+L), Rückgängig, Wiederholen und ein Neustart des Dienstes vergessen es auch.
- Ein neuer Schritt ist ein leerer Text und gewählt: erst die Art, dann Enter. Tippen bei gewählter Zeile schreibt
  nur in einen leeren Wert, sonst sagt das Feld, wie man hineinkommt.
- Strg+V fügt in der Liste nur in einen offenen Wert ein, und nur eine Zeile (ein Umbruch am Ende fällt weg).
  Lässt die Antwort auf sich warten, kommt der Text nur in genau dieser Zeile an: Löschst oder schiebst du
  inzwischen eine Zeile, legst eine an, wechselst eine Art oder nimmst etwas zurück, verfällt er.
- Gehaltenes Entf löscht nur eine Zeile, die Rücktaste bei gewählter Zeile keine. Ein zweiter Klick eines
  Doppelklicks wirkt nicht, wenn der erste unter dem Zeiger etwas anderes erscheinen ließ.
- Zeilen, die das Feld nicht lesen kann (unbekannte Anweisung, `text` ohne Anführungszeichen, Steuerzeichen),
  stehen als „?“ da: wählbar, ändern, löschen und schieben lassen sie sich aber nur „als Text“. Andere Zeilen ziehen
  an ihnen vorbei.
- Der Wert einer unveränderten Vorlage ist beim ersten Enter markiert: Tippen ersetzt ihn.

**Im Editor** stehen bei einem Ablauf eine kurze Hilfe (an kleinen Feldern nur die Prüfzeile) und darunter, was
das Feld versteht: „✓ 3 Schritte“ oder die erste Zeile, die es nicht versteht, ohne deren Inhalt: in der Liste so
benannt, wie man sie dort sieht („Schritt 2: …“, „Takt: …“), als Text „Zeile 2: …“, gezählt ab der ersten Zeile des
Texts. Speichern geht auch mit Fehler; laufen kann er dann nicht.

**Freigabe.** Nichts läuft von selbst, und kein Ablauf läuft ungesehen: Vor dem ersten Start zeigt das Feld
jeden Schritt in Worten, mit hervorgehobenem Enter, Strg, Alt und „endlos“. Was nicht zu sehen wäre (etwa ein
geschütztes Leerzeichen), steht mit seiner Nummer da: `‹U+00A0›`. Bestätigen geht nur mit Enter oder dem Knopf,
frühestens nach einer halben Sekunde und erst, wenn das Ende der Liste zu sehen war; die Taste, die die Vorschau
geöffnet hat, bestätigt nicht. Die Freigabe gilt für genau diesen Inhalt **und dieses Programm**
(sein Terminal zählt eigens). Jede Änderung oder ein anderes Programm: neue Vorschau. Ist das Programm nicht
bekannt (`"zielerkennung": false` oder keine Fensterliste), kommt die Vorschau jedes Mal. Freigaben stehen in
`~/.local/state/emoji-feld/freigaben.json` (nur für dich lesbar), nie im Datenordner: Eine weitergegebene Datei
kann sich nicht selbst freigeben.

**Während er läuft** steht am Cursor `● läuft · Name · Runde · Taste = Stopp`. Eine neue Taste (auch Umschalt
oder Strg allein) stoppt und erreicht das Programm nicht; mit `stopp esc` tut das nur Esc, andere Tasten gehen
ins Programm. Er endet auch, sobald ein anderes Fenster aktiv wird, der Cursor in ein anderes Feld wandert, ein
Passwortfeld kommt, das Textfeld verschwindet oder die Höchstdauer erreicht ist (Vorgabe 10 Minuten,
`"ablaufHoechstdauerMinuten": 0` hebt sie auf). Nach jeder Taste ruht er 150 ms (`ablaufNachTasteMs`, nie unter
100), weil Text sonst die Taste überholen kann. Ohne Fensterliste endet er bei jedem Verlust des Textfelds.

**Außerhalb des Felds** öffnet sich eine `.ablauf`-Datei wie ein Text: `einbau.sh` meldet dafür den Dateityp
`text/x-emoji-feld-ablauf` an (eine Unterart von Markdown). Ohne ihn hält das System die Zeile `=== Name` für den
Anfang eines Patches.

**Abschalten:** `"ablaeufe": false`. Dann werden `.ablauf`-Dateien nicht gelesen.

**Was er nicht kann, und wovor die Freigabe nicht schützt**

- Er schreibt nur in das Textfeld mit dem Cursor: nicht in andere Fenster, nicht in X11-Programme, Mausklicks
  gibt es nicht, KDE-Kurzbefehle löst er nicht aus.
- **Keine Kennwörter hineinschreiben:** Alles ist Klartext. Passwortfelder sind gesperrt, eine Kennwortfrage im
  Terminal (etwa `sudo`) ist es nicht.
- **Nicht für Spiele.** Spiele melden meist kein Textfeld, und automatische Eingaben können dort zur Sperre
  führen (Anti-Cheat).
- Freigeben ohne zu lesen schützt nicht. Eingebettete Terminals werden nur in Kate und Dolphin erkannt, in
  anderen Editoren (etwa VS Code) gilt die Freigabe des Editors auch im Terminal darin. Andere Programme unter
  deinem Benutzer können `einsetzen` mit freigegebenen Abläufen aufrufen.
- Meldet ein Programm den Wechsel in ein anderes Feld nicht, schreibt der Ablauf dort weiter; eine Taste hält
  ihn an.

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

`einbauen` meldet außerdem den Dateityp für `.ablauf` an (`~/.local/share/mime/packages/`), `zurueck` nimmt ihn
zurück; fehlt `update-mime-database`, bleibt es bei einem Hinweis.

Ein erneutes `einbauen` aktualisiert und behält den ursprünglichen Vorzustand. Erfolg meldet es erst, wenn
ein neuer Dienst aus der neuen Datei antwortet; übernimmt KWin die Wahl nicht, schaltet es bis zu dreimal um
und nennt sonst den nächsten Schritt. Die KDE-Emoji-Auswahl bleibt auf Meta+Strg+Alt+Umschalt+Leertaste
erreichbar. Notfall ohne Tastatur: Systemeinstellungen → Tastatur → Virtuelle Tastatur → „Keine“.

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

`EMOJI_FELD_SCHRIFT=<datei.ttf>` und `EMOJI_FELD_LISTE=<emoji-test.txt>` lassen die Zeichentests andere Dateien
nehmen als die Systempfade (ohne die Referenzbilder und die Integrationstests). Das nutzt der Arbeitsablauf
[`windows-messlauf`](.github/workflows/windows-messlauf.yml): Er baut und testet auf einem Windows-Läufer und misst,
was dort noch fehlt. Rote Tests sind dabei zu erwarten; eine Windows-Fassung gibt es nicht. Fälle, die eine
Linux-Bibliothek brauchen oder einen Fehlschlag mit `chmod` erzwingen, werden dort mit Grund übersprungen.

## Befehle

```
emoji-feld umschalten   Feld öffnen oder schließen
emoji-feld einsetzen <Name|Schlüssel>
                        Baustein oder Ablauf wie seine Strg-Taste; ein Ablauf ohne Freigabe wird nur gezeigt
emoji-feld stopp        einen laufenden Ablauf anhalten
emoji-feld stand        Zustand als JSON (nie Tasten oder Text)
emoji-feld ende         Dienst beenden (KWin startet ihn erst bei neuer Anmeldung wieder)
emoji-feld nachbild aus|puffer|bildschirm
```

Für eine Maustaste legt man `emoji-feld einsetzen <Name>` als KDE-Kurzbefehl auf die Taste, die sie schickt.
`einsetzen` endet mit 1, wenn kein Textfeld da ist, das Feld ein Passwortfeld ist, im Feld gerade ein Titel
geschrieben wird oder der Editor offen ist, es den Namen nicht oder mehrfach gibt oder der Eintrag nicht lesbar
ist; gleich nach einem
Abbruch (eine halbe Sekunde) startet nichts.

`einsetzen` setzt wie die Strg-Taste auch **Textbausteine ohne Rückfrage** ein: Jedes Programm, das unter deinem
Benutzer läuft, kann damit einen kurzen Textbaustein (mit `sofort` auch einen langen) in das Programm mit dem
Cursor schreiben, ohne dass das Feld aufgeht.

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
  "ablaeufe": true,                          // false: „.ablauf“-Dateien werden nicht gelesen, nichts läuft
  "ablaufNachTasteMs": 150,                  // Ruhe nach jeder Taste eines Ablaufs, 100 bis 1000
  "ablaufHoechstdauerMinuten": 10,           // danach endet jeder Ablauf; 0: keine Grenze
  "tastenbildNachMs": 300,                   // so lange Strg halten zeigt das Tastenbild; 0: nie
  "bearbeiten": "feld",                      // oder "extern": „Text bearbeiten“ und „＋ Neu“ über „editor“;
                                             // das Häkchen im Editor und ⚙ „Öffnen“ ändern die Wahl
  "editor": ["xdg-open"],                    // das Programm zum extern Bearbeiten; der Pfad wird angehängt
  "ordnerBefehl": ["xdg-open"],              // „Ordner öffnen“
  "ablaufAnsicht": "liste",                  // oder "text": wie der Editor einen Ablauf zuerst zeigt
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
| `EmojiFeld.Kern` | Katalog, Ansichten, Auswahl, Suche, Verlauf, Tastenart, Feldmaße; `Bausteine/`: Regeln für Tasten, Texte und Einfügen; `Ablauf/`: Format, Liste und Lauf der Abläufe, ohne Tastencodes | nichts |
| `EmojiFeld.Anwendung` | Anwendungsfälle und alle Ports | Kern |
| `EmojiFeld.Wayland` | eigener schmaler Wayland-Client: Eingabemethode, Fläche, Maus, Lesen der Zwischenablage | Anwendung, Kern |
| `EmojiFeld.Zeichnen` | Feldbild mit SkiaSharp und HarfBuzz | Anwendung, Kern |
| `EmojiFeld.Daten` | Katalog (Unicode + CLDR), Verlaufs-, Größen- und Entwurfsdatei, eigene Namen, Bausteine und Vorlagen, Ersatzbefehl | Anwendung, Kern |
| `EmojiFeld.Dienst` | Zusammenbau, Optionen, Steuersocket, Befehlszeile | alle |

Die Richtung erzwingt `ArchitekturTests.cs`.

## Sicherheit

Das Programm kann Tasten sehen. Darum:

- Abläufe senden nur, was du [freigegeben](#abläufe) hast, über dieselbe Eingabemethode; dafür braucht das
  Programm kein zusätzliches Recht. Ihr Text steht weder im Protokoll noch in `stand`. Programme, die Verhalten
  prüfen (Virenscanner), können ein Programm, das Tasten sendet, trotzdem verdächtig finden.
- Tasten und Getipptes werden nie protokolliert, es gibt keinen Netzzugriff. Die Suche lebt nur im Speicher
  und verfällt mit dem Feld; die Tastaturbelegung wird nur bei offenem Feld befragt.
- **Ein Entwurf liegt als Datei auf der Platte:** Was du in Editor oder Titel änderst, steht im Klartext in
  `entwurf.json` (0600), samt dem Text beim Öffnen und der Fassung davor (`entwurf.json.vorher`), bis du
  speicherst oder verwirfst. Beschädigte oder neuere Fassungen bleiben aufbewahrt, bis du sie löschst. Also auch
  dort keine Kennwörter.
- Sonst wird nur gespeichert, was über das Feld eingesetzt, angeheftet, als Hautton, Größe oder „extern öffnen“
  gewählt, freigegeben, in Titel oder Editor bestätigt oder in `bausteine.json` eingestellt wurde.
- Der Tastengriff kommt erst beim ersten Öffnen in einem Textfeld, nie in Passwortfeldern.
- Das Protokoll (Version 1) kennt kein Loslassen des Griffs: Nach dem Schließen reicht der Dienst bis
  zum Fokuswechsel alles durch.
- Hängt die Ereignisschleife länger als 2 s bei aktivem Griff, beendet sich der Dienst; KWin gibt die
  Tastatur frei.
- **Zwischenablage: nur auf Strg+V bzw. das Klemmbrett, nur lesend.** Vorher wird weder ihr Inhalt noch ihr
  Angebot angesehen; das Datengerät (`ext_data_control_v1`) entsteht beim Verlangen und wird gleich wieder
  abgebaut. Der Dienst setzt die Zwischenablage nie. Ihr Inhalt steht nie im Protokoll oder in `stand`; was du
  einfügst, gilt wie Getipptes (siehe Entwurf). Ausnahme: der Ersatzbefehl ist ein fremdes Programm und tut, was
  er tut.
- Bausteine werden zum Einsetzen, für die Liste und zum Bearbeiten gelesen; Inhalte und die Namen aus
  Sammlungen stehen nie im Protokoll. Dateipfade und Tastennamen können dort vorkommen.
- Um Terminals zu erkennen, liest der Dienst die Fensterliste von KWin. Er merkt sich nur die
  Anwendungskennungen und eine Kennnummer je Fenster, Fenstertitel werden nicht ausgewertet;
  `"zielerkennung": false` fragt die Liste nicht an.
- Stürzt beim Zeichnen oder Lesen etwas Unerwartetes ab, schließt das Feld und der Dienst läuft weiter. Geht
  die Verbindung zum Compositor verloren, endet er per Signal, damit KWin ihn neu startet.

## Grenzen

- **Ungeprüft:** Firefox, Electron-Programme (z. B. VS Code), Umbenennen in Dolphin. Geprüft sind
  Qt-Dialoge, GTK (zenity), Kate und Konsole in einem verschachtelten KWin. Abläufe sind nur dort geprüft, nicht
  an einem echten Bildschirm.
- **Terminals in anderen Programmen:** in Kate und Dolphin erkannt (Liste `terminalsImFenster`), in VS Code
  und anderen nicht. Die Vorschau zeigt die Einfügeart und warnt bei „direkt“, dass eine Shell jede Zeile
  ausführt; dort ← → auf „wie eingefügt“.
- **Tabulatoren in Kate:** Kate macht aus eingesetzten Tabulatoren Leerzeichen (Strg+V behält sie). Wer sie
  braucht, schaltet in Kate „Tabulatoren durch Leerzeichen ersetzen“ ab. Einrückung mit Leerzeichen, Klammern
  und Leerzeilen kommen auch mit Auto-Einzug unverändert an.
- „Wie eingefügt“ verlangt ein Programm mit diesem Modus. Eine Shell ohne ihn (etwa `dash`) zeigt `[200~` und
  **führt die Zeilen trotzdem aus**.
- **Editor:** Bei rechtsläufiger Schrift (etwa Arabisch) sitzen Cursor und Mausklick nicht verlässlich. Ob das
  Feld beim Schreiben und beim Ziehen mit der Maus stehen bleibt, ist nur im verschachtelten Test-Desktop belegt;
  in Firefox ist der Editor ungeprüft.
- KWin hat nur einen Platz für die Eingabemethode: Bildschirmtastatur oder fcitx laufen nicht gleichzeitig.
- X11-Programme melden kein Textfeld; für sie gibt es nur die Ersatz-Auswahl.
- Ein Klick in dasselbe Textfeld schließt das Feld nicht; das Protokoll meldet ihn nicht.
- Die Grenze „nicht größer als der Bildschirm“ ist nur mit einem Bildschirm geprüft; das Verschieben auch mit
  zwei virtuellen, die ab- und wieder angeschaltet werden, noch nicht mit echten.

## Lizenz

MIT, siehe `LICENSE`. Die Emoji-Namen und Stichwörter unter `daten/cldr/` stammen aus Unicode CLDR
(release-49-1) und stehen unter der Unicode-Lizenz: `daten/cldr/LICENSE-UNICODE`.
