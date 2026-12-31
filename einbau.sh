#!/usr/bin/env bash
# Emoji-Feld einbauen oder zurücknehmen (KDE Plasma 6 unter Wayland, ohne sudo).
#   ./einbau.sh einbauen [<veröffentlichter Ordner>]   Programm nach ~/.local/lib/emoji-feld, als
#                                                      Eingabemethode wählen, Win+. übernehmen,
#                                                      Dateityp für „.ablauf“ anmelden
#   ./einbau.sh zurueck                                Eingabemethode und Win+. wie vorher, Dateityp weg
# Ohne Ordner wird vorher gebaut (.NET-10-SDK, gcc, zlib1g-dev).
# Die bisherige Eingabemethode und die Belegung des bisherigen Inhabers von Win+. werden gemerkt.
# Notfall ohne Tastatur: Systemeinstellungen → Tastatur → Virtuelle Tastatur → „Keine“.
set -euo pipefail

HIER="$(cd "$(dirname "$(readlink -f "$0")")" && pwd)"
ZIEL="$HOME/.local/lib/emoji-feld"
APPS="${XDG_DATA_HOME:-$HOME/.local/share}/applications"
MIME="${XDG_DATA_HOME:-$HOME/.local/share}/mime"
ABLAUFTYP="$MIME/packages/emoji-feld-ablauf.xml"
MERKER="${XDG_STATE_HOME:-$HOME/.local/state}/emoji-feld/einbau-vorher"
DIENST="$APPS/emoji-feld.desktop"
PROGRAMMDATEIEN=(libSkiaSharp.so libHarfBuzzSharp.so emoji-feld) # in dieser Reihenfolge, das Programm zuletzt
KURZ="emoji-feld-umschalten.desktop"
WIN_PUNKT=$((0x1000002e)) # Qt: Meta + Punkt
# Ab Werk gehört Win+. der KDE-Emoji-Auswahl, die außerdem auf Meta+Strg+Alt+Umschalt+Leertaste liegt.
WERK_INHABER="org.kde.plasma.emojier.desktop"
WERK_TASTEN="$WIN_PUNKT $((0x1e000020))"

abbruch() {
  echo "Abbruch: $1" >&2
  exit 1
}

kurzbefehle() {
  busctl --user --json=short call org.kde.kglobalaccel /kglobalaccel org.kde.KGlobalAccel "$@"
}

# Wer die Taste $1 hält: Komponente und Aktion, je eine Zeile; nichts, wenn sie frei ist.
inhaber() {
  kurzbefehle action i "$1" |
    python3 -I -c 'import json,sys; d=json.load(sys.stdin)["data"][0]; print("\n".join(d[:2]) if d and d[0] else "")'
}

# Alle Tasten der Aktion $2 der Komponente $1.
tasten() {
  kurzbefehle shortcut as 4 "$1" "$2" "" "" |
    python3 -I -c 'import json,sys; print(" ".join(str(k) for k in json.load(sys.stdin)["data"][0] if k))'
}

# Belegt die Aktion $2 der Komponente $1 mit genau den folgenden Tasten (keine: ohne Belegung).
belege() {
  local komponente="$1" aktion="$2"
  shift 2
  kurzbefehle setForeignShortcut asai 4 "$komponente" "$aktion" "" "" "$#" "$@" >/dev/null
}

# Wählt die Eingabemethode (Desktop-Datei; leer: keine) und lässt KWin sie übernehmen.
waehle() {
  if [ -n "$1" ]; then
    kwriteconfig6 --notify --file kwinrc --group Wayland --key InputMethod "$1"
  else
    kwriteconfig6 --notify --file kwinrc --group Wayland --key InputMethod --delete
  fi
  qdbus6 org.kde.KWin /KWin reconfigure >/dev/null
  sleep 1
}

# PID des Dienstes, der gerade antwortet; nichts, wenn keiner antwortet. Mit Zeitgrenze: eine schon eingebaute ältere
# Fassung kommt bei hängendem Dienst und voller Warteschlange sonst nie zurück.
dienst_pid() {
  timeout -k 1 4 "$ZIEL/emoji-feld" stand 2>/dev/null |
    python3 -I -c 'import json,sys; print(json.load(sys.stdin)["pid"])' 2>/dev/null || true
}

# Wartet auf einen Dienst, der nicht der bisherige ($1) ist und aus der neuen Datei läuft: zehn Nachfragen im
# Abstand von 0,5 s. Antwortet „stand“ nicht, endet das Warten nach rund 10 s.
warte_auf_neuen() {
  local bisher="$1" pid bis=$((SECONDS + 8))
  for _ in 1 2 3 4 5 6 7 8 9 10; do
    pid="$(dienst_pid)"
    if [ -n "$pid" ] && [ "$pid" != "$bisher" ] && [ "/proc/$pid/exe" -ef "$ZIEL/emoji-feld" ]; then
      return 0
    fi
    ((SECONDS < bis)) || break
    sleep 0.5
  done
  return 1
}

