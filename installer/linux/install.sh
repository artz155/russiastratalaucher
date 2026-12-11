#!/usr/bin/env bash
# PolyStrata Launcher - simple Linux installer (no root, no external packages).
set -euo pipefail

APP_NAME="PolyStrata Launcher"
VERSION="1.0.2"
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PACKAGE_ROOT="$(cd "$HERE/../.." && pwd)"

PREFIX="${PREFIX:-$HOME/.local/share/polystrata-launcher}"
BIN_DIR="${BIN_DIR:-$HOME/.local/bin}"
ENGINE_DIR="${POLYSTRATA_ENGINE:-}"
MODEL_ROOT="${POLYSTRATA_MODELS:-$HOME/models}"
UI_PORT="${POLYSTRATA_UI_PORT:-8099}"
MAKE_DESKTOP=1
INSTALL_DEPS=0
NO_BROWSER=0

while [[ $# -gt 0 ]]; do
  case "$1" in
    --prefix) PREFIX="$2"; shift 2 ;;
    --engine) ENGINE_DIR="$2"; shift 2 ;;
    --models) MODEL_ROOT="$2"; shift 2 ;;
    --ui-port) UI_PORT="$2"; shift 2 ;;
    --no-desktop) MAKE_DESKTOP=0; shift ;;
    --install-deps) INSTALL_DEPS=1; shift ;;
    --no-browser) NO_BROWSER=1; shift ;;
    -h|--help)
      cat <<EOF
PolyStrata Launcher installer (Linux)
  --prefix DIR       куда ставить (по умолчанию ~/.local/share/polystrata-launcher)
  --engine DIR       папка terminal установленной PolyStrata
  --models DIR       папка с GGUF (по умолчанию ~/models)
  --ui-port N        порт веб-интерфейса (по умолчанию 8099)
  --no-desktop       не создавать ярлык на рабочем столе
  --install-deps     попробовать установить python3 пакетным менеджером (нужен sudo)
  --no-browser       не открывать браузер автоматически
EOF
      exit 0 ;;
    *) echo "Неизвестный аргумент: $1"; exit 1 ;;
  esac
done

say()  { printf '\n== %s ==\n' "$1"; }
ok()   { printf '  OK  %s\n' "$1"; }
warn() { printf '  !   %s\n' "$1"; }
die()  { printf '  x   %s\n' "$1" >&2; exit 1; }

say "Проверка системы"
[[ "$(uname -m)" == "x86_64" ]] || die "Нужен x86_64."
if [[ -f /etc/os-release ]]; then
  . /etc/os-release
  ok "${PRETTY_NAME:-Linux}"
else
  ok "$(uname -s)"
fi

if ! command -v python3 >/dev/null 2>&1; then
  warn "python3 не найден."
  if [[ "$INSTALL_DEPS" == "1" ]]; then
    if command -v apt-get >/dev/null 2>&1; then sudo apt-get update && sudo apt-get install -y python3
    elif command -v dnf >/dev/null 2>&1; then sudo dnf install -y python3
    elif command -v pacman >/dev/null 2>&1; then sudo pacman -S --noconfirm python
    else die "Установите python3 вручную."
    fi
  else
    echo "    Debian/Ubuntu: sudo apt install python3"
    echo "    Fedora:        sudo dnf install python3"
    echo "    Arch:          sudo pacman -S python"
    echo "    Или повторите с --install-deps"
    exit 1
  fi
fi
python3 -c 'import sys; raise SystemExit(0 if sys.version_info >= (3,9) else 1)' \
  || die "Нужен Python 3.9+."
ok "Python: $(python3 -V 2>&1)"

say "Проверка GPU"
GPU_VENDOR="none"
if command -v nvidia-smi >/dev/null 2>&1; then
  LINE="$(nvidia-smi --query-gpu=name,memory.total,driver_version --format=csv,noheader,nounits 2>/dev/null | head -n1 || true)"
  if [[ -n "$LINE" ]]; then
    IFS=',' read -r GPU_NAME VRAM_MB DRIVER <<< "$LINE"
    GPU_NAME="$(echo "$GPU_NAME" | sed 's/^ *//;s/ *$//')"
    VRAM_MB="$(echo "$VRAM_MB" | sed 's/^ *//;s/ *$//')"
    DRIVER="$(echo "$DRIVER" | sed 's/^ *//;s/ *$//')"
    GPU_VENDOR="nvidia"
    MAJOR="${DRIVER%%.*}"
    if [[ "$MAJOR" =~ ^[0-9]+$ && "$MAJOR" -ge 580 ]]; then
      ok "NVIDIA: $GPU_NAME · ${VRAM_MB} МБ · драйвер $DRIVER (CUDA 13: да)"
    else
      warn "NVIDIA: $GPU_NAME · драйвер $DRIVER — нужен 580+. Обновите: https://www.nvidia.com/drivers"
    fi
  fi
