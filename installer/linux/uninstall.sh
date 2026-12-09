#!/usr/bin/env bash
# PolyStrata Launcher - Linux uninstaller.
set -euo pipefail
PREFIX="${PREFIX:-$HOME/.local/share/polystrata-launcher}"
BIN_DIR="${BIN_DIR:-$HOME/.local/bin}"
KEEP=0
for arg in "$@"; do
  case "$arg" in
    --keep-config) KEEP=1 ;;
    --yes) YES=1 ;;
    *) echo "Неизвестный аргумент: $arg"; exit 1 ;;
  esac
done
if [[ "${YES:-0}" != "1" ]]; then
  read -r -p "Удалить PolyStrata Launcher из $PREFIX? Модели и PolyStrata не затрагиваются. [y/N] " ans
  [[ "$ans" =~ ^[Yy]$ ]] || { echo "Отменено."; exit 0; }
fi
pkill -f "polystrata-launcher" 2>/dev/null || true
pkill -f "webui/launcher.py" 2>/dev/null || true
rm -f "$BIN_DIR/polystrata-launcher"
rm -f "$HOME/.local/share/applications/polystrata-launcher.desktop"
rm -f "$HOME/Desktop/polystrata-launcher.desktop"
if [[ "$KEEP" == "1" ]]; then
  find "$PREFIX" -mindepth 1 -maxdepth 1 ! -name config ! -name profiles -exec rm -rf {} +
  echo "Удалено, конфигурация сохранена в $PREFIX."
else
  rm -rf "$PREFIX"
  echo "PolyStrata Launcher удалён."
fi