# Lässt KWin den Dienst neu starten. Unter Last übernimmt KWin eine neue Wahl manchmal nicht: dann noch einmal.
# Nach 25 s beginnt kein Anlauf mehr, damit das Skript auch bei hängenden Gegenstellen unter 100 s bleibt.
starte_neuen_dienst() {
  local bisher="$1" bis=$((SECONDS + 25))
  for _ in 1 2 3; do
    waehle "" # erst abwählen: KWin startet den Dienst nur, wenn sich die Wahl ändert
    waehle "$DIENST"
    if warte_auf_neuen "$bisher"; then
      return 0
    fi
    ((SECONDS < bis)) || break
  done
  return 1
}

voraussetzungen() {
  [ "${XDG_SESSION_TYPE:-}" = wayland ] || abbruch "Nur für KDE Plasma unter Wayland."
  local programm
  for programm in busctl kwriteconfig6 kreadconfig6 qdbus6 kbuildsycoca6 python3; do
    command -v "$programm" >/dev/null || abbruch "$programm fehlt."
  done
  kurzbefehle action i "$WIN_PUNKT" >/dev/null 2>&1 || abbruch "KDEs Kurzbefehl-Dienst antwortet nicht."
}

merke_vorzustand() {
  [ -f "$MERKER" ] && return 0 # beim erneuten Einbau bleibt der ursprüngliche Stand
  local methode besitzer komponente="" aktion="" belegung=""
  methode="$(kreadconfig6 --file kwinrc --group Wayland --key InputMethod)"
  [ "$methode" = "$DIENST" ] && methode=""
  mapfile -t besitzer < <(inhaber "$WIN_PUNKT")
  if [ "${besitzer[0]:-}" = "$KURZ" ]; then
    # Schon anders eingebaut: wer vorher dran war, ist unbekannt, also gilt der Zustand ab Werk.
    komponente="$WERK_INHABER"
    aktion="_launch"
    belegung="$WERK_TASTEN"
  elif [ -n "${besitzer[0]:-}" ]; then
    komponente="${besitzer[0]}"
    aktion="${besitzer[1]}"
    belegung="$(tasten "$komponente" "$aktion")"
  fi
  mkdir -p "$(dirname "$MERKER")"
  printf '%s\n' "$methode" "$komponente" "$aktion" "$belegung" >"$MERKER"
  if [ -n "$methode" ]; then
    echo "Hinweis: Die bisherige Eingabemethode ($methode) läuft solange nicht; „zurueck“ stellt sie wieder her."
  fi
}

# Liest die Dateitypen neu ein; ohne das Programm dafür bleibt nur alles beim Alten.
lies_dateitypen_neu() {
  if ! command -v update-mime-database >/dev/null; then
    echo "Hinweis: update-mime-database fehlt; .ablauf-Dateien behalten ihren bisherigen Dateityp."
  elif ! update-mime-database "$MIME" >/dev/null 2>&1; then
    echo "Hinweis: update-mime-database ist gescheitert; .ablauf-Dateien behalten ihren bisherigen Dateityp."
  fi
}

# Eigener Dateityp für „.ablauf“: ohne ihn hält das System eine Datei, die mit „=== “ beginnt, für einen Patch und
# öffnet sie in einem anderen Programm als andere Texte.
melde_ablauftyp_an() {
  mkdir -p "$MIME/packages"
  cat >"$ABLAUFTYP" <<'EOF'
<?xml version="1.0" encoding="UTF-8"?>
<mime-info xmlns="http://www.freedesktop.org/standards/shared-mime-info">
  <mime-type type="text/x-emoji-feld-ablauf">
    <comment>Emoji-Feld-Ablauf</comment>
    <sub-class-of type="text/markdown"/>
    <glob pattern="*.ablauf"/>
  </mime-type>
</mime-info>
EOF
  lies_dateitypen_neu
}

# Legt alle Programmdateien als „.neu“ neben die bisherigen. Scheitert eine Kopie, bleibt der bisherige Stand ganz.
kopiere_programm() {
  local quelle="$1" datei rest
  mkdir -p "$ZIEL"
  for datei in "${PROGRAMMDATEIEN[@]}"; do
    if ! install -m 755 "$quelle/$datei" "$ZIEL/$datei.neu"; then
      for rest in "${PROGRAMMDATEIEN[@]}"; do
        rm -f "$ZIEL/$rest.neu"
      done
      abbruch "$datei ließ sich nicht nach $ZIEL kopieren, nichts geändert."
    fi
  done
}

