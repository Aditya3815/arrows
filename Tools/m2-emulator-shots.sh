#!/bin/bash
# Installs Builds/Arrows-M2.apk on the running emulator, starts it with the dev flag `autoplay shots` (intent extras), and takes an adb
# screencap whenever the game logs "ARROWS_SHOT <name> level=<n> ..." (the game freezes its clock for 4 s at each of these moments).
# Also saves the filtered logcat. Usage: Tools/m2-emulator-shots.sh [apk] [outdir] [timeoutSeconds]
ADB="/c/Users/tiadi/AppData/Local/Android/Sdk/platform-tools/adb.exe"
APK="${1:-Builds/Arrows-M2.apk}"
OUT="${2:-Docs/img}"
LIMIT="${3:-420}"
PKG=com.UnityTechnologies.com.unity.template.urpblank
mkdir -p "$OUT"
"$ADB" install -r -t "$APK" | tail -1
"$ADB" shell am force-stop $PKG
"$ADB" logcat -c
ACT=$("$ADB" shell cmd package resolve-activity --brief $PKG | tail -1 | tr -d '\r')
echo "activity: $ACT"
"$ADB" shell am start -n "$ACT" -e autoplay shots >/dev/null
declare -A done_markers
start=$(date +%s)
while true; do
  sleep 1
  now=$(date +%s)
  if [ $((now-start)) -gt "$LIMIT" ]; then echo "TIMEOUT after ${LIMIT}s"; break; fi
  "$ADB" logcat -d -s Unity > "$OUT/m2-logcat-raw.txt" 2>/dev/null
  while IFS= read -r line; do
    name=$(echo "$line" | sed -n 's/.*ARROWS_SHOT \([a-z-]*\) level=\([0-9]\).*/\1 \2/p')
    [ -z "$name" ] && continue
    set -- $name
    key="$2-$1"
    if [ -z "${done_markers[$key]}" ]; then
      done_markers[$key]=1
      lvl=$([ "$2" = "0" ] && echo level4 || echo dog)
      sleep 1.3
      "$ADB" exec-out screencap -p > "$OUT/m2-$lvl-$1.png"
      echo "shot: $OUT/m2-$lvl-$1.png"
    fi
  done < <(grep "ARROWS_SHOT " "$OUT/m2-logcat-raw.txt" | tr -d '\r')
  if grep -q "ARROWS_AUTOPLAY_DONE" "$OUT/m2-logcat-raw.txt"; then echo "autoplay done"; break; fi
done
"$ADB" logcat -d -s Unity > "$OUT/m2-logcat-raw.txt"
"$ADB" logcat -d *:E > "$OUT/m2-logcat-errors.txt"
echo "logcat lines: $(wc -l < "$OUT/m2-logcat-raw.txt")"
