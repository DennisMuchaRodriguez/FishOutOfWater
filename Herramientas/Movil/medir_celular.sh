#!/usr/bin/env bash
# Mide FishOutOfWater en el celular conectado por USB y deja un informe que Claude puede leer.
#
# Antes: en el celular, Opciones de desarrollador > Depuración USB (y aceptar el aviso al enchufarlo).
# Uso (Git Bash en Windows, o la terminal en Mac/Linux), desde la carpeta del proyecto:
#   bash Herramientas/Movil/medir_celular.sh                                   # 120 s con el juego ya instalado
#   bash Herramientas/Movil/medir_celular.sh -i Builds/Android/FishOutOfWater-medicion.apk -s 180
# Opciones: -i APK a instalar   -s segundos (120)   -c capturas (4)   -p paquete (com.DefaultCompany.FishOutOfWater)
#
# Mientras mide: entrá a un nivel con aves y jugá normal (el medidor de arriba a la izquierda tiene que verse;
# en el APK de medición sale solo, en otro APK se prende con un toque de 3 dedos).
# Al terminar queda Herramientas/Movil/Informes/<fecha>/ con:
#   informe.txt   celular, temperatura, resumen, las líneas [FOW-PERF]/[FOW-CENSO] y los errores
#   logcat.txt    el registro completo de Unity
#   captura_N.png capturas de pantalla
# Para que Claude lo vea: subí esa carpeta (git add + commit + push) o pegale informe.txt en el chat.
set -u
export MSYS_NO_PATHCONV=1   # Git Bash: que no cambie /sdcard/... por rutas de Windows

PKG=com.DefaultCompany.FishOutOfWater
SECS=120
SHOTS=4
APK=""
while getopts "i:s:c:p:" o; do
  case $o in
    i) APK=$OPTARG ;;
    s) SECS=$OPTARG ;;
    c) SHOTS=$OPTARG ;;
    p) PKG=$OPTARG ;;
    *) sed -n 2,20p "$0"; exit 1 ;;
  esac
done

# --- adb: el del PATH, o el que trae Unity (módulo Android) ---
ADB=""
if command -v adb >/dev/null 2>&1; then ADB=adb; fi
if [ -z "$ADB" ]; then
  for c in "/c/Program Files/Unity/Hub/Editor/"*/Editor/Data/PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb.exe \
           "/Applications/Unity/Hub/Editor/"*/PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb \
           "$HOME/Unity/Hub/Editor/"*/Editor/Data/PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb \
           "${ANDROID_HOME:-/nada}/platform-tools/adb" "${LOCALAPPDATA:-/nada}/Android/Sdk/platform-tools/adb.exe"; do
    if [ -x "$c" ]; then ADB="$c"; fi
  done
fi
if [ -z "$ADB" ]; then
  echo "No encuentro adb. Instalá el módulo Android de Unity (Unity Hub > Installs > Add modules) o las platform-tools."
  exit 1
fi

STATE=$("$ADB" get-state 2>/dev/null | tr -d '\r')
if [ "$STATE" != "device" ]; then
  echo "No hay celular listo ($STATE). Enchufalo, activá Depuración USB y aceptá el aviso en la pantalla."
  "$ADB" devices
  exit 1
fi

HERE=$(cd "$(dirname "$0")" && pwd)
OUT="$HERE/Informes/$(date +%Y-%m-%d_%H-%M)"
mkdir -p "$OUT"
REP="$OUT/informe.txt"

prop() { "$ADB" shell getprop "$1" | tr -d '\r'; }
temp() {
  local b
  b=$("$ADB" shell dumpsys battery 2>/dev/null | tr -d '\r' | grep -m1 temperature | grep -o '[0-9]*')
  if [ -n "$b" ]; then echo "bateria $((b / 10)).$((b % 10)) C"; fi
  "$ADB" shell dumpsys thermalservice 2>/dev/null | tr -d '\r' | grep -m1 -i "Thermal Status" | sed 's/^ */estado termico: /'
}

{
  echo "== FishOutOfWater: medición en el celular =="
  echo "fecha: $(date '+%Y-%m-%d %H:%M')"
  echo "celular: $(prop ro.product.manufacturer) $(prop ro.product.model)  Android $(prop ro.build.version.release)  chip $(prop ro.soc.model) $(prop ro.board.platform)"
  echo "pantalla: $("$ADB" shell wm size | tr -d '\r' | tail -1)  densidad $("$ADB" shell wm density | tr -d '\r' | tail -1)"
  echo "temperatura al empezar: $(temp | tr '\n' ' ')"
  echo "segundos: $SECS"
} > "$REP"