fi
if [[ "$GPU_VENDOR" == "none" ]] && command -v lspci >/dev/null 2>&1; then
  LINE="$(lspci 2>/dev/null | grep -Ei 'VGA|3D controller|Display' | head -n1 || true)"
  if [[ -n "$LINE" ]]; then
    ok "GPU: $LINE"
    [[ "$LINE" =~ (NVIDIA) ]] && GPU_VENDOR="nvidia"
    [[ "$LINE" =~ (AMD|ATI|Radeon) ]] && GPU_VENDOR="amd"
  fi
fi
if [[ "$GPU_VENDOR" == "none" ]]; then
  warn "GPU не обнаружена. Qwen4 требует NVIDIA CUDA 13 или AMD HIP."
elif [[ "$GPU_VENDOR" == "amd" ]]; then
  warn "AMD: нужен amdgpu в ядре (обычно уже есть), ROCm не требуется для готового HIP-движка."
fi
ok "RAM: $(awk '/MemTotal/{printf "%.1f", $2/1048576}' /proc/meminfo) ГБ всего, $(awk '/MemAvailable/{printf "%.1f", $2/1048576}' /proc/meminfo) ГБ свободно"

say "Поиск PolyStrata"
CANDIDATES=()
[[ -n "$ENGINE_DIR" ]] && CANDIDATES+=("$ENGINE_DIR")
[[ -n "${POLYSTRATA_ENGINE:-}" ]] && CANDIDATES+=("$POLYSTRATA_ENGINE")
CANDIDATES+=("$HOME/polystrata/terminal" "/opt/polystrata/terminal")
FOUND_ENGINE=""
for c in "${CANDIDATES[@]}"; do
  if [[ -x "$c/engine-poly/strata-poly" || -x "$c/engine-poly/strata-poly.exe" ]]; then FOUND_ENGINE="$c"; break; fi
done
if [[ -n "$FOUND_ENGINE" ]]; then
  ok "Движок: $FOUND_ENGINE"
else
  warn "PolyStrata не найдена. Лаунчер установится, но модель не запустится."
  echo "    Официальная установка:"
  echo "      git clone https://github.com/simplexai-labs/PolyStrata.git ~/polystrata"
  echo "      cd ~/polystrata && ./setup.sh"
  echo "    Затем: $0 --engine ~/polystrata/terminal"
fi

MODEL_PATH=""
if [[ -d "$MODEL_ROOT" ]]; then
  MODEL_PATH="$(find "$MODEL_ROOT" -type f -name '*.gguf' ! -name 'mmproj*' \
    \( -name '*-00001-of-*' -o ! -name '*-of-*' \) 2>/dev/null | grep -i 'UD-Q4_K_M-00001-of' | head -n1 || true)"
  if [[ -z "$MODEL_PATH" ]]; then
    MODEL_PATH="$(find "$MODEL_ROOT" -type f -name '*.gguf' ! -name 'mmproj*' 2>/dev/null | head -n1 || true)"
  fi
fi
if [[ -n "$MODEL_PATH" ]]; then ok "Модель: $MODEL_PATH"; else warn "В $MODEL_ROOT нет GGUF — выберите модель в лаунчере."; fi

say "Установка файлов"
[[ -f "$PACKAGE_ROOT/PolyStrata.exe" || -d "$PACKAGE_ROOT/webui" ]] || die "Пакет повреждён: нет webui."
mkdir -p "$PREFIX" "$BIN_DIR" "$PREFIX/config/backups" "$PREFIX/profiles" "$PREFIX/logs"
for item in webui docs tools README.md LICENSE NOTICE.md; do
  if [[ -e "$PACKAGE_ROOT/$item" ]]; then
    rm -rf "$PREFIX/$item"
    cp -R "$PACKAGE_ROOT/$item" "$PREFIX/$item"
  fi
done
cp "$HERE/uninstall.sh" "$PREFIX/uninstall.sh"
chmod +x "$PREFIX/uninstall.sh"
ok "Файлы: $PREFIX"

