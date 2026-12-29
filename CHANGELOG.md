# Changelog

Format nach [Keep a Changelog](https://keepachangelog.com/de/1.1.0/), Versionen nach SemVer.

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