if [ -n "$APK" ]; then
  echo "Instalando $APK ..."
  "$ADB" install -r "$APK" | tee -a "$REP" || exit 1
fi

"$ADB" logcat -c
"$ADB" logcat -v time Unity:V AndroidRuntime:E CRASH:E DEBUG:E libc:E '*:S' > "$OUT/logcat.txt" 2>/dev/null &
LOGPID=$!
"$ADB" shell monkey -p "$PKG" -c android.intent.category.LAUNCHER 1 >/dev/null 2>&1
echo "Midiendo $SECS s: jugá un nivel con aves. Capturas: $SHOTS. Informe en $OUT"

STEP=$((SECS / (SHOTS + 1)))
[ "$STEP" -lt 5 ] && STEP=5
ELAPSED=0
N=0
while [ "$ELAPSED" -lt "$SECS" ]; do
  WAIT=$STEP
  [ $((ELAPSED + WAIT)) -gt "$SECS" ] && WAIT=$((SECS - ELAPSED))
  sleep "$WAIT"
  ELAPSED=$((ELAPSED + WAIT))
  if [ "$N" -lt "$SHOTS" ] && [ "$ELAPSED" -lt "$SECS" ]; then
    N=$((N + 1))
    "$ADB" shell screencap -p /sdcard/fow_captura.png >/dev/null 2>&1 && \
      "$ADB" pull /sdcard/fow_captura.png "$OUT/captura_$N.png" >/dev/null 2>&1
    echo "  captura $N ($ELAPSED s)"
  fi
done
"$ADB" shell rm -f /sdcard/fow_captura.png >/dev/null 2>&1
kill "$LOGPID" 2>/dev/null
wait "$LOGPID" 2>/dev/null

tr -d '\r' < "$OUT/logcat.txt" > "$OUT/logcat.tmp" && mv "$OUT/logcat.tmp" "$OUT/logcat.txt"
{
  echo "temperatura al terminar: $(temp | tr '\n' ' ')"
  echo
  echo "== RESUMEN (ventanas de 5 s en el lago) =="
  grep -o '\[FOW-PERF\].*' "$OUT/logcat.txt" | awk '
    { for (i = 2; i <= NF; i++) { split($i, kv, "="); v[kv[1]] = kv[2] }
      if (v["escena"] == "MainMenu" || v["escena"] == "Taller") next
      n++; fps += v["fps"]; cpu += v["cpu"]; dib += v["dibujo"]; gpu += v["gpu"]; dc += v["dc"]; tri += v["tris"]
      if (n == 1 || v["bajo1"] < low) low = v["bajo1"]
      if (n == 1 || v["fps"] < minf) minf = v["fps"]
      lim[v["limite"]]++ }
    END {
      if (n == 0) { print "sin líneas [FOW-PERF] del lago: ¿se vio el medidor? ¿se entró a un nivel?"; exit }
      printf "ventanas %d  fps promedio %.1f  peor ventana %.1f  peor 1%% bajo %.1f\n", n, fps/n, minf, low
      printf "cpu %.1f ms  dibujo %.1f ms  gpu %.1f ms  draw calls %.0f  triangulos %.0f\n", cpu/n, dib/n, gpu/n, dc/n, tri/n
      printf "limite:"; for (k in lim) printf " %s=%d", k, lim[k]; printf "\n" }'
  echo
  echo "== CELULAR Y JUEGO =="
  grep -o '\[FOW-INFO\].*' "$OUT/logcat.txt" | tail -2
  echo
  echo "== MEDICIONES CADA 5 s =="
  grep -o '\[FOW-PERF\].*' "$OUT/logcat.txt"
  echo
  echo "== CENSO DE LA ESCENA =="
  grep -o '\[FOW-CENSO\].*' "$OUT/logcat.txt"
  echo
  echo "== ERRORES Y EXCEPCIONES =="
  grep -E "Exception|Error|error CS|FATAL|signal [0-9]+|ANR" "$OUT/logcat.txt" | sed 's/^[0-9-]* [0-9:.]* //' \
    | sort | uniq -c | sort -rn | head -40
} >> "$REP"

echo
sed -n '/== RESUMEN/,/^$/p' "$REP"
echo "Listo: $REP"
echo "Para que Claude lo vea:  git add \"Herramientas/Movil/Informes/$(basename "$OUT")\" && git commit -m \"Informe de rendimiento\" && git push"