lege_dateien_ab() {
  local datei
  mkdir -p "$HOME/.local/bin" "$APPS"
  # Erst jetzt, da alle Kopien liegen, ersetzen die neuen Dateien die bisherigen.
  for datei in "${PROGRAMMDATEIEN[@]}"; do
    mv -f "$ZIEL/$datei.neu" "$ZIEL/$datei"
  done
  ln -sfn "$ZIEL/emoji-feld" "$HOME/.local/bin/emoji-feld"

  cat >"$DIENST" <<EOF
[Desktop Entry]
Type=Application
Name=Emoji-Feld
Comment=Emoji-Auswahl am Textcursor (läuft als Eingabemethode von KWin)
Exec="$ZIEL/emoji-feld"
Icon=face-smile
NoDisplay=true
X-KDE-Wayland-VirtualKeyboard=true
X-KDE-Wayland-Interfaces=org_kde_plasma_window_management
EOF
  cat >"$APPS/$KURZ" <<EOF
[Desktop Entry]
Type=Application
Name=Emoji-Feld öffnen
Comment=Emoji-Feld am Textcursor öffnen oder schließen (Win+.)
Exec="$ZIEL/emoji-feld" umschalten
Icon=face-smile
Terminal=false
NoDisplay=true
StartupNotify=false
X-KDE-Shortcuts=Meta+.
EOF
  melde_ablauftyp_an
  kbuildsycoca6 >/dev/null 2>&1
}

uebernimm_win_punkt() {
  local besitzer
  mapfile -t besitzer < <(inhaber "$WIN_PUNKT")
  if [ -n "${besitzer[0]:-}" ] && [ "${besitzer[0]}" != "$KURZ" ]; then
    # Dem bisherigen Inhaber bleiben seine übrigen Tasten.
    local rest
    rest="$(tasten "${besitzer[0]}" "${besitzer[1]}" | tr ' ' '\n' | grep -vx "$WIN_PUNKT" | tr '\n' ' ' || true)"
    # shellcheck disable=SC2086 # je Taste ein Argument
    belege "${besitzer[0]}" "${besitzer[1]}" $rest
  fi
  belege "$KURZ" _launch "$WIN_PUNKT"
}

einbauen() {
  voraussetzungen
  local quelle="${1:-}" datei bisher stand="Der Dienst läuft nicht"
  if [ -z "$quelle" ]; then
    quelle="$(mktemp -d)"
    dotnet publish "$HIER/src/EmojiFeld.Dienst" -c Release -r linux-x64 -o "$quelle"
  fi
  for datei in "${PROGRAMMDATEIEN[@]}"; do
    [ -f "$quelle/$datei" ] || abbruch "$quelle/$datei fehlt, nichts geändert."
  done

  bisher="$(dienst_pid)"
  kopiere_programm "$quelle"
  # Ab hier ändert sich etwas: auch ein unerwarteter Abbruch nennt den Rückweg.
  trap '[ $? -eq 0 ] || echo "Abbruch: Einbau unvollständig. Rückweg: $0 zurueck" >&2' EXIT
  merke_vorzustand
  lege_dateien_ab
  uebernimm_win_punkt

  if starte_neuen_dienst "$bisher"; then
    echo "Eingebaut: Win+. öffnet das Emoji-Feld. Rückweg: $0 zurueck"
    return 0
  fi
  if [ -n "$(dienst_pid)" ]; then
    stand="Es läuft noch die alte Fassung"
  fi
  trap - EXIT # der Rückweg steht in der folgenden Meldung
  abbruch "$stand. Nächster Schritt: noch einmal einbauen oder ab- und anmelden. Rückweg: $0 zurueck"
}

zurueck() {
  voraussetzungen
  local methode="" komponente="$WERK_INHABER" aktion="_launch" belegung="$WERK_TASTEN" gemerkt waehlen=1
  # Ohne Merkdatei wird nur die eigene Wahl zurückgenommen, eine fremde bleibt stehen.
  if [ ! -f "$MERKER" ] && [ "$(kreadconfig6 --file kwinrc --group Wayland --key InputMethod)" != "$DIENST" ]; then
    waehlen=0
  fi
  if [ -f "$MERKER" ]; then
    mapfile -t gemerkt <"$MERKER"
    methode="${gemerkt[0]:-}"
    komponente="${gemerkt[1]:-}"
    aktion="${gemerkt[2]:-}"
    belegung="${gemerkt[3]:-}"
  fi

  timeout -k 1 4 "$ZIEL/emoji-feld" ende >/dev/null 2>&1 || true
  if [ "$waehlen" = 1 ]; then
    waehle "$methode"
  fi
  belege "$KURZ" _launch
  if [ -n "$komponente" ]; then
    # shellcheck disable=SC2086 # je Taste ein Argument
    belege "$komponente" "$aktion" $belegung
  fi
  if [ -f "$ABLAUFTYP" ]; then
    rm -f "$ABLAUFTYP"
    lies_dateitypen_neu
  fi
  if [ -f "$MERKER" ]; then
    mv -f "$MERKER" "$MERKER.zuletzt"
  fi
  echo "Zurückgenommen. Die Programmdateien bleiben in $ZIEL."
}

case "${1:-}" in
  einbauen) einbauen "${2:-}" ;;
  zurueck) zurueck ;;
  *)
    echo "Aufruf: $0 einbauen [<veröffentlichter Ordner>] | zurueck" >&2
    exit 2
    ;;
esac