EXPERT_PROFILE="$HOME/polystrata/PolyStrata-data/packs/qwen4-qwen4-35b-a3b-q4_k_m/expert-profile.txt"
[[ -f "$EXPERT_PROFILE" ]] || EXPERT_PROFILE=""

export PS_ENGINE="$FOUND_ENGINE" PS_MODEL="$MODEL_PATH" PS_EXPERT="$EXPERT_PROFILE" PS_CONFIG="$PREFIX/config/launcher.json"
python3 - <<'PY'
import glob, json, os
model = os.environ.get("PS_MODEL", "")
mmprojs = sorted(glob.glob(os.path.join(os.path.dirname(model), "mmproj*.gguf"))) if model else []
mmproj = next((p for p in mmprojs if "bf16" in os.path.basename(p).lower()), mmprojs[0] if mmprojs else "")
cfg = {
    "Version": 1,
    "EngineDir": os.environ.get("PS_ENGINE", ""),
    "ModelPath": model,
    "DisplayName": os.path.basename(model).replace(".gguf", "") if model else "",
    "Context": 524288, "Threads": 0, "PleMode": "direct", "KvQuant": "fp16",
    "KvResident": False,
    "BasinEnabled": True, "BasinResident": 2048, "BasinCap": 8,
    "BasinIndex": "quest", "BasinKvQuant": "int8",
    "ColdLut": False, "ColdQ2Lut": False,
    "RamExpertsAuto": True, "RamExpertsMib": -1,
    "VramPool": False, "VramReserveMib": 0, "RamReserveMib": 0,
    "ExpertProfile": os.environ.get("PS_EXPERT", ""),
    "VisionEnabled": bool(mmproj), "VisionMmproj": mmproj,
    "VisionDevice": "cpu", "VisionMaxTokens": 0,
    "Mtp": True, "Window": 8, "PromptBatch": 1024, "Parallel": 1,
    "Port": 8080, "ApiMonitor": True, "ExtraArgs": "", "LastProfile": "Стандартный",
}
path = os.environ["PS_CONFIG"]
if os.path.exists(path):
    try:
        with open(path, encoding="utf-8") as f:
            old = json.load(f)
        cfg.update({k: old[k] for k in old if k in cfg})
    except Exception:
        pass
with open(path, "w", encoding="utf-8") as f:
    json.dump(cfg, f, ensure_ascii=False, indent=4)
PY
ok "Конфигурация: $PREFIX/config/launcher.json"

say "Команда запуска"
LAUNCHER="$BIN_DIR/polystrata-launcher"
cat > "$LAUNCHER" <<EOF
#!/usr/bin/env bash
exec python3 "$PREFIX/webui/launcher.py" --ui-port "\${POLYSTRATA_UI_PORT:-$UI_PORT}" "\$@"
EOF
chmod +x "$LAUNCHER"
ok "Команда: $LAUNCHER"

ICON="$PREFIX/webui/icon.svg"
DESKTOP_FILE="$HOME/.local/share/applications/polystrata-launcher.desktop"
mkdir -p "$(dirname "$DESKTOP_FILE")"
cat > "$DESKTOP_FILE" <<EOF
[Desktop Entry]
Type=Application
Name=PolyStrata
Comment=Графический лаунчер PolyStrata
Exec="$LAUNCHER"
Icon=$ICON
Terminal=false
Categories=Utility;Development;
StartupNotify=false
EOF
chmod +x "$DESKTOP_FILE"
ok "Ярлык меню: $DESKTOP_FILE"

if [[ "$MAKE_DESKTOP" == "1" && -d "$HOME/Desktop" ]]; then
  cp "$DESKTOP_FILE" "$HOME/Desktop/polystrata-launcher.desktop"
  chmod +x "$HOME/Desktop/polystrata-launcher.desktop"
  ok "Ярлык на рабочем столе: $HOME/Desktop/polystrata-launcher.desktop"
fi

say "Авто-рекомендации"
REC="$PREFIX/config/recommendations.txt"
POLYSTRATA_MODELS="$MODEL_ROOT" python3 "$PREFIX/tools/hardware-advisor.py" > "$REC" 2>&1 || true
head -n 22 "$REC" 2>/dev/null || true
ok "Полный отчёт: $REC"

say "Готово"
echo "  Запуск: $LAUNCHER"
echo "  Или ярлык PolyStrata в меню приложений."
[[ -z "$FOUND_ENGINE" ]] && warn "Установите PolyStrata и укажите папку движка в настройках."
if [[ "$NO_BROWSER" == "0" ]]; then
  echo "  Открываю браузер…"
  "$LAUNCHER" &
fi
