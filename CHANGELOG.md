# Changelog

Format nach [Keep a Changelog](https://keepachangelog.com/de/1.1.0/), Versionen nach SemVer.

## [0.4.5] – 2026-12-31

### Hinzugefügt
- Editor im Feld: „Text bearbeiten“, „＋ Neu“, „＋ Neuer Ablauf“ und Einfg schreiben in der Fläche des Felds, mit
  Titel und mehrzeiligem Text, Rückgängig und Wiederholen, Markieren mit Tasten und Maus. Gespeichert wird erst beim
  Speichern (Strg+Enter, Strg+S oder „Speichern“), bytegleich bis auf den Text; hat sich die Datei inzwischen
  geändert, wird nichts überschrieben, sondern gefragt. Verweise und zu große oder nicht lesbare Texte gehen wie
  bisher mit `editor` auf.
- Entwurf und „Später“ (F3): Ungespeichertes bleibt nach Schließen, Fensterwechsel und Neustart des Dienstes
  erhalten (`~/.local/state/emoji-feld/entwurf.json`, 0600); im Raster führt die Marke „✎ F3“ links in der Fußzeile
  zurück, neben dem Namen des gewählten Eintrags.
- Einfügen aus der Zwischenablage in Editor und Titel: Strg+V oder das Klemmbrett oben rechts. Gelesen wird nur
  dann und nur lesend; ganz oder gar nicht (UTF-8, höchstens 64 KiB, keine anderen Steuerzeichen als Umbruch und
  Tabulator), als ein Schritt zum Zurücknehmen. Ein als Kennwort markierter Text wird eingefügt, mit Warnung.
  Braucht keinen neuen Eintrag in der Desktop-Datei.
- Häkchen „extern öffnen“ (Strg+E) und ⚙ „Öffnen ‹ im Feld | außen ›“; Einstellung `bearbeiten` (Vorgabe `feld`).
- Abläufe als Liste von Schritten im Editor: je Zeile Art (Text, Taste, Pause, Takt, Wiederholen, Stopp) und Wert,
  anlegen, löschen, schieben und die Art wechseln mit Maus und Tasten; die Vorgabe einer neu gewählten Art ist beim
  Öffnen mit Enter oder Tab markiert. Die Liste ist eine Ansicht auf denselben Text:
  eine Änderung berührt nur die betroffenen Zeilen, ohne Änderung wird nichts geschrieben. „als Text“ / „als Liste“ (Strg+L);
  Einstellung `ablaufAnsicht` (Vorgabe `liste`). Neu in `entwurf.json`, freiwillig: `ansicht`, `imWert`, `aufPlus`.
- Im Editor eines Ablaufs eine kurze Hilfe und die Prüfzeile („✓ 3 Schritte“ bzw. „Schritt 2: …“ in der Liste,
  „Zeile 2: …“ als Text); F8 oder ein Klick führt in der Liste zu der Zeile.
- Titel im Feld schreiben, wenn extern bearbeitet wird: „＋ Neu“, „＋ Neuer Ablauf“ und Einfg fragen nach dem
  Titel, vorgegeben mit dem Gesuchten. Angelegt wird erst mit Enter oder „Anlegen“; Esc oder „Abbrechen“ schreibt
  nichts.
- Umbenennen im ⚙ (Taste U) für eigene Bausteine, Abläufe und Verweise. In einer Sammlung ändert sich nur die
  Markenzeile, eine Datei ohne Marke heißt um, beim Verweis ändert sich nur sein Name. Tasten, Angaben, Favorit und
  Freigaben ziehen mit.
- Im Titel gehen Cursor, Markieren, Wortsprünge, Klick und die Akzent-Tasten (é, ^, ´, Backtick). Alle Tasten
  gehören dabei dem Feld. Ein geänderter, noch nicht bestätigter Titel wird wie ein Entwurf aufbewahrt.
- `emoji-feld stand` nennt `titel` und `editor`; `einsetzen` wird abgelehnt, solange Titelblatt oder Editor offen
  sind (Antwort `editor-offen`).
- `einbau.sh einbauen` meldet für `.ablauf` den Dateityp `text/x-emoji-feld-ablauf` an (Unterklasse von Markdown);
  `zurueck` nimmt ihn zurück.

### Geändert
- „Text bearbeiten“ öffnet den Editor im Feld statt das Programm aus `editor`; mit `"bearbeiten": "extern"` bleibt
  es wie bisher.
- „＋ Neu“ legt nicht mehr sofort an: erst „Speichern“ im Editor bzw. „Anlegen“ im Titelblatt schreibt.
- „＋ Neuer Ablauf“ beginnt in der Liste mit einer Notiz und einem Text-Schritt; die ausführliche Vorlage mit dem
  Format gibt es mit `"ablaufAnsicht": "text"` und beim externen Bearbeiten.

### Entfernt
- Die acht mitgelieferten Vorlagen der Gruppe „Prompts“ (`vorlage:prompt-…`). Eigene Bausteine einer Gruppe
  „Prompts“ und eigene Fassungen bleiben; eine Taste, die noch auf eine der acht zeigt, meldet, dass es den Baustein
  nicht mehr gibt.

### Behoben
- Eine `.ablauf`-Datei öffnete sich außerhalb des Felds in einem anderen Programm als andere Texte, weil das System
  sie für einen Patch hielt.
- Nahm der Dienst keine Verbindungen mehr an, warteten `emoji-feld stand`, `ende` und `umschalten` (Win+.) ohne
  Ende. Verbinden und Senden sind jetzt auf 3 s begrenzt, wie schon das Warten auf die Antwort; Win+. startet dann
  die Ersatz-Auswahl.
- Scheiterte beim Einbauen eine Kopie (etwa bei voller Platte), standen neue Bibliotheken neben dem alten Programm.
  `einbau.sh einbauen` ersetzt die drei Programmdateien erst, wenn alle Kopien liegen, und lässt sonst alles beim
  Alten.

## [0.4.4] – 2026-12-30

### Hinzugefügt
- Abläufe: Dateien mit der Endung `.ablauf` unter `bausteine/` tippen Text, drücken Tasten, warten und
  wiederholen. Jeder läuft erst, nachdem alle Schritte gezeigt und für dieses Programm freigegeben wurden (was
  nicht zu sehen wäre, steht mit seiner Nummer da, etwa `‹U+00A0›`); eine
  Taste, ein Fensterwechsel oder ein Klick auf die Laufanzeige stoppt. Im Feld mit ▶, ⚙ zum Ansehen, für die
  Stoppart und zum Zurücknehmen der Freigabe, „＋ Neuer Ablauf“ mit Vorlage.
- `emoji-feld einsetzen <Name>` (wie die belegte Strg-Taste) und `emoji-feld stopp`; `stand` nennt `ablauf`.
- Einstellungen `ablaeufe` (Vorgabe `true`), `ablaufNachTasteMs` (150) und `ablaufHoechstdauerMinuten` (10).
- Einstellung `haeufigZeilen` (Vorgabe `1`): so viele Zeilen zeigt „Häufig“ höchstens; `0` hebt die Grenze auf.

### Geändert
- Ab Werk zeigt „Häufig“ nur noch eine Zeile, gefüllt nach der aktuellen Breite des Feldes, auch nach dem Ändern
  der Größe. Die Pfeiltasten sind so schneller bei „Zuletzt“. `"haeufigZeilen": 0` stellt das bisherige Verhalten
  her. `haeufigAnzahl` bleibt die Obergrenze; „Favoriten“, „Zuletzt“ und der Verlauf ändern sich nicht.

### Behoben
- In der Vorschau langer Textbausteine rutschte hinter sehr breiten, verbundenen oder rückwärts laufenden Zeichen
  Text aus dem Bild, der trotzdem eingesetzt wurde. Solche Zeilen werden jetzt nach ihrer gezeichneten Breite
  geteilt.
- Nach einem Fensterwechsel mit gehaltener Zusatztaste meldete das Einsetzen mit `{cursor}` dem Programm die Taste
  weiter als gehalten.
- `einbau.sh einbauen` meldete bei einem Update unter Last Erfolg, obwohl noch die alte Fassung lief, oder der
  Dienst blieb aus. Erfolg gilt jetzt erst, wenn ein neuer Dienst aus der neuen Datei antwortet; sonst schaltet
  das Skript bis zu dreimal um und nennt dann den nächsten Schritt.
- `einbau.sh zurueck` ohne vorherigen Einbau (auch ein zweites Mal) hob eine fremde Eingabemethode auf.
- Wurde unter dem verschobenen Feld der Bildschirm abgeschaltet oder abgezogen, endete der Dienst. Das Feld kommt
  jetzt an den Textcursor zurück.
- Nach dem Aus- und Wiedereinschalten eines Bildschirms ließ sich das Feld dort bis zum Neustart des Dienstes
  nicht verschieben.
- Sehr viele Zusatzzeichen an einem Zeichen hielten das Einsetzen so lange auf, dass der Dienst beendet wurde und
  nur ein Teil des Textes ankam.
- „Taste lösen“ aus der Suche und danach eine Pfeiltaste schloss das Feld mit einer Fehlermeldung.
- Ein leerer Pfad oder `null` in einem Befehl der Konfiguration verhinderte den Start des Dienstes; jetzt gilt
  dafür die Vorgabe, mit einer Meldung.

## [0.4.3] – 2026-12-30

### Hinzugefügt
- Acht Vorlagen für Arbeitsaufträge in der Gruppe „Prompts“: Erst Konzept, Zweiter Blick, Review-Auftrag, Stand
  fortschreiben, Weiter, wo wir waren, Am Stück, Übergabe (Gerüst) und Notizkopf (mit Datum, Uhrzeit und Cursor).
  Eigene Bausteine einer Gruppe „Prompts“ stehen in derselben Gruppe davor.

## [0.4.2] – 2026-12-30

### Hinzugefügt
- Größe ändern: die Ecke unten rechts ziehen gibt mehr oder weniger Spalten und Zeilen, Strg+Mausrad und
  Strg+Plus / Minus vergrößern oder verkleinern alles (70 bis 200 %), Doppelklick auf die Ecke und Strg+0 stellen
  den Standard her. Die Größe wird gemerkt. Liegt ein Baustein auf einer dieser Tasten, gewinnt er.
- Einstellung `groesseAenderbar` (Vorgabe `true`).

### Geändert
- Ab Werk lässt sich das Feld an der Kopfleiste verschieben (`verschieben` ist jetzt `true`); beim nächsten
  Öffnen hängt es wieder am Textcursor. `"verschieben": false` stellt das bisherige Verhalten her. Ein Klick in
  die Kopfleiste (Reiter, ✕) zählt damit beim Loslassen.
- Strg+Plus, Strg+Minus und Strg+0 ändern bei offenem Feld die Größe, statt das Feld zu schließen und ins
  Programm zu gehen. Das gilt auch mit `"kuerzel": "aus"`, das nur die Baustein-Kürzel abschaltet; wer die
  Tasten beim Programm lassen will, setzt `"groesseAenderbar": false`.

### Behoben
- Verschieben: Schon beim ersten Zug ist zu sehen, wohin das Feld wandert; bisher kam es erst beim Loslassen an
  der neuen Stelle an.

## [0.4.1] – 2026-12-30

### Geändert
- Ab Werk setzt Strg+. bei offenem Feld „…“ ein, wie Strg+Pfeil die Pfeilzeichen, statt das Feld zu schließen
  und ins Programm zu gehen. `"kuerzel": "ohnePfeile"` lässt Strg+. stehen. Eine vorhandene `bausteine.json`
  mit `tasten` wird nicht geändert: dort kommt die Zeile `".": { "text": "…" }` von Hand oder über das Zahnrad
  dazu.

## [0.4.0] – 2026-12-30

### Hinzugefügt
- Eigene Strg-Tasten bei offenem Feld: ab Werk setzen Strg+← ↑ → ↓ die Pfeilzeichen ein. Belegbar mit Text,
  Datei, verlinkter Datei oder Vorlage in `~/Emoji-Feld/bausteine.json`.
- Textbausteine aus Dateien unter `~/Emoji-Feld/bausteine/` (mehrere je Datei mit `=== Name`), verlinkte
  Dateien und eingebaute Vorlagen samt Code-Gerüsten; Platzhalter für Datum, Uhrzeit, Kalenderwoche und Cursor.
- Lange Texte zeigen erst eine Vorschau mit Wahl der Einfügeart. In erkannten Terminals (auch in Kate und
  Dolphin) kommen sie „wie eingefügt“ an: eine Shell mit Einfüge-Modus (bash, zsh, fish) führt nichts aus,
  eine ohne ihn (etwa `dash`) führt die Zeilen aus.
- Ansicht „Bausteine“ mit Suche, je Eintrag ein Zahnrad (F2: auf eine Taste legen, lösen, bearbeiten,
  Vorschau, Einfügeart, „Danach“, Favorit), Tastenbild beim Halten von Strg oder über ⌨, neue Bausteine mit
  Einfg bzw. „＋ Neu“, Knöpfe zum Schließen, Anheften, für das Zahnrad und das Tastenbild; Klick auf das
  Dreieck öffnet die Hauttöne.
- Einstellungen `bausteine`, `datenordner`, `kuerzel`, `nachLangemSchliessen`, `zielerkennung`, `terminals`,
  `terminalsImFenster`, `tastenbildNachMs`, `editor`, `ordnerBefehl`.

### Geändert
- Bei offenem Feld setzt Strg+Pfeil jetzt das Pfeilzeichen ein, statt wortweise zu springen
  (`"kuerzel": "ohnePfeile"` stellt das Alte her).
- Ein Klick auf das Dreieck in der Ecke öffnet die Hauttöne, statt einzusetzen. Das Feld hat einen fünften
  Reiter und statt des Hinweistexts unten Knöpfe (`"bausteine": false` zeigt es wie bisher).
- Langer Text geht in Stücken an das Programm; ein unerwarteter Fehler schließt nur das Feld, statt den Dienst
  zu beenden. Scheitert dabei das Öffnen, startet die Ersatz-Auswahl.

## [0.3.2] – 2026-12-29

### Geändert
- Die Leertaste schließt das Feld und kommt im Programm an, auch aus der Suche. Das bisherige Verschlucken
  gibt es mit `leertasteVerschlucken`. Esc bleibt verschluckt.

## [0.3.1] – 2026-12-29

### Geändert
- Solange das Feld offen ist, wird nichts mehr umsortiert; die neue Ordnung gilt beim nächsten Öffnen.
  Neue Einstellung `reihenfolge` (`beimOeffnen`, `sofort`).

## [0.3.0] – 2026-12-29

### Hinzugefügt
- Einstellung `verschieben` (Vorgabe aus): das Feld an der Kopfleiste mit der Maus ziehen. Ab Werk hängt
  es wie bisher am Textcursor und läuft mit.
- Maße, Schriftgröße, Emoji-Größe, Deckkraft, Eckenradius, Farben, Trefferzahl und Radschritte einstellbar.
- `einbau.sh` zum Einbauen und Zurücknehmen samt Übernahme von Win+.
- MIT-Lizenz.

### Geändert
- Das Feld ist deckend (vorher 96 %, Text darunter schimmerte durch).
- „Zuletzt“ zeigt 500 statt 30 Einträge; der gespeicherte Verlauf wird nie gekürzt.
- Die Start-Ansicht frischt nach jedem Einsetzen auf.
- Ersatz-Auswahl für Programme ohne Textfeld ist ab Werk `plasma-emojier`.

## [0.2.1] – 2026-12-29

### Behoben
- Nach dem Schließen konnte das Feld auf manchen Grafiktreibern als Nachbild stehen bleiben. Neue
  Einstellung `nachbild` (`bildschirm`, `puffer`, `aus`) und Befehl `emoji-feld nachbild <art>` zum Vergleichen.
- Beim Wechsel von 0.1 wird die Zuletzt-Liste (`zuletzt.txt`) einmalig übernommen.

## [0.2.0] – 2026-12-29

### Hinzugefügt
- Start-Ansicht mit Favoriten, Häufig und Zuletzt; Ansichten für alle Emojis, Symbole und Kaomoji.
- Suche beim Tippen in deutschen, englischen und eigenen Namen und Stichwörtern, mit der Tastaturbelegung
  des Systems; geläufige und benutzte Emojis zuerst.
- Favoriten (Strg+Enter, Rechtsklick), Hauttöne (Umschalt+Enter), Mausrad, KDE-Farben.
- Eigene Namen und Stichwörter in `namen.txt`.
- Einstellung `tippen` (`suchen` oder `durchreichen`).

### Geändert
- Buchstaben und Ziffern suchen, statt das Feld zu schließen; die Leertaste schließt wie Esc.
- „Zuletzt“ liegt mit Häufig und Favoriten in `verlauf.json`, mit Vorgängerfassung und Schutz vor Verlust.

## [0.1.0] – 2026-12-29

### Hinzugefügt
- Emoji-Feld am Textcursor als eigene Eingabemethode für KWin: Kategorien, Raster, Name in der Fußzeile.
- Bedienung mit Pfeiltasten, Tab, Enter, Esc und Maus; jede andere Taste schließt und geht ins Programm.
- „Zuletzt“ als erste Kategorie, deutsche Namen aus Unicode CLDR.
- Befehle `umschalten`, `stand`, `ende`; Konfigurationsdatei; Ersatz-Auswahl für Programme ohne Textfeld.
- Schutz: kein Griff in Passwortfeldern, Wachhund gegen hängende Tastatur, keine Protokollierung von Eingaben.
